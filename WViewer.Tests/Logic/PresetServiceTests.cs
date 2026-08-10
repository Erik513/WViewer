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
            bool result = service.SavePreset(new StreamPreset { Name = "Gaming", LayoutName = "2x2", StreamUrls = { "https://a" } }, out string error);

            var loaded = service.LoadPresets();

            Assert.True(result);
            Assert.Null(error);
            Assert.Single(loaded);
            Assert.Equal("Gaming", loaded[0].Name);
            Assert.Equal("2x2", loaded[0].LayoutName);
        }

        [Fact]
        public void SavePreset_WithUnknownLayout_FallsBackToDefaultLayout()
        {
            service.SavePreset(new StreamPreset { Name = "Gaming", LayoutName = "9x9" }, out _);

            var loaded = service.LoadPresets();

            Assert.Equal("1x1", loaded[0].LayoutName);
        }

        [Fact]
        public void SavePreset_WithSameNameCaseInsensitive_ReplacesExistingPreset()
        {
            service.SavePreset(new StreamPreset { Name = "Gaming", LayoutName = "1x1" }, out _);
            service.SavePreset(new StreamPreset { Name = "GAMING", LayoutName = "2x2" }, out _);

            var loaded = service.LoadPresets();

            Assert.Single(loaded);
            Assert.Equal("2x2", loaded[0].LayoutName);
        }

        [Fact]
        public void SavePreset_WhenRepositorySaveFails_ReturnsFalseWithErrorAndLeavesLoadUnaffected()
        {
            repository.SucceedsSave = false;

            bool result = service.SavePreset(new StreamPreset { Name = "Gaming" }, out string error);

            Assert.False(result);
            Assert.False(string.IsNullOrEmpty(error));
            Assert.Empty(service.LoadPresets());
        }

        [Fact]
        public void RenamePreset_RenamesExistingPreset()
        {
            service.SavePreset(new StreamPreset { Name = "Old" }, out _);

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
            service.SavePreset(new StreamPreset { Name = "First" }, out _);
            service.SavePreset(new StreamPreset { Name = "Second" }, out _);

            bool result = service.RenamePreset("First", "Second", out string error);

            Assert.False(result);
            Assert.False(string.IsNullOrEmpty(error));
        }

        [Fact]
        public void RenamePreset_WhenRepositorySaveFails_ReturnsFalseWithError()
        {
            service.SavePreset(new StreamPreset { Name = "Old" }, out _);
            repository.SucceedsSave = false;

            bool result = service.RenamePreset("Old", "New", out string error);

            Assert.False(result);
            Assert.False(string.IsNullOrEmpty(error));
        }

        [Fact]
        public void DeletePreset_RemovesExistingPreset()
        {
            service.SavePreset(new StreamPreset { Name = "Gaming" }, out _);

            bool result = service.DeletePreset("Gaming");

            Assert.True(result);
            Assert.Empty(service.LoadPresets());
        }

        [Fact]
        public void DeletePreset_ReturnsFalseWhenPresetDoesNotExist()
        {
            Assert.False(service.DeletePreset("Missing"));
        }

        [Fact]
        public void DeletePreset_WhenRepositorySaveFails_ReturnsFalse()
        {
            service.SavePreset(new StreamPreset { Name = "Gaming" }, out _);
            repository.SucceedsSave = false;

            Assert.False(service.DeletePreset("Gaming"));
        }
    }
}
