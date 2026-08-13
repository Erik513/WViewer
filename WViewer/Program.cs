using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Diagnostics;

namespace WViewer
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        ///
        [STAThread]
        static void Main()
        {
            if (!SingleInstanceGuard.TryAcquire(out Mutex instanceMutex))
                return;

            try
            {
                AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
                {
                    UiLog.LogError("Unhandled AppDomain exception", e.ExceptionObject as Exception);
                    CompositionRoot.PowerManagementService.AllowSleep();
                };
                Application.ThreadException += (sender, e) =>
                {
                    UiLog.LogError("Unhandled UI thread exception", e.Exception);
                    CompositionRoot.PowerManagementService.AllowSleep();
                };

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(CompositionRoot.CreateApplicationContext());
            }
            finally
            {
                instanceMutex.ReleaseMutex();
                instanceMutex.Dispose();
            }
        }
    }
}
