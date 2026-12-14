using System;
using System.IO;
using System.Linq;
using WViewer.Data.Repositories;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class SiteSortTests
    {
        [Fact]
        public void QuickLinksAreSortedByTheSameModesAsPresetsAndUseIsRemembered()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xml");
            try
            {
                var service = new StreamSiteService(new XmlStreamSiteRepository(path), new UrlValidator());
                service.SaveSite(new StreamSite("Aaa", "https://aaa.example/"), "", out _);
                Assert.Equal(new[] { "Twitch", "YouTube", "Aaa" }, SiteOrder.Apply(service.LoadSites(), PresetSortMode.Manual).Select(site => site.Name));
                Assert.Equal(new[] { "Aaa", "Twitch", "YouTube" }, SiteOrder.Apply(service.LoadSites(), PresetSortMode.Name).Select(site => site.Name));

                Assert.True(service.MarkUsed("https://www.youtube.com/"));
                Assert.True(service.MarkUsed("https://aaa.example/"));
                Assert.Equal(new[] { "Aaa", "YouTube", "Twitch" }, SiteOrder.Apply(service.LoadSites(), PresetSortMode.LastUsed).Select(site => site.Name));

                // Editing a link does not forget when it was used.
                service.SaveSite(new StreamSite("Bbb", "https://aaa.example/"), "https://aaa.example/", out _);
                Assert.Equal("Bbb", SiteOrder.Apply(service.LoadSites(), PresetSortMode.LastUsed).First().Name);
                Assert.False(service.MarkUsed("https://unknown.example/"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void TheSortModeOfTheQuickLinksIsKeptApartFromThatOfThePresets()
        {
            string path = Path.Combine(Path.GetTempPath(), "wviewer-" + Guid.NewGuid() + ".txt");
            try
            {
                var store = new ViewSettingsStore(path);
                store.SavePresetSort(PresetSortMode.Name);
                store.SaveSiteSort(PresetSortMode.LastUsed);

                Assert.Equal(PresetSortMode.Name, store.LoadPresetSort());
                Assert.Equal(PresetSortMode.LastUsed, store.LoadSiteSort());
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
