using System;
using WViewer.Localization;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using ErikwnkWFUI.Forms;
using MessageBox = ErikwnkWFUI.Forms.MessageBox;
using MessageBoxButtons = ErikwnkWFUI.Forms.MessageBoxButtons;
using MessageBoxIcon = ErikwnkWFUI.Forms.MessageBoxIcon;

namespace WViewer.UI.Notifications
{
    public static class ErrorNotification
    {
        // Fehler anzeigen
        public static void ShowError(string message, string title = null, Control parent = null)
        {
            title = title ?? Loc.S("Error");
            ShowCustomMessage(message, title, MessageBoxIcon.Error, parent);

            WViewer.Diagnostics.UiLog.WriteLine($"ERROR: {title} - {message}");
        }

        // Warnung anzeigen
        public static void ShowWarning(string message, string title = null, Control parent = null)
        {
            title = title ?? Loc.S("Warning");
            ShowCustomMessage(message, title, MessageBoxIcon.Warning, parent);

            WViewer.Diagnostics.UiLog.WriteLine($"WARNING: {title} - {message}");
        }

        // Info anzeigen
        public static void ShowInfo(string message, string title = null, Control parent = null)
        {
            title = title ?? Loc.S("Information");
            ShowCustomMessage(message, title, MessageBoxIcon.Info, parent);

            WViewer.Diagnostics.UiLog.WriteLine($"INFO: {title} - {message}");
        }

        /// <summary>True to save and close, false to close without saving, null to stay.</summary>
        public static bool? AskToSave(string message, Control parent)
        {
            DialogResult result = MessageBox.Show(message, "WViewer", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question,
                parent?.FindForm(), size: FormSize.Medium,
                buttonTexts: new[] { Loc.S("Save and close"), Loc.S("Close without saving"), Loc.S("Cancel") });
            WViewer.Diagnostics.UiLog.WriteLine($"CONFIRM: {message} - Result: {result}");
            return result == DialogResult.Yes ? true : result == DialogResult.No ? false : (bool?)null;
        }

        // Bestätigungsdialog
        public static bool ShowConfirmation(string message, string title = null, Control parent = null)
        {
            title = title ?? Loc.S("Confirm");
            DialogResult result = MessageBox.Show(
                message,
                title,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                parent?.FindForm(),
                size: FormSize.Medium);

            WViewer.Diagnostics.UiLog.WriteLine($"CONFIRM: {title} - {message} - Result: {result}");
            return result == DialogResult.Yes;
        }

        // A toast over the window it concerns; without any window yet only a message box can be seen.
        private static void ShowCustomMessage(
            string message,
            string title,
            MessageBoxIcon icon,
            Control parent)
        {
            Form owner = parent?.FindForm() ?? (Application.OpenForms.Count > 0 ? Application.OpenForms[0] : null);
            if (owner == null || !owner.Visible)
            {
                MessageBox.Show(message, title, MessageBoxButtons.OK, icon, owner, size: FormSize.Medium);
                return;
            }

            ToastNotification.Show(message, owner,
                icon == MessageBoxIcon.Error ? ToastIcon.Error : icon == MessageBoxIcon.Warning ? ToastIcon.Warning : ToastIcon.Info);
        }
    }
}
