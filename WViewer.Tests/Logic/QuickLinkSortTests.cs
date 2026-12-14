using System;
using System.IO;
using System.Linq;
using System.Threading;
using WViewer.Data.Repositories;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class QuickLinkSortTests
    {
        [Fact]
        public void MovingARowStoresTheNewOrder()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xml");
                try
                {
                    var layouts = new StreamLayoutService();
                    var sites = new StreamSiteService(new XmlStreamSiteRepository(path), new UrlValidator());
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    using (var view = new LibraryView(presets, sites, layouts.SupportedLayouts))
                    {
                        view.ShowPage(LibraryPage.QuickLinks);
                        view.Reload(null, "1x1", new[] { "" });

                        view.Sites.MoveRow(view.Sites.Rows[1], 0);

                        Assert.Equal(new[] { "YouTube", "Twitch" }, sites.LoadSites().Select(site => site.Name));
                        Assert.Equal(new[] { "YouTube", "Twitch" }, view.Sites.Rows.Select(row => row.Link.Name));
                    }
                }
                catch (Exception ex) { failure = ex; }
                finally { File.Delete(path); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }
    }
}
