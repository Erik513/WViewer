using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class LibraryUpdateTests
    {
        [Fact]
        public void ThePresetsAreCardsInTheChosenOrderAndTheCardsStayWhenReloaded()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    foreach (var name in new[] { "C", "A", "B" })
                        presets.SavePreset(new StreamPreset { Name = name, LayoutName = "1x2", StreamUrls = new List<string>() }, out _);

                    using (var host = new Form { ClientSize = new Size(1000, 600), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false })
                    {
                        var view = new LibraryView(presets, null, layouts.SupportedLayouts);
                        host.Controls.Add(view);
                        host.Show();
                        view.Reload("A", "1x1", new[] { "" });
                        Application.DoEvents();
                        Func<List<PresetTile>> tiles = () => Find(view).OfType<PresetTile>().ToList();
                        Assert.Equal(new[] { "C", "A", "B" }, tiles().Select(tile => tile.PresetName));
                        Assert.True(tiles()[1].Active);
                        var first = tiles()[0];

                        // Dragging stores the order of the user.
                        view.Presets.MoveTile(tiles()[2], 0);
                        Assert.Equal(new[] { "B", "C", "A" }, presets.LoadPresets().Select(preset => preset.Name));

                        view.Reload("A", "1x1", new[] { "" });
                        Application.DoEvents();
                        Assert.Equal(new[] { "B", "C", "A" }, tiles().Select(tile => tile.PresetName));
                        Assert.Contains(first, tiles());
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }

        [Fact]
        public void ReloadingTheLinksKeepsTheRowsThatAreStillThere()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".xml");
                try
                {
                    var sites = new StreamSiteService(new WViewer.Data.Repositories.XmlStreamSiteRepository(file), new UrlValidator());
                    var layouts = new StreamLayoutService();
                    using (var host = new Form { ClientSize = new Size(1000, 600), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false })
                    {
                        var view = new LibraryView(new PresetService(new InMemoryPresetRepository(), layouts), sites, layouts.SupportedLayouts);
                        host.Controls.Add(view);
                        host.Show();
                        sites.SaveSite(new StreamSite("One", "https://one.example/"), "", out _);
                        view.ShowPage(LibraryPage.QuickLinks);
                        view.Reload(null, "1x1", new[] { "" });
                        Application.DoEvents();
                        Func<List<QuickLinkRow>> rows = () => Find(view).OfType<QuickLinkRow>().ToList();
                        var kept = rows().First();
                        int before = rows().Count;

                        sites.SaveSite(new StreamSite("Two", "https://two.example/"), "", out _);
                        view.Reload(null, "1x1", new[] { "" });
                        Assert.Equal(before + 1, rows().Count);
                        Assert.Same(kept, rows().First());
                        Assert.Equal("Two", rows().Last().Link.Name);

                        sites.DeleteSite("https://two.example/");
                        view.Reload(null, "1x1", new[] { "" });
                        Assert.Equal(before, rows().Count);
                        Assert.Same(kept, rows().First());
                    }
                }
                catch (Exception ex) { failure = ex; }
                finally { System.IO.File.Delete(file); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }

        private static IEnumerable<Control> Find(Control root) =>
            root.Controls.Cast<Control>().SelectMany(child => new[] { child }.Concat(Find(child)));
    }
}
