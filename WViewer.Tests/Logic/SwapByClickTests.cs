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
    public sealed class SwapByClickTests
    {
        [Fact]
        public void TwoClicksLetTwoViewsChangePlaces()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var preset = new StreamPreset { Name = "Two", LayoutName = "1x2", StreamUrls = new List<string> { "", "" } };
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets, preset,
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        var cells = ((StreamPanel[])type.GetMethod("Cells", hidden).Invoke(form, null))
                            .OrderBy(cell => (int)cell.Tag).ToArray();

                        type.GetMethod("PickSwapPartner", hidden).Invoke(form, new object[] { cells[0] });
                        type.GetMethod("OnCoverClicked", hidden).Invoke(form, new object[] { cells[1] });

                        Assert.Equal(1, cells[0].Tag);
                        Assert.Equal(0, cells[1].Tag);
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
