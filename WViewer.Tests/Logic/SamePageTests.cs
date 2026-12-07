using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class SamePageTests
    {
        [Theory]
        [InlineData("https://twitch.tv/somebody", "https://www.twitch.tv/somebody/", true)]
        [InlineData("http://example.com", "https://example.com/", true)]
        [InlineData("https://example.com/a", "https://example.com/b", false)]
        [InlineData("https://example.com/?v=A", "https://example.com/?v=a", false)]
        [InlineData("", "https://example.com/", false)]
        [InlineData("https://www.twitch.tv/EliasN97", "https://player.twitch.tv/?autoplay=true&channel=eliasn97&parent=twitch.tv", true)]
        [InlineData("https://www.twitch.tv/eliasn97?referrer=raid", "https://www.twitch.tv/eliasn97", true)]
        [InlineData("https://www.twitch.tv/eliasn97", "https://www.twitch.tv/", false)]
        [InlineData("https://youtu.be/abc", "https://www.youtube.com/watch?v=abc&t=3", true)]
        [InlineData("https://kick.com/somebody", "https://player.kick.com/somebody", true)]
        public void IgnoresWhatDoesNotChangeThePage(string left, string right, bool same) =>
            Assert.Equal(same, WebsiteAddress.SamePage(left, right));
    }
}
