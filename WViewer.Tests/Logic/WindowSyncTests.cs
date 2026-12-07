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
    public sealed class WindowSyncTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        [Fact]
        public void AWindowWithoutOwnChangesTakesOverWhatAnotherSaves() => Run((presets, layouts, window) =>
        {
            presets.SavePreset(Preset("A", "2x2"), out _);

            Assert.Equal("2x2", Field(window, "currentLayoutName"));
        });

        [Fact]
        public void AWindowWithOwnChangesKeepsThem() => Run((presets, layouts, window) =>
        {
            Call(window, "ApplyLayoutSelection", layouts.SupportedLayouts.First(l => l.DisplayName == "3x3"));

            presets.SavePreset(Preset("A", "2x2"), out _);

            Assert.Equal("3x3", Field(window, "currentLayoutName"));
            Assert.Equal(true, Field(window, "isPresetModified"));
        });

        [Fact]
        public void ARenameIsFollowed() => Run((presets, layouts, window) =>
        {
            presets.RenamePreset("A", "B", out _);

            Assert.Equal("B", Field(window, "activePresetName"));
        });

        [Fact]
        public void ADeletedPresetIsNotBroughtBack() => Run((presets, layouts, window) =>
        {
            presets.DeletePreset("A");

            Assert.Equal(false, Field(window, "isPresetLoaded"));
            Assert.Equal("1x2", Field(window, "currentLayoutName"));
            Assert.Empty(presets.LoadPresets());
        });

        [Fact]
        public void AnOpenPresetIsNotLoadedAgain() => Run((presets, layouts, window) =>
        {
            Call(window, "ApplyLayoutSelection", layouts.SupportedLayouts.First(l => l.DisplayName == "3x3"));

            Call(window, "LoadPresetByName", "A", false);

            Assert.Equal("3x3", Field(window, "currentLayoutName"));
        });

        [Fact]
        public void ThePagesAreOpenInOneWindowAtATime() => Run((presets, layouts, window) =>
        {
            var type = window.GetType();
            using (var other = (Form)Activator.CreateInstance(type, layouts,
                type.GetField("presetService", Hidden).GetValue(window).GetType()
                    .GetProperty("Shared", Hidden).GetValue(type.GetField("presetService", Hidden).GetValue(window)),
                null, new UrlValidator(), new YouTubeUrlService(), null, null))
            {
                var page = type.GetMethod("ShowLibrary", Hidden).GetParameters()[0].ParameterType;
                foreach (var form in new[] { window, other })
                {
                    Call(form, "ShowSettingsSidebar");
                    Call(form, "ShowLibrary", Enum.ToObject(page, 0));
                }

                Assert.Equal(false, Field(window, "libraryOpen"));
                Assert.Equal(true, Field(other, "libraryOpen"));
            }
        });

        [Fact]
        public void TheWindowIsKeptWithThePresetAndNothingElse() => Run((presets, layouts, window) =>
        {
            Call(window, "ApplyLayoutSelection", layouts.SupportedLayouts.First(l => l.DisplayName == "3x3"));
            window.Bounds = new System.Drawing.Rectangle(40, 50, 900, 600);

            Call(window, "RememberWindow");

            var stored = presets.LoadPresets().Single();
            Assert.Equal("1x2", stored.LayoutName);
            Assert.Equal((900, 600), (stored.Window.Width, stored.Window.Height));
        });

        [Fact]
        public void AWindowAsLargeAsTheScreenIsNotKept() => Run((presets, layouts, window) =>
        {
            window.Bounds = new System.Drawing.Rectangle(40, 50, 900, 600);
            Call(window, "RememberWindow");

            window.Size = new System.Drawing.Size(20000, 20000);
            Call(window, "RememberWindow");

            Assert.Equal(900, presets.LoadPresets().Single().Window.Width);
        });

        [Fact]
        public void TheWindowOfAPresetSurvivesTheFile()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".xml");
            try
            {
                var preset = Preset("A", "1x2");
                preset.Window = new PresetWindow { Width = 800, Height = 500, TopMost = true };
                new WViewer.Data.Repositories.XmlPresetRepository(path).SavePresets(new[] { preset });

                var window = new WViewer.Data.Repositories.XmlPresetRepository(path).LoadPresets().Single().Window;

                Assert.Equal((800, 500, true), (window.Width, window.Height, window.TopMost));
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }

        private static StreamPreset Preset(string name, string layout) =>
            new StreamPreset { Name = name, LayoutName = layout, StreamUrls = new List<string>() };

        private static object Field(Form window, string name) => window.GetType().GetField(name, Hidden).GetValue(window);

        private static void Call(Form window, string name, params object[] args) =>
            window.GetType().GetMethod(name, Hidden).Invoke(window, args.Length == 0 ? null : args);

        // A window that has the preset "A" loaded; the changes come from outside of it.
        private static void Run(Action<PresetService, StreamLayoutService, Form> check)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    var layouts = new StreamLayoutService();
                    var presets = new PresetService(new InMemoryPresetRepository(), layouts);
                    presets.SavePreset(Preset("A", "1x2"), out _);
                    var type = typeof(StreamLayoutService).Assembly.GetType("WViewer.UI.Forms.MainForm", true);
                    using (var window = (Form)Activator.CreateInstance(type, layouts, presets, Preset("A", "1x2"),
                        new UrlValidator(), new YouTubeUrlService(), null, null))
                    {
                        check(presets, layouts, window);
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
