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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;

namespace PurplePen
{
    public partial class InitialScreen : BaseDialog
    {
        float dpiScale = 1.0F;
        Bitmap headerIconBitmap;
        Label sectionLabel;
        Panel footerPanel;
        Button cancelButton;
        RadioButton hoveredChoice;
        bool okHovered;
        bool okPressed;
        bool cancelHovered;
        bool cancelPressed;
        RadioButton lastClickChoice;
        int lastClickTime;
        Point lastClickPos;

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        static extern IntPtr LoadCursor(IntPtr hInstance, int lpCursorName);

        static readonly Cursor ModernHandCursor = CreateModernHandCursor();

        static Cursor CreateModernHandCursor()
        {
            IntPtr hCursor = LoadCursor(IntPtr.Zero, 32649); // IDC_HAND
            return hCursor != IntPtr.Zero ? new Cursor(hCursor) : Cursors.Hand;
        }

        public InitialScreen()
        {
            InitializeComponent();

            // Only enable the sample event if it exists.
            openSampleRadioButton.Enabled = File.Exists(SampleEventFileName());

            // Only enable last event if it exists.
            if (File.Exists(Settings.Default.LastLoadedFile)) {
                openLastRadioButton.Text = string.Format(MiscText.OpenLastEvent, Path.GetFileNameWithoutExtension(Settings.Default.LastLoadedFile));
            }
            else {
                openLastRadioButton.Enabled = false;
                openLastRadioButton.Checked = false;
                openExistingRadioButton.Checked = true;
            }

            ApplyWelcomeStyle();
        }

        int S(float px)
        {
            return (int)Math.Round(px * dpiScale);
        }

        float Sf(float px)
        {
            return px * dpiScale;
        }

        static void EnableDoubleBuffering(Control control)
        {
            PropertyInfo prop = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
            if (prop != null)
                prop.SetValue(control, true, null);
        }

        static GraphicsPath CreateRoundedPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2F, Math.Min(rect.Width, rect.Height));
            if (d <= 0.5F) {
                path.AddRectangle(rect);
                return path;
            }

            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // Visual only. The four choices and both buttons keep their original actions.
        void ApplyWelcomeStyle()
        {
            using (Graphics g = CreateGraphics()) {
                dpiScale = Math.Max(1.0F, g.DpiX / 96F);
            }

            using (Stream stream = typeof(InitialScreen).Assembly.GetManifestResourceStream("PurplePen.Images.XPenIcon.png")) {
                if (stream != null)
                    headerIconBitmap = new Bitmap(stream);
            }
            Disposed += (s, e) => {
                if (headerIconBitmap != null) {
                    headerIconBitmap.Dispose();
                    headerIconBitmap = null;
                }
            };

            DoubleBuffered = true;
            Text = MiscText.AppTitle;
            BackColor = Color.FromArgb(250, 248, 251);
            ForeColor = XPenTheme.Ink;
            Font = new Font("Microsoft YaHei UI", 9F);

            ClientSize = new Size(S(440), S(476));

            panel1.Visible = false;
            donationLink.Visible = false;
            label1.Visible = false;

            backgroundPanel.Dock = DockStyle.None;
            backgroundPanel.Location = new Point(0, 0);
            backgroundPanel.Size = new Size(ClientSize.Width, S(124));
            EnableDoubleBuffering(backgroundPanel);

            sectionLabel = new Label();
            sectionLabel.Text = "开始使用";
            sectionLabel.AutoSize = true;
            sectionLabel.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold);
            sectionLabel.ForeColor = Color.FromArgb(122, 110, 128);
            sectionLabel.BackColor = BackColor;
            sectionLabel.Location = new Point(S(24), S(136));
            Controls.Add(sectionLabel);

