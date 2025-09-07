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
    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
            btnOpenStream.Click += btnOpenStream_Click;
        }
        private void btnOpenStream_Click(object sender, EventArgs e)
        {
            string url = txtUrl.Text.Trim();

            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Bitte eine gültige URL eingeben.");
                return;
            }

            string embedUrl = ConvertToEmbedUrl(txtUrl.Text);
            var viewer = new WViewerForm(embedUrl);
            viewer.Show();
            txtUrl.Text = null;
        }
        private string ConvertToEmbedUrl(string url)
        {
            // 🔹 YouTube "watch" Links
            if (url.Contains("youtube.com/watch"))
            {
                // Beispiel: https://www.youtube.com/watch?v=dQw4w9WgXcQ&ab_channel=RickAstley
                var videoId = url.Split(new[] { "v=" }, StringSplitOptions.None)[1]
                                 .Split('&')[0];
                return $"https://www.youtube.com/embed/{videoId}?autoplay=1&fs=1";
            }

            // 🔹 YouTube Shorts
            else if (url.Contains("youtube.com/shorts/"))
            {
                // Beispiel: https://www.youtube.com/shorts/abc123xyz
                var videoId = url.Split(new[] { "shorts/" }, StringSplitOptions.None)[1]
                                 .Split('?')[0]
                                 .Split('/')[0];
                return $"https://www.youtube.com/embed/{videoId}?autoplay=1&fs=1";
            }

            // 🔹 YouTube Kurzlinks (youtu.be)
            else if (url.Contains("youtu.be/"))
            {
                // Beispiel: https://youtu.be/dQw4w9WgXcQ?t=43
                var videoId = url.Split(new[] { "youtu.be/" }, StringSplitOptions.None)[1]
                                 .Split('?')[0]
                                 .Split('/')[0];
                return $"https://www.youtube.com/embed/{videoId}?autoplay=1&fs=1";
            }
            // 🔹 Twitch
            else if (url.Contains("twitch.tv/"))
            {
                // Beispiel: https://www.twitch.tv/summit1g oder https://www.twitch.tv/summit1g?param=123
                var part = url.Split(new[] { "twitch.tv/" }, StringSplitOptions.None)[1];

                // Parameter & Slashes entfernen
                if (part.Contains("?")) part = part.Split('?')[0];
                if (part.Contains("&")) part = part.Split('&')[0];
                if (part.Contains("/")) part = part.Split('/')[0];

                var channel = part.Trim();
                return $"https://player.twitch.tv/?channel={channel}&parent=localhost&autoplay=true";
            }

            // 🔹 Kick
            else if (url.Contains("kick.com/"))
            {
                var part = url.Split(new[] { "kick.com/" }, StringSplitOptions.None)[1];
                if (part.Contains("?")) part = part.Split('?')[0];
                if (part.Contains("&")) part = part.Split('&')[0];
                if (part.Contains("/")) part = part.Split('/')[0];

                var channel = part.Trim();
                return $"https://player.kick.com/{channel}";
            }

            // 🔹 Fallback: Original-URL laden
            return url;
        }
    }
}
