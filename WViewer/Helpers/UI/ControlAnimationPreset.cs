using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WViewer.Helpers.UI
{
    public enum UIAnimationProperty
    {
        Height,
        Width,
        Left,
        Top,
        Opacity
    }

    public class ControlAnimationPreset : UIAnimationPreset
    {
        private Timer animationTimer;
        private int currentValue;
        private readonly UIAnimationProperty animationProperty;

        public override bool IsAnimating => animationTimer?.Enabled ?? false;

        public event EventHandler<int> ValueChanged;

        public ControlAnimationPreset(Control control, UIAnimationDirection direction, UIAnimationProperty property)
            : base(control, direction)
        {
            animationProperty = property;
            originalValue = GetCurrentPropertyValue();

            animationTimer = new Timer();
            animationTimer.Interval = 16;
            animationTimer.Tick += AnimationTimer_Tick;
        }

        public override void AnimateTo(int newTargetValue)
        {
            if (IsAnimating)
                Stop();

            targetValue = newTargetValue;
            currentValue = GetCurrentPropertyValue();

            Console.WriteLine($"Starting {animationProperty} animation: {currentValue} -> {targetValue}");

            OnAnimationStarted();
            animationTimer.Start();
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            int step = StepSize;

            if (currentValue < targetValue)
            {
                currentValue = Math.Min(targetValue, currentValue + step);
            }
            else if (currentValue > targetValue)
            {
                currentValue = Math.Max(targetValue, currentValue - step);
            }

            SetPropertyValue(currentValue);
            ValueChanged?.Invoke(this, currentValue);

            if (currentValue == targetValue)
            {
                Stop();
                OnAnimationCompleted();
            }
        }

        private int GetCurrentPropertyValue()
        {
            switch (animationProperty)
            {
                case UIAnimationProperty.Height:
                    return TargetControl.Height;
                case UIAnimationProperty.Width:
                    return TargetControl.Width;
                case UIAnimationProperty.Left:
                    return TargetControl.Left;
                case UIAnimationProperty.Top:
                    return TargetControl.Top;
                case UIAnimationProperty.Opacity:
                    // Für Opacity - hier müsste angepasst werden
                    if (TargetControl is Form form)
                        return (int)(form.Opacity * 100);
                    return 100;
                default:
                    return TargetControl.Height;
            }
        }

        private void SetPropertyValue(int value)
        {
            switch (animationProperty)
            {
                case UIAnimationProperty.Height:
                    TargetControl.Height = value;
                    break;
                case UIAnimationProperty.Width:
                    TargetControl.Width = value;
                    break;
                case UIAnimationProperty.Left:
                    TargetControl.Left = value;
                    break;
                case UIAnimationProperty.Top:
                    TargetControl.Top = value;
                    break;
                case UIAnimationProperty.Opacity:
                    // Für WinForms Controls: Opacity über Form oder spezielles Control
                    if (TargetControl is Form form)
                    {
                        form.Opacity = value / 100.0; // Angenommen Wert 0-100
                    }
                    break;
            }
        }

        public override void Stop()
        {
            animationTimer?.Stop();
        }

        public override void Dispose()
        {
            Stop();
            animationTimer?.Dispose();
            base.Dispose();
        }
    }
}