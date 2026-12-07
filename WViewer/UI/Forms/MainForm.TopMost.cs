using System;
using System.Linq;
using System.Windows.Forms;

namespace WViewer.UI.Forms
{
    // With "Always on top" every dialog has to be on top as well. The library dialogs have their window handle before they
    // get an owner, so Windows does not pass this on and they would open behind the main window.
    public partial class MainForm
    {
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Application.Idle -= RaiseDialogs;
            Application.Idle += RaiseDialogs;
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Application.Idle -= RaiseDialogs;
            base.OnHandleDestroyed(e);
        }

        // Idle also comes inside the loop of a modal dialog; the order of OpenForms keeps a nested dialog above its parent.
        private void RaiseDialogs(object sender, EventArgs e)
        {
            if (!TopMost)
                return;

            foreach (var dialog in Application.OpenForms.Cast<Form>().Where(f => f != this && f.Modal && !f.TopMost).ToList())
                dialog.TopMost = true;
        }
    }
}
