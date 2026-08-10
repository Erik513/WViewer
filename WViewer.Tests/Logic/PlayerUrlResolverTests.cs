using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class PlayerUrlResolverTests
    {
        private readonly PlayerUrlResolver resolver = new PlayerUrlResolver(new YouTubeUrlService());

        [Fact]
        public void TryResolvePlayerUrl_ResolvesTwitchChannel()
        {
            bool resolved = resolver.TryResolvePlayerUrl("https://www.twitch.tv/somechannel", out string playerUrl);

            Assert.True(resolved);
            Assert.Equal("https://player.twitch.tv/?channel=somechannel&parent=twitch.tv&autoplay=true", playerUrl);
        }

        [Fact]
        public void TryResolvePlayerUrl_ResolvesTwitchVideo()
        {
            bool resolved = resolver.TryResolvePlayerUrl("https://www.twitch.tv/videos/123456789", out string playerUrl);

            Assert.True(resolved);
            Assert.Equal("https://player.twitch.tv/?video=v123456789&parent=twitch.tv&autoplay=true", playerUrl);
        }

        [Fact]
        public void TryResolvePlayerUrl_RejectsTwitchSystemPaths()
        {
            bool resolved = resolver.TryResolvePlayerUrl("https://www.twitch.tv/directory", out _);

            Assert.False(resolved);
        }

        [Fact]
        public void TryResolvePlayerUrl_ResolvesYouTubeVideo()
        {
            bool resolved = resolver.TryResolvePlayerUrl("https://www.youtube.com/watch?v=abc123", out string playerUrl);

            Assert.True(resolved);
            Assert.Equal("https://www.youtube.com/watch?v=abc123&autoplay=1", playerUrl);
        }

        [Fact]
        public void TryResolvePlayerUrl_ResolvesKickChannel()
        {
            bool resolved = resolver.TryResolvePlayerUrl("https://kick.com/somechannel", out string playerUrl);

            Assert.True(resolved);
            Assert.Equal("https://player.kick.com/somechannel", playerUrl);
        }

        [Fact]
        public void TryResolvePlayerUrl_RejectsKickSystemPaths()
        {
            bool resolved = resolver.TryResolvePlayerUrl("https://kick.com/browse", out _);

            Assert.False(resolved);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("not a url")]
        [InlineData("https://example.com")]
        public void TryResolvePlayerUrl_ReturnsFalseForUnsupportedInput(string url)
        {
            bool resolved = resolver.TryResolvePlayerUrl(url, out string playerUrl);

            Assert.False(resolved);
            Assert.Equal(string.Empty, playerUrl);
        }
    }
}
