using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using WViewer.Data;
using WViewer.Data.Repositories;
using WViewer.Diagnostics;

namespace WViewer.UI.Controls
{
    /// <summary>Keeps the add-on of the browser profile, which all views share, in step with the setting.</summary>
    internal static class AdBlocker
    {
        internal const string Name = "uBlock Origin Lite";

        private static readonly SemaphoreSlim oneAtATime = new SemaphoreSlim(1, 1);
        private static bool started;

        internal static AdBlockerPackage Package { get; set; } = new AdBlockerPackage();

        internal static Func<bool> Wanted { get; set; } = () => new ViewSettingsStore().LoadAdBlocker();

        internal static async Task PrepareAsync(CoreWebView2Profile profile)
        {
            await oneAtATime.WaitAsync();
            try
            {
                bool wanted = Wanted();
                bool updated = false;
                if (!started)
                {
                    started = true;
                    updated = Package.ApplyUpdate();
                    if (wanted)
                        UpdateInBackground();
                }

                var installed = (await profile.GetBrowserExtensionsAsync()).FirstOrDefault(item => item.Name == Name);
                if (updated && installed != null)
                {
                    await installed.RemoveAsync();
                    installed = null;
                }

                if (installed == null)
                {
                    if (wanted && Package.IsInstalled)
                        await profile.AddBrowserExtensionAsync(Package.Folder);
                }
                else if (installed.IsEnabled != wanted)
                    await installed.EnableAsync(wanted);
            }
            catch (Exception ex)
            {
                // Without the blocker the pages still work.
                UiLog.LogError("Could not set up the ad blocker", ex);
            }
            finally
            {
                oneAtATime.Release();
            }
        }

        private static async void UpdateInBackground()
        {
            try
            {
                await Task.Run(() => Package.DownloadAsync());
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not update the ad blocker", ex);
            }
        }
    }
}
