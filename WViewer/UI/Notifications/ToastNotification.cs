using System.Windows.Forms;
using ErikwnkWFUI.Forms;

namespace WViewer.UI.Notifications
{
    public static class ToastNotification
    {
        public static void Show(string message, Form owner, ToastIcon icon = ToastIcon.Success)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            try
            {
                ToastForm.ShowToast(message, owner, icon: icon,
                    duration: icon == ToastIcon.Error || icon == ToastIcon.Warning ? PopupDuration.Long : PopupDuration.Medium);
            }
            catch
            {
                // Toasts are helpful feedback, but they must never interrupt core workflows.
            }
        }
    }
}
