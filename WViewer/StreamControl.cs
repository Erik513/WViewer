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
            await webView.EnsureCoreWebView2Async(null);

            // Convert the URL to an embeddable format (YouTube, Twitch, etc.)
            string embedUrl = StreamHelper.ConvertToEmbedUrl(url);

            // Show placeholder if the URL is invalid
            if (string.IsNullOrEmpty(embedUrl))
            {
                Label lbl = new Label
                {
                    Text = "Invalid Link",
                    ForeColor = Color.White,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                };

                this.Controls.Clear();
                this.Controls.Add(lbl);
                return;
            }

            // Load the stream
            webView.Source = new Uri(embedUrl);
        }
        public async void UpdateUrl(string newUrl)
        {
            this.Url = newUrl;
            string newEmbedUrl = StreamHelper.ConvertToEmbedUrl(newUrl);

            if (newEmbedUrl == embedUrl)
                return; // URL unverändert, nichts tun

            embedUrl = newEmbedUrl;

            await webView.EnsureCoreWebView2Async(null);

            if (string.IsNullOrEmpty(embedUrl))
            {
                Label lbl = new Label
                {
                    Text = "Invalid Link",
                    ForeColor = Color.White,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                };

                this.Controls.Clear();
                this.Controls.Add(lbl);
            }
            else
            {
                // WebView2 nur neu laden, wenn nötig
                if (!this.Controls.Contains(webView))
                {
                    this.Controls.Clear();
                    this.Controls.Add(webView);
                }

                webView.Source = new Uri(embedUrl);
            }
        }
    }
}
