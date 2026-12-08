using System;
using System.Text.Json;
using System.Threading.Tasks;
using WViewer.Logic.Services;
using WViewer.UI.Forms;

namespace WViewer.UI.Controls
{
    // On a page with a stream or video the player is put into fullscreen, which in a view fills the view. It is the
    // page's own fullscreen: Esc or the button of the player leads back to the page.
    public partial class StreamControl
    {
        // The page whose player was shown: after the user has left it, it is not forced on them again.
        private string playerShownFor;

        // YouTube's own button, so that its controls come along; elsewhere the player around the video (Twitch ignores a
        // click on its button that no mouse made).
        internal const string ShowPlayerScript = @"(() => {
            if (document.fullscreenElement) return 'done';
            const video = [...document.querySelectorAll('video')].find(v => v.readyState > 0 && v.offsetWidth > 100);
            if (!video) return 'wait';
            const button = document.querySelector('.ytp-fullscreen-button');
            if (button) button.click(); else (video.closest('.video-player') || video.parentElement || video).requestFullscreen();
            // A player that is not ready yet ignores the click: only fullscreen itself ends the attempts.
            return 'wait';
        })()";

        private bool WantsPlayer => (FindForm() as MainForm)?.PlayerFullscreen == true;

        /// <summary>Follows the switch of the window.</summary>
        internal async void ApplyPlayerSetting()
        {
            playerShownFor = null;
            if (WantsPlayer)
            {
                ShowPlayer();
                return;
            }

            try
            {
                if (webView?.CoreWebView2 != null)
                    await webView.CoreWebView2.ExecuteScriptAsync("document.fullscreenElement && document.exitFullscreen()");
            }
            catch (Exception ex)
            {
                Diagnostics.UiLog.LogError("Could not leave the player", ex);
            }
        }

        private async void ShowPlayer()
        {
            if (!WantsPlayer || !TryResolveCurrentPlayer(out _))
                return;

            string page = webView.Source.AbsoluteUri;
            if (WebsiteAddress.SamePage(page, playerShownFor))
                return;

            playerShownFor = page;
            try
            {
                // The player comes some time after the page.
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    if (IsDisposed || !WantsPlayer || playerShownFor != page || webView?.CoreWebView2 == null ||
                        await RunAsUser(webView.CoreWebView2, ShowPlayerScript) == "done")
                        return;

                    await Task.Delay(500);
                }
            }
            catch (Exception ex)
            {
                Diagnostics.UiLog.LogError("Could not show the player", ex);
            }
        }

        // Browsers allow fullscreen only as the answer to something the user did.
        internal static async Task<string> RunAsUser(Microsoft.Web.WebView2.Core.CoreWebView2 browser, string script)
        {
            string reply = await browser.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                JsonSerializer.Serialize(new { expression = script, userGesture = true, returnByValue = true }));
            using (var json = JsonDocument.Parse(reply))
                return json.RootElement.GetProperty("result").TryGetProperty("value", out var value) ? value.ToString() : null;
        }
    }
}
