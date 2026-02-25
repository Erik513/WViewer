using System;
using System.Drawing;
using System.Windows.Forms;

namespace WViewer.Helpers.UI
{
    public class GlobalMouseTracker : IMessageFilter, IDisposable
    {
        // ========== EVENTS ==========
        public event EventHandler<Point> MouseMoved;
        public event EventHandler<Rectangle> TrackingAreaEntered;
        public event EventHandler TrackingAreaLeft;

        // ========== FIELDS ==========
        private readonly Form targetForm;
        private Rectangle trackingArea;
        private bool isInTrackingArea = false;
        private const int WM_MOUSEMOVE = 0x0200;
        private bool isDisposed = false;

        // ========== CONSTRUCTOR ==========
        public GlobalMouseTracker(Form form)
        {
            targetForm = form ?? throw new ArgumentNullException(nameof(form));
            trackingArea = Rectangle.Empty;
            Application.AddMessageFilter(this);
        }

        // ========== PUBLIC METHODS ==========
        public void SetTrackingArea(Rectangle area)
        {
            trackingArea = area;
            Console.WriteLine($"Global tracking area set: {area}");
        }

        public void ClearTrackingArea()
        {
            trackingArea = Rectangle.Empty;
            if (isInTrackingArea)
            {
                isInTrackingArea = false;
                TrackingAreaLeft?.Invoke(this, EventArgs.Empty);
            }
        }

        // ========== IMESSAGEFILTER ==========
        public bool PreFilterMessage(ref Message m)
        {
            if (isDisposed || m.Msg != WM_MOUSEMOVE)
                return false;

            try
            {
                Point screenPos = Cursor.Position;
                Point clientPos = targetForm.PointToClient(screenPos);

                MouseMoved?.Invoke(this, clientPos);

                if (targetForm.ClientRectangle.Contains(clientPos))
                {
                    bool inArea = trackingArea != Rectangle.Empty &&
                                  trackingArea.Contains(clientPos);

                    if (inArea && !isInTrackingArea)
                    {
                        isInTrackingArea = true;
                        TrackingAreaEntered?.Invoke(this, trackingArea);
                    }
                    else if (!inArea && isInTrackingArea)
                    {
                        isInTrackingArea = false;
                        TrackingAreaLeft?.Invoke(this, EventArgs.Empty);
                    }
                }
                else if (isInTrackingArea)
                {
                    isInTrackingArea = false;
                    TrackingAreaLeft?.Invoke(this, EventArgs.Empty);
                }
            }
            catch { }

            return false;
        }

        // ========== IDISPOSABLE ==========
        public void Dispose()
        {
            if (!isDisposed)
            {
                Application.RemoveMessageFilter(this);
                isDisposed = true;
            }
        }
    }
}