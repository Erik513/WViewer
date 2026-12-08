using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WViewer.Data;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class AdBlockerPackageTests : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "wviewer-adblock-" + Guid.NewGuid().ToString("N"));
        private readonly Releases releases = new Releases();

        private AdBlockerPackage Package => new AdBlockerPackage(new HttpClient(releases), root);

        [Fact]
        public async Task TheFirstReleaseIsReadyAtOnceAndANewerOneAtTheNextStart()
        {
            await Package.DownloadAsync();
            Assert.True(Package.IsInstalled);
            Assert.False(Package.ApplyUpdate());

            releases.Version = "2";
            await Package.DownloadAsync();
            Assert.Equal("1", File.ReadAllText(Path.Combine(Package.Folder, "manifest.json")));

            Assert.True(Package.ApplyUpdate());
            Assert.Equal("2", File.ReadAllText(Path.Combine(Package.Folder, "manifest.json")));
        }

        [Fact]
        public async Task AWrongChecksumInstallsNothing()
        {
            releases.Checksum = "sha256:00";

            await Assert.ThrowsAsync<InvalidDataException>(() => Package.DownloadAsync());

            Assert.False(Package.IsInstalled);
        }

        [Fact]
        public async Task NothingIsLoadedFromAnotherAddress()
        {
            releases.Address = "https://example.com/blocker.edge.zip";

            await Assert.ThrowsAsync<InvalidDataException>(() => Package.DownloadAsync());

            Assert.False(Package.IsInstalled);
        }

        public void Dispose()
        {
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }

        // Answers like GitHub: the newest release and the file of it.
        private sealed class Releases : HttpMessageHandler
        {
            public string Version = "1";
            public string Checksum;
            public string Address = "https://github.com/uBlockOrigin/uBOL-home/releases/download/x/uBOLite.edge.zip";

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var stream = new MemoryStream();
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    var entry = zip.CreateEntry("manifest.json");
                    entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
                    using (var writer = new StreamWriter(entry.Open()))
                        writer.Write(Version);
                }

                byte[] package = stream.ToArray();
                string checksum = Checksum ?? "sha256:" + Convert.ToHexString(SHA256.HashData(package)).ToLowerInvariant();
                HttpContent content = request.RequestUri.Host == "api.github.com"
                    ? new StringContent("{\"tag_name\":\"" + Version + "\",\"assets\":[{\"name\":\"uBOLite.edge.zip\",\"browser_download_url\":\"" +
                        Address + "\",\"digest\":\"" + checksum + "\"}]}", Encoding.UTF8, "application/json")
                    : new ByteArrayContent(package);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
            }
        }
    }
}
