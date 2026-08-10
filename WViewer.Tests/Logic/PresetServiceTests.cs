using System.Linq;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class PresetServiceTests
    {
        private readonly InMemoryPresetRepository repository = new InMemoryPresetRepository();
        private readonly PresetService service;

        public PresetServiceTests()
        {
            service = new PresetService(repository, new StreamLayoutService());
        }

        [Fact]
        public void SavePreset_ThenLoadPresets_RoundTrips()
        {
            service.SavePreset(new StreamPreset { Name = "Gaming", LayoutName = "2x2", StreamUrls = { "https://a" } });

            var loaded = service.LoadPresets();

            Assert.Single(loaded);
            Assert.Equal("Gaming", loaded[0].Name);
            Assert.Equal("2x2", loaded[0].LayoutName);
        }

        [Fact]
        public void SavePreset_WithUnknownLayout_FallsBackToDefaultLayout()
        {
            service.SavePreset(new StreamPreset { Name = "Gaming", LayoutName = "9x9" });

            var loaded = service.LoadPresets();

            Assert.Equal("1x1", loaded[0].LayoutName);
        }

        [Fact]
        public void SavePreset_WithSameNameCaseInsensitive_ReplacesExistingPreset()
        {
            service.SavePreset(new StreamPreset { Name = "Gaming", LayoutName = "1x1" });
            service.SavePreset(new StreamPreset { Name = "GAMING", LayoutName = "2x2" });

            var loaded = service.LoadPresets();

            Assert.Single(loaded);
            Assert.Equal("2x2", loaded[0].LayoutName);
        }

        [Fact]
        public void RenamePreset_RenamesExistingPreset()
        {
            service.SavePreset(new StreamPreset { Name = "Old" });

            bool result = service.RenamePreset("Old", "New", out string error);

            Assert.True(result);
            Assert.Null(error);
            Assert.Equal("New", service.LoadPresets().Single().Name);
        }

        [Fact]
        public void RenamePreset_FailsWhenPresetDoesNotExist()
        {
            bool result = service.RenamePreset("Missing", "New", out string error);

            Assert.False(result);
            Assert.False(string.IsNullOrEmpty(error));
        }

        [Fact]
        public void RenamePreset_FailsWhenTargetNameAlreadyTaken()
        {
            service.SavePreset(new StreamPreset { Name = "First" });
            service.SavePreset(new StreamPreset { Name = "Second" });

            bool result = service.RenamePreset("First", "Second", out string error);

            Assert.False(result);
            Assert.False(string.IsNullOrEmpty(error));
        }

        [Fact]
        public void DeletePreset_RemovesExistingPreset()
        {
            service.SavePreset(new StreamPreset { Name = "Gaming" });

            bool result = service.DeletePreset("Gaming");

            Assert.True(result);
            Assert.Empty(service.LoadPresets());
        }

        [Fact]
        public void DeletePreset_ReturnsFalseWhenPresetDoesNotExist()
        {
            Assert.False(service.DeletePreset("Missing"));
        }
    }
}
