using System.Drawing;
using System.Windows.Forms;
using CustomWFUI;
using WViewer.Logic.Interfaces;
using WViewer.UI.Controls;

namespace WViewer.UI.Factories
{
    public static class StreamFormPool
    {
        public static Form CreateStreamForm(
            string url,
            IUrlValidator urlValidator,
            IYouTubeUrlService youTubeUrlService,
            IPlayerUrlResolver playerUrlResolver = null,
            IStreamSiteService streamSiteService = null)
        {
            var form = new Form
            {
                Text = "WViewer Stream",
                BackColor = UIStyles.Colors.Black,
                Size = new Size(1024, 768),
                StartPosition = FormStartPosition.CenterScreen
            };

            var streamPanel = new StreamPanel(urlValidator, youTubeUrlService, playerUrlResolver, streamSiteService)
            {
                StreamUrl = url,
                Dock = DockStyle.Fill
            };

            form.Controls.Add(streamPanel);
            form.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                    form.DoDragDrop(form, DragDropEffects.Move);
            };

            return form;
        }
    }
}
