using Microsoft.Web.WebView2.WinForms;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace WViewer
{
    public partial class StreamControl : UserControl
    {
        private WebView2 webView;
        private bool webViewInitialized = false;
        private string embedUrl;
        public string Url { get; private set; }
        public StreamControl()
        {
            this.Dock = DockStyle.Fill;

            // Initialize WebView2
            webView = new WebView2
            {
                Dock = DockStyle.Fill
            };

            this.Controls.Add(webView);
        }
        /// <summary>
        /// Constructor with URL, initializes the WebView2 with the given stream link.
        /// </summary>
        /// <param name="url">URL of the stream</param>
        public StreamControl(string url) : this()
        {
            Initialize(url);
        }
        /// <summary>
        /// Initializes the WebView2 with a converted embed URL.
        /// Shows placeholder if URL is invalid.
        /// </summary>
        /// <param name="url">Original stream URL</param>
        private async void Initialize(string url)
        {
            embedUrl = StreamHelper.ConvertToEmbedUrl(url);

            if (!webViewInitialized)
            {
                await webView.EnsureCoreWebView2Async(null);
                webViewInitialized = true;
            }

            LoadStream(embedUrl);
        }
        public async void UpdateUrl(string newUrl, bool forceReload = false)
        {
            this.Url = newUrl;
            string newEmbedUrl = StreamHelper.ConvertToEmbedUrl(newUrl);

            if (!forceReload && newEmbedUrl == embedUrl)
                return;

            embedUrl = newEmbedUrl;

            await webView.EnsureCoreWebView2Async(null);

            this.Controls.Clear(); // Remove Old Controls

            if (string.IsNullOrEmpty(embedUrl))
            {
                Label lbl = new Label
                {
                    Text = "",
                    ForeColor = Color.White,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                this.Controls.Add(lbl);
            }
            else
            {
                this.Controls.Add(webView);
                webView.Dock = DockStyle.Fill;

                // ForceReload: füge einen zufälligen Parameter hinzu
                string reloadUrl = embedUrl;
                if (forceReload)
                {
                    string separator = embedUrl.Contains("?") ? "&" : "?";
                    reloadUrl += $"{separator}reload={Guid.NewGuid()}";
                }

                webView.CoreWebView2.Navigate(reloadUrl);
            }
        }
        /// <summary>
        /// Refreshes the current stream by reloading the WebView2 content
        /// </summary>
        public void RefreshStream()
        {
            if (webViewInitialized && webView.CoreWebView2 != null && !string.IsNullOrEmpty(embedUrl))
            {
                // Add a cache-busting parameter to force refresh
                string separator = embedUrl.Contains("?") ? "&" : "?";
                string refreshUrl = $"{embedUrl}{separator}refresh={Guid.NewGuid().ToString("N").Substring(0, 8)}";

                webView.CoreWebView2.Reload();
                // Alternative: webView.CoreWebView2.Navigate(refreshUrl);
            }
            else if (!string.IsNullOrEmpty(embedUrl))
            {
                // If WebView2 isn't fully initialized yet, just reload the URL
                LoadStream(embedUrl);
            }
        }

        private void LoadStream(string url)
        {
            this.Controls.Clear();

            if (string.IsNullOrEmpty(url))
            {
                Label lbl = new Label
                {
                    Text = "",
                    ForeColor = Color.White,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                this.Controls.Add(lbl);
            }
            else
            {
                if (!this.Controls.Contains(webView))
                    this.Controls.Add(webView);

                webView.Source = new Uri(url);
            }
        }
    }
}
