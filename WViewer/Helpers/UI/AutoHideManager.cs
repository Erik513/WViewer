using System;
using System.Drawing;
using System.Windows.Forms;

namespace WViewer.Helpers.UI
{
    public class AutoHideManager : IDisposable
    {
        // ========== EVENTS ==========
        public event EventHandler AnimationCompleted;

        // ========== PROPERTIES ==========
        public int InactivityDelaySeconds { get; set; } = 3;
        public Func<bool> CanCollapseCondition { get; set; } = () => true;
        public Func<bool> CanExpandCondition { get; set; } = () => true;

        // ========== FIELDS ==========
        private readonly Control targetControl;
        private readonly int expandedHeight;
        private readonly int collapsedHeight;
        private Timer inactivityTimer;
        private Timer animationTimer;
        private bool isExpanded = true;
        private bool isEnabled = false;

        // ========== CONSTRUCTOR ==========
        public AutoHideManager(Control control, int expandedH, int collapsedH)
        {
            targetControl = control ?? throw new ArgumentNullException(nameof(control));
            expandedHeight = expandedH;
            collapsedHeight = collapsedH;

            InitializeTimers();
        }

        // ========== PUBLIC METHODS ==========
        public void Enable()
        {
            if (isEnabled) return;
            isEnabled = true;
            StartInactivityTimer();
            Console.WriteLine("AutoHideManager enabled");
        }

        public void Disable()
        {
            if (!isEnabled) return;
            isEnabled = false;
            inactivityTimer?.Stop();
            Expand();
            Console.WriteLine("AutoHideManager disabled");
        }

        public void Expand()
        {
            if (!CanExpandCondition()) return;
            AnimateToHeight(expandedHeight);
        }

        public void Collapse()
        {
            if (!CanCollapseCondition() || !isEnabled) return;
            AnimateToHeight(collapsedHeight);
        }

        public void ResetTimer()
        {
            if (!isEnabled) return;
            StartInactivityTimer();
        }

        // ========== PRIVATE METHODS ==========
        private void StartInactivityTimer()
        {
            inactivityTimer?.Stop();
            if (isEnabled)
            {
                inactivityTimer?.Start();
            }
        }

        private void InitializeTimers()
        {
            inactivityTimer = new Timer { Interval = InactivityDelaySeconds * 1000 };
            inactivityTimer.Tick += (s, e) =>
            {
                if (isEnabled && isExpanded)
                {
                    Collapse();
                }
            };

            animationTimer = new Timer { Interval = 15 };
        }

        private void AnimateToHeight(int targetHeight)
        {
            if (targetControl.Height == targetHeight) return;

            animationTimer?.Stop();

            int startHeight = targetControl.Height;
            int steps = 10;
            int currentStep = 0;
            int stepHeight = (targetHeight - startHeight) / steps;

            // Wichtig: EventHandler jedes Mal neu erstellen
            EventHandler tickHandler = null;
            tickHandler = (s, e) =>
            {
                if (currentStep >= steps)
                {
                    animationTimer.Tick -= tickHandler;
                    animationTimer.Stop();
                    targetControl.Height = targetHeight;
                    isExpanded = (targetHeight == expandedHeight);
                    AnimationCompleted?.Invoke(this, EventArgs.Empty);
                    return;
                }

                targetControl.Height += stepHeight;
                currentStep++;
            };

            animationTimer.Tick += tickHandler;
            animationTimer.Start();
        }

        // ========== IDISPOSABLE ==========
        public void Dispose()
        {
            inactivityTimer?.Dispose();
            animationTimer?.Dispose();
        }
    }
}