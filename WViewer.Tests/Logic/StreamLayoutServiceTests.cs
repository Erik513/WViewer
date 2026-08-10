using System.Collections.Generic;
using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class StreamLayoutServiceTests
    {
        private readonly StreamLayoutService service = new StreamLayoutService();

        [Fact]
        public void TryGetLayout_FindsKnownLayoutCaseInsensitively()
        {
            bool found = service.TryGetLayout("2x2", out var layout);

            Assert.True(found);
            Assert.Equal(2, layout.Rows);
            Assert.Equal(2, layout.Columns);
        }

        [Fact]
        public void TryGetLayout_ReturnsFalseForUnknownLayout()
        {
            bool found = service.TryGetLayout("9x9", out var layout);

            Assert.False(found);
            Assert.Null(layout);
        }

        [Fact]
        public void EnsureCapacity_PadsListUpToCellCount()
        {
            var urls = new List<string> { "a" };

            service.EnsureCapacity(urls, 4);

            Assert.Equal(4, urls.Count);
            Assert.Equal(new[] { "a", "", "", "" }, urls);
        }

        [Fact]
        public void EnsureCapacity_DoesNotShrinkListAboveCellCount()
        {
            var urls = new List<string> { "a", "b", "c" };

            service.EnsureCapacity(urls, 1);

            Assert.Equal(3, urls.Count);
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData("https://example.com", true)]
        public void IsActiveStream_ReflectsWhetherUrlIsPresent(string url, bool expected)
        {
            Assert.Equal(expected, service.IsActiveStream(url));
        }
    }
}
