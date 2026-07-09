using System.Diagnostics;

namespace WViewer.UI.Diagnostics
{
    internal static class UiLog
    {
        [Conditional("TRACE_UI")]
        public static void WriteLine(string message)
        {
            Debug.WriteLine(message);
        }
    }
}
