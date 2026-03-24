using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace WViewer
{
    public partial class StreamControl : UserControl
    {
        private WebView2 webView;
        private bool webViewInitialized = false;
        private string currentUrl;
        private bool isYouTubeUrl = false;
        public StreamOverlay streamOverlay;

        public string Url => currentUrl;

        public StreamControl()
        {
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.Black;

            webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.Black
            };

            // WICHTIG: NavigationCompleted Event für YouTube-Erkennung
            webView.NavigationCompleted += WebView_NavigationCompleted;

            this.Controls.Add(webView);
        }

        public StreamControl(string url) : this()
        {
            Initialize(url);
        }
        public void OpenSettingsFromExternalDrag()
        {
            streamOverlay?.SetState(StreamOverlay.BarState.Settings, false);
        }

        public void CloseSettings()
        {
            streamOverlay?.SetState(StreamOverlay.BarState.Collapsed, false);
        }

        private async void Initialize(string url)
        {
            currentUrl = url;
            isYouTubeUrl = IsYouTubeUrl(url);

            if (!webViewInitialized)
            {
                await webView.EnsureCoreWebView2Async(null);
                webViewInitialized = true;
            }

            // YouTube-spezifische Konfiguration
            if (isYouTubeUrl)
            {
                ConfigureWebViewForYouTube();
            }

            LoadStream();
        }

        private bool IsYouTubeUrl(string url)
        {
            return !string.IsNullOrEmpty(url) &&
                   (url.Contains("youtube.com") || url.Contains("youtu.be"));
        }

        private void ConfigureWebViewForYouTube()
        {
            if (webView.CoreWebView2 == null) return;

            // User-Agent setzen
            webView.CoreWebView2.Settings.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/121.0.0.0 Safari/537.36";
        }

        private string ExtractYouTubeVideoId(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;

            // youtube.com/watch?v=VIDEO_ID
            if (url.Contains("watch?v="))
            {
                string[] parts = url.Split(new[] { "watch?v=" }, StringSplitOptions.None);
                if (parts.Length > 1)
                {
                    string videoId = parts[1].Split('&')[0]; // Entferne weitere Parameter
                    return videoId;
                }
            }
            // youtu.be/VIDEO_ID
            else if (url.Contains("youtu.be/"))
            {
                string[] parts = url.Split(new[] { "youtu.be/" }, StringSplitOptions.None);
                if (parts.Length > 1)
                {
                    string videoId = parts[1].Split('?')[0]; // Entferne Parameter
                    return videoId;
                }
            }
            // youtube.com/embed/VIDEO_ID (bereits Embed)
            else if (url.Contains("/embed/"))
            {
                string[] parts = url.Split(new[] { "/embed/" }, StringSplitOptions.None);
                if (parts.Length > 1)
                {
                    string videoId = parts[1].Split('?')[0].Split('/')[0];
                    return videoId;
                }
            }

            return null;
        }

        private void LoadStream()
        {
            if (string.IsNullOrEmpty(currentUrl))
            {
                ShowEmptyMessage();
                return;
            }

            try
            {
                if (isYouTubeUrl)
                {
                    // YouTube VIDEOS ÜBER IFRAME LADEN!
                    string videoId = ExtractYouTubeVideoId(currentUrl);
                    if (!string.IsNullOrEmpty(videoId))
                    {
                        LoadYouTubeInIframe(videoId);
                    }
                    else
                    {
                        webView.Source = new Uri(currentUrl);
                    }
                }
                else
                {
                    // Normale URLs direkt laden
                    webView.Source = new Uri(currentUrl);
                }
            }
            catch (Exception ex)
            {
                ShowErrorMessage($"Fehler beim Laden: {ex.Message}");
            }
        }

        // ========== NEUE IFRAME-METHODE ==========
        private void LoadYouTubeInIframe(string videoId)
        {
            if (webView.CoreWebView2 == null) return;

            string html = $@"
            <!DOCTYPE html>
            <html>
            <head>
                <meta charset='UTF-8'>
                <meta name='viewport' content='width=device-width, initial-scale=1.0'>
                <style>
                    body, html {{
                        margin: 0;
                        padding: 0;
                        width: 100%;
                        height: 100%;
                        overflow: hidden;
                        background-color: black;
                    }}
                    .container {{
                        position: relative;
                        width: 100%;
                        height: 100%;
                    }}
                    iframe {{
                        position: absolute;
                        top: 0;
                        left: 0;
                        width: 100%;
                        height: 100%;
                        border: 0;
                    }}
                </style>
            </head>
            <body>
                <div class='container'>
                    <iframe 
                        src='https://www.youtube-nocookie.com/embed/{videoId}?autoplay=1&enablejsapi=1'
                        title='YouTube video player'
                        frameborder='0'
                        allow='accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share'
                        allowfullscreen>
                    </iframe>
                </div>
                <script>
                    // Optional: YouTube API für Steuerung
                    function playVideo() {{
                        var iframe = document.querySelector('iframe');
                        iframe.contentWindow.postMessage('{{""event"":""command"",""func"":""playVideo"",""args"":""""}}', '*');
                    }}
                </script>
            </body>
            </html>";

            webView.NavigateToString(html);
            Console.WriteLine($"YouTube iFrame geladen für Video-ID: {videoId}");
        }

        private void WebView_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            // Hier kannst du auf erfolgreiche Navigation reagieren
            Console.WriteLine($"Navigation completed: {e.IsSuccess}");
        }

        private void ShowEmptyMessage()
        {
            this.Controls.Clear();
            var lbl = new Label
            {
                Text = "",
                ForeColor = Color.White,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            this.Controls.Add(lbl);
        }

        private void ShowErrorMessage(string message)
        {
            this.Controls.Clear();
            var lbl = new Label
            {
                Text = message,
                ForeColor = Color.Red,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            this.Controls.Add(lbl);
        }

        public async void UpdateUrl(string newUrl, bool forceReload = false)
        {
            if (newUrl == currentUrl && !forceReload)
                return;

            currentUrl = newUrl;
            bool wasYouTube = isYouTubeUrl;
            isYouTubeUrl = IsYouTubeUrl(newUrl);

            // Bei Wechsel von YouTube zu normal oder umgekehrt
            if (wasYouTube != isYouTubeUrl)
            {
                await webView.EnsureCoreWebView2Async(null);
                if (isYouTubeUrl)
                {
                    ConfigureWebViewForYouTube();
                }
            }

            LoadStream();
        }

        public void RefreshStream()
        {
            if (webViewInitialized && webView.CoreWebView2 != null)
            {
                if (isYouTubeUrl)
                {
                    // Bei YouTube: iFrame neu laden durch erneutes Navigieren
                    string videoId = ExtractYouTubeVideoId(currentUrl);
                    if (!string.IsNullOrEmpty(videoId))
                    {
                        LoadYouTubeInIframe(videoId);
                    }
                }
                else
                {
                    webView.CoreWebView2.Reload();
                }
            }
        }
    }
}