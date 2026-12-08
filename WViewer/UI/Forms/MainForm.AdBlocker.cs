using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using WViewer.Diagnostics;
using WViewer.Localization;
using WViewer.UI.Controls;
using WViewer.UI.Notifications;

namespace WViewer.UI.Forms
{
    // Ad blocking is one setting of all windows: the add-on belongs to the browser profile that all views share.
    public partial class MainForm
    {
        private async void SetAdBlocker(bool block)
        {
            if (block && !AdBlocker.Package.IsInstalled)
            {
                if (!ErrorNotification.ShowConfirmation(
                    Loc.S("WViewer downloads the free add-on uBlock Origin Lite (about 9 MB, GPL-3.0) from its page on GitHub and keeps it up to date. Continue?"),
                    Loc.S("Block ads"), this))
                {
                    settingsSidebar.SetAdBlocker(false);
                    return;
                }

                ToastNotification.Show(Loc.S("Loading the ad blocker..."), this);
                settingsSidebar.SetAdBlockerBusy(true);
                try
                {
                    await Task.Run(() => AdBlocker.Package.DownloadAsync());
                }
                catch (Exception ex)
                {
                    UiLog.LogError("Could not download the ad blocker", ex);
                    if (IsDisposed)
                        return;
                    settingsSidebar.SetAdBlocker(false);
                    ErrorNotification.ShowError(Loc.S("The ad blocker could not be downloaded."), Loc.S("Block ads"), this);
                    return;
                }
                finally
                {
                    if (!IsDisposed)
                        settingsSidebar.SetAdBlockerBusy(false);
                }
            }

            viewSettings.SaveAdBlocker(block);
            await ReloadWithAdBlockerAsync();
        }

        private List<StreamPanel> AllCells() =>
            OtherWindows().Concat(new[] { this }).SelectMany(window => window.Cells()).ToList();

        // The browser profile can only be reached through a view that shows a page.
        private static CoreWebView2Profile ProfileOf(IEnumerable<StreamPanel> cells) =>
            cells.Select(cell => cell.StreamControl?.Profile).FirstOrDefault(item => item != null);

        private async void ShowAddOns()
        {
            var profile = ProfileOf(AllCells());
            if (profile == null)
            {
                ToastNotification.Show(Loc.S("Open a website first, then the add-ons can be managed."), this);
                return;
            }

            try
            {
                await BrowserAddOnsDialog.ShowAsync(this, profile);
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not manage browser add-ons", ex);
            }
        }

        // Pages that are open keep what they have loaded: they are loaded again.
        private async Task ReloadWithAdBlockerAsync()
        {
            var cells = AllCells();
            var profile = ProfileOf(cells);
            // Without any page yet the first one sets it up.
            if (profile == null)
                return;

            await AdBlocker.PrepareAsync(profile);
            // The add-on needs a moment before it blocks.
            await Task.Delay(2000);
            foreach (var cell in cells.Where(cell => !cell.IsDisposed))
                cell.StreamControl?.RefreshStream();
        }
    }
}
