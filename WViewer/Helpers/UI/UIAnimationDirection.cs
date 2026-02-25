using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WViewer.Helpers.UI
{
    public enum UIAnimationDirection
    {
        Up, Down, Left, Right, FadeIn, FadeOut
    }

    public abstract class UIAnimationPreset : IDisposable
    {
        protected int originalValue;
        protected int targetValue;

        public Control TargetControl { get; protected set; }
        public UIAnimationDirection Direction { get; protected set; }
        public int StepSize { get; set; } = 5;
        public int DurationMs { get; set; } = 300; // Optional hinzufügen

        public abstract bool IsAnimating { get; }

        public event EventHandler AnimationStarted;
        public event EventHandler AnimationCompleted;

        // KORREKTER Konstruktor - mit nameof() !
        public UIAnimationPreset(Control control, UIAnimationDirection direction)
        {
            TargetControl = control ?? throw new ArgumentNullException(nameof(control)); // HIER ÄNDERN
            Direction = direction;
        }

        public abstract void AnimateTo(int targetValue);
        public abstract void Stop();

        protected virtual void OnAnimationStarted()
        {
            AnimationStarted?.Invoke(this, EventArgs.Empty);
        }

        protected virtual void OnAnimationCompleted()
        {
            AnimationCompleted?.Invoke(this, EventArgs.Empty);
        }

        public virtual void Dispose() { }
    }
}
