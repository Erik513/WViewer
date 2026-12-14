using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class PresetDragTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        // Mouse messages of a real drag: pressed on the card, moved in steps to the middle of the target card, released there.
        [Fact]
        public void ACardDraggedOntoAnotherTakesItsPlaceFromAnyCardToAnyCard()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var names = Enumerable.Range(1, 8).Select(number => "P" + number).ToList();
                    foreach (var name in names)
                        presets.SavePreset(new StreamPreset { Name = name, LayoutName = "1x1", StreamUrls = new List<string>() }, out _);

                    using (var host = new Form { ClientSize = new Size(1000, 700), StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), ShowInTaskbar = false })
                    {
                        var view = new LibraryView(presets, null, layouts.SupportedLayouts);
                        host.Controls.Add(view);
                        host.Show();
                        view.Reload("P1", "1x1", new[] { "" });
                        Application.DoEvents();

                        for (int from = 0; from < names.Count; from++)
                        {
                            for (int to = 0; to < names.Count; to++)
                            {
                                if (from == to)
                                    continue;

                                presets.ReorderPresets(names);
                                view.Reload("P1", "1x1", new[] { "" });
                                Application.DoEvents();
                                var tiles = view.Presets.Tiles;
                                var tile = tiles[from];
                                var centers = tiles.Select(item => item.Parent.PointToScreen(new Point(item.Left + item.Width / 2, item.Top + item.Height / 2))).ToList();

                                Mouse(tile, "OnMouseDown", centers[from]);
                                for (int step = 1; step <= 12; step++)
                                    Mouse(tile, "OnMouseMove", new Point(
                                        centers[from].X + (centers[to].X - centers[from].X) * step / 12,
                                        centers[from].Y + (centers[to].Y - centers[from].Y) * step / 12));
                                Mouse(tile, "OnMouseUp", centers[to]);
                                Application.DoEvents();

                                var expected = names.ToList();
                                expected.RemoveAt(from);
                                expected.Insert(to, names[from]);
                                Assert.True(expected.SequenceEqual(presets.LoadPresets().Select(preset => preset.Name)),
                                    $"{names[from]} to place {to + 1}: {string.Join(",", presets.LoadPresets().Select(preset => preset.Name))}");
                            }
                        }
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }

        private static void Mouse(PresetTile tile, string handler, Point screen)
        {
            var local = tile.PointToClient(screen);
            typeof(PresetTile).GetMethod(handler, Hidden).Invoke(tile, new object[] { new MouseEventArgs(MouseButtons.Left, handler == "OnMouseMove" ? 0 : 1, local.X, local.Y, 0) });
        }
    }
}
