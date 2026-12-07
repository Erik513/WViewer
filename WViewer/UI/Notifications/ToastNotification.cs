using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ErikwnkWFUI.Forms;

namespace WViewer.UI.Notifications
{
    public static class ToastNotification
    {
        [ThreadStatic] private static bool watching;

        public static void Show(string message, Form owner, ToastIcon icon = ToastIcon.Success)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            // A toast waits for its window to be in front; behind a dialog that would be too late.
            Form active = Form.ActiveForm;
            if (active != null && active != owner && active.Modal)
                owner = active;

            // Also for a toast that is shown later, when its window comes back to the front.
            if (!watching)
            {
                watching = true;
                Application.Idle += (sender, e) => RaiseToasts();
            }

            try
            {
                ToastForm.ShowToast(message, owner, icon: icon,
                    duration: icon == ToastIcon.Error || icon == ToastIcon.Warning ? PopupDuration.Long : PopupDuration.Medium);
                RaiseToasts();
            }
            catch
            {
                // Toasts are helpful feedback, but they must never interrupt core workflows.
            }
        }

        // Notifications lie above everything, also above windows that are "Always on top".
        private static void RaiseToasts()
        {
            foreach (var toast in Application.OpenForms.OfType<ToastForm>().Where(f => f.Visible).ToList())
            {
                const int exStyle = -20, topMostStyle = 0x8, keepPlaceSizeAndFocus = 0x1 | 0x2 | 0x10;
                if ((GetWindowLong(toast.Handle, exStyle) & topMostStyle) == 0)
                    SetWindowPos(toast.Handle, new IntPtr(-1), 0, 0, 0, 0, keepPlaceSizeAndFocus);
            }
        }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, int flags);
    }
}
