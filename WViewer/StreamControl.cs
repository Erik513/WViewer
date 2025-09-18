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

            this.Controls.Clear(); // alte Controls entfernen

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
