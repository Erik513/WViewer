using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI.Forms;
using WViewer.UI.Notifications;

namespace WViewer.UI.Controls
{
    /// <summary>One page of the library: a table that is built anew from what is stored.</summary>
    internal abstract class LibraryPageControl : TableLayoutPanel
    {
        protected LibraryPageControl()
        {
            LibraryControls.Setup(this, 100f);
        }

        // What the shown fields still have to save when the page goes away without them losing the focus.
        protected List<Action> Pending { get; } = new List<Action>();

        internal void Commit()
        {
            foreach (var action in Pending.ToList())
                action();
        }

        internal void Rebuild()
        {
            Pending.Clear();
            SuspendLayout();
            LibraryControls.Clear(this);
            Build();
            ResumeLayout(true);
        }

        internal virtual void Empty()
        {
            Pending.Clear();
            LibraryControls.Clear(this);
        }

        protected abstract void Build();

        // Rebuilding disposes the control whose event is running: finish the event first.
        protected void Later(Action action)
        {
            if (IsHandleCreated)
                BeginInvoke(action);
            else
                action();
        }

        protected void Fail(string problem)
        {
            if (problem != null)
                ToastNotification.Show(problem, FindForm(), ToastIcon.Warning);
        }

        protected void Done(string message) => ToastNotification.Show(message, FindForm());
    }
}
