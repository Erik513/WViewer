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
        public void ChoosingAndChangingAPresetKeepsThePageAndItsList()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    foreach (var name in new[] { "A", "B" })
                        presets.SavePreset(new StreamPreset { Name = name, LayoutName = "1x2", StreamUrls = new List<string>() }, out _);

                    using (var host = new Form { ClientSize = new Size(1000, 600), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false })
                    {
                        var view = new LibraryView(presets, null, layouts.SupportedLayouts);
                        host.Controls.Add(view);
                        host.Show();
                        view.Reload("A", "1x1", new[] { "" });
                        Application.DoEvents();
                        var first = Button(view, "A").Parent.Parent;

                        Button(view, "B").PerformClick();
                        Application.DoEvents();
                        Assert.Same(first, Button(view, "B").Parent.Parent);
                        Assert.Same(first, Button(view, "A").Parent.Parent);

                        Button(view, "+  New preset").PerformClick();
                        Application.DoEvents();
                        Assert.Same(first, Button(view, "Preset 1").Parent.Parent);

                        Button(view, "Delete preset").PerformClick();
                        Button(view, "Cancel").PerformClick();
                        Application.DoEvents();
                        Assert.True(Button(view, "Delete preset").Visible);

                        Button(view, "Delete preset").PerformClick();
                        Button(view, "Delete").PerformClick();
                        Application.DoEvents();
                        Assert.Equal(2, presets.LoadPresets().Count());
                        Assert.Null(Find(view).OfType<Button>().FirstOrDefault(button => button.Text == "Preset 1"));
                        Assert.Same(first, Button(view, "A").Parent.Parent);

                        var field = Find(view).OfType<TextBox>().First(box => box.Visible);
                        view.Reload("B", "1x1", new[] { "" });
                        Application.DoEvents();
                        Assert.Same(field, Find(view).OfType<TextBox>().First(box => box.Visible));
                        Assert.Equal("B", field.Text);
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
        public void AddingEditingAndDeletingALinkKeepsTheOtherRows()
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

                        var fields = Find(view).OfType<TextBox>().ToList();
                        fields[0].Text = "Two";
                        fields[1].Text = "https://two.example/";
                        Button(view, "Add").PerformClick();
                        Application.DoEvents();
                        Assert.Equal(before + 1, rows().Count);
                        Assert.Same(kept, rows().First());

                        var added = rows().Last();
                        added.Focus();
                        Find(added).OfType<Button>().First().PerformClick();
                        Application.DoEvents();
                        Find(view).OfType<TextBox>().Single(box => box.Text == "Two").Text = "Three";
                        Button(view, "Save").PerformClick();
                        Application.DoEvents();
                        Assert.Equal("Three", rows().Last().Site.Name);
                        Assert.Same(kept, rows().First());

                        rows().Last().Focus();
                        Find(rows().Last()).OfType<Button>().Last().PerformClick();
                        Button(view, "Delete").PerformClick();
                        Application.DoEvents();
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

        private static Button Button(Control root, string text) =>
            Find(root).OfType<Button>().Single(button => button.Text == text && button.Visible);

        private static IEnumerable<Control> Find(Control root) =>
            root.Controls.Cast<Control>().SelectMany(child => new[] { child }.Concat(Find(child)));
    }
}
