using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WViewer.UI.Forms
{
    // Whether the maximized app window leaves the taskbar visible (the library's way, and the default) or covers it.
    public partial class MainForm
    {
        private const int WmGetMinMaxInfo = 0x0024;

        private bool maximizeCoversTaskbar;

        private void SetMaximizeCoversTaskbar(bool covers)
        {
            ApplyMaximizeCoversTaskbar(covers);
            if (isPresetLoaded)
                RememberWindow();
            else
                viewSettings.SaveMaximizeCoversTaskbar(covers);
        }

        private void ApplyMaximizeCoversTaskbar(bool covers)
        {
            maximizeCoversTaskbar = covers;

            // Windows asks for the size only while maximizing: a window that is maximized already does it once more.
            if (WindowState == FormWindowState.Maximized && !FullScreen)
            {
                WindowState = FormWindowState.Normal;
                WindowState = FormWindowState.Maximized;
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg != WmGetMinMaxInfo || !maximizeCoversTaskbar)
                return;

            // MINMAXINFO is five points: reserved, maximized size, maximized position, smallest and largest tracking size.
            Size screen = (IsHandleCreated ? Screen.FromHandle(Handle) : Screen.PrimaryScreen).Bounds.Size;
            Marshal.WriteInt32(m.LParam, 8, screen.Width);
            Marshal.WriteInt32(m.LParam, 12, screen.Height);
            Marshal.WriteInt32(m.LParam, 16, 0);
            Marshal.WriteInt32(m.LParam, 20, 0);
        }
    }
}
