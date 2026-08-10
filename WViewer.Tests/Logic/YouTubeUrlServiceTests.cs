using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class YouTubeUrlServiceTests
    {
        private readonly YouTubeUrlService service = new YouTubeUrlService();

        [Theory]
        [InlineData("https://www.youtube.com/watch?v=abc123", true)]
        [InlineData("https://youtu.be/abc123", true)]
        [InlineData("https://www.twitch.tv/somechannel", false)]
        [InlineData(null, false)]
        public void IsYouTubeUrl_DetectsYouTubeHosts(string url, bool expected)
        {
            Assert.Equal(expected, service.IsYouTubeUrl(url));
        }

        [Theory]
        [InlineData("https://www.youtube.com/watch?v=abc123", "abc123")]
        [InlineData("https://www.youtube.com/watch?v=abc123&t=30s", "abc123")]
        [InlineData("https://youtu.be/abc123", "abc123")]
        [InlineData("https://youtu.be/abc123?t=30", "abc123")]
        [InlineData("https://www.youtube.com/embed/abc123", "abc123")]
        [InlineData("https://www.youtube.com/shorts/abc123", "abc123")]
        [InlineData("https://www.youtube.com/live/abc123", "abc123")]
        public void ExtractVideoId_HandlesCommonUrlShapes(string url, string expectedId)
        {
            Assert.Equal(expectedId, service.ExtractVideoId(url));
        }

        [Fact]
        public void ExtractVideoId_ReturnsNullForNonYouTubeUrl()
        {
            Assert.Null(service.ExtractVideoId("https://www.twitch.tv/somechannel"));
        }

        [Fact]
        public void BuildWatchUrl_BuildsCanonicalWatchUrl()
        {
            Assert.Equal("https://www.youtube.com/watch?v=abc123", service.BuildWatchUrl("abc123"));
        }

        [Fact]
        public void BuildWatchUrl_ReturnsEmptyForBlankVideoId()
        {
            Assert.Equal(string.Empty, service.BuildWatchUrl("   "));
        }
    }
}
