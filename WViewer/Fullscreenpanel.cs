using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WViewer
{
    public class FullscreenPanel : Panel
    {
        private Panel overlayPanel;
        private Button btnRefresh;
        private Button btnExitFullscreen;
        private Timer hideTimer;
        private bool isVisible = true;
        private OverlayTracker overlayTracker;
        private StreamControl streamControl;

        public FullscreenPanel(StreamControl streamCtrl, EventHandler refreshHandler, EventHandler exitHandler)
        {
            this.streamControl = streamCtrl;
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.Black;
            this.Margin = new Padding(0);
            this.Padding = new Padding(0);

            // StreamControl hinzufügen
            streamCtrl.Dock = DockStyle.Fill;
            this.Controls.Add(streamCtrl);

            // OverlayTracker erstellen
            overlayTracker = new OverlayTracker(this);
            overlayTracker.RefreshClicked += (s, e) => refreshHandler?.Invoke(streamCtrl, e);
            overlayTracker.FullscreenClicked += (s, e) => exitHandler?.Invoke(this, e);

            // Mausbewegung erkennen
            this.MouseMove += (s, e) => overlayTracker.ShowOverlay();
            streamCtrl.MouseMove += (s, e) => overlayTracker.ShowOverlay();
        }
        public void Cleanup()
        {
            overlayTracker?.Cleanup();
        }

        public void SetFullscreenButtonText(bool isFullscreen)
        {
            overlayTracker?.SetFullscreenButtonText(isFullscreen);
        }
    }
}
