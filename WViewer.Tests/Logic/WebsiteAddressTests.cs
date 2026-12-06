using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class WebsiteAddressTests
    {
        [Theory]
        [InlineData(" example.org/path ", "https://example.org/path")]
        [InlineData("http://localhost:8080/", "http://localhost:8080/")]
        public void AcceptsWebAddresses(string input, string address)
        {
            Assert.True(WebsiteAddress.TryParse(input, out var result));
            Assert.Equal(address, result.AbsoluteUri);
        }

        [Theory]
        [InlineData("")]
        [InlineData("file:///C:/test.html")]
        [InlineData("ftp://example.org/")]
        [InlineData("not a website")]
        public void RejectsInvalidOrNonWebAddresses(string input)
        {
            Assert.False(WebsiteAddress.TryParse(input, out _));
        }
    }
}
