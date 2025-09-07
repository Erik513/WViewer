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
        private string _url;
        public WViewerForm(string url)
        {
            InitializeComponent();
            _url = url;

            this.Load += WViewerForm_Load;
            this.TopMost = true;
        }

        private async void WViewerForm_Load(object sender, EventArgs e)
        {
            await webView21.EnsureCoreWebView2Async(null);
            webView21.Dock = DockStyle.Fill;
            webView21.Source = new Uri(_url);
        }

    }
}
