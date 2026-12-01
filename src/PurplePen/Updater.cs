/* Copyright (c) 2013, Peter Golde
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
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace PurplePen
{
    // Checks for new stable GitHub Releases, shows release notes, and downloads/launches Setup.
    static class Updater
    {
        private const string directoryName = "XPen";
        private static readonly object syncLock = new object();
        private static bool autoCheckStarted;
        private static bool checkInProgress;

        internal sealed class GitHubReleaseInfo
        {
            public string TagName;
            public string Version;
            public string Title;
            public string Body;
            public string HtmlUrl;
            public string InstallerUrl;
            public string InstallerFileName;
            public bool IsDraft;
            public bool IsPrerelease;
        }

        private enum FetchStatus { Ok, NoStableRelease, Error }

        private sealed class FetchResult
        {
            public FetchStatus Status;
            public GitHubReleaseInfo Release;
            public string ErrorMessage;
        }

        // If non-null, controller is checked for unsaved work before launching an installer.
        public static Controller Controller { get; set; }

        public static void CheckForUpdates()
        {
            CheckForUpdates(false, null);
        }

        public static void CheckForUpdates(bool manual, IWin32Window owner = null)
        {
            string repo = VersionNumber.EffectiveGitHubRepo;
            if (string.IsNullOrEmpty(repo)) {
                if (manual) {
                    MessageBox.Show(
                        ResolveOwner(owner),
                        string.Format(L(
                            "当前版本：{0}\r\n\r\n尚未配置 GitHub 更新仓库（VersionNumber.GitHubRepo）。\r\n发布到 GitHub 后填入“用户名/仓库名”即可启用正式版自动与手动更新检测。",
                            "目前版本：{0}\r\n\r\n尚未設定 GitHub 更新存放庫（VersionNumber.GitHubRepo）。\r\n發佈到 GitHub 後填入「使用者名稱/存放庫名稱」即可啟用正式版自動與手動更新檢查。",
                            "Current version: {0}\r\n\r\nThe GitHub repository for updates (VersionNumber.GitHubRepo) is not configured yet.\r\nSet it to \"owner/repo\" once published to enable stable update checks."),
                            VersionNumber.Display),
                        L("检查更新", "檢查更新", "Check for Updates"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                return;
            }

            lock (syncLock) {
                if (!manual) {
                    if (autoCheckStarted)
                        return;
                    autoCheckStarted = true;
                }
                if (checkInProgress)
                    return;
                checkInProgress = true;
            }

            string apiUrl = VersionNumber.GitHubLatestApiUrl;
            Task.Run(async () => {
                FetchResult result = await FetchLatestStableReleaseAsync(apiUrl).ConfigureAwait(false);
                lock (syncLock) {
                    checkInProgress = false;
                }
                MarshalToUiThread(owner, uiOwner => HandleFetchResult(result, manual, uiOwner));
            });
        }

        internal static bool TryParseGitHubReleaseJson(string json, out GitHubReleaseInfo info)
        {
            info = null;
            if (string.IsNullOrWhiteSpace(json))
                return false;

            try {
                JObject root = JObject.Parse(json);
                bool draft = root.Value<bool?>("draft") ?? false;
                bool prerelease = root.Value<bool?>("prerelease") ?? false;
                string tagName = (root.Value<string>("tag_name") ?? "").Trim();

                // Stable channel only: reject drafts, GitHub prereleases, and SemVer prerelease tags.
                if (draft || prerelease || string.IsNullOrEmpty(tagName) || VersionNumber.IsPrereleaseSemVer(tagName))
                    return false;

                if (!VersionNumber.TryParseSemVer(tagName, out int maj, out int min, out int pat, out _))
                    return false;

                string normalizedVersion = string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", maj, min, pat);
                string title = (root.Value<string>("name") ?? tagName).Trim();
                string body = (root.Value<string>("body") ?? "").Trim();
                string htmlUrl = (root.Value<string>("html_url") ?? "").Trim();

                string setupUrl = null;
                string setupFile = null;
                string fallbackExeUrl = null;
                string fallbackExeFile = null;

                if (root["assets"] is JArray assets) {
                    foreach (JObject asset in assets.OfType<JObject>()) {
                        string name = (asset.Value<string>("name") ?? "").Trim();
                        string dlUrl = (asset.Value<string>("browser_download_url") ?? "").Trim();
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(dlUrl))
                            continue;
                        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) {
                            if (name.IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0) {
                                setupUrl = dlUrl;
                                setupFile = name;
                                break;
                            }
                            if (fallbackExeUrl == null) {
                                fallbackExeUrl = dlUrl;
                                fallbackExeFile = name;
                            }
                        }
                    }
                }

                info = new GitHubReleaseInfo {
                    TagName = tagName,
                    Version = normalizedVersion,
                    Title = title,
                    Body = body,
                    HtmlUrl = htmlUrl,
                    InstallerUrl = setupUrl ?? fallbackExeUrl,
                    InstallerFileName = setupFile ?? fallbackExeFile,
                    IsDraft = draft,
                    IsPrerelease = prerelease
                };
                return true;
            }
            catch {
                info = null;
                return false;
            }
        }

        private static async Task<FetchResult> FetchLatestStableReleaseAsync(string apiUrl)
        {
            DeletePreviouslyDownloadedFiles();
            EnsureTls();

            try {
                using (HttpClient client = CreateGitHubHttpClient(TimeSpan.FromSeconds(12)))
                using (HttpResponseMessage response = await client.GetAsync(apiUrl).ConfigureAwait(false)) {
                    if (response.StatusCode == HttpStatusCode.NotFound) {
                        return new FetchResult { Status = FetchStatus.NoStableRelease };
                    }
                    response.EnsureSuccessStatusCode();
                    string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (TryParseGitHubReleaseJson(json, out GitHubReleaseInfo info)) {
                        return new FetchResult { Status = FetchStatus.Ok, Release = info };
                    }
                    return new FetchResult { Status = FetchStatus.NoStableRelease };
                }
            }
            catch (Exception ex) {
                return new FetchResult { Status = FetchStatus.Error, ErrorMessage = ex.Message };
            }
        }

        private static void HandleFetchResult(FetchResult result, bool manual, Form uiOwner)
        {
            if (result == null || result.Status == FetchStatus.Error) {
                if (manual) {
                    string msg = string.Format(
                        L("无法检查更新：{0}\r\n\r\n是否前往 GitHub Releases 页面手动查看？",
                          "無法檢查更新：{0}\r\n\r\n是否前往 GitHub Releases 頁面手動查看？",
                          "Unable to check for updates: {0}\r\n\r\nWould you like to open the GitHub Releases page in your browser?"),
                        result?.ErrorMessage ?? L("网络请求失败", "網路要求失敗", "Network request failed"));
                    if (MessageBox.Show(uiOwner, msg, L("检查更新", "檢查更新", "Check for Updates"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) {
                        OpenReleasePage(VersionNumber.GitHubReleasesUrl);
                    }
                }
                return;
            }

            if (result.Status == FetchStatus.NoStableRelease || result.Release == null) {
                if (manual) {
                    MessageBox.Show(
                        uiOwner,
                        string.Format(L("当前版本：{0}\r\n暂未找到已发布的正式版本，当前已是最新状态。",
                                        "目前版本：{0}\r\n暫未找到已發佈的正式版本，目前已是最新狀態。",
                                        "Current version: {0}\r\nNo published stable release was found on GitHub yet."),
                                      VersionNumber.Display),
                        L("检查更新", "檢查更新", "Check for Updates"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                return;
            }

            GitHubReleaseInfo rel = result.Release;
            int cmp = VersionNumber.CompareSemVer(VersionNumber.SemVer, rel.Version);
            if (cmp < 0) {
                if (!manual && string.Equals(Settings.Default.SkippedUpdateVersion, rel.Version, StringComparison.OrdinalIgnoreCase))
                    return;

                ShowUpdateDialog(rel, uiOwner);
            }
            else if (manual) {
                MessageBox.Show(
                    uiOwner,
                    string.Format(L("当前已是最新正式版本（{0}）。",
                                    "目前已是最新正式版本（{0}）。",
                                    "You are using the latest stable version ({0})."),
                                  VersionNumber.Display),
                    L("检查更新", "檢查更新", "Check for Updates"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
        }

        private static void ShowUpdateDialog(GitHubReleaseInfo release, Form uiOwner)
        {
            using (var dlg = new UpdateAvailableDialog(release)) {
                DialogResult res = (uiOwner != null && !uiOwner.IsDisposed) ? dlg.ShowDialog(uiOwner) : dlg.ShowDialog();
                if (res == DialogResult.Yes && !string.IsNullOrEmpty(release.InstallerUrl)) {
                    if (Controller != null && !Controller.TryCloseFile())
                        return;

                    string fileName = string.IsNullOrEmpty(release.InstallerFileName)
                        ? string.Format(CultureInfo.InvariantCulture, "XPen_{0}_Setup.exe", release.Version)
                        : release.InstallerFileName;

                    if (!DownloadAndInstall(new Uri(release.InstallerUrl), fileName, true)) {
                        if (MessageBox.Show(
                                uiOwner,
                                L("安装程序下载或启动失败，是否打开 GitHub 下载页面手动下载？",
                                  "安裝程式下載或啟動失敗，是否開啟 GitHub 下載頁面手動下載？",
                                  "Failed to download or launch the installer. Open the GitHub download page instead?"),
                                L("下载失败", "下載失敗", "Download Failed"),
                                MessageBoxButtons.YesNo,
                                MessageBoxIcon.Warning) == DialogResult.Yes) {
                            OpenReleasePage(!string.IsNullOrEmpty(release.HtmlUrl) ? release.HtmlUrl : VersionNumber.GitHubReleasesUrl);
                        }
                    }
                }
                else if (res == DialogResult.Retry) {
                    OpenReleasePage(!string.IsNullOrEmpty(release.HtmlUrl) ? release.HtmlUrl : VersionNumber.GitHubReleasesUrl);
                }
                else if (res == DialogResult.Ignore) {
                    try {
                        Settings.Default.SkippedUpdateVersion = release.Version;
                        Settings.Default.Save();
                    }
                    catch { }
                }
            }
        }

        private static void OpenReleasePage(string url)
        {
            if (!string.IsNullOrEmpty(url))
                Util.GoToWebPage(url);
        }

        public static bool DownloadAndInstall(Uri downloadFrom, string fileName, bool exitToInstall)
        {
            EnsureTls();
            string downloadDir = GetDownloadDirectory();
            if (string.IsNullOrEmpty(downloadDir))
                return false;

            string downloadedFile = FindNonexistantFile(Path.Combine(downloadDir, fileName));
            bool completed = false;
            bool success = false;

            using (HttpClient client = CreateGitHubHttpClient(TimeSpan.FromMinutes(10)))
            using (DownloadProgressDialog downloadProgressDialog = new DownloadProgressDialog()) {
                Task.Run(async () => {
                    try {
                        using (HttpResponseMessage response = await client.GetAsync(downloadFrom, HttpCompletionOption.ResponseHeadersRead)) {
                            response.EnsureSuccessStatusCode();
                            long? totalBytes = response.Content.Headers.ContentLength;

                            using (Stream contentStream = await response.Content.ReadAsStreamAsync())
                            using (FileStream fileStream = new FileStream(downloadedFile, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true)) {
                                byte[] buffer = new byte[8192];
                                long totalRead = 0;
                                int bytesRead;

                                while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0) {
                                    await fileStream.WriteAsync(buffer, 0, bytesRead);
                                    totalRead += bytesRead;

                                    if (totalBytes.HasValue && totalBytes.Value > 0) {
                                        int progressPercentage = (int)Math.Min(100, totalRead * 100 / totalBytes.Value);
                                        if (!downloadProgressDialog.IsDisposed && downloadProgressDialog.IsHandleCreated)
                                            downloadProgressDialog.BeginInvoke((Action)(() => downloadProgressDialog.SetProgress(progressPercentage)));
                                    }
                                }
                            }
                        }

                        completed = true;
                        if (!downloadProgressDialog.IsDisposed && downloadProgressDialog.IsHandleCreated)
                            downloadProgressDialog.BeginInvoke((Action)(() => downloadProgressDialog.DialogResult = DialogResult.OK));
                    }
                    catch {
                        try {
                            if (File.Exists(downloadedFile))
                                File.Delete(downloadedFile);
                        }
                        catch { }
                        if (!downloadProgressDialog.IsDisposed && downloadProgressDialog.IsHandleCreated)
                            downloadProgressDialog.BeginInvoke((Action)(() => downloadProgressDialog.DialogResult = DialogResult.Abort));
                    }
                });

                DialogResult result = downloadProgressDialog.ShowDialog();
                if (result == DialogResult.OK && completed) {
                    success = Install(downloadedFile, exitToInstall);
                }
            }

            return success;
        }

        private static string FindNonexistantFile(string downloadedFile)
        {
            if (!File.Exists(downloadedFile))
                return downloadedFile;

            int i = 1;
            string newFile;
            do {
                newFile = Path.Combine(Path.GetDirectoryName(downloadedFile), Path.GetFileNameWithoutExtension(downloadedFile) + "(" + i.ToString(CultureInfo.InvariantCulture) + ")" + Path.GetExtension(downloadedFile));
                i += 1;
            } while (File.Exists(newFile));
            return newFile;
        }

        private static bool Install(string downloadedInstallerFile, bool exitToInstall)
        {
            try {
                var process = Process.Start(new ProcessStartInfo(downloadedInstallerFile) { UseShellExecute = true });
                if (process == null)
                    return false;

                if (exitToInstall) {
                    try { process.WaitForInputIdle(3000); } catch { }
                    process.Dispose();
                    Environment.Exit(0);
                    return true;
                }
                else {
                    process.WaitForExit();
                    bool success = (process.ExitCode == 0);
                    process.Dispose();
                    return success;
                }
            }
            catch {
                return false;
            }
        }

        private static string GetDownloadDirectory()
        {
            try {
                string downloadDir = Path.Combine(Path.GetTempPath(), directoryName);
                if (!Directory.Exists(downloadDir))
                    Directory.CreateDirectory(downloadDir);
                return Directory.Exists(downloadDir) ? downloadDir : null;
            }
            catch {
                return null;
            }
        }

        private static void DeletePreviouslyDownloadedFiles()
        {
            try {
                string downloadDir = GetDownloadDirectory();
                if (downloadDir != null) {
                    foreach (string file in Directory.GetFiles(downloadDir, "*.exe")) {
                        try { File.Delete(file); } catch { }
                    }
                }
            }
            catch { }
        }

        private static void EnsureTls()
        {
            try {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        private static HttpClient CreateGitHubHttpClient(TimeSpan timeout)
        {
            var client = new HttpClient { Timeout = timeout };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("XPen/" + VersionNumber.SemVer);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        private static Form ResolveOwner(IWin32Window explicitOwner)
        {
            if (explicitOwner is Form f && !f.IsDisposed && f.Visible)
                return f;
            Form active = Form.ActiveForm;
            if (active != null && !active.IsDisposed && active.Visible)
                return active;
            return Application.OpenForms.Cast<Form>().FirstOrDefault(x => !x.IsDisposed && x.Visible);
        }

        private static void MarshalToUiThread(IWin32Window explicitOwner, Action<Form> action)
        {
            Form target = ResolveOwner(explicitOwner);
            if (target == null || target.IsDisposed)
                return;
            if (!target.IsHandleCreated) {
                try { target.BeginInvoke((Action)(() => action(target))); } catch { }
                return;
            }
            if (target.InvokeRequired) {
                try { target.BeginInvoke((Action)(() => action(ResolveOwner(explicitOwner)))); } catch { }
            }
            else {
                action(target);
            }
        }

        private static string L(string zhCn, string zhTw, string en)
        {
            string name = CultureInfo.CurrentUICulture.Name;
            if (name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase))
                return zhTw;
            if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                return zhCn;
            return en;
        }

        private sealed class UpdateAvailableDialog : Form
        {
            private float dpiScale = 1F;
            private int S(int px) => (int)Math.Round(px * dpiScale);

            public UpdateAvailableDialog(GitHubReleaseInfo release)
            {
                using (Graphics g = CreateGraphics()) {
                    dpiScale = Math.Max(1F, g.DpiX / 96F);
                }

                Text = L("发现新版本", "發現新版本", "Update Available");
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                MinimizeBox = false;
                MaximizeBox = false;
                ShowInTaskbar = false;
                BackColor = Color.White;
                ForeColor = XPenTheme.Ink;
                Font = new Font("Microsoft YaHei UI", 9F);
                ClientSize = new Size(S(460), S(320));

                var titleLabel = new Label {
                    Text = string.Format(L("发现 XPen 新正式版本：v{0}", "發現 XPen 新正式版本：v{0}", "New XPen stable release available: v{0}"), release.Version),
                    Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold),
                    ForeColor = XPenTheme.Pen,
                    AutoSize = false,
                    Bounds = new Rectangle(S(20), S(16), S(420), S(26))
                };

                var verLabel = new Label {
                    Text = string.Format(L("当前版本：{0}   →   最新版本：v{1}", "目前版本：{0}   →   最新版本：v{1}", "Current: {0}   →   Latest: v{1}"), VersionNumber.Display, release.Version),
                    ForeColor = XPenTheme.Muted,
                    AutoSize = false,
                    Bounds = new Rectangle(S(20), S(46), S(420), S(20))
                };

                string notesText = string.IsNullOrWhiteSpace(release.Body)
                    ? L("（此版本未填写发布说明，可点击“前往下载页”查看详情。）", "（此版本未填寫發佈說明，可點擊「前往下載頁」檢視詳情。）", "(No release notes provided.)")
                    : release.Body.Replace("\r\n", "\n").Replace("\n", "\r\n");

                var notesBox = new TextBox {
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    BackColor = Color.FromArgb(248, 246, 250),
                    ForeColor = XPenTheme.Ink,
                    Text = notesText,
                    Bounds = new Rectangle(S(20), S(74), S(420), S(186))
                };

                int btnY = S(274);
                int btnH = S(30);
                var skipBtn = new Button {
                    Text = L("跳过此版本", "略過此版本", "Skip Version"),
                    DialogResult = DialogResult.Ignore,
                    Bounds = new Rectangle(S(20), btnY, S(94), btnH)
                };

                var webBtn = new Button {
                    Text = L("前往下载页", "前往下載頁", "Open Release Page"),
                    DialogResult = DialogResult.Retry,
                    Enabled = !string.IsNullOrEmpty(release.HtmlUrl) || !string.IsNullOrEmpty(VersionNumber.GitHubReleasesUrl),
                    Bounds = new Rectangle(S(122), btnY, S(106), btnH)
                };

                bool hasInstaller = !string.IsNullOrEmpty(release.InstallerUrl);
                var installBtn = new Button {
                    Text = L("下载并安装", "下載並安裝", "Download & Install"),
                    DialogResult = DialogResult.Yes,
                    Visible = hasInstaller,
                    Enabled = hasInstaller,
                    Bounds = new Rectangle(S(236), btnY, S(110), btnH)
                };

                var laterBtn = new Button {
                    Text = L("稍后提醒", "稍後提醒", "Later"),
                    DialogResult = DialogResult.Cancel,
                    Bounds = new Rectangle(S(354), btnY, S(86), btnH)
                };

                Controls.AddRange(new Control[] { titleLabel, verLabel, notesBox, skipBtn, webBtn, installBtn, laterBtn });
                AcceptButton = hasInstaller ? installBtn : webBtn;
                CancelButton = laterBtn;
            }
        }
    }
}
