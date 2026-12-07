using System;
using System.Collections.Generic;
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
    public sealed class LayoutChangeTests
    {
        [Fact]
        public void ViewsThatStayAreNotTakenOutOfTheGrid()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var preset = new StreamPreset { Name = "Four", LayoutName = "2x2", StreamUrls = new List<string> { "", "", "", "" } };
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets, preset,
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        Func<StreamPanel[]> cells = () => ((StreamPanel[])type.GetMethod("Cells", hidden).Invoke(form, null))
                            .OrderBy(cell => (int)cell.Tag).ToArray();
                        var before = cells();
                        int moves = 0;
                        foreach (var cell in before.Take(2))
                            cell.ParentChanged += (sender, args) => moves++;

                        Action<string> choose = name => type.GetMethod("ApplyLayoutSelection", hidden)
                            .Invoke(form, new object[] { layouts.SupportedLayouts.First(layout => layout.DisplayName == name) });
                        choose("1x2");
                        choose("3x3");

                        Assert.Equal(0, moves);
                        Assert.Equal(9, cells().Length);
                        Assert.Same(before[0], cells()[0]);
                        Assert.Same(before[1], cells()[1]);
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }
    }
}
