using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using WViewer.Data.Interfaces;
using WViewer.Logic.Models;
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
                Watch(form);
            }

            if (formList.Count > 0)
            {
                var mainForm = formList[0];
                mainForm.Shown += async (s, e) => await CompositionRoot.CheckForUpdatesAsync(mainForm);
            }

            foreach (var form in formList)
                ShowWindow(form);

            if (openFormCount == 0)
                ExitThread();
        }

        private void Watch(MainForm form)
        {
            form.WebsiteWindowRequested += ShowWindow;
            form.PresetWindowRequested += ShowPresetWindow;
        }

        private void ShowPresetWindow(MainForm source, StreamPreset preset)
        {
            var form = CompositionRoot.CreateMainForm(preset);
            Watch(form);
            // The remembered position is the one of the first window: a further one opens a bit beside its source.
            form.RememberBoundsKey = null;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new System.Drawing.Point(source.Left + 32, source.Top + 32);
            form.TopMost = source.TopMost;
            ShowWindow(form);
        }

        private void ShowWindow(Form form)
        {
            openFormCount++;
            form.FormClosed += OnFormClosed;
            form.Show();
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
