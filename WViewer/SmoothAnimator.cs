using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;


namespace WViewer
{
    public class SmoothAnimator
    {
        private Timer animationTimer;
        private int currentValue;
        private int targetValue;
        public int TargetValue { get; private set; }
        private int stepSize;
        private Action<int> onValueChanged;
        private Action onAnimationComplete;

        public bool IsAnimating { get; private set; }

        public SmoothAnimator(int initialValue, int stepSize, Action<int> valueChangedCallback)
        {
            currentValue = initialValue;
            this.stepSize = Math.Max(1, stepSize);
            onValueChanged = valueChangedCallback;

            animationTimer = new Timer { Interval = 16 }; // ~60 FPS
            animationTimer.Tick += AnimationTimer_Tick;
        }

        public void AnimateTo(int newTargetValue, Action completeCallback = null)
        {
            if (newTargetValue == currentValue)
                return;

            TargetValue = newTargetValue; // <-- WICHTIG: Speichern
            onAnimationComplete = completeCallback;

            if (!IsAnimating)
            {
                IsAnimating = true;
                animationTimer.Start();
            }
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            if (currentValue < targetValue)
            {
                // Nach oben animieren
                currentValue = Math.Min(targetValue, currentValue + stepSize);
            }
            else if (currentValue > targetValue)
            {
                // Nach unten animieren
                currentValue = Math.Max(targetValue, currentValue - stepSize);
            }

            // Wertänderung melden
            onValueChanged?.Invoke(currentValue);

            // Animation beenden wenn Ziel erreicht
            if (currentValue == targetValue)
            {
                StopAnimation();
                onAnimationComplete?.Invoke();
            }
        }

        public void StopAnimation()
        {
            IsAnimating = false;
            animationTimer.Stop();
        }

        public void Dispose()
        {
            StopAnimation();
            animationTimer?.Dispose();
        }
    }
}
