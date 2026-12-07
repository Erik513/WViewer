namespace WViewer.Logic.Services
{
    internal enum CellOverlayMode
    {
        /// <summary>Nothing covers the page.</summary>
        Hidden,

        /// <summary>Only the small handle at the top of the cell.</summary>
        Handle,

        /// <summary>The toolbar of the cell.</summary>
        Bar
    }

    /// <summary>What the pointer does at one moment, seen from one cell.</summary>
    internal struct CellPointer
    {
        public bool InCell;
        public bool InHandleZone;
        public bool InBar;
        public bool Moved;

        /// <summary>The bar must stay: its address has the focus, a menu is open or the cell is being dragged.</summary>
        public bool Locked;
    }

    /// <summary>Decides when the overlay of a cell is hidden, collapsed to its handle or open.</summary>
    internal sealed class CellOverlayState
    {
        internal const int OpenDelayMs = 150;
        internal const int CloseDelayMs = 1500;
        internal const int HandleIdleMs = 2000;

        private long? hoverSince;
        private long lastInBar;
        private long lastMove;

        public CellOverlayMode Mode { get; private set; }

        public void Open(long now)
        {
            Mode = CellOverlayMode.Bar;
            lastInBar = now;
            hoverSince = null;
        }

        public void Close()
        {
            Mode = CellOverlayMode.Hidden;
            hoverSince = null;
        }

        public CellOverlayMode Update(CellPointer pointer, long now)
        {
            if (Mode == CellOverlayMode.Bar)
            {
                if (pointer.Locked || pointer.InBar || pointer.InHandleZone)
                    lastInBar = now;
                else if (now - lastInBar >= CloseDelayMs)
                {
                    Mode = pointer.InCell ? CellOverlayMode.Handle : CellOverlayMode.Hidden;
                    lastMove = now;
                }

                return Mode;
            }

            if (!pointer.InCell)
            {
                Close();
                return Mode;
            }

            if (pointer.InHandleZone)
            {
                hoverSince = hoverSince ?? now;
                Mode = CellOverlayMode.Handle;
                lastMove = now;
                if (now - hoverSince.Value >= OpenDelayMs)
                    Open(now);
                return Mode;
            }

            hoverSince = null;
            if (pointer.Moved)
            {
                Mode = CellOverlayMode.Handle;
                lastMove = now;
            }
            else if (Mode == CellOverlayMode.Handle && now - lastMove >= HandleIdleMs)
                Mode = CellOverlayMode.Hidden;

            return Mode;
        }
    }

    /// <summary>Which parts of the cell toolbar fit and make sense.</summary>
    internal struct CellToolbarItems
    {
        public bool QuickLinks, Save, Move, Back, Forward, Reload, Address, Link, Player, Fullscreen, Clear;

        internal const int ButtonSlot = 32;
        internal const int MinimumAddressWidth = 140;

        public int ButtonCount =>
            (QuickLinks ? 1 : 0) + (Save ? 1 : 0) + (Move ? 1 : 0) + (Back ? 1 : 0) + (Forward ? 1 : 0) + (Reload ? 1 : 0) +
            (Link ? 1 : 0) + (Player ? 1 : 0) + (Fullscreen ? 1 : 0) + (Clear ? 1 : 0);

        public static CellToolbarItems For(int width, bool hasStream, bool hasPlayerMode, bool canMove, bool canSave = false)
        {
            var items = new CellToolbarItems
            {
                Save = canSave,
                Move = canMove,
                Back = hasStream,
                Forward = hasStream,
                Reload = hasStream,
                Player = hasStream && hasPlayerMode,
                Fullscreen = hasStream,
                Clear = hasStream,
                Link = true
            };

            // With enough room the address field replaces the link button.
            if (width >= items.ButtonCount * ButtonSlot + MinimumAddressWidth)
            {
                items.Link = false;
                // Next to the address; the link card of narrow views has the quick links itself.
                items.QuickLinks = true;
                items.Address = true;
            }

            // Small cells lose the least needed buttons first.
            if (items.ButtonCount * ButtonSlot > width) items.Forward = false;
            if (items.ButtonCount * ButtonSlot > width) items.Back = false;
            if (items.ButtonCount * ButtonSlot > width) items.Clear = false;
            if (items.ButtonCount * ButtonSlot > width) items.Player = false;
            return items;
        }
    }
}
