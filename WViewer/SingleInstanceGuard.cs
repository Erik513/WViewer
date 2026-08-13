using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using WViewer.Diagnostics;

namespace WViewer
{
    /// <summary>
    /// Ensures only one WViewer instance runs per user session. A second launch focuses the
    /// already-running instance's window instead of starting a new one.
    /// </summary>
    internal static class SingleInstanceGuard
    {
        private const string MutexName = "WViewer-SingleInstance-D59BE684-4AEF-4C5E-93DE-3DD1D1543146";
        private const int SW_RESTORE = 9;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        /// <summary>
        /// Tries to become the sole running instance. Returns false (and focuses the existing
        /// instance's window, best-effort) if one is already running.
        /// </summary>
        public static bool TryAcquire(out Mutex instanceMutex)
        {
            instanceMutex = new Mutex(true, MutexName, out bool createdNew);

            if (createdNew)
                return true;

            instanceMutex.Dispose();
            instanceMutex = null;

            BringExistingInstanceToFront();
            return false;
        }

        private static void BringExistingInstanceToFront()
        {
            try
            {
                var current = Process.GetCurrentProcess();
                var existing = Process.GetProcessesByName(current.ProcessName)
                    .FirstOrDefault(p => p.Id != current.Id);

                IntPtr handle = existing?.MainWindowHandle ?? IntPtr.Zero;
                if (handle == IntPtr.Zero)
                    return;

                ShowWindow(handle, SW_RESTORE);
                SetForegroundWindow(handle);
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not bring the already-running WViewer instance to front", ex);
            }
        }
    }
}
