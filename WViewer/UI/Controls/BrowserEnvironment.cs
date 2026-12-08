using WViewer.Localization;
using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using WViewer.Diagnostics;
using WViewer.UI.Notifications;

namespace WViewer.UI.Controls
{
    internal static class BrowserEnvironment
    {
        private const string RuntimeDownloadUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

        // Browser profile (cookies, logins, add-ons) belongs in the user's local app data, not next to
        // the exe: WebView2's default folder breaks when the app is installed somewhere read-only
        // (e.g. Program Files) and would be lost whenever the exe is replaced by an update.
        internal static readonly string UserDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WViewer",
            "WebView2");

        private static Task<CoreWebView2Environment> environment;
        private static bool runtimeMissingReported;

        internal static async Task InitializeAsync(WebView2 browser)
        {
            if (environment == null || environment.IsFaulted || environment.IsCanceled)
            {
                environment = CreateEnvironmentAsync();
            }

            var sharedEnvironment = await environment;
            if (browser.IsDisposed || browser.Disposing)
                throw new ObjectDisposedException(nameof(browser));

            await browser.EnsureCoreWebView2Async(sharedEnvironment);
            // Before the first page, so that it is blocked from the start.
            await AdBlocker.PrepareAsync(browser.CoreWebView2.Profile);
        }

        private static async Task<CoreWebView2Environment> CreateEnvironmentAsync()
        {
            try
            {
                Directory.CreateDirectory(UserDataFolder);
                return await CoreWebView2Environment.CreateAsync(
                    browserExecutableFolder: null,
                    userDataFolder: UserDataFolder,
                    options: new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = true });
            }
            catch (WebView2RuntimeNotFoundException ex)
            {
                UiLog.LogError("WebView2 runtime not found", ex);
                ReportMissingRuntimeOnce();
                throw;
            }
        }

        private static void ReportMissingRuntimeOnce()
        {
            if (runtimeMissingReported)
                return;

            runtimeMissingReported = true;
            ErrorNotification.ShowError(
                Loc.S("WViewer needs the Microsoft Edge WebView2 Runtime to show websites, but it is not installed.") + "\n\n" +
                Loc.S("Download it from:") + "\n" + RuntimeDownloadUrl + "\n\n" + Loc.S("Then restart WViewer."),
                Loc.S("WebView2 Runtime missing"));
        }
    }
}
