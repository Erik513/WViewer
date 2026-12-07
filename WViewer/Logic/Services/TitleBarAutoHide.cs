namespace WViewer.Logic.Services
{
    /// <summary>
    /// When the title bar that hides itself is shown: the pointer at the very top edge of the window brings it,
    /// and it goes again a moment after the pointer has left it. The edge is thin, so that the panel of a view just
    /// below it can still be reached.
    /// </summary>
    internal sealed class TitleBarAutoHide
    {
        internal const int RevealZone = 6;
        internal const int HideDelayMs = 4000;

        private long lastNear;

        public bool Visible { get; private set; }

        /// <param name="pointerY">Pointer position below the top of the window; null when it is not over the window.</param>
        public bool Update(int? pointerY, int barHeight, long now)
        {
            int zone = Visible ? barHeight : RevealZone;
            if (pointerY >= 0 && pointerY < zone)
            {
                Visible = true;
                lastNear = now;
            }
            else if (Visible && now - lastNear >= HideDelayMs)
                Visible = false;

            return Visible;
        }
    }
}
