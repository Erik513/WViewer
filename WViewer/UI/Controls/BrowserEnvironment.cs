using System;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WViewer.UI.Controls
{
    internal static class BrowserEnvironment
    {
        private static Task<CoreWebView2Environment> environment;

        internal static async Task InitializeAsync(WebView2 browser)
        {
            if (environment == null || environment.IsFaulted || environment.IsCanceled)
            {
                environment = CoreWebView2Environment.CreateAsync(options: new CoreWebView2EnvironmentOptions
                {
                    AreBrowserExtensionsEnabled = true
                });
            }

            var sharedEnvironment = await environment;
            if (browser.IsDisposed || browser.Disposing)
                throw new ObjectDisposedException(nameof(browser));

            await browser.EnsureCoreWebView2Async(sharedEnvironment);
        }
    }
}
