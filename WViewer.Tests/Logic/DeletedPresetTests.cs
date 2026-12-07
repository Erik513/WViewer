using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class DeletedPresetTests
    {
        [Fact]
        public void DeletingTheLoadedPresetDoesNotBringItBack()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var preset = new StreamPreset { Name = "Gone", LayoutName = "1x2", StreamUrls = new List<string> { "", "" } };
                    Assert.True(presets.SavePreset(preset, out _));

                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets, preset,
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        // What the library page does: delete, then tell the window on closing.
                        Assert.True(presets.DeletePreset("Gone"));
                        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
                        type.GetField("activePresetStale", hidden).SetValue(form, true);
                        type.GetMethod("ApplyPresetChanges", hidden).Invoke(form, null);

                        Assert.Empty(presets.LoadPresets());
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
