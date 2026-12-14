using System.Linq;
using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class LayoutLabelTests
    {
        [Fact]
        public void TheLabelNamesColumnsFirstAndTheKeyStaysTheStoredOne()
        {
            var layout = new StreamLayoutService().SupportedLayouts.Single(item => item.DisplayName == "1x2");

            // The key "1x2" (stored in presets) is one row of two views: two wide, one high.
            Assert.Equal(1, layout.Rows);
            Assert.Equal(2, layout.Columns);
            Assert.Equal("2x1", layout.Label);
        }

        [Fact]
        public void EveryLayoutIsLabeledWithItsWidthFirst()
        {
            Assert.All(new StreamLayoutService().SupportedLayouts, item => Assert.Equal(item.Columns + "x" + item.Rows, item.Label));
        }
    }
}
