using System;
using System.Drawing;
using System.Windows.Forms;

namespace WViewer.Helpers.UI
{
    public class GlobalTitleBarTracker : IMessageFilter, IDisposable
    {
        // ========== EVENTS ==========
        public event EventHandler ExpandRequested;
        public event EventHandler CollapseRequested;

        // ========== FIELDS ==========
        private readonly Form targetForm;
        private readonly Control titleBar;
        private readonly int invisibleTrackingHeight;
        private readonly int titleBarExpandedHeight;

        private Timer inactivityTimer;
        private bool isInInvisibleZone = false;
        private bool isOverTitleBar = false;
        private bool isExpanded = true;
        private bool hasActiveStreams = false;
        private bool isDisposed = false;

        private const int WM_MOUSEMOVE = 0x0200;
        private Point lastMousePos = Point.Empty;

        // ========== PROPERTIES ==========
        public int InactivityDelaySeconds { get; set; } = 5;

        public bool HasActiveStreams
        {
            get => hasActiveStreams;
            set
            {
                hasActiveStreams = value;
                if (!hasActiveStreams && isExpanded)
                {
                    inactivityTimer?.Stop();
                }
            }
        }

        // ========== CONSTRUCTOR ==========
        public GlobalTitleBarTracker(Form form, Control titleBarControl, int expandedHeight, int invisibleHeight = 20)
        {
            targetForm = form ?? throw new ArgumentNullException(nameof(form));
            titleBar = titleBarControl ?? throw new ArgumentNullException(nameof(titleBarControl));
            titleBarExpandedHeight = expandedHeight;
            invisibleTrackingHeight = invisibleHeight;

            Console.WriteLine($"GlobalTitleBarTracker initialized:");
            Console.WriteLine($"  - Expanded height: {titleBarExpandedHeight}px");
            Console.WriteLine($"  - Invisible tracking zone: {invisibleTrackingHeight}px");

            InitializeTimer();
            Application.AddMessageFilter(this);

            isExpanded = true;
        }

        private void InitializeTimer()
        {
            inactivityTimer = new Timer();
            inactivityTimer.Interval = InactivityDelaySeconds * 1000;
            inactivityTimer.Tick += InactivityTimer_Tick;
        }

        // ========== GLOBAL MOUSE FILTER ==========
        public bool PreFilterMessage(ref Message m)
        {
            if (isDisposed || m.Msg != WM_MOUSEMOVE)
                return false;

            try
            {
                Point screenPos = Cursor.Position;
                Point clientPos = targetForm.PointToClient(screenPos);

                if (clientPos == lastMousePos)
                    return false;

                lastMousePos = clientPos;

                // Prüfe ob Maus innerhalb der Form ist
                if (!targetForm.ClientRectangle.Contains(clientPos))
                {
                    HandleMouseLeftForm();
                    return false;
                }

                // Mausposition für Debug ausgeben
                if (clientPos.Y <= 30)
                {
                    Console.WriteLine($"Mouse Y={clientPos.Y}, Expanded={isExpanded}, OverBar={isOverTitleBar}, InZone={isInInvisibleZone}");
                }

                // Prüfe ob Maus über Titelleiste oder ihren Controls ist
                bool overTitleBar = IsMouseOverTitleBar(clientPos);

                // Prüfe ob Maus in der unsichtbaren Tracking-Zone ist
                bool inInvisibleZone = clientPos.Y <= invisibleTrackingHeight;

                UpdateState(overTitleBar, inInvisibleZone);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GlobalTitleBarTracker error: {ex.Message}");
            }

            return false;
        }

