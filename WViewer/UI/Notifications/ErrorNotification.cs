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

        private static void ShowCustomMessage(
            string message,
            string title,
            MessageBoxIcon icon,
            Control parent)
        {
            MessageBox.Show(
                message,
                title,
                MessageBoxButtons.OK,
                icon,
                parent?.FindForm(),
                size: FormSize.Medium);
        }
    }
}
