using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class UrlValidatorTests
    {
        private readonly UrlValidator validator = new UrlValidator();

        [Theory]
        [InlineData("https://example.com")]
        [InlineData("http://192.168.1.1")]
        [InlineData("mailto:user@example.com")]
        [InlineData("ftp://files.example.com")]
        public void IsValidUrl_AcceptsSupportedSchemes(string url)
        {
            Assert.True(validator.IsValidUrl(url));
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("not a url")]
        [InlineData("just some text without a scheme")]
        public void IsValidUrl_RejectsInvalidInput(string url)
        {
            Assert.False(validator.IsValidUrl(url));
        }

        [Theory]
        [InlineData("example.com", "https://example.com")]
        [InlineData("twitch.tv/somechannel", "https://twitch.tv/somechannel")]
        public void TryRepairUrl_AddsHttpsForBareDomains(string input, string expected)
        {
            Assert.Equal(expected, validator.TryRepairUrl(input));
        }

        [Fact]
        public void TryRepairUrl_AddsMailtoForEmailAddresses()
        {
            Assert.Equal("mailto:user@example.com", validator.TryRepairUrl("user@example.com"));
        }

        [Theory]
        [InlineData("htttp://www.example.com", "http://www.example.com")]
        [InlineData("htps://www.example.com", "https://www.example.com")]
        [InlineData("htp://www.example.com", "http://www.example.com")]
        public void TryRepairUrl_CorrectsCommonProtocolTypos(string input, string expected)
        {
            // Typo correction (step 5) only runs for inputs that already contain "://";
            // using a "www." host keeps ShouldAddWww (step 6) a no-op so the assertion
            // isolates the typo-correction behavior itself.
            Assert.Equal(expected, validator.TryRepairUrl(input));
        }

        [Fact]
        public void TryRepairUrl_LeavesAlreadyValidUrlsUnchanged()
        {
            Assert.Equal("https://example.com/path", validator.TryRepairUrl("https://example.com/path"));
        }

        [Fact]
        public void ValidateAndRepairUrl_AllowsEmptyWhenPermitted()
        {
            var result = validator.ValidateAndRepairUrl("", allowEmpty: true);

            Assert.True(result.IsValid);
            Assert.Null(result.ErrorMessage);
        }

        [Fact]
        public void ValidateAndRepairUrl_RejectsEmptyWhenNotPermitted()
        {
            var result = validator.ValidateAndRepairUrl("", allowEmpty: false);

            Assert.False(result.IsValid);
            Assert.False(string.IsNullOrEmpty(result.ErrorMessage));
        }

        [Fact]
        public void ValidateAndRepairUrl_RepairsBareDomainAndReportsSuccess()
        {
            var result = validator.ValidateAndRepairUrl("example.com");

            Assert.True(result.IsValid);
            Assert.Equal("https://example.com", result.RepairedUrl);
            Assert.Null(result.ErrorMessage);
        }

        [Fact]
        public void ValidateAndRepairUrl_ReturnsErrorForUnrepairableInput()
        {
            var result = validator.ValidateAndRepairUrl("just some text without a dot");

            Assert.False(result.IsValid);
            Assert.False(string.IsNullOrEmpty(result.ErrorMessage));
        }

        [Fact]
        public void ValidateAndRepairUrl_GivesSpecificHintForUrlsWithSpaces()
        {
            var result = validator.ValidateAndRepairUrl("not a valid url at all");

            Assert.False(result.IsValid);
            Assert.Contains("spaces", result.ErrorMessage);
        }
    }
}
