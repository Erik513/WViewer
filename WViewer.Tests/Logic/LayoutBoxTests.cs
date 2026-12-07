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
    public sealed class LayoutBoxTests
    {
        [Fact]
        public void TheLayoutBoxOfThePresetEditorIsNotCutOff()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    presets.SavePreset(new StreamPreset { Name = "A", LayoutName = "2x2", StreamUrls = new List<string>() }, out _);
                    using (var host = new Form { ClientSize = new Size(1000, 600), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false })
                    {
                        // As in the app: the page is hidden while it is built, then shown.
                        var view = new LibraryView(presets, null, layouts.SupportedLayouts) { Visible = false };
                        host.Controls.Add(view);
                        host.Show();
                        view.Reload("A", "1x1", new[] { "" });
                        view.Show();
                        Application.DoEvents();

                        var box = Find(view).OfType<ComboBox>().Single();
                        var row = box.Parent;
                        Assert.True(box.Top >= 0 && box.Bottom <= row.ClientSize.Height,
                            $"box {box.Bounds}, preferred {box.PreferredSize}, row {row.ClientSize}");
                    }
                }
                catch (Exception ex) { failure = ex; }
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
