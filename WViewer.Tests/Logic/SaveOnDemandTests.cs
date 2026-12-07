using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class SaveOnDemandTests
    {
        [Fact]
        public void APresetChangesOnlyWhenSaved()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var preset = new StreamPreset { Name = "Kept", LayoutName = "1x2", StreamUrls = new List<string> { "", "" } };
                    Assert.True(presets.SavePreset(preset, out _));

                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets, preset,
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        var quad = layouts.SupportedLayouts.First(layout => layout.DisplayName == "2x2");
                        type.GetMethod("ApplyLayoutSelection", hidden).Invoke(form, new object[] { quad });

                        Assert.Equal("1x2", presets.LoadPresets().Single().LayoutName);
                        Assert.Equal("WViewer - Kept *", form.Text);

                        type.GetMethod("SaveWindowAsPreset", hidden).Invoke(form, null);

                        Assert.Equal("2x2", presets.LoadPresets().Single().LayoutName);
                        Assert.Equal("WViewer - Kept", form.Text);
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
