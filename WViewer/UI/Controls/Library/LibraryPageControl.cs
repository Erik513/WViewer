using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI.Forms;
using WViewer.UI.Notifications;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// One page of the library: a table that is built once and then only filled with what is stored. Only another
    /// language builds it anew.
    /// </summary>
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

        private string builtFor;

        /// <summary>Shows what is stored now.</summary>
        internal void Reload() => Quietly(() =>
        {
            string language = Localization.Loc.S("Delete preset");
            if (builtFor != language)
            {
                Empty();
                Build();
                builtFor = language;
            }

            Fill();
        });

        // Changes of several controls appear at once.
        protected void Quietly(Action change)
        {
            bool drawn = IsHandleCreated && Visible;
            if (drawn)
                SendMessage(Handle, SetRedraw, IntPtr.Zero, IntPtr.Zero);
            SuspendLayout();
            try
            {
                change();
            }
            finally
            {
                ResumeLayout(true);
                if (drawn)
                {
                    SendMessage(Handle, SetRedraw, new IntPtr(1), IntPtr.Zero);
                    Parent?.Invalidate(true);
                }
            }
        }

        private const int SetRedraw = 0x000B;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        protected virtual void Empty()
        {
            builtFor = null;
            Pending.Clear();
            LibraryControls.Clear(this);
        }

        protected abstract void Build();

        protected abstract void Fill();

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
