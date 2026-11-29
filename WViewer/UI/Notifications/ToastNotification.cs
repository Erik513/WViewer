using System;
using System.Windows.Forms;
using ErikwnkWFUI.Forms;

namespace WViewer.UI.Notifications
{
    public static class ToastNotification
    {
        public static void Show(string message, Form owner)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            try
            {
                ToastForm.ShowToast(message, owner);
            }
            catch
            {
                // Toasts are helpful feedback, but they must never interrupt core workflows.
            }
        }
    }
}
