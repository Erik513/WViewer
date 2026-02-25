using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;

namespace WViewer.Helpers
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
            if (parent != null && parent.IsHandleCreated)
            {
                MessageBox.Show(parent, message, title,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                MessageBox.Show(message, title,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            Console.WriteLine($"ERROR: {title} - {message}");
        }

        // Warnung anzeigen
        public static void ShowWarning(string message, string title = "Warning", Control parent = null)
        {
            if (parent != null && parent.IsHandleCreated)
            {
                MessageBox.Show(parent, message, title,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                MessageBox.Show(message, title,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            Console.WriteLine($"WARNING: {title} - {message}");
        }

        // Info anzeigen
        public static void ShowInfo(string message, string title = "Information", Control parent = null)
        {
            if (parent != null && parent.IsHandleCreated)
            {
                MessageBox.Show(parent, message, title,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(message, title,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            Console.WriteLine($"INFO: {title} - {message}");
        }

        // Bestätigungsdialog
        public static bool ShowConfirmation(string message, string title = "Confirm", Control parent = null)
        {
            DialogResult result;

            if (parent != null && parent.IsHandleCreated)
            {
                result = MessageBox.Show(parent, message, title,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            }
            else
            {
                result = MessageBox.Show(message, title,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            }

            Console.WriteLine($"CONFIRM: {title} - {message} - Result: {result}");
            return result == DialogResult.Yes;
        }
    }
}
