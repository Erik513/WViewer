using System;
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

            // A toast waits for its window to be in front; behind a dialog that would be too late.
            Form active = Form.ActiveForm;
            if (active != null && active != owner && active.Modal)
                owner = active;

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
