using System.Drawing;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class MenuPlacementTests
    {
        private static readonly Rectangle View = new Rectangle(1000, 100, 500, 300);

        [Fact]
        public void MenuEndsAtTheButtonAndGrowsToTheLeft()
        {
            Assert.Equal(1450 - 200, StreamPanel.MenuLeft(View, 1450, 200));
        }

        [Fact]
        public void MenuNeverLeavesTheViewToTheRight()
        {
            // A button near the right edge, a menu wider than the room to its left of the edge.
            int left = StreamPanel.MenuLeft(View, 1600, 200);
            Assert.True(left + 200 <= View.Right);
        }

        [Fact]
        public void MenuNeverLeavesTheViewToTheLeft()
        {
            Assert.Equal(View.Left, StreamPanel.MenuLeft(View, 1100, 300));
        }
    }
}
