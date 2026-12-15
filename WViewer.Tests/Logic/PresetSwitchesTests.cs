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
    public sealed class PresetSwitchesTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        // Closing writes the switches of the window into its preset, so a preset loaded from the list of the settings has to bring
        // its own switches along - otherwise the window would overwrite them with the ones it had before.
        [Fact]
        public void LoadingFromTheListOfTheSettingsTakesOverTheSwitchesOfThePreset()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    presets.SavePreset(new StreamPreset
                    {
                        Name = "Loose", LayoutName = "2x2", StreamUrls = new List<string> { "", "", "", "" },
                        Window = new PresetWindow { Width = 900, Height = 600, ViewGaps = false, TopMost = true, FullscreenInWindow = true }
                    }, out _);
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets, null,
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        form.Opacity = 0;
                        form.ShowInTaskbar = false;
                        form.Show();
                        Application.DoEvents();

                        type.GetMethod("LoadPresetViews", Hidden).Invoke(form, new object[] { "Loose" });

                        Assert.False((bool)type.GetField("viewGaps", Hidden).GetValue(form));
                        Assert.True(form.TopMost);
                        Assert.Equal("Window", type.GetField("fullscreenTarget", Hidden).GetValue(form).ToString());
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        [InlineData(null)]
        public void TheFullscreenKindIsKeptInTheFile(bool? inWindow)
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fs-" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                var repository = new WViewer.Data.Repositories.XmlPresetRepository(path);
                repository.SavePresets(new List<StreamPreset>
                {
                    new StreamPreset { Name = "P", Window = new PresetWindow { Width = 800, Height = 600, FullscreenInWindow = inWindow } }
                });

                Assert.Equal(inWindow, new WViewer.Data.Repositories.XmlPresetRepository(path).LoadPresets().Single().Window.FullscreenInWindow);
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        [Fact]
        public void SavingChangesIsOnlyPossibleWhenTheViewsDifferFromThePreset()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var preset = new StreamPreset { Name = "Same", LayoutName = "2x2", StreamUrls = new List<string> { "", "", "", "" } };
                    presets.SavePreset(preset, out _);
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets, presets.LoadPresets().Single(),
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        form.Opacity = 0;
                        form.ShowInTaskbar = false;
                        form.Show();
                        type.GetMethod("ShowSettingsSidebar", Hidden).Invoke(form, null);
                        Application.DoEvents();
                        var sidebar = type.GetField("settingsSidebar", Hidden).GetValue(form);
                        var button = (Button)sidebar.GetType().GetField("saveButton", Hidden).GetValue(sidebar);

                        Assert.Equal("Save changes", button.Text);
                        Assert.False(button.Enabled);

                        type.GetMethod("ApplyLayoutSelection", Hidden | BindingFlags.Public).Invoke(form,
                            new object[] { layouts.SupportedLayouts.First(item => item.DisplayName == "1x2") });
                        Application.DoEvents();

                        Assert.True(button.Enabled);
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
