using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class WindowMinimumTests
    {
        [Fact]
        public void OneViewNeedsLessThanFourAndMoreViewsNeedMore()
        {
            var one = WindowMinimum.For(1, 1, 2, 4, 2);
            var four = WindowMinimum.For(2, 2, 2, 4, 2);
            var sixteen = WindowMinimum.For(4, 4, 2, 4, 2);

            Assert.True(one.Width < four.Width && one.Height < four.Height);
            Assert.True(four.Width < sixteen.Width && four.Height < sixteen.Height);
            Assert.True(sixteen.Width >= 4 * WindowMinimum.Cell.Width);
        }
    }
}
