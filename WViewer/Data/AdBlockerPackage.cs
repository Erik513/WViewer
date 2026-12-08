using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace WViewer.Data
{
    /// <summary>
    /// The files of uBlock Origin Lite. They are not part of WViewer: they are loaded from the releases of its
    /// authors when the user switches ad blocking on, and checked against the checksum published there.
    /// </summary>
    internal sealed class AdBlockerPackage
    {
        internal const string Repository = "uBlockOrigin/uBOL-home";
        private const string DownloadPrefix = "https://github.com/" + Repository + "/releases/download/";
        private const string VersionFile = "wviewer-version.txt";

        private readonly string root;
        private readonly HttpClient http;

        internal AdBlockerPackage(HttpClient http = null, string root = null)
        {
            this.http = http ?? new HttpClient();
            this.root = root ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WViewer", "AdBlocker");
        }

        /// <summary>The folder the browser loads; always the same, so that it stays the same add-on.</summary>
        internal string Folder => Path.Combine(root, "ubol");

        private string NextFolder => Path.Combine(root, "next");

        internal bool IsInstalled => File.Exists(Path.Combine(Folder, "manifest.json"));

        private static string VersionOf(string folder)
        {
            string file = Path.Combine(folder, VersionFile);
            return File.Exists(file) ? File.ReadAllText(file).Trim() : string.Empty;
        }

        /// <summary>
        /// Loads the newest release unless it is there already. The first one is ready at once, a newer one waits
        /// for <see cref="ApplyUpdate"/> at the next start.
        /// </summary>
        // The update in the background and switching the blocker on would unpack into the same folder.
        private readonly SemaphoreSlim oneDownload = new SemaphoreSlim(1, 1);

        internal async Task DownloadAsync()
        {
            await oneDownload.WaitAsync();
            try
            {
                await DownloadLatestAsync();
            }
            finally
            {
                oneDownload.Release();
            }
        }

        private async Task DownloadLatestAsync()
        {
            string version, url, checksum;
            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + Repository + "/releases/latest"))
            {
                request.Headers.UserAgent.ParseAdd("WViewer");
                using (var response = await http.SendAsync(request))
                {
                    response.EnsureSuccessStatusCode();
                    using (var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
                    {
                        version = json.RootElement.GetProperty("tag_name").GetString();
                        var asset = json.RootElement.GetProperty("assets").EnumerateArray()
                            .First(item => item.GetProperty("name").GetString().EndsWith(".edge.zip", StringComparison.OrdinalIgnoreCase));
                        url = asset.GetProperty("browser_download_url").GetString();
                        checksum = asset.GetProperty("digest").GetString();
                    }
                }
            }

            if (version == VersionOf(Folder) || version == VersionOf(NextFolder))
                return;

            if (!url.StartsWith(DownloadPrefix, StringComparison.Ordinal))
                throw new InvalidDataException("Unexpected address of the ad blocker: " + url);

            byte[] package = await http.GetByteArrayAsync(url);
            string actual = "sha256:" + Convert.ToHexString(SHA256.HashData(package));
            if (!string.Equals(actual, checksum, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The checksum of the ad blocker does not match.");

            string unpacked = Path.Combine(root, "unpacking");
            if (Directory.Exists(unpacked))
                Directory.Delete(unpacked, true);
            Directory.CreateDirectory(unpacked);
            using (var zip = new ZipArchive(new MemoryStream(package)))
                zip.ExtractToDirectory(unpacked);
            if (!File.Exists(Path.Combine(unpacked, "manifest.json")))
                throw new InvalidDataException("The ad blocker package has no manifest.");
            File.WriteAllText(Path.Combine(unpacked, VersionFile), version);

            string target = IsInstalled ? NextFolder : Folder;
            if (Directory.Exists(target))
                Directory.Delete(target, true);
            Directory.Move(unpacked, target);
        }

        /// <summary>Puts a newer release in place; only before the browser has loaded the files. True if it did.</summary>
        internal bool ApplyUpdate()
        {
            if (!File.Exists(Path.Combine(NextFolder, "manifest.json")))
                return false;

            if (Directory.Exists(Folder))
                Directory.Delete(Folder, true);
            Directory.Move(NextFolder, Folder);
            return true;
        }
    }
}
