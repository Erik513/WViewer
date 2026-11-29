using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class MultiviewToolbarTests
    {
        [Theory]
        [InlineData(false, false, false, false, false)]
        [InlineData(false, true, false, false, false)]
        [InlineData(true, false, true, false, true)]
        [InlineData(true, true, true, true, true)]
        public void ActionColumnsMatchAvailableStreamFeatures(
            bool hasStream, bool hasPlayerMode, bool refresh, bool player, bool fullscreen)
        {
            Assert.Equal(new[] { true, refresh, player, fullscreen }, StreamOverlay.GetToolbarColumns(hasStream, hasPlayerMode));
        }
    }
}
