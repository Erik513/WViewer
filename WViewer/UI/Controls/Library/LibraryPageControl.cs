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

        /// <summary>The page wants an editor shown in its place, with this title.</summary>
        internal event Action<Control, string> EditorRequested;
        internal event Action EditorClosed;

        protected void OpenEditor(Control editor, string title) => EditorRequested?.Invoke(editor, title);

        protected void CloseEditor() => EditorClosed?.Invoke();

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

        protected void Quietly(Action change) => QuietChange.Run(this, change);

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
