using System;
using System.IO;
using System.Linq;
using WViewer.Data.Repositories;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Tests.Fakes;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class PresetOrderTests
    {
        private readonly PresetService service = new PresetService(new InMemoryPresetRepository(), new StreamLayoutService());

        private void Add(params string[] names)
        {
            foreach (var name in names)
                service.SavePreset(new StreamPreset { Name = name }, out _);
        }

        private string[] Stored() => service.LoadPresets().Select(preset => preset.Name).ToArray();

        [Fact]
        public void ANewPresetComesLastAndASavedOneKeepsItsPlace()
        {
            Add("B", "A", "C");
            Assert.Equal(new[] { "B", "A", "C" }, Stored());

            service.SavePreset(new StreamPreset { Name = "A", LayoutName = "2x2" }, out _);

            Assert.Equal(new[] { "B", "A", "C" }, Stored());
            Assert.Equal("2x2", service.LoadPresets()[1].LayoutName);
        }

        [Fact]
        public void ReorderingStoresTheGivenOrderAndKeepsTheOthersBehindIt()
        {
            Add("A", "B", "C", "D");
            int told = 0;
            service.OrderChanged += () => told++;

            Assert.True(service.ReorderPresets(new[] { "c", "A", "unknown" }));

            Assert.Equal(new[] { "C", "A", "B", "D" }, Stored());
            Assert.Equal(1, told);
        }

        [Fact]
        public void UsingAPresetPutsItFirstInTheLastUsedOrderAndSavingKeepsThat()
        {
            Add("A", "B", "C");
            service.MarkUsed("B");
            service.MarkUsed("C");
            service.MarkUsed("B");

            Assert.Equal(new[] { "B", "C", "A" }, PresetOrder.Names(service.LoadPresets(), PresetSortMode.LastUsed));

            // A window saves its preset without knowing when it was used.
            service.SavePreset(new StreamPreset { Name = "B", LayoutName = "1x2" }, out _);
            Assert.Equal(new[] { "B", "C", "A" }, PresetOrder.Names(service.LoadPresets(), PresetSortMode.LastUsed));
            Assert.False(service.MarkUsed("missing"));
        }

        [Fact]
        public void TheModesSortByStoreNameOrUse()
        {
            Add("b", "C", "a");
            var presets = service.LoadPresets();

            Assert.Equal(new[] { "b", "C", "a" }, PresetOrder.Names(presets, PresetSortMode.Manual));
            Assert.Equal(new[] { "a", "b", "C" }, PresetOrder.Names(presets, PresetSortMode.Name));
            // Nothing used yet: the order of the store stays.
            Assert.Equal(new[] { "b", "C", "a" }, PresetOrder.Names(presets, PresetSortMode.LastUsed));
        }

        [Fact]
        public void TheSortModeIsRememberedWithTheOtherViewSettings()
        {
            string path = Path.Combine(Path.GetTempPath(), "wviewer-" + Guid.NewGuid() + ".txt");
            try
            {
                var store = new ViewSettingsStore(path);
                Assert.Equal(PresetSortMode.Manual, store.LoadPresetSort());

                store.SaveHideTitleBar(true);
                store.SavePresetSort(PresetSortMode.LastUsed);
                store.SaveViewGaps(false);

                Assert.Equal(PresetSortMode.LastUsed, store.LoadPresetSort());
                Assert.True(store.LoadHideTitleBar());
                Assert.False(store.LoadViewGaps());
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
