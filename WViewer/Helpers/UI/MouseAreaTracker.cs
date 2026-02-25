using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Drawing;
using System.Windows.Forms;

namespace WViewer.Helpers.UI
{
    public class MouseAreaTracker : IDisposable
    {
        private Timer inactivityTimer;
        private Timer positionCheckTimer;
        private Control targetControl;
        private Rectangle trackingArea;

        private bool isMouseInArea = false;
        private DateTime? mouseLeftTime = null; // WICHTIG: Hier ist die Zeit!
        private DateTime lastActivityTime = DateTime.Now; // Für ResetInactivityTimer

        // Konfiguration
        public int InactivityDelaySeconds { get; set; } = 5;
        public int CheckIntervalMs { get; set; } = 50;
        public bool TrackMovement { get; set; } = true;

        // Events
        public event EventHandler MouseEnteredArea;
        public event EventHandler MouseLeftArea;
        public event EventHandler InactivityDetected;

        public Rectangle TrackingArea
        {
            get => trackingArea;
            set => UpdateTrackingArea(value);
        }

        public bool IsMouseInArea => isMouseInArea;

        public bool IsTrackingEnabled
        {
            get => inactivityTimer.Enabled;
            set
            {
                if (value && InactivityDelaySeconds > 0)
                    inactivityTimer.Start();
                else
                    inactivityTimer.Stop();
            }
        }

        public MouseAreaTracker(Control control, Rectangle area)
        {
            if (control == null) throw new ArgumentNullException(nameof(control));

            targetControl = control;
            trackingArea = area;

            InitializeTimers();
            StartTracking();

            Console.WriteLine($"Tracker initialized for area: {area}");
        }

        private void InitializeTimers()
        {
            // Timer für Positionsprüfung
            positionCheckTimer = new Timer();
            positionCheckTimer.Interval = CheckIntervalMs;
            positionCheckTimer.Tick += PositionCheckTimer_Tick;

            // Timer für Inaktivitätserkennung
            inactivityTimer = new Timer();
            inactivityTimer.Interval = InactivityDelaySeconds * 1000;
            inactivityTimer.Tick += InactivityTimer_Tick;
        }

        private void StartTracking()
        {
            if (TrackMovement)
            {
                targetControl.MouseMove += Control_MouseMove;
            }

            targetControl.MouseEnter += Control_MouseEnter;
            targetControl.MouseLeave += Control_MouseLeave;

            positionCheckTimer.Start();
        }

        public void UpdateTrackingArea(Rectangle newArea)
        {
            var oldArea = trackingArea;
            trackingArea = newArea;

            CheckMousePosition();

            Console.WriteLine($"Tracking area updated: {oldArea} -> {newArea}");
        }

        private void CheckMousePosition()
        {
            if (targetControl == null || !targetControl.IsHandleCreated)
                return;

            try
            {
                Point mousePos = targetControl.PointToClient(Cursor.Position);
                bool nowInArea = trackingArea.Contains(mousePos);

                HandleAreaStateChange(nowInArea);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error checking mouse position: {ex.Message}");
            }
        }

        private void HandleAreaStateChange(bool nowInArea)
        {
            if (nowInArea && !isMouseInArea)
            {
                // Maus betritt den Bereich
                isMouseInArea = true;
                mouseLeftTime = null;
                lastActivityTime = DateTime.Now;
                inactivityTimer.Stop();

                Console.WriteLine("Mouse ENTERED tracking area");
                MouseEnteredArea?.Invoke(this, EventArgs.Empty);
            }
            else if (!nowInArea && isMouseInArea)
            {
                // Maus verlässt den Bereich
                isMouseInArea = false;
                mouseLeftTime = DateTime.Now;
                lastActivityTime = DateTime.Now;

                // Starte Inaktivitätstimer nur wenn nötig
                if (InactivityDelaySeconds > 0)
                {
                    inactivityTimer.Interval = InactivityDelaySeconds * 1000;
                    inactivityTimer.Start();
                }

                Console.WriteLine("Mouse LEFT tracking area");
                MouseLeftArea?.Invoke(this, EventArgs.Empty);
            }
        }

        private void Control_MouseMove(object sender, MouseEventArgs e)
        {
            if (!TrackMovement) return;

            Point mousePos = new Point(e.X, e.Y);
            bool nowInArea = trackingArea.Contains(mousePos);

            // Aktivität aktualisieren
            lastActivityTime = DateTime.Now;

            HandleAreaStateChange(nowInArea);
        }

        private void Control_MouseEnter(object sender, EventArgs e)
        {
            CheckMousePosition();
        }

        private void Control_MouseLeave(object sender, EventArgs e)
        {
            if (isMouseInArea)
            {
                isMouseInArea = false;
                mouseLeftTime = DateTime.Now;
                lastActivityTime = DateTime.Now;

                if (InactivityDelaySeconds > 0)
                {
                    inactivityTimer.Interval = InactivityDelaySeconds * 1000;
                    inactivityTimer.Start();
                }

                Console.WriteLine("Mouse left entire control");
                MouseLeftArea?.Invoke(this, EventArgs.Empty);
            }
        }

        private void PositionCheckTimer_Tick(object sender, EventArgs e)
        {
            CheckMousePosition();
        }

        private void InactivityTimer_Tick(object sender, EventArgs e)
        {
            inactivityTimer.Stop();

            // Nur prüfen wenn Maus nicht im Bereich
            if (!isMouseInArea && mouseLeftTime.HasValue)
            {
                if ((DateTime.Now - mouseLeftTime.Value).TotalSeconds >= InactivityDelaySeconds)
                {
                    InactivityDetected?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    // Timer mit Restzeit neu starten
                    inactivityTimer.Start();
                }
            }
        }

        public void ResetInactivityTimer(bool forceStart = false)
        {
            lastActivityTime = DateTime.Now;

            if (!isMouseInArea || forceStart)
            {
                mouseLeftTime = DateTime.Now;
                inactivityTimer.Stop();

                if (InactivityDelaySeconds > 0)
                {
                    inactivityTimer.Interval = InactivityDelaySeconds * 1000;
                    inactivityTimer.Start();
                }
            }
        }

        public void Reset()
        {
            isMouseInArea = false;
            mouseLeftTime = null;
            lastActivityTime = DateTime.Now;
            inactivityTimer.Stop();
            CheckMousePosition();
        }

        public void Dispose()
        {
            if (targetControl != null)
            {
                targetControl.MouseMove -= Control_MouseMove;
                targetControl.MouseEnter -= Control_MouseEnter;
                targetControl.MouseLeave -= Control_MouseLeave;
            }

            positionCheckTimer?.Stop();
            positionCheckTimer?.Dispose();

            inactivityTimer?.Stop();
            inactivityTimer?.Dispose();

            Console.WriteLine("MouseAreaTracker disposed");
        }
    }
}
