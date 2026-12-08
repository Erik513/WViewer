using System.Linq;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class StreamSiteServiceTests
    {
        private readonly UrlValidator urlValidator = new UrlValidator();

        [Fact]
        public void LoadSites_ReturnsDefaultsWhenRepositoryHasNoStoredFile()
        {
            var repository = new InMemoryStreamSiteRepository(initialSites: null);
            var service = new StreamSiteService(repository, urlValidator);

            var sites = service.LoadSites();

            Assert.Contains(sites, s => s.Name == "Twitch");
            Assert.Contains(sites, s => s.Name == "YouTube");
        }

        [Fact]
        public void SaveSite_AddsNewSite()
        {
            var repository = new InMemoryStreamSiteRepository(new[] { new StreamSite("Twitch", "https://www.twitch.tv/") });
            var service = new StreamSiteService(repository, urlValidator);

            bool result = service.SaveSite(new StreamSite("Kick", "https://kick.com/streamer"), originalUrl: null, out string error);

            Assert.True(result);
            Assert.Null(error);
            Assert.Contains(service.LoadSites(), s => s.Name == "Kick");
        }

        [Fact]
        public void SaveSite_RejectsDuplicateUrl()
        {
            var repository = new InMemoryStreamSiteRepository(new[]
            {
                new StreamSite("Twitch", "https://www.twitch.tv/"),
                new StreamSite("Kick", "https://kick.com/streamer")
            });
            var service = new StreamSiteService(repository, urlValidator);

            bool result = service.SaveSite(new StreamSite("Duplicate", "https://kick.com/streamer"), originalUrl: null, out string error);

            Assert.False(result);
            Assert.False(string.IsNullOrEmpty(error));
        }

        [Fact]
        public void SaveSite_EditingByOriginalUrl_ReplacesInPlace()
        {
            var repository = new InMemoryStreamSiteRepository(new[] { new StreamSite("Kick", "https://kick.com/old") });
            var service = new StreamSiteService(repository, urlValidator);

            bool result = service.SaveSite(
                new StreamSite("Kick", "https://kick.com/new"),
                originalUrl: "https://kick.com/old",
                out string error);

            Assert.True(result);
            var sites = service.LoadSites();
            Assert.DoesNotContain(sites, s => s.Url == "https://kick.com/old/");
            Assert.Contains(sites, s => s.Url == "https://kick.com/new");
        }

        [Fact]
        public void DeleteSite_RemovesMatchingSite()
        {
            var repository = new InMemoryStreamSiteRepository(new[] { new StreamSite("Kick", "https://kick.com/streamer") });
            var service = new StreamSiteService(repository, urlValidator);

            bool result = service.DeleteSite("https://kick.com/streamer");

            Assert.True(result);
            Assert.Empty(service.LoadSites());
        }

        [Fact]
        public void DeleteSite_ReturnsFalseWhenSiteNotFound()
        {
            var repository = new InMemoryStreamSiteRepository(new[] { new StreamSite("Kick", "https://kick.com/streamer") });
            var service = new StreamSiteService(repository, urlValidator);

            Assert.False(service.DeleteSite("https://not-there.example/"));
        }

        [Fact]
        public void SaveSite_FrontPageOfKick_IsKept()
        {
            var service = new StreamSiteService(new InMemoryStreamSiteRepository(initialSites: null), urlValidator);

            Assert.True(service.SaveSite(new StreamSite("Kick", "https://kick.com/"), originalUrl: null, out _));

            Assert.Contains(service.LoadSites(), s => s.Url == "https://kick.com/");
        }

        [Fact]
        public void SaveSite_WhenRepositorySaveFails_ReturnsFalseWithError()
        {
            var repository = new InMemoryStreamSiteRepository(new[] { new StreamSite("Twitch", "https://www.twitch.tv/") })
            {
                SucceedsSave = false
            };
            var service = new StreamSiteService(repository, urlValidator);

            bool result = service.SaveSite(new StreamSite("Kick", "https://kick.com/streamer"), originalUrl: null, out string error);

            Assert.False(result);
            Assert.False(string.IsNullOrEmpty(error));
            Assert.DoesNotContain(service.LoadSites(), s => s.Name == "Kick");
        }

        [Fact]
        public void DeleteSite_WhenRepositorySaveFails_ReturnsFalse()
        {
            var repository = new InMemoryStreamSiteRepository(new[] { new StreamSite("Kick", "https://kick.com/streamer") })
            {
                SucceedsSave = false
            };
            var service = new StreamSiteService(repository, urlValidator);

            Assert.False(service.DeleteSite("https://kick.com/streamer"));
        }
    }
}
