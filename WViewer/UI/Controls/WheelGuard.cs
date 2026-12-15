using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Turning the mouse wheel over a closed list must not choose another entry: with the list of presets that would
    /// switch the preset (and ask to save) on a scroll across the settings. An open list scrolls as usual; over a closed one
    /// the wheel goes on to the panel behind it, so that the settings still scroll.
    /// </summary>
    internal static class WheelGuard
    {
        private const int WM_MOUSEWHEEL = 0x020A;

        private static Filter installed;

        /// <summary>Once for the whole program.</summary>
        internal static void Install()
        {
            if (installed != null)
                return;

            installed = new Filter();
            Application.AddMessageFilter(installed);
        }

        /// <summary>What the message loop does with a message: true when it was taken. For tests, which send none.</summary>
        internal static bool PreFilter(ref Message m) => new Filter().PreFilterMessage(ref m);

        private sealed class Filter : IMessageFilter
        {
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_MOUSEWHEEL)
                    return false;

                var combo = ComboBoxOf(m.HWnd);
                if (combo == null || combo.DroppedDown)
                    return false;

                // The panel that holds the list scrolls instead (nothing happens when it has nothing to scroll).
                Control parent = combo.Parent;
                if (parent != null && parent.IsHandleCreated)
                    SendMessage(parent.Handle, m.Msg, m.WParam, m.LParam);
                return true;
            }

            // The window of the wheel is the list or, for a list that can be typed in, the box inside it.
            private static ComboBox ComboBoxOf(IntPtr handle)
            {
                for (Control control = Control.FromChildHandle(handle); control != null; control = control.Parent)
                {
                    if (control is ComboBox combo)
                        return combo;
                }

                return null;
            }

            [DllImport("user32.dll")]
            private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        }
    }
}
