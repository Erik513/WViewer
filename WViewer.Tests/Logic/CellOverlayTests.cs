using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class CellOverlayTests
    {
        private static CellPointer Over(bool zone = false, bool bar = false, bool moved = false, bool locked = false) =>
            new CellPointer { InCell = true, InHandleZone = zone, InBar = bar, Moved = moved, Locked = locked };

        [Fact]
        public void MovingOverACellShowsOnlyTheHandleWhichHidesWhenTheMouseRests()
        {
            var state = new CellOverlayState();
            Assert.Equal(CellOverlayMode.Handle, state.Update(Over(moved: true), 0));
            Assert.Equal(CellOverlayMode.Handle, state.Update(Over(), CellOverlayState.HandleIdleMs - 1));
            Assert.Equal(CellOverlayMode.Hidden, state.Update(Over(), CellOverlayState.HandleIdleMs));
        }

        [Fact]
        public void RestingOnTheHandleOpensTheBarAndLeavingClosesItAfterADelay()
        {
            var state = new CellOverlayState();
            Assert.Equal(CellOverlayMode.Handle, state.Update(Over(zone: true), 0));
            Assert.Equal(CellOverlayMode.Bar, state.Update(Over(zone: true), CellOverlayState.OpenDelayMs));
            Assert.Equal(CellOverlayMode.Bar, state.Update(new CellPointer(), CellOverlayState.OpenDelayMs + 100));
            Assert.Equal(CellOverlayMode.Hidden, state.Update(new CellPointer(), 5000));
        }

        [Fact]
        public void ABusyBarStaysOpen()
        {
            var state = new CellOverlayState();
            state.Open(0);
            Assert.Equal(CellOverlayMode.Bar, state.Update(new CellPointer { Locked = true }, 100000));
        }

        [Theory]
        [InlineData(600, true, false)]
        [InlineData(240, false, true)]
        public void TheAddressFieldGivesWayToALinkButtonInSmallCells(int width, bool address, bool link)
        {
            var items = CellToolbarItems.For(width, hasStream: true, hasPlayerMode: true, canMove: true);
            Assert.Equal(address, items.Address);
            Assert.Equal(link, items.Link);
            Assert.True(items.ButtonCount * CellToolbarItems.ButtonSlot <= width);
            Assert.True(items.Settings && items.Reload && items.Fullscreen && items.Move);
        }

        [Fact]
        public void AnEmptyCellOffersNoPageActions()
        {
            var items = CellToolbarItems.For(600, hasStream: false, hasPlayerMode: false, canMove: true);
            Assert.False(items.Back || items.Forward || items.Reload || items.Player || items.Fullscreen || items.Clear);
        }
    }
}
