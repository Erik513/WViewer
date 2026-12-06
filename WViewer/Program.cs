using System;
using System.Collections.Generic;
using System.Linq;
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
            // Theme, accent color and language of the last run (dark and English on the first start); every
            // later change in the appearance window is kept by the library. Before the first window and
            // before the "already running" notice, so both already use them.
            ErikwnkWFUI.UIStyles.RememberAppearance();
            Appearance.UseBlackAndWhiteAccent();

            if (!SingleInstanceGuard.TryAcquire(out ErikwnkCore.SingleInstanceGuard guard))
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
                guard.Dispose();
            }
        }
    }
}
