using System;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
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

        // Is there a player that plays? "done": the page is in fullscreen, "wait": not yet, "ready": the player can go.
        // A video that has no picture yet (a page that asks first whether to show mature content) is not one.
        internal const string PlayerStateScript = @"(() => {
            if (document.fullscreenElement) return 'done';
            const video = [...document.querySelectorAll('video')].find(v => v.videoWidth > 0 && v.offsetWidth > 100);
            return video ? 'ready' : 'wait';
        })()";

        // The own button of the player, so that the page knows about it and lays the player out for fullscreen (YouTube,
        // Twitch). Elsewhere the player around the video.
        internal const string ShowPlayerScript = @"(() => {
            const video = [...document.querySelectorAll('video')].find(v => v.videoWidth > 0 && v.offsetWidth > 100);
            if (!video) return 'wait';
            const button = document.querySelector('.ytp-fullscreen-button, [data-a-target=""player-fullscreen-button""]');
            if (button) button.click(); else (video.closest('.video-player') || video.parentElement || video).requestFullscreen();
            return 'wait';
        })()";

        // A page left from fullscreen is shown for a moment in its normal layout before the next player fills the view again: that
        // stretch is covered, until the player is there. A page that brings no player (an age check, a channel that is offline)
        // must not stay hidden: the cover goes when there is no video after NoVideoAttempts, and at the latest after PlayerCoverMs.
        private const int NoVideoAttempts = 6;
        private const int PlayerCoverMs = 5000;
        private System.Windows.Forms.Panel playerCover;
        private int playerCoverVersion;
        private Microsoft.Web.WebView2.Core.CoreWebView2 coverWatching;

        private void CoverForPlayer()
        {
            // A window that is not the active one gets no fullscreen from the browser: there is nothing to wait for.
            if (!WantsPlayer || webView?.CoreWebView2 == null || !webView.CoreWebView2.ContainsFullScreenElement
                || FindForm() != Form.ActiveForm)
                return;

            // The cover goes as soon as the page is in fullscreen again.
            if (coverWatching != webView.CoreWebView2)
            {
                coverWatching = webView.CoreWebView2;
                coverWatching.ContainsFullScreenElementChanged += (sender, args) =>
                {
                    if (coverWatching != null && coverWatching.ContainsFullScreenElement && playerCover != null)
                        UncoverPlayer();
                };
            }

            if (playerCover == null || playerCover.IsDisposed)
            {
                playerCover = new System.Windows.Forms.Panel { BackColor = System.Drawing.Color.Black, Dock = DockStyle.Fill };
                Controls.Add(playerCover);
            }

            playerCover.BringToFront();
            CoverTimeout(++playerCoverVersion);
        }

        private async void CoverTimeout(int version)
        {
            await Task.Delay(PlayerCoverMs);
            if (version == playerCoverVersion)
                UncoverPlayer();
        }

        private void UncoverPlayer()
        {
            playerCoverVersion++;
            if (playerCover != null && !playerCover.IsDisposed)
                playerCover.Dispose();
            playerCover = null;
        }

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
            {
                UncoverPlayer();
                return;
            }

            string page = webView.Source.AbsoluteUri;
            if (WebsiteAddress.SamePage(page, playerShownFor))
                return;

            playerShownFor = page;
            try
            {
                // The player comes some time after the page.
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    if (IsDisposed || !WantsPlayer || playerShownFor != page || webView?.CoreWebView2 == null)
                        return;

                    string state = await RunAsUser(webView.CoreWebView2, PlayerStateScript);
                    if (state == "done")
                    {
                        UncoverPlayer();
                        return;
                    }

                    if (state == "wait" && attempt >= NoVideoAttempts)
                        UncoverPlayer();

                    if (state == "ready")
                        await GoFullscreenWithFocus();

                    await Task.Delay(500);
                }

                UncoverPlayer();
            }
            catch (Exception ex)
            {
                UncoverPlayer();
                Diagnostics.UiLog.LogError("Could not show the player", ex);
            }
        }

        // The browser refuses fullscreen to a view that does not have the focus ("not granted"): the focus is lent for
        // the moment of the request and then given back.
        private async Task GoFullscreenWithFocus()
        {
            var view = webView;
            Control previous = null;
            bool lent = false;
            if (!view.ContainsFocus && FindForm() is Form form && form.ContainsFocus)
            {
                previous = form;
                while (previous is ContainerControl container && container.ActiveControl != null)
                    previous = container.ActiveControl;
                lent = view.Focus();
            }

            try
            {
                await RunAsUser(view.CoreWebView2, ShowPlayerScript);
                // The player takes a moment to start; with the focus gone the browser would refuse it again.
                await Task.Delay(300);
            }
            finally
            {
                if (lent && previous != null && !previous.IsDisposed && !view.IsDisposed)
                    previous.Focus();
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
