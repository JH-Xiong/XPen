/* Copyright (c) 2006-2008, Peter Golde
 * All rights reserved.
 * 
 * Redistribution and use in source and binary forms, with or without 
 * modification, are permitted provided that the following conditions are 
 * met:
 * 
 * 1. Redistributions of source code must retain the above copyright
 * notice, this list of conditions and the following disclaimer.
 * 
 * 2. Redistributions in binary form must reproduce the above copyright
 * notice, this list of conditions and the following disclaimer in the
 * documentation and/or other materials provided with the distribution.
 * 
 * 3. Neither the name of Peter Golde, nor "Purple Pen", nor the names
 * of its contributors may be used to endorse or promote products
 * derived from this software without specific prior written permission.
 * 
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF
 * MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
 * DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
 * BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
 * SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
 * WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
 * NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE
 * USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY
 * OF SUCH DAMAGE.
 */

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using System.Globalization;
using CrashReporterDotNET;
using System.Configuration;
using System.IO;

namespace PurplePen
{
    static class Program
    {
        private static bool crashReported = false;   // Has a crash already been reported?

        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            // Resources are preserialized by the .NET 10 SDK. On .NET Framework 4.8,
            // KeysConverter ignores the invariant culture and looks shortcuts up in the
            // current UI language, so names such as "Del" fail to load the main window.
            TypeDescriptor.AddProvider(new FrameworkKeysConverterProvider(), typeof(Keys));

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Make sure that settings aren't corrupted, and fix them.
            try {
                string uiLanguage = Settings.Default.UILanguage;
            }
            catch (ConfigurationErrorsException ex) { //(requires System.Configuration)
                // Once the configuration system is corrupt, there doesn't appear a way to 
                // fix it (Settings.Default.Reload() doesn't work, even though you would
                // think it would. So restarting the application appears to be the best way.
                // We inform the user in case deleting doesn't work they can try to delete the file
                // themselves. This is so rare it isn't worth localizing the message.

                string filename = ((ConfigurationErrorsException)ex.InnerException).Filename;
                MessageBox.Show(string.Format("The configuration file '{0}' is corrupted. XPen will delete this file and restart.", filename),
                                "Corrupt Configuration File",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                File.Delete(filename);
                System.Diagnostics.Process.Start(Application.ExecutablePath); // start new instance of application
                return;  // exit current instance of application.
            }

            // Enable crash reporting.
            Application.ThreadException += (sender, e) => SendCrashReport(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (sender, e) => {
                    SendCrashReport((Exception)e.ExceptionObject);
                    Environment.Exit(0);
                };



            InitUILanguage();
            InitClientId();
            FontDesc.InitializeFonts();

            if (args.Length > 0 && LoadCommandLineFile(args[0])) {
                // We successfully loaded a file from the command line.
                // Nothing more to do here.
            }
            else {
                // No command line args. Show initial screen to load/create an event.
                new InitialScreen().Show();
            }

            Application.Run();
        }

        // Initialize the UI language. If there is no language set, keep with the default language.
        static void InitUILanguage()
        {
            string uiLanguage = Settings.Default.UILanguage;

            if (!string.IsNullOrEmpty(uiLanguage)) {
                try {
                    System.Threading.Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(uiLanguage);
                }
                catch (Exception) { }        // Ignore problem -- e.g. this culture name isn't supported.
            }
        }

        // Initialize the client id if we don't have one.
        static void InitClientId()
        {
            Guid clientId = Settings.Default.ClientId;
            if (clientId == new Guid()) {
                Settings.Default.ClientId = Guid.NewGuid();
                Settings.Default.Save();
            }
        }

        // Attempt to load file from a command line file. Return true on success.
        static bool LoadCommandLineFile(string filename)
        {
            MainFrame mainFrame = new MainFrame();
            Controller controller = new Controller(mainFrame);

            if (!controller.LoadInitialFile(filename, true)) {
                // File didn't load. 
                // Go back and show the initial screen again.
                mainFrame.Dispose();
                return false;
            }

            // Start the UI
            mainFrame.Show();
            return true;
        }

        // Put up dialog to send crash report.
        private static void SendCrashReport(Exception exception)
        {
            if (!crashReported) {
                crashReported = true;   // Only report crash one time. Further ones are likely to be annoying and useless.

                try {
                    string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash-log.txt");
                    File.WriteAllText(logPath, exception == null ? "(null)" : exception.ToString());
                }
                catch (Exception) { }

                var reportCrash = new ReportCrash {
                    // XPen does not send crash reports to purple-pen.org.
                    FromEmail = "",
                    ToEmail = "",
                    SmtpHost = "",
                    Port = 587,
                    UserName = "",
                    Password = "",
                    EnableSSL = false,

                    TextIntro = MiscText.CrashIntro,
                    TextEmail = MiscText.CrashEmail,
                    TextMessage = MiscText.CrashMessage,
                    TextSend = MiscText.CrashSend,
                    TextSave = MiscText.CrashSave,
                    TextCancel = MiscText.CrashCancel
                };

                reportCrash.Send(exception);
            }
        }

        // TypeConverter installed before any form reads its resources.
        sealed class FrameworkKeysConverterProvider : TypeDescriptionProvider
        {
            public FrameworkKeysConverterProvider()
                : base(TypeDescriptor.GetProvider(typeof(Keys)))
            {
            }

            public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object instance)
            {
                return new FrameworkKeysDescriptor(base.GetTypeDescriptor(objectType, instance));
            }
        }

        sealed class FrameworkKeysDescriptor : CustomTypeDescriptor
        {
            public FrameworkKeysDescriptor(ICustomTypeDescriptor parent)
                : base(parent)
            {
            }

            public override TypeConverter GetConverter()
            {
                return new FrameworkKeysConverter();
            }
        }

        // Accept the invariant shortcut names the SDK writes, without asking the
        // culture-specific Framework converter.
        sealed class FrameworkKeysConverter : KeysConverter
        {
            static readonly Dictionary<string, Keys> aliases = new Dictionary<string, Keys>(StringComparer.OrdinalIgnoreCase)
            {
                { "Del", Keys.Delete },
                { "Ins", Keys.Insert },
                { "Esc", Keys.Escape },
                { "Enter", Keys.Return },
                { "Backspace", Keys.Back },
                { "PgUp", Keys.PageUp },
                { "PgDn", Keys.PageDown },
                { "PageUp", Keys.PageUp },
                { "PageDown", Keys.PageDown },
                { "Ctrl", Keys.Control },
                { "Control", Keys.Control },
                { "Shift", Keys.Shift },
                { "Alt", Keys.Alt },
                { "0", Keys.D0 }, { "1", Keys.D1 }, { "2", Keys.D2 }, { "3", Keys.D3 }, { "4", Keys.D4 },
                { "5", Keys.D5 }, { "6", Keys.D6 }, { "7", Keys.D7 }, { "8", Keys.D8 }, { "9", Keys.D9 },
            };

            public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
            {
                string text = value as string;
                if (text == null)
                    return base.ConvertFrom(context, culture, value);

                text = text.Trim();
                if (text.Length == 0)
                    return Keys.None;

                Keys result = Keys.None;
                string[] parts = text.Split('+');
                for (int i = 0; i < parts.Length; i++) {
                    string token = parts[i].Trim();
                    if (token.Length == 0)
                        continue;

                    Keys key;
                    if (!aliases.TryGetValue(token, out key))
                        key = (Keys)Enum.Parse(typeof(Keys), token, true);
                    result |= key;
                }
                return result;
            }
        }

    }
}