using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using WViewer.Data.Interfaces;
using WViewer.UI.Forms;

namespace WViewer
{
    internal sealed class PresetApplicationContext : ApplicationContext
    {
        private readonly IPowerManagementService powerManagementService;
        private int openFormCount;
        private bool sleepAllowed;

        public PresetApplicationContext(IEnumerable<MainForm> forms, IPowerManagementService powerManagementService)
        {
            this.powerManagementService = powerManagementService;

            var formList = (forms ?? Enumerable.Empty<MainForm>()).ToList();
            if (formList.Count > 0)
                this.powerManagementService?.PreventSleep();

            foreach (var form in formList)
            {
                openFormCount++;
                form.FormClosed += OnFormClosed;
                form.Show();
            }

            // Once, after the first (currently only) window is up - not per form, and
            // not before anything is visible to own the update-available dialog.
            if (formList.Count > 0)
            {
                var mainForm = formList[0];
                mainForm.Shown += async (s, e) => await CompositionRoot.CheckForUpdatesAsync(mainForm);
            }

            if (openFormCount == 0)
                ExitThread();
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            if (sender is Form form)
                form.FormClosed -= OnFormClosed;

            openFormCount--;
            if (openFormCount <= 0)
                ExitThread();
        }

        protected override void ExitThreadCore()
        {
            AllowSleepOnce();
            base.ExitThreadCore();
        }

        private void AllowSleepOnce()
        {
            if (sleepAllowed)
                return;

            powerManagementService?.AllowSleep();
            sleepAllowed = true;
        }
    }
}
