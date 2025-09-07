using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;

namespace WViewer
{
    public partial class WViewerForm : Form
    {
        private string _initialUrl;
        private string _videoUrl;
        public WViewerForm(string url)
        {
            InitializeComponent();
            _initialUrl = url;

            this.Load += WViewerForm_Load;
            this.TopMost = true;
        }

        private async void WViewerForm_Load(object sender, EventArgs e)
        {
            await webView21.EnsureCoreWebView2Async(null);
            if (!string.IsNullOrEmpty(_videoUrl))
            {
                // HTML5 Video
                PlayVideoInWebView(_videoUrl);
            }
            else if (!string.IsNullOrEmpty(_initialUrl))
            {
                // Embed-Link oder normale URL
                webView21.Source = new Uri(_initialUrl);
            }
        }
        public void SetVideoUrl(string videoUrl)
        {
            _videoUrl = videoUrl;

            // Prüfen, ob CoreWebView2 schon initialisiert ist
            if (webView21.CoreWebView2 != null)
            {
                PlayVideoInWebView(videoUrl);
            }
        }
        private void PlayVideoInWebView(string videoUrl)
        {
            string html = $@"
            <html>
                <body style='margin:0; background:black;'>
                    <video src='{videoUrl}' autoplay controls style='width:100%; height:100%;'></video>
                </body>
            </html>";

            webView21.NavigateToString(html);
        }

    }
}
