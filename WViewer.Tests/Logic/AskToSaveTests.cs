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
    public sealed class AskToSaveTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        [Fact]
        public void ClosingDropsChangesWithoutAskingWhenTheSwitchIsOff() => Run(false, (type, form, presets) =>
        {
            Assert.Equal(true, type.GetMethod("SaveOrDiscardChanges", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(form, null));
            Assert.Equal("1x2", presets.LoadPresets().Single().LayoutName);
        });

        [Fact]
        public void SavingTheWindowKeepsTheSwitchOfThePreset() => Run(false, (type, form, presets) =>
        {
            type.GetMethod("SaveWindowAsPreset", Hidden).Invoke(form, null);

            Assert.False(presets.LoadPresets().Single().AskToSave);
            Assert.Equal("2x2", presets.LoadPresets().Single().LayoutName);
        });

        [Theory]
        [InlineData("https://www.twitch.tv/example", true)]
        [InlineData("", false)]
        public void ViewsWithoutAPresetCountAsUnsavedOnlyWhenTheyShowSomething(string url, bool expected)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    var window = new StreamPreset { Name = "", LayoutName = "1x2", StreamUrls = new List<string> { url, "" } };
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets, window,
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        form.Opacity = 0;
                        form.ShowInTaskbar = false;
                        form.Show();
                        Application.DoEvents();
                        Assert.Equal(expected, (bool)type.GetMethod("HasUnsavedViews", Hidden).Invoke(form, null));
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }

        private static void Run(bool ask, Action<Type, Form, PresetService> check)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    var preset = new StreamPreset
                    {
                        Name = "P", LayoutName = "1x2", StreamUrls = new List<string> { "", "" },
                        AskToSave = ask
                    };
                    presets.SavePreset(preset, out _);
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    using (var form = (Form)Activator.CreateInstance(type, layouts, presets, preset,
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        type.GetMethod("ApplyLayoutSelection", Hidden | BindingFlags.Public).Invoke(form,
                            new object[] { layouts.SupportedLayouts.First(l => l.DisplayName == "2x2") });
                        check(type, form, presets);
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
