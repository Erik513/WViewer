using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WViewer
{
    public class OverlayTracker
    {
        private Panel overlayPanel;
        private List<Panel> trackers = new List<Panel>();
        private Timer hideTimer;
        private Timer animationTimer;
        private bool isOverlayVisible = false;
        private int overlayHeight;
        private int animationStep = 2;
        private DateTime lastMoveTime = DateTime.Now;
        private int inactivitySeconds = 3;

        public event EventHandler RefreshClicked;
        public event EventHandler FullscreenClicked;

        public OverlayTracker(Control parentControl, int overlayWidth = 60, int overlayHeight = 30)
        {
            this.overlayHeight = overlayHeight;

            // Overlay Panel erstellen
            overlayPanel = new Panel
            {
                Size = new Size(overlayWidth, 0), // Höhe startet bei 0 (wird animiert)
                BackColor = Color.FromArgb(60, 0, 0, 0),
                Location = new Point(parentControl.Width - overlayWidth - 2, 2)
            };

            // Buttons erstellen
            CreateButtons(overlayWidth, overlayHeight);

            parentControl.Controls.Add(overlayPanel);
            overlayPanel.BringToFront();

            // Tracker Panels erstellen
            CreateTrackers(parentControl);

            // Timer für Auto-Hide
            hideTimer = new Timer { Interval = 1000 };
            hideTimer.Tick += HideTimer_Tick;
            hideTimer.Start();

            // Timer für Animation
            animationTimer = new Timer { Interval = 20 };
            animationTimer.Tick += AnimationTimer_Tick;
            animationTimer.Start();

            // Resize-Event für Parent
            parentControl.Resize += (s, e) =>
            {
                overlayPanel.Location = new Point(parentControl.Width - overlayWidth - 2, 2);
            };
        }

        private void CreateButtons(int overlayWidth, int buttonHeight)
        {
            // Refresh Button
            var btnRefresh = new Button
            {
                Text = "↻",
                Size = new Size(30, buttonHeight),
                FlatStyle = FlatStyle.Flat,
                TabStop = false,
                BackColor = Color.FromArgb(80, 0, 0, 0),
                ForeColor = Color.White,
                Location = new Point(overlayWidth - 60, 0)
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (s, e) => RefreshClicked?.Invoke(this, EventArgs.Empty);

            // Fullscreen Button
            var btnFullscreen = new Button
            {
                Text = "⛶",
                Size = new Size(30, buttonHeight),
                FlatStyle = FlatStyle.Flat,
                TabStop = false,
                BackColor = Color.FromArgb(80, 0, 0, 0),
                ForeColor = Color.White,
                Location = new Point(overlayWidth - 30, 0)
            };
            btnFullscreen.FlatAppearance.BorderSize = 0;
            btnFullscreen.Click += (s, e) => FullscreenClicked?.Invoke(this, EventArgs.Empty);

            overlayPanel.Controls.Add(btnRefresh);
            overlayPanel.Controls.Add(btnFullscreen);
        }

        private void CreateTrackers(Control parentControl)
        {
            int thickness = 2;

            var topTracker = new Panel { Dock = DockStyle.Top, Height = thickness, BackColor = Color.Transparent };
            var bottomTracker = new Panel { Dock = DockStyle.Bottom, Height = thickness, BackColor = Color.Transparent };
            var leftTracker = new Panel { Dock = DockStyle.Left, Width = thickness, BackColor = Color.Transparent };
            var rightTracker = new Panel { Dock = DockStyle.Right, Width = thickness, BackColor = Color.Transparent };

            trackers.AddRange(new[] { topTracker, bottomTracker, leftTracker, rightTracker });

            foreach (var tracker in trackers)
            {
                parentControl.Controls.Add(tracker);
                tracker.BringToFront();
                tracker.MouseEnter += (s, e) => ShowOverlay();
                tracker.MouseMove += (s, e) => ShowOverlay();
            }
        }

        private void HideTimer_Tick(object sender, EventArgs e)
        {
            if ((DateTime.Now - lastMoveTime).TotalSeconds >= inactivitySeconds)
            {
                isOverlayVisible = false;
            }
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            AnimateOverlay();
        }

        private void AnimateOverlay()
        {
            int currentHeight = overlayPanel.Height;
            int newHeight = currentHeight;

            if (isOverlayVisible && currentHeight < overlayHeight)
            {
                newHeight = Math.Min(overlayHeight, currentHeight + animationStep);
            }
            else if (!isOverlayVisible && currentHeight > 0)
            {
                newHeight = Math.Max(0, currentHeight - animationStep);
            }

            if (newHeight != currentHeight)
            {
                overlayPanel.Height = newHeight;
                overlayPanel.Invalidate();
            }
        }

        public void ShowOverlay()
        {
            isOverlayVisible = true;
            lastMoveTime = DateTime.Now;
        }

        public void HideOverlay()
        {
            isOverlayVisible = false;
        }

        public void Cleanup()
        {
            hideTimer?.Stop();
            hideTimer?.Dispose();
            animationTimer?.Stop();
            animationTimer?.Dispose();

            foreach (var tracker in trackers)
            {
                tracker.Dispose();
            }
            overlayPanel?.Dispose();
        }

        // Methode um den Fullscreen-Button Text zu ändern
        public void SetFullscreenButtonText(bool isFullscreen)
        {
            var btnFullscreen = overlayPanel.Controls.OfType<Button>()
                .FirstOrDefault(b => b.Text == "⛶" || b.Text == "⛷");

            if (btnFullscreen != null)
            {
                btnFullscreen.Text = isFullscreen ? "⛷" : "⛶";
            }
        }
    }
}
