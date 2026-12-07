using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using WViewer.Data.Repositories;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class PlaceholderTests
    {
        [Fact]
        public void ThePlaceholdersUseTheWholeWidthOfTheirBoxes()
        {
            Exception failure = null;
            var t = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var sites = new StreamSiteService(new XmlStreamSiteRepository(Path.GetTempFileName() + ".x"), new UrlValidator());
                    using (var host = new Form { ClientSize = new Size(720, 460), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false })
                    {
                        var view = new LibraryView(presets, sites, layouts.SupportedLayouts);
                        host.Controls.Add(view);
                        host.Show();
                        view.ShowPage(LibraryPage.QuickLinks);
                        view.Reload(null, "1x1", new[] { "" });
                        Application.DoEvents();
                        Check(view);
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            Assert.True(failure == null, failure?.ToString());
        }

        // The library draws a placeholder in a window over the box; its region has to be as wide as the box.
        private static void Check(Control root)
        {
            foreach (Control c in root.Controls)
            {
                if (c is ErikwnkWFUI.Controls.TextField field && field.Visible && field.Text.Length == 0)
                {
                    var shield = field.Controls.Cast<Control>().Single();
                    using (var graphics = shield.CreateGraphics())
                        Assert.True(shield.Region.IsVisible(new Point(field.ClientSize.Width * 3 / 4, field.ClientSize.Height / 2), graphics),
                            "placeholder cut off: " + field.Placeholder);
                }

                Check(c);
            }
        }
    }
}
