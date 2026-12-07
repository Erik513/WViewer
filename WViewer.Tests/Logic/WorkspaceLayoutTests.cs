using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class WorkspaceLayoutTests
    {
        [Fact]
        public async Task EmptyWorkspaceCanChangeLayoutsAndEditItsUrlSlots()
        {
            var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", throwOnError: true);
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets,
                        StreamPreset.CreateEmptyStartupPreset(), new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        var applyLayout = type.GetMethod("ApplyLayoutSelection", BindingFlags.Instance | BindingFlags.NonPublic);
                        var showSettings = type.GetMethod("ShowSettingsSidebar", BindingFlags.Instance | BindingFlags.NonPublic);
                        showSettings.Invoke(form, new object[] { false });
                        Assert.DoesNotContain(Descendants(form).OfType<Button>(), button =>
                            button.AccessibleName == "Toggle browser controls");
                        foreach (var name in new[] { "1x1", "2x2", "4x4", "1x2", "1x1" })
                        {
                            Assert.True(layouts.TryGetLayout(name, out var layout));
                            applyLayout.Invoke(form, new object[] { layout });
                            var panels = Descendants(form).OfType<StreamPanel>().OrderBy(panel => (int)panel.Tag).ToList();
                            Assert.Equal(Enumerable.Range(0, layout.CellCount), panels.Select(panel => (int)panel.Tag));
                            Assert.All(panels, panel => Assert.Empty(panel.StreamUrl));
                            var sidebar = Descendants(form).OfType<WViewer.UI.Forms.WorkspaceSettingsSidebar>().Single();
                            Assert.Equal(layout.CellCount, sidebar.VisibleStreamAddressCount);
                            if (panels.Count > 1)
                            {
                                // Swapping two cells moves the controls, so their pages stay loaded.
                                var swap = type.GetMethod("SwapCells", BindingFlags.Instance | BindingFlags.NonPublic);
                                swap.Invoke(form, new object[] { panels[0], panels[1] });
                                Assert.Equal(1, (int)panels[0].Tag);
                                Assert.Equal(0, (int)panels[1].Tag);
                                swap.Invoke(form, new object[] { panels[0], panels[1] });
                                Assert.Equal(0, (int)panels[0].Tag);
                            }
                        }
                    }
                    completed.SetResult(true);
                }
                catch (Exception ex)
                {
                    completed.SetException(ex);
                }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.Same(completed.Task, await Task.WhenAny(completed.Task, Task.Delay(TimeSpan.FromSeconds(15))));
            await completed.Task;
        }

        private static IEnumerable<Control> Descendants(Control root)
        {
            foreach (Control child in root.Controls)
            {
                yield return child;
                foreach (Control descendant in Descendants(child))
                    yield return descendant;
            }
        }
    }
}
