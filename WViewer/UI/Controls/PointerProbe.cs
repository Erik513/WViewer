using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Asks Windows where the pointer is. A WebView2 is a window of another process: it reports no mouse or drag
    /// events to WinForms, so the overlay of a cell has to look instead of listen.
    /// </summary>
    internal static class PointerProbe
    {
        /// <summary>True when the window under the point is <paramref name="control"/> or inside it (not covered).</summary>
        internal static bool IsOver(Control control, Point screen)
        {
            if (control == null || !control.IsHandleCreated || !control.Visible)
                return false;

            IntPtr window = WindowFromPoint(screen);
            return window != IntPtr.Zero && (window == control.Handle || IsChild(control.Handle, window));
        }

        /// <summary>True when the window under the point belongs to this program (a dialog, a menu).</summary>
        internal static bool IsOverOwnProcess(Point screen)
        {
            IntPtr window = WindowFromPoint(screen);
            if (window == IntPtr.Zero)
                return false;

            GetWindowThreadProcessId(window, out int process);
            return process == Environment.ProcessId;
        }

        /// <summary>True while a menu of this program is open, also the edit menu of a text field of the library.</summary>
        internal static bool IsMenuOpen()
        {
            bool open = false;
            EnumThreadWindows(GetCurrentThreadId(), (window, data) =>
            {
                open = Control.FromHandle(window) is ToolStripDropDown menu && menu.Visible;
                return !open;
            }, IntPtr.Zero);
            return open;
        }

        private delegate bool WindowVisitor(IntPtr window, IntPtr data);

        [DllImport("user32.dll")]
        private static extern bool EnumThreadWindows(int thread, WindowVisitor visitor, IntPtr data);

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentThreadId();

        internal static bool IsPrimaryButtonDown()
        {
            const int swapButtons = 23, leftButton = 1, rightButton = 2;
            int key = GetSystemMetrics(swapButtons) != 0 ? rightButton : leftButton;
            return (GetAsyncKeyState(key) & 0x8000) != 0;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        private static extern int GetWindowThreadProcessId(IntPtr window, out int process);

        [DllImport("user32.dll")]
        private static extern bool IsChild(IntPtr parent, IntPtr child);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);
    }
}
