using System;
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
        // Standard-Nachrichten
        public const string INVALID_URL = "The entered URL is not valid.\n\nPlease enter a valid stream URL (HTTP/HTTPS/RTMP/RTSP).";
        public const string EMPTY_URL = "Please enter a URL.";
        public const string STREAM_LOAD_ERROR = "Could not load the stream.\n\nPlease check the URL and try again.";
        public const string CLIPBOARD_EMPTY = "Clipboard is empty or does not contain text.";

        // Fehler anzeigen
        public static void ShowError(string message, string title = "Error", Control parent = null)
        {
            ShowCustomMessage(message, title, MessageBoxIcon.Error, parent);

            WViewer.Diagnostics.UiLog.WriteLine($"ERROR: {title} - {message}");
        }

        // Warnung anzeigen
        public static void ShowWarning(string message, string title = "Warning", Control parent = null)
        {
            ShowCustomMessage(message, title, MessageBoxIcon.Warning, parent);

            WViewer.Diagnostics.UiLog.WriteLine($"WARNING: {title} - {message}");
        }

        // Info anzeigen
        public static void ShowInfo(string message, string title = "Information", Control parent = null)
        {
            ShowCustomMessage(message, title, MessageBoxIcon.Info, parent);

            WViewer.Diagnostics.UiLog.WriteLine($"INFO: {title} - {message}");
        }

        // Bestätigungsdialog
        public static bool ShowConfirmation(string message, string title = "Confirm", Control parent = null)
        {
            DialogResult result = MessageBox.Show(
                message,
                title,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                parent?.FindForm(),
                MessageBoxSize.Medium);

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
                MessageBoxSize.Medium);
        }
    }
}
