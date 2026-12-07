using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ErikwnkWFUI.Forms;

namespace WViewer.UI.Forms
{
    // With "Always on top" every dialog has to be on top as well. The library dialogs have their window handle before they
    // get an owner, so Windows does not pass this on and they would open behind the main window.
    public partial class MainForm
    {
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Application.Idle -= RaiseDialogs;
            Application.Idle += RaiseDialogs;
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Application.Idle -= RaiseDialogs;
            base.OnHandleDestroyed(e);
        }

        // Idle also comes inside the loop of a modal dialog; the order of OpenForms keeps a nested dialog above its parent.
        private void RaiseDialogs(object sender, EventArgs e)
        {
            if (!TopMost)
                return;

            foreach (var dialog in Application.OpenForms.Cast<Form>().Where(f => f != this && f.Modal && !f.TopMost).ToList())
                dialog.TopMost = true;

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