        private bool IsMouseOverTitleBar(Point clientPos)
        {
            // Prüfe ob Maus im Bereich der Titelleiste ist (bis expandedHeight)
            if (clientPos.Y <= titleBarExpandedHeight)
                return true;

            // Prüfe Controls auf der Titelleiste
            foreach (Control ctrl in titleBar.Controls)
            {
                if (ctrl.Visible)
                {
                    Point ctrlScreenPos = ctrl.PointToScreen(Point.Empty);
                    Point ctrlClientPos = targetForm.PointToClient(ctrlScreenPos);
                    Rectangle ctrlRect = new Rectangle(ctrlClientPos, ctrl.Size);

                    if (ctrlRect.Contains(clientPos))
                        return true;
                }
            }

            return false;
        }

        private void UpdateState(bool overTitleBar, bool inInvisibleZone)
        {
            // Maus über Titelleiste?
            if (overTitleBar)
            {
                if (!isOverTitleBar)
                {
                    isOverTitleBar = true;
                    Console.WriteLine("Mouse entered title bar area");

                    // Wenn Maus über Titelleiste, immer expanded halten
                    if (!isExpanded && hasActiveStreams)
                    {
                        ExpandRequested?.Invoke(this, EventArgs.Empty);
                        isExpanded = true;
                    }
                    StopInactivityTimer();
                }
            }
            else
            {
                if (isOverTitleBar)
                {
                    isOverTitleBar = false;
                    Console.WriteLine("Mouse left title bar area");

                    // Wenn Maus Titelleiste verlässt, Timer starten
                    if (isExpanded && hasActiveStreams && !inInvisibleZone)
                    {
                        StartInactivityTimer();
                    }
                }
            }

            // Unsichtbare Tracking-Zone (nur relevant wenn nicht über Titelleiste)
            if (!overTitleBar)
            {
                if (inInvisibleZone && !isInInvisibleZone)
                {
                    isInInvisibleZone = true;
                    Console.WriteLine($"ENTERED invisible zone");

                    // Wenn in unsichtbarer Zone und eingeklappt -> expandieren
                    if (!isExpanded && hasActiveStreams)
                    {
                        ExpandRequested?.Invoke(this, EventArgs.Empty);
                        isExpanded = true;
                    }
                }

                if (!inInvisibleZone && isInInvisibleZone)
                {
                    isInInvisibleZone = false;
                    Console.WriteLine("LEFT invisible zone");

                    // Wenn Zone verlassen und expanded -> Timer starten
                    if (isExpanded && hasActiveStreams && !isOverTitleBar)
                    {
                        StartInactivityTimer();
                    }
                }
            }
        }

        private void HandleMouseLeftForm()
        {
            if (isExpanded && hasActiveStreams && !isOverTitleBar)
            {
                StartInactivityTimer();
            }
            isInInvisibleZone = false;
        }

        // ========== TIMER MANAGEMENT ==========
        private void StartInactivityTimer()
        {
            if (!hasActiveStreams || !isExpanded) return;

            inactivityTimer.Stop();
            inactivityTimer.Interval = InactivityDelaySeconds * 1000;
            inactivityTimer.Start();
            Console.WriteLine($"Inactivity timer started ({InactivityDelaySeconds}s)");
        }

        private void StopInactivityTimer()
        {
            inactivityTimer.Stop();
            Console.WriteLine("Inactivity timer stopped");
        }

        private void InactivityTimer_Tick(object sender, EventArgs e)
        {
            inactivityTimer.Stop();

            if (!isOverTitleBar && !isInInvisibleZone && hasActiveStreams && isExpanded)
            {
                Console.WriteLine("Inactivity detected - collapsing");
                isExpanded = false;
                CollapseRequested?.Invoke(this, EventArgs.Empty);
            }
        }

        // ========== PUBLIC METHODS ==========
        public void ForceExpand()
        {
            if (!isExpanded)
            {
                isExpanded = true;
                ExpandRequested?.Invoke(this, EventArgs.Empty);
            }
            StopInactivityTimer();
        }

        // ========== DISPOSE ==========
        public void Dispose()
        {
            if (!isDisposed)
            {
                isDisposed = true;
                Application.RemoveMessageFilter(this);
                inactivityTimer?.Stop();
                inactivityTimer?.Dispose();
            }
        }
    }
}