            int cardY = S(162);
            foreach (RadioButton choice in new[] { createNewRadioButton, openExistingRadioButton, openLastRadioButton, openSampleRadioButton }) {
                choice.AutoSize = false;
                choice.FlatStyle = FlatStyle.Flat;
                choice.FlatAppearance.BorderSize = 0;
                choice.FlatAppearance.MouseDownBackColor = BackColor;
                choice.FlatAppearance.MouseOverBackColor = BackColor;
                choice.FlatAppearance.CheckedBackColor = BackColor;
                choice.Appearance = Appearance.Button;
                choice.BackColor = BackColor;
                choice.Font = Font;
                choice.Location = new Point(S(24), cardY);
                choice.Size = new Size(ClientSize.Width - S(48), S(56));
                choice.Cursor = choice.Enabled ? ModernHandCursor : Cursors.Default;
                EnableDoubleBuffering(choice);

                choice.CheckedChanged += WelcomeChoiceChanged;
                choice.EnabledChanged += WelcomeChoiceEnabledChanged;
                choice.MouseEnter += WelcomeChoiceMouseEnter;
                choice.MouseLeave += WelcomeChoiceMouseLeave;
                choice.MouseDown += WelcomeChoiceMouseDown;
                choice.Paint += ChoiceCard_Paint;
                cardY += S(64);
            }

            footerPanel = new Panel();
            footerPanel.Dock = DockStyle.None;
            footerPanel.Bounds = new Rectangle(0, S(424), ClientSize.Width, S(52));
            footerPanel.BackColor = Color.White;
            EnableDoubleBuffering(footerPanel);
            footerPanel.Paint += FooterPanel_Paint;
            Controls.Add(footerPanel);

            Label hintLabel = new Label();
            hintLabel.Text = "双击选项或按 Enter 确认";
            hintLabel.AutoSize = true;
            hintLabel.Font = new Font("Microsoft YaHei UI", 8F);
            hintLabel.ForeColor = Color.FromArgb(142, 131, 149);
            hintLabel.BackColor = Color.White;
            hintLabel.Location = new Point(S(24), S(18));
            footerPanel.Controls.Add(hintLabel);

