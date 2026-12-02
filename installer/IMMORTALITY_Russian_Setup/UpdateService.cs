using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

namespace ImmortalityRussianSetup
{
    public sealed class UpdateInfo
    {
        public bool Available { get; set; }
        public string Version { get; set; }
        public string DownloadUrl { get; set; }
        public string ReleaseUrl { get; set; }
        public string Error { get; set; }
    }

    public static class UpdateService
    {
        private const string LatestReleaseApi = "https://api.github.com/repos/FunnyRain/immortality-russian/releases/latest";
        private const string InstallerAssetName = "IMMORTALITY_Russian_Setup.exe";

        static UpdateService()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
        }

        public static Version CurrentVersion
        {
            get { return Assembly.GetExecutingAssembly().GetName().Version; }
        }

        public static string CurrentVersionText
        {
            get { return CurrentVersion.ToString(3); }
        }

        public static UpdateInfo Check()
        {
            try
            {
                using (var client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "IMMORTALITY-Russian-Setup");
                    client.Headers.Add("Accept", "application/vnd.github+json");
                    var json = client.DownloadString(LatestReleaseApi);

                    var tag = Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                    var releaseUrl = Match(json, "\"html_url\"\\s*:\\s*\"([^\"]+)\"");
                    var latest = ParseVersion(tag);
                    var current = CurrentVersion;

                    string downloadUrl = null;
                    var assetRegex = new Regex("\"browser_download_url\"\\s*:\\s*\"([^\"]*" +
                                               Regex.Escape(InstallerAssetName) + "[^\"]*)\"",
                                               RegexOptions.IgnoreCase);
                    var assetMatch = assetRegex.Match(json);
                    if (assetMatch.Success) downloadUrl = assetMatch.Groups[1].Value;

                    bool available = latest != null && current != null && latest > current && !string.IsNullOrEmpty(downloadUrl);
                    return new UpdateInfo
                    {
                        Available = available,
                        Version = tag,
                        DownloadUrl = downloadUrl,
                        ReleaseUrl = releaseUrl
                    };
                }
            }
            catch (Exception ex)
            {
                return new UpdateInfo { Error = ex.Message };
            }
        }

        public static string Download(string url, IProgress<int> progress)
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "IMMORTALITY_RU_Update");
            Directory.CreateDirectory(tempDir);
            var target = Path.Combine(tempDir, "IMMORTALITY_Russian_Setup_latest.exe");

            using (var client = new WebClient())
            {
                client.Headers.Add("User-Agent", "IMMORTALITY-Russian-Setup");
                client.DownloadProgressChanged += (s, e) =>
                {
                    if (progress != null) progress.Report(e.ProgressPercentage);
                };
                client.DownloadFile(url, target);
            }
            return target;
        }

        private static string Match(string text, string pattern)
        {
            var m = Regex.Match(text, pattern);
            return m.Success ? m.Groups[1].Value : null;
        }

        private static Version ParseVersion(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            tag = tag.Trim().TrimStart('v', 'V');
            Version version;
            return Version.TryParse(tag, out version) ? version : null;
        }
    }
}
