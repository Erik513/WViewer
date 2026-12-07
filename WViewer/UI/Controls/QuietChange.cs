using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WViewer.UI.Controls
{
    /// <summary>Changes of several controls inside a container appear at once instead of one after the other.</summary>
    internal static class QuietChange
    {
        private const int SetRedraw = 0x000B;

        internal static void Run(Control container, Action change)
        {
            bool drawn = container.IsHandleCreated && container.Visible;
            if (drawn)
                SendMessage(container.Handle, SetRedraw, IntPtr.Zero, IntPtr.Zero);
            container.SuspendLayout();
            try
            {
                change();
            }
            finally
            {
                container.ResumeLayout(true);
                if (drawn)
                {
                    SendMessage(container.Handle, SetRedraw, new IntPtr(1), IntPtr.Zero);
                    container.Parent?.Invalidate(true);
                }
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
