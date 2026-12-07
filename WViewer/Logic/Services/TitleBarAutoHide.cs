namespace WViewer.Logic.Services
{
    /// <summary>
    /// When the title bar that hides itself (by setting, or in fullscreen) is shown: the pointer resting at the very top edge of the window brings it,
    /// and it goes again a moment after the pointer has left it. The edge is thin, so that the panel of a view just
    /// below it can still be reached.
    /// </summary>
    internal sealed class TitleBarAutoHide
    {
        internal const int RevealZone = 3;
        internal const int RevealDelayMs = 400;
        internal const int HideDelayMs = 4000;

        private long lastNear;
        private long? atEdgeSince;

        public bool Visible { get; private set; }

        public void Show(long now)
        {
            Visible = true;
            lastNear = now;
        }

        public void Hide()
        {
            Visible = false;
            atEdgeSince = null;
        }

        /// <summary>Keeps things as they are; the time to hide starts anew afterwards.</summary>
        public void Hold(long now)
        {
            lastNear = now;
            atEdgeSince = null;
        }

        /// <param name="pointerY">Pointer position below the top of the window; null when it is not over the window.</param>
        public bool Update(int? pointerY, int barHeight, long now)
        {
            int zone = Visible ? barHeight : RevealZone;
            if (pointerY >= 0 && pointerY < zone)
            {
                // Passing the edge on the way to a button there is not asking for the bar.
                atEdgeSince = atEdgeSince ?? now;
                if (Visible || now - atEdgeSince.Value >= RevealDelayMs)
                    Show(now);
            }
            else
            {
                atEdgeSince = null;
                if (Visible && now - lastNear >= HideDelayMs)
                    Visible = false;
            }

            return Visible;
        }
    }
}
