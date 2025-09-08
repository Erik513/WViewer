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

namespace WViewer
{
    public partial class StreamControl : UserControl
    {
        private WebView2 webView;

        public StreamControl(string url)
        {
            this.Dock = DockStyle.Fill;
            webView = new WebView2 { Dock = DockStyle.Fill };
            this.Controls.Add(webView);
            Initialize(url);
        }

        private async void Initialize(string url)
        {
            await webView.EnsureCoreWebView2Async(null);
            string embedUrl = StreamHelper.ConvertToEmbedUrl(url);
            webView.Source = new Uri(embedUrl);
        }
    }
}
