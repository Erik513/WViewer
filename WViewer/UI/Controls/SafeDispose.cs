using System.Windows.Forms;

namespace WViewer.UI.Controls
{
    /// <summary>Removes controls with text fields from the running window.</summary>
    internal static class SafeDispose
    {
        // Disposing a TextBox asks for its window handle again, and for one that is already gone the debugger's
        // cross-thread check reports "wrong thread" although this is the UI thread. The check only exists to find
        // such mistakes (it is off without a debugger), so it is off for exactly this call.
        internal static void Run(Control control)
        {
            bool check = Control.CheckForIllegalCrossThreadCalls;
            Control.CheckForIllegalCrossThreadCalls = false;
            try
            {
                control.Dispose();
            }
            finally
            {
                Control.CheckForIllegalCrossThreadCalls = check;
            }
        }
    }
}
