using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class PageNameTests
    {
        [Theory]
        [InlineData("https://player.twitch.tv/?autoplay=true&channel=eliasn97&parent=twitch.tv", "Twitch · eliasn97")]
        [InlineData("https://www.twitch.tv/eliasn97", "Twitch · eliasn97")]
        [InlineData("https://www.twitch.tv/directory", "Twitch")]
        [InlineData("https://player.kick.com/somebody", "Kick · somebody")]
        [InlineData("https://www.youtube.com/@somebody/live", "YouTube · @somebody")]
        [InlineData("https://www.youtube.com/watch?v=abc", "YouTube")]
        [InlineData("https://example.com/", "example.com")]
        [InlineData("https://example.com/news/today", "example.com · today")]
        public void NamesTheChannelWhereTheAddressHasOne(string address, string expected) =>
            Assert.Equal(expected, PageName.From(address));

    }
}
