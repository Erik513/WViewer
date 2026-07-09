using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using CustomWFUI.Forms;

namespace WViewer.UI.Notifications
{
    public static class ErrorNotification
    {
        // Standard-Nachrichten
        public const string INVALID_URL = "The entered URL is not valid.\n\nPlease enter a valid stream URL (HTTP/HTTPS/RTMP/RTSP).";
        public const string EMPTY_URL = "Please enter a URL.";
        public const string STREAM_LOAD_ERROR = "Could not load the stream.\n\nPlease check the URL and try again.";
        public const string CLIPBOARD_EMPTY = "Clipboard is empty or does not contain text.";

        // Fehler anzeigen
        public static void ShowError(string message, string title = "Error", Control parent = null)
        {
            ShowCustomMessage(message, title, CustomMessageBoxIcon.Error, parent);

            WViewer.UI.Diagnostics.UiLog.WriteLine($"ERROR: {title} - {message}");
        }

        // Warnung anzeigen
        public static void ShowWarning(string message, string title = "Warning", Control parent = null)
        {
            ShowCustomMessage(message, title, CustomMessageBoxIcon.Warning, parent);

            WViewer.UI.Diagnostics.UiLog.WriteLine($"WARNING: {title} - {message}");
        }

        // Info anzeigen
        public static void ShowInfo(string message, string title = "Information", Control parent = null)
        {
            ShowCustomMessage(message, title, CustomMessageBoxIcon.Info, parent);

            WViewer.UI.Diagnostics.UiLog.WriteLine($"INFO: {title} - {message}");
        }

        // Bestätigungsdialog
        public static bool ShowConfirmation(string message, string title = "Confirm", Control parent = null)
        {
            DialogResult result = CustomMessageBox.Show(
                message,
                title,
                CustomMessageBoxButtons.YesNo,
                CustomMessageBoxIcon.Question,
                parent?.FindForm(),
                CustomMessageBoxSize.Medium);

            WViewer.UI.Diagnostics.UiLog.WriteLine($"CONFIRM: {title} - {message} - Result: {result}");
            return result == DialogResult.Yes;
        }

        private static void ShowCustomMessage(
            string message,
            string title,
            CustomMessageBoxIcon icon,
            Control parent)
        {
            CustomMessageBox.Show(
                message,
                title,
                CustomMessageBoxButtons.OK,
                icon,
                parent?.FindForm(),
                CustomMessageBoxSize.Medium);
        }
    }
}
