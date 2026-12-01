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
using System.Globalization;
using System.Text;

namespace PurplePen
{
    // Central version and GitHub release metadata (SemVer 2.0: Major.Minor.Patch[-prerelease]).
    // Use pp-work/set-release-version.ps1 to synchronize VersionNumber.cs, XPen.iss, and VERSION.txt.
    static class VersionNumber
    {
        public const string SemVer = "1.0.0";
        public const string Tag = "v" + SemVer;
        public const string Current = "1.0.0.0";
        public const string Display = "v" + SemVer;

        // Set to "owner/repo" once the GitHub repository is created (e.g., "yourname/XPen"),
        // or run pp-work/set-release-version.ps1 -Version 1.0.0 -GitHubRepo owner/repo.
        public const string GitHubRepo = "JH-Xiong/XPen";

        // Legacy 4th-component markers kept for compatibility with existing helpers.
        public const int Alpha = 100;
        public const int Beta = 200;
        public const int RC = 300;
        public const int Stable = 500;

        public static string EffectiveGitHubRepo {
            get {
                string raw = Environment.GetEnvironmentVariable("XPEN_UPDATE_REPO");
                if (string.IsNullOrWhiteSpace(raw))
                    raw = GitHubRepo;
                if (string.IsNullOrWhiteSpace(raw))
                    return "";
                string trimmed = raw.Trim().Trim('/');
                int slash = trimmed.IndexOf('/');
                if (slash <= 0 || slash >= trimmed.Length - 1 || trimmed.IndexOf('/', slash + 1) >= 0)
                    return "";
                return trimmed;
            }
        }

        public static string GitHubHomeUrl {
            get {
                string repo = EffectiveGitHubRepo;
                return string.IsNullOrEmpty(repo) ? "" : "https://github.com/" + repo;
            }
        }

        public static string GitHubReleasesUrl {
            get {
                string repo = EffectiveGitHubRepo;
                return string.IsNullOrEmpty(repo) ? "" : "https://github.com/" + repo + "/releases";
            }
        }

        public static string GitHubLatestApiUrl {
            get {
                string repo = EffectiveGitHubRepo;
                return string.IsNullOrEmpty(repo) ? "" : "https://api.github.com/repos/" + repo + "/releases/latest";
            }
        }

        public static bool TryParseSemVer(string raw, out int major, out int minor, out int patch, out string prerelease)
        {
            return TryParseSemVerInternal(raw, out major, out minor, out patch, out _, out prerelease);
        }

        public static bool IsPrereleaseSemVer(string raw)
        {
            if (!TryParseSemVerInternal(raw, out _, out _, out _, out int rev, out string prerelease))
                return false;
            if (!string.IsNullOrEmpty(prerelease))
                return true;
            return rev > 0 && rev < Stable;
        }

        public static int CompareSemVer(string a, string b)
        {
            if (!TryParseSemVerInternal(a, out int aMaj, out int aMin, out int aPat, out int aRev, out string aPre) ||
                !TryParseSemVerInternal(b, out int bMaj, out int bMin, out int bPat, out int bRev, out string bPre)) {
                return 0;
            }

            int cmp = aMaj.CompareTo(bMaj);
            if (cmp != 0) return cmp;
            cmp = aMin.CompareTo(bMin);
            if (cmp != 0) return cmp;
            cmp = aPat.CompareTo(bPat);
            if (cmp != 0) return cmp;

            bool aHasPre = !string.IsNullOrEmpty(aPre);
            bool bHasPre = !string.IsNullOrEmpty(bPre);
            if (aHasPre != bHasPre)
                return aHasPre ? -1 : 1; // Stable release has higher precedence than prerelease.

            if (aHasPre)
                return ComparePrereleaseIdentifiers(aPre, bPre);

            // Handle legacy 4-part revisions (e.g. 0.1.0.101 vs 0.1.0.500) where no -pre suffix is present.
            int aNormRev = (aRev == 0) ? Stable : aRev;
            int bNormRev = (bRev == 0) ? Stable : bRev;
            return aNormRev.CompareTo(bNormRev);
        }

        private static bool TryParseSemVerInternal(string raw, out int major, out int minor, out int patch, out int revision, out string prerelease)
        {
            major = 0; minor = 0; patch = 0; revision = 0; prerelease = "";
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(1);

            int plusIdx = s.IndexOf('+');
            if (plusIdx >= 0)
                s = s.Substring(0, plusIdx);

            int dashIdx = s.IndexOf('-');
            if (dashIdx >= 0) {
                prerelease = s.Substring(dashIdx + 1).Trim();
                s = s.Substring(0, dashIdx);
            }

            string[] parts = s.Split('.');
            if (parts.Length < 2 || parts.Length > 4)
                return false;

            if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out major))
                return false;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out minor))
                return false;
            if (parts.Length >= 3 && !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out patch))
                return false;
            if (parts.Length == 4 && !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out revision))
                return false;

            return true;
        }

        private static int ComparePrereleaseIdentifiers(string aPre, string bPre)
        {
            string[] aParts = aPre.Split('.');
            string[] bParts = bPre.Split('.');
            int count = Math.Min(aParts.Length, bParts.Length);
            for (int i = 0; i < count; ++i) {
                string ap = aParts[i];
                string bp = bParts[i];
                bool aNum = int.TryParse(ap, NumberStyles.None, CultureInfo.InvariantCulture, out int aVal);
                bool bNum = int.TryParse(bp, NumberStyles.None, CultureInfo.InvariantCulture, out int bVal);

                if (aNum && bNum) {
                    int cmp = aVal.CompareTo(bVal);
                    if (cmp != 0) return cmp;
                }
                else if (aNum != bNum) {
                    return aNum ? -1 : 1; // SemVer 2.0: numeric identifiers always have lower precedence than non-numeric.
                }
                else {
                    int cmp = string.CompareOrdinal(ap, bp);
                    if (cmp != 0) return cmp;
                }
            }
            return aParts.Length.CompareTo(bParts.Length);
        }
    }
}
