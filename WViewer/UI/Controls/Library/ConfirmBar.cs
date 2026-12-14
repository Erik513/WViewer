using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;

namespace WViewer.UI.Controls
{
    /// <summary>A question on the page itself instead of a window: shown on demand, with a button for the answer and one to cancel.</summary>
    internal sealed class ConfirmBar : TableLayoutPanel
    {
        private readonly Label question;
        private Action confirmed;

        internal ConfirmBar()
        {
            LibraryControls.Setup(this, 100f);
            Visible = false;
            Margin = new Padding(0, 0, 0, 12);
            Padding = new Padding(10, 6, 6, 6);
            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundDarkElevated);

            question = LibraryControls.CreateText(string.Empty);
            question.UseMnemonic = false;
            var yes = LibraryControls.TextButton(Loc.S("Delete"), () => Answer(true), primary: true);
            var no = LibraryControls.TextButton(Loc.S("Cancel"), () => Answer(false));
            var row = LibraryControls.CreateRow(new Control[] { question }, new[] { 100f }, yes, no);
            row.Margin = Padding.Empty;
            Controls.Add(row);
        }

        internal void Ask(string text, Action onConfirmed)
        {
            question.Text = text;
            confirmed = onConfirmed;
            Visible = true;
        }

        private void Answer(bool yes)
        {
            var action = confirmed;
            confirmed = null;
            Visible = false;
            if (yes)
                action?.Invoke();
        }
    }
}
