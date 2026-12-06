using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace KlimBatteryTray.Update
{
    /// <summary>
    /// Finds the latest GitHub release and installs it.
    /// No API token or JSON: https://github.com/OWNER/REPO/releases/latest redirects to .../releases/tag/vX.Y.Z,
    /// and every release carries KlimBatteryTray.exe plus SHA256SUMS.txt.
    /// </summary>
    internal static class Updater
    {
        public sealed class Release
        {
            public Version Version;
            public string Tag;
        }

        private static string ReleasesUrl => AppInfo.RepoUrl + "/releases";

        static Updater()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        /// <summary>Returns the latest published release (any version).</summary>
        public static Task<Release> GetLatestAsync() => Task.Run(() =>
        {
            var request = (HttpWebRequest)WebRequest.Create(ReleasesUrl + "/latest");
            request.Method = "HEAD";
            request.AllowAutoRedirect = false;
            request.UserAgent = $"{AppInfo.Id}/{AppInfo.VersionText}";
            request.Timeout = 15000;
            using (var response = (HttpWebResponse)request.GetResponse())
            {
                string location = response.Headers[HttpResponseHeader.Location] ?? "";
                int i = location.LastIndexOf("/tag/", StringComparison.Ordinal);
                if (i < 0) throw new InvalidOperationException("no published release yet");
                string tag = Uri.UnescapeDataString(location.Substring(i + 5));
                if (!TryParseVersion(tag, out Version version))
                    throw new InvalidOperationException("unexpected release tag " + tag);
                return new Release { Tag = tag, Version = version };
            }
        });

        public static bool IsNewer(Release release) => release != null && release.Version > AppInfo.Version;

        /// <summary>Downloads the release, verifies its SHA-256 and starts it with --update.</summary>
        public static Task DownloadAndRunAsync(Release release) => Task.Run(() =>
        {
            string dir = Path.Combine(Path.GetTempPath(), AppInfo.Id + "-update");
            Directory.CreateDirectory(dir);
            string exe = Path.Combine(dir, AppInfo.ExeName);
            string baseUrl = $"{ReleasesUrl}/download/{Uri.EscapeDataString(release.Tag)}/";

            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = $"{AppInfo.Id}/{AppInfo.VersionText}";
                client.DownloadFile(baseUrl + AppInfo.ExeName, exe);
                string sums = Encoding.UTF8.GetString(client.DownloadData(baseUrl + "SHA256SUMS.txt"));
                string expected = FindHash(sums, AppInfo.ExeName);
                if (expected == null || !string.Equals(expected, Sha256(exe), StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(exe);
                    throw new ChecksumException();
                }
            }

            Log.Info($"Starting update to {release.Tag}");
            Process.Start(new ProcessStartInfo(exe, "--update") { UseShellExecute = false, WorkingDirectory = dir });
        });

        public sealed class ChecksumException : Exception
        {
        }

        internal static bool TryParseVersion(string tag, out Version version)
        {
            string s = (tag ?? "").Trim().TrimStart('v', 'V');
            int dash = s.IndexOfAny(new[] { '-', '+' });
            if (dash >= 0) s = s.Substring(0, dash);
            if (Version.TryParse(s, out version))
            {
                version = new Version(version.Major, version.Minor, Math.Max(0, version.Build));
                return true;
            }
            return false;
        }

        /// <summary>Parses "hash  filename" lines (sha256sum format).</summary>
        internal static string FindHash(string sums, string fileName)
        {
            foreach (string line in sums.Split('\n'))
            {
                string[] parts = line.Trim().Split(new[] { ' ', '\t', '*' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && string.Equals(parts[parts.Length - 1], fileName, StringComparison.OrdinalIgnoreCase))
                    return parts[0];
            }
            return null;
        }

        private static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                var sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(stream)) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