            okButton.Parent = footerPanel;
            okButton.FlatStyle = FlatStyle.Flat;
            okButton.FlatAppearance.BorderSize = 0;
            okButton.BackColor = Color.White;
            okButton.ForeColor = Color.White;
            okButton.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            okButton.Size = new Size(S(92), S(32));
            okButton.Location = new Point(footerPanel.Width - S(24) - okButton.Width, S(10));
            okButton.Cursor = ModernHandCursor;
            EnableDoubleBuffering(okButton);
            okButton.MouseEnter += (s, e) => { okHovered = true; okButton.Invalidate(); };
            okButton.MouseLeave += (s, e) => { okHovered = false; okPressed = false; okButton.Invalidate(); };
            okButton.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { okPressed = true; okButton.Invalidate(); } };
            okButton.MouseUp += (s, e) => { okPressed = false; okButton.Invalidate(); };
            okButton.Paint += OkButton_Paint;

            cancelButton = new Button();
            cancelButton.Text = "取消";
            cancelButton.FlatStyle = FlatStyle.Flat;
            cancelButton.FlatAppearance.BorderSize = 0;
            cancelButton.BackColor = Color.White;
            cancelButton.ForeColor = Color.FromArgb(74, 65, 80);
            cancelButton.Font = new Font("Microsoft YaHei UI", 9F);
            cancelButton.Size = new Size(S(76), S(32));
            cancelButton.Location = new Point(okButton.Left - S(10) - cancelButton.Width, S(10));
            cancelButton.Cursor = ModernHandCursor;
            cancelButton.TabIndex = okButton.TabIndex + 1;
            EnableDoubleBuffering(cancelButton);
            cancelButton.Click += quitButton_Click;
            cancelButton.MouseEnter += (s, e) => { cancelHovered = true; cancelButton.Invalidate(); };
            cancelButton.MouseLeave += (s, e) => { cancelHovered = false; cancelPressed = false; cancelButton.Invalidate(); };
            cancelButton.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { cancelPressed = true; cancelButton.Invalidate(); } };
            cancelButton.MouseUp += (s, e) => { cancelPressed = false; cancelButton.Invalidate(); };
            cancelButton.Paint += CancelButton_Paint;
            footerPanel.Controls.Add(cancelButton);
            CancelButton = cancelButton;
        }

        void WelcomeChoiceChanged(object sender, EventArgs e)
        {
            RadioButton choice = sender as RadioButton;
            if (choice != null)
                choice.Invalidate();
        }

        void WelcomeChoiceEnabledChanged(object sender, EventArgs e)
        {
            RadioButton choice = sender as RadioButton;
            if (choice != null) {
                choice.Cursor = choice.Enabled ? ModernHandCursor : Cursors.Default;
                choice.Invalidate();
            }
        }

        void WelcomeChoiceMouseEnter(object sender, EventArgs e)
        {
            hoveredChoice = sender as RadioButton;
            if (hoveredChoice != null)
                hoveredChoice.Invalidate();
        }

        void WelcomeChoiceMouseLeave(object sender, EventArgs e)
        {
            RadioButton choice = sender as RadioButton;
            if (hoveredChoice == choice)
                hoveredChoice = null;
            if (choice != null)
                choice.Invalidate();
        }

        void WelcomeChoiceMouseDown(object sender, MouseEventArgs e)
        {
            RadioButton choice = sender as RadioButton;
            if (choice == null || e.Button != MouseButtons.Left || !choice.Enabled)
                return;

            int now = Environment.TickCount;
            Size dblSize = SystemInformation.DoubleClickSize;
            bool isDoubleClick = (e.Clicks >= 2) ||
                (lastClickChoice == choice &&
                 unchecked(now - lastClickTime) <= SystemInformation.DoubleClickTime &&
                 Math.Abs(e.X - lastClickPos.X) <= dblSize.Width &&
                 Math.Abs(e.Y - lastClickPos.Y) <= dblSize.Height);

            if (isDoubleClick) {
                lastClickChoice = null;
                choice.Checked = true;
                okButton.PerformClick();
            }
            else {
                lastClickChoice = choice;
                lastClickTime = now;
                lastClickPos = e.Location;
            }
        }

        string GetChoiceSubtitle(RadioButton choice)
        {
            if (choice == createNewRadioButton)
                return "从定向地图文件创建新的线路设计项目";
            if (choice == openExistingRadioButton)
                return "浏览并打开本地 .ppen / .xpen 赛事文件";
            if (choice == openLastRadioButton) {
                if (choice.Enabled && !string.IsNullOrEmpty(Settings.Default.LastLoadedFile))
                    return "最近编辑 · " + Path.GetFileName(Settings.Default.LastLoadedFile);
                return "暂无最近打开的赛事记录";
            }
            return "使用内置示例地图体验线路设计功能";
        }

        void ChoiceCard_Paint(object sender, PaintEventArgs e)
        {
            RadioButton choice = sender as RadioButton;
            if (choice == null)
                return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            g.Clear(BackColor);

            bool selected = choice.Checked && choice.Enabled;
            bool hovered = (hoveredChoice == choice) && choice.Enabled && !selected;
            bool enabled = choice.Enabled;

            RectangleF cardRect = new RectangleF(0.5F, 0.5F, choice.Width - 1.5F, choice.Height - 1.5F);
            Color fillColor = !enabled
                ? Color.FromArgb(244, 242, 246)
                : (selected ? Color.FromArgb(251, 242, 250) : (hovered ? Color.FromArgb(245, 239, 247) : Color.White));
            Color borderColor = !enabled
                ? Color.FromArgb(235, 230, 238)
                : (selected ? Color.FromArgb(166, 38, 139) : (hovered ? Color.FromArgb(213, 191, 211) : Color.FromArgb(231, 224, 234)));
            float borderWidth = selected ? Sf(1.5F) : Sf(1F);

            using (GraphicsPath cardPath = CreateRoundedPath(cardRect, Sf(10)))
            using (SolidBrush fillBrush = new SolidBrush(fillColor))
            using (Pen borderPen = new Pen(borderColor, borderWidth)) {
                g.FillPath(fillBrush, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            if (selected) {
                RectangleF accentRect = new RectangleF(Sf(4.5F), Sf(12), Sf(3.5F), choice.Height - Sf(24));
                using (GraphicsPath accentPath = CreateRoundedPath(accentRect, Sf(1.75F)))
                using (SolidBrush accentBrush = new SolidBrush(Color.FromArgb(166, 38, 139)))
                    g.FillPath(accentBrush, accentPath);
            }

            // Left icon badge
            float badgeSize = Sf(34);
            RectangleF badgeRect = new RectangleF(Sf(15), (choice.Height - badgeSize) / 2F, badgeSize, badgeSize);
            Color badgeFill = !enabled
                ? Color.FromArgb(238, 235, 240)
                : (selected ? Color.FromArgb(242, 223, 240) : Color.FromArgb(242, 238, 244));
            Color glyphColor = !enabled
                ? Color.FromArgb(176, 167, 181)
                : (selected ? Color.FromArgb(166, 38, 139) : Color.FromArgb(98, 86, 105));

            using (GraphicsPath badgePath = CreateRoundedPath(badgeRect, Sf(8)))
            using (SolidBrush badgeBrush = new SolidBrush(badgeFill))
                g.FillPath(badgeBrush, badgePath);

            DrawChoiceGlyph(g, choice, badgeRect, glyphColor);

            // Two-line text
            float textX = Sf(60);
            float textWidth = Math.Max(Sf(60), choice.Width - textX - Sf(42));
            Color titleColor = !enabled
                ? Color.FromArgb(165, 155, 169)
                : (selected ? Color.FromArgb(138, 29, 117) : XPenTheme.Ink);
            Color descColor = !enabled
                ? Color.FromArgb(181, 172, 185)
                : Color.FromArgb(122, 110, 128);

            using (StringFormat fmt = new StringFormat(StringFormatFlags.NoWrap)) {
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                fmt.LineAlignment = StringAlignment.Center;

                using (Font titleFont = new Font("Microsoft YaHei UI", 9.5F, selected ? FontStyle.Bold : FontStyle.Regular))
                using (SolidBrush titleBrush = new SolidBrush(titleColor))
                    g.DrawString(choice.Text, titleFont, titleBrush, new RectangleF(textX, Sf(8), textWidth, Sf(20)), fmt);

                using (Font descFont = new Font("Microsoft YaHei UI", 8F))
                using (SolidBrush descBrush = new SolidBrush(descColor))
                    g.DrawString(GetChoiceSubtitle(choice), descFont, descBrush, new RectangleF(textX, Sf(29), textWidth, Sf(18)), fmt);
            }

            // Right radio/check indicator
            float cx = choice.Width - Sf(22);
            float cy = choice.Height / 2F;
            if (selected) {
                float d = Sf(18);
                using (SolidBrush circleBrush = new SolidBrush(Color.FromArgb(166, 38, 139)))
                    g.FillEllipse(circleBrush, cx - d / 2F, cy - d / 2F, d, d);

                using (Pen checkPen = new Pen(Color.White, Sf(1.8F))) {
                    checkPen.StartCap = LineCap.Round;
                    checkPen.EndCap = LineCap.Round;
                    checkPen.LineJoin = LineJoin.Round;
                    g.DrawLines(checkPen, new[] {
                        new PointF(cx - Sf(4.0F), cy + Sf(0.2F)),
                        new PointF(cx - Sf(1.0F), cy + Sf(3.2F)),
                        new PointF(cx + Sf(4.3F), cy - Sf(2.8F))
                    });
                }
            }
            else {
                float d = Sf(16);
                Color ringColor = !enabled
                    ? Color.FromArgb(221, 215, 224)
                    : (hovered ? Color.FromArgb(185, 155, 182) : Color.FromArgb(207, 198, 212));
                using (Pen ringPen = new Pen(ringColor, Sf(1.5F)))
                    g.DrawEllipse(ringPen, cx - d / 2F, cy - d / 2F, d, d);
            }
        }

        void DrawChoiceGlyph(Graphics g, RadioButton choice, RectangleF badge, Color color)
        {
            float cx = badge.X + badge.Width / 2F;
            float cy = badge.Y + badge.Height / 2F;
            using (Pen pen = new Pen(color, Sf(1.75F))) {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                if (choice == createNewRadioButton) {
                    float r = Sf(6.0F);
                    g.DrawLine(pen, cx - r, cy, cx + r, cy);
                    g.DrawLine(pen, cx, cy - r, cx, cy + r);
                }
                else if (choice == openExistingRadioButton) {
                    GraphicsPath folder = new GraphicsPath();
                    float x0 = cx - Sf(7.5F);
                    float y0 = cy - Sf(5.5F);
                    folder.AddLines(new[] {
                        new PointF(x0, y0 + Sf(1.5F)),
                        new PointF(x0 + Sf(5.2F), y0 + Sf(1.5F)),
                        new PointF(x0 + Sf(6.8F), y0 + Sf(3.4F)),
                        new PointF(x0 + Sf(14.5F), y0 + Sf(3.4F)),
                        new PointF(x0 + Sf(14.5F), y0 + Sf(11.5F)),
                        new PointF(x0, y0 + Sf(11.5F)),
                    });
                    folder.CloseFigure();
                    g.DrawPath(pen, folder);
                    folder.Dispose();
                }
                else if (choice == openLastRadioButton) {
                    float r = Sf(7.0F);
                    g.DrawEllipse(pen, cx - r, cy - r, r * 2F, r * 2F);
                    g.DrawLine(pen, cx, cy - Sf(3.8F), cx, cy);
                    g.DrawLine(pen, cx, cy, cx + Sf(3.2F), cy + Sf(2.2F));
                }
                else {
                    float ro = Sf(7.2F);
                    float ri = Sf(3.5F);
                    g.DrawEllipse(pen, cx - ro, cy - ro, ro * 2F, ro * 2F);
                    g.DrawEllipse(pen, cx - ri, cy - ri, ri * 2F, ri * 2F);
                }
            }
        }

        void FooterPanel_Paint(object sender, PaintEventArgs e)
        {
            using (Pen border = new Pen(Color.FromArgb(231, 224, 234), Sf(1F)))
                e.Graphics.DrawLine(border, 0, 0, footerPanel.Width, 0);
        }

        void OkButton_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);

            RectangleF rect = new RectangleF(0.5F, 0.5F, okButton.Width - 1.5F, okButton.Height - 1.5F);
            Color cTop = okPressed ? Color.FromArgb(127, 22, 107) : (okHovered ? Color.FromArgb(200, 59, 169) : Color.FromArgb(184, 49, 157));
            Color cBot = okPressed ? Color.FromArgb(105, 16, 89) : (okHovered ? Color.FromArgb(174, 40, 146) : Color.FromArgb(158, 31, 131));

            using (GraphicsPath path = CreateRoundedPath(rect, Sf(7)))
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, cTop, cBot, LinearGradientMode.Vertical))
                g.FillPath(brush, path);

            using (StringFormat fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush textBrush = new SolidBrush(Color.White))
                g.DrawString(okButton.Text, okButton.Font, textBrush, rect, fmt);
        }

        void CancelButton_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Color.White);

            RectangleF rect = new RectangleF(0.5F, 0.5F, cancelButton.Width - 1.5F, cancelButton.Height - 1.5F);
            Color fill = cancelPressed ? Color.FromArgb(236, 231, 240) : (cancelHovered ? Color.FromArgb(245, 241, 247) : Color.White);
            Color border = cancelHovered ? Color.FromArgb(206, 194, 212) : Color.FromArgb(226, 218, 230);

            using (GraphicsPath path = CreateRoundedPath(rect, Sf(7)))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border, Sf(1F))) {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            using (StringFormat fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(74, 65, 80)))
                g.DrawString(cancelButton.Text, cancelButton.Font, textBrush, rect, fmt);
        }

        // Create new event was selected.
        public void CreateNewEvent()
        {
            NewEventWizard wizard = new NewEventWizard();
            DialogResult result = wizard.ShowDialog(this);

            if (result == DialogResult.Cancel) {
                // User cancelled 
                // Go back and show the initial screen again.
                Show();
                Activate();
                return;
            }
            else {
                // Start the UI
                MainFrame mainFrame = new MainFrame();
                Controller controller = new Controller(mainFrame);

                // Create the new event.
                if (controller.InitialNewEvent(wizard.CreateEventInfo)) {
                    // success

                    // show the main frame with the new event.
                    mainFrame.Show();
                    mainFrame.Activate();

                    // The initial screen is over and out.
                    Dispose();
                }
                else {
                    // Failure: Go back and show the initial screen again.
                    mainFrame.Dispose();
                    Show();
                    Activate();
                }
            }
        }

        // Open existing event was selected.
        public void OpenExistingEvent()
        {
            MainFrame mainFrame = new MainFrame();
            Controller controller = new Controller(mainFrame);

            string fileName = mainFrame.GetOpenFileName();
            if (fileName == null || ! controller.LoadInitialFile(fileName, true)) {
                // User cancelled or the file didn't load. 
                // Go back and show the initial screen again.
                mainFrame.Dispose();
                Activate();
                return;
            }

            // Start the UI
            mainFrame.Show();
            mainFrame.Activate();

            Dispose();      // The initial screen is over and out.
        }

        // Open existing event was selected.
        public void OpenLastViewedEvent()
        {
            MainFrame mainFrame = new MainFrame();
            Controller controller = new Controller(mainFrame);

            if (!controller.LoadInitialFile(Settings.Default.LastLoadedFile, true)) {
                // User cancelled or the file didn't load. 
                // Go back and show the initial screen again.
                mainFrame.Dispose();
                Activate();
                return;
            }

            // Start the UI
            mainFrame.Show();
            mainFrame.Activate();

            Dispose();      // The initial screen is over and out.
        }

        // Get the file name of the sample event.
        string SampleEventFileName()
        {
            string xpenSample = Util.GetFileInAppDirectory(@"Samples\Sample Event.xpen");
            if (File.Exists(xpenSample))
                return xpenSample;
            return Util.GetFileInAppDirectory(@"Samples\Sample Event.ppen");
        }

        // Open sample event was selected
        public void OpenSampleEvent()
        {
            MainFrame mainFrame = new MainFrame();
            Controller controller = new Controller(mainFrame);

            if (!controller.LoadInitialFile(SampleEventFileName(), false)) {        // Don't set sample event as the last loaded file.
                // File didn't load. 
                // Go back and show the initial screen again.
                mainFrame.Dispose();
                Activate();
                return;
            }

            // Set the description language to the UI language.
            string langId = Util.CurrentLangName();
            if (controller.HasDescriptionLanguage(langId)) {
                controller.SetDescriptionLanguage(langId);
                controller.MarkClean();
            }

            // Start the UI
            mainFrame.Show();
            mainFrame.Activate();

            Dispose();      // The initial screen is over and out.
        }

        private void okButton_Click(object sender, EventArgs e)
        {
            if (openExistingRadioButton.Checked) {
                OpenExistingEvent();
            }
            else if (openLastRadioButton.Checked) {
                OpenLastViewedEvent();
            }
            else if (createNewRadioButton.Checked) {
                CreateNewEvent();
            }
            else if (openSampleRadioButton.Checked) {
                OpenSampleEvent();
            }
            else
                Debug.Fail("how can this happen?");
        }

        private void quitButton_Click(object sender, EventArgs e)
        {
            Quit();
        }

        private void donationLink_Click(object sender, EventArgs e)
        {
            // Donation is not part of XPen, and this must not open purple-pen.org.
        }

        private void donationLink_Click(object sender, LinkLabelLinkClickedEventArgs e)
        {
            donationLink_Click(sender, EventArgs.Empty);
        }



        private void Quit() {
            Close();
            Dispose();
            Application.ExitThread();
        }

        private void InitialScreen_FormClosed(object sender, FormClosedEventArgs e)
        {
            // Shut down if the form is closed for some reason we don't understand.
            Application.Exit();
        }

        private void backgroundPanel_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            Rectangle rect = backgroundPanel.ClientRectangle;
            if (rect.Width <= 0 || rect.Height <= 0)
                return;

            // Rich ISOM-purple deep gradient backdrop
            using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                new Point(0, 0),
                new Point(rect.Width, rect.Height),
                Color.FromArgb(41, 19, 45),
                Color.FromArgb(118, 27, 104))) {
                ColorBlend blend = new ColorBlend();
                blend.Colors = new[] {
                    Color.FromArgb(41, 19, 45),
                    Color.FromArgb(78, 22, 76),
                    Color.FromArgb(118, 27, 104)
                };
                blend.Positions = new[] { 0.0F, 0.52F, 1.0F };
                bgBrush.InterpolationColors = blend;
                g.FillRectangle(bgBrush, rect);
            }

            // Subtle upper-right orchid glow
            using (GraphicsPath glowPath = new GraphicsPath()) {
                glowPath.AddEllipse(rect.Width - Sf(190), -Sf(70), Sf(260), Sf(210));
                using (PathGradientBrush glow = new PathGradientBrush(glowPath)) {
                    glow.CenterColor = Color.FromArgb(46, 232, 128, 212);
                    glow.SurroundColors = new[] { Color.FromArgb(0, 118, 27, 104) };
                    g.FillPath(glow, glowPath);
                }
            }

            // Topographic contour arcs & orienteering finish-circle motif
            using (Pen contourThin = new Pen(Color.FromArgb(36, 250, 208, 243), Sf(1.5F)))
            using (Pen contourBold = new Pen(Color.FromArgb(52, 250, 208, 243), Sf(2.4F))) {
                g.DrawEllipse(contourBold, rect.Width - Sf(76), -Sf(20), Sf(92), Sf(92));
                g.DrawEllipse(contourThin, rect.Width - Sf(56), 0, Sf(52), Sf(52));
                g.DrawArc(contourThin, rect.Width - Sf(138), -Sf(56), Sf(190), Sf(170), 85, 130);
                g.DrawArc(contourThin, rect.Width - Sf(172), -Sf(74), Sf(248), Sf(216), 92, 115);
            }

            // App Icon with subtle drop shadow
            RectangleF iconRect = new RectangleF(Sf(24), Sf(31), Sf(58), Sf(58));
            RectangleF shadowRect = new RectangleF(iconRect.X, iconRect.Y + Sf(3), iconRect.Width, iconRect.Height);
            using (GraphicsPath shadowPath = CreateRoundedPath(shadowRect, Sf(13)))
            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(72, 14, 4, 16)))
                g.FillPath(shadowBrush, shadowPath);

            if (headerIconBitmap != null) {
                g.DrawImage(headerIconBitmap, iconRect);
            }

            // Brand Title + Version Pill
            float textX = Sf(96);
            using (Font titleFont = new Font("Microsoft YaHei UI", 18.5F, FontStyle.Bold))
            using (SolidBrush white = new SolidBrush(Color.White)) {
                g.DrawString(MiscText.AppTitle, titleFont, white, textX, Sf(23));
                SizeF titleSize = g.MeasureString(MiscText.AppTitle, titleFont, PointF.Empty, StringFormat.GenericTypographic);

                float pillX = textX + titleSize.Width + Sf(12);
                float maxPillW = rect.Width - pillX - Sf(16);
                if (maxPillW > Sf(40)) {
                    using (Font pillFont = new Font("Microsoft YaHei UI", 8F)) {
                        SizeF verSize = g.MeasureString(VersionNumber.Display, pillFont, PointF.Empty, StringFormat.GenericTypographic);
                        float pillW = Math.Min(maxPillW, verSize.Width + Sf(16));
                        RectangleF pillRect = new RectangleF(pillX, Sf(30), pillW, Sf(22));
                        using (GraphicsPath pillPath = CreateRoundedPath(pillRect, Sf(11)))
                        using (SolidBrush pillFill = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
                        using (Pen pillBorder = new Pen(Color.FromArgb(72, 255, 255, 255), Sf(1F))) {
                            g.FillPath(pillFill, pillPath);
                            g.DrawPath(pillBorder, pillPath);
                        }
                        using (StringFormat pillFmt = new StringFormat(StringFormatFlags.NoWrap) {
                            Alignment = StringAlignment.Center,
                            LineAlignment = StringAlignment.Center,
                            Trimming = StringTrimming.EllipsisCharacter
                        })
                        using (SolidBrush pillText = new SolidBrush(Color.FromArgb(253, 234, 249)))
                            g.DrawString(VersionNumber.Display, pillFont, pillText, pillRect, pillFmt);
                    }
                }
            }

            using (Font subtitleFont = new Font("Microsoft YaHei UI", 9.5F))
            using (SolidBrush muted = new SolidBrush(Color.FromArgb(236, 224, 236)))
                g.DrawString(MiscText.AppSubtitle, subtitleFont, muted, textX + Sf(1), Sf(62));

            using (Font noteFont = new Font("Microsoft YaHei UI", 8F))
            using (SolidBrush note = new SolidBrush(Color.FromArgb(204, 174, 201))) {
                string uiName = System.Globalization.CultureInfo.CurrentUICulture.Name;
                string tagline = (uiName.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) || uiName.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) || uiName.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase))
                    ? "定向越野路線設計與製圖工具"
                    : uiName.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                        ? "定向越野路线设计与制图工具"
                        : "Orienteering Course Setting & Mapping";
                g.DrawString(tagline, noteFont, note, textX + Sf(1), Sf(86));
            }

            // Bottom accent bar
            float barH = Sf(2.5F);
            RectangleF barRect = new RectangleF(0, rect.Height - barH, rect.Width, barH);
            using (LinearGradientBrush accentBrush = new LinearGradientBrush(
                barRect, Color.FromArgb(200, 59, 169), Color.FromArgb(122, 22, 106), LinearGradientMode.Horizontal))
                g.FillRectangle(accentBrush, barRect);
        }

        private void InitialScreen_Shown(object sender, EventArgs e)
        {
            Updater.CheckForUpdates(false, this);
        }

    }
}