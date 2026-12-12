using System;
using System.IO;
using WViewer.Data.Repositories;
using WViewer.Logic.Models;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class ViewGapsTests
    {
        private static void WithStore(Action<ViewSettingsStore> test)
        {
            string path = Path.Combine(Path.GetTempPath(), "wviewer-" + Guid.NewGuid() + ".txt");
            try
            {
                test(new ViewSettingsStore(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void TheViewsAreSetApartUnlessSaidOtherwise()
        {
            Assert.True(new PresetWindow().ViewGaps);
            WithStore(store => Assert.True(store.LoadViewGaps()));
        }

        [Fact]
        public void TheGapIsRememberedAndTheOtherSettingsStayAsTheyWere()
        {
            WithStore(store =>
            {
                store.SaveHideTitleBar(true);
                store.SaveAdBlocker(true);
                store.SaveLastPreset("Fußball");
                store.SaveViewGaps(false);

                Assert.False(store.LoadViewGaps());
                Assert.True(store.LoadHideTitleBar());
                Assert.True(store.LoadAdBlocker());
                Assert.Equal("Fußball", store.LoadLastPreset());

                // Saving another setting does not bring the gap back.
                store.SaveMaximizeCoversTaskbar(true);
                Assert.False(store.LoadViewGaps());

                store.SaveViewGaps(true);
                Assert.True(store.LoadViewGaps());
            });
        }

        [Fact]
        public void APresetWithoutTheSettingKeepsTheGap()
        {
            // Presets from before the setting have no such element.
            var serializer = new System.Xml.Serialization.XmlSerializer(typeof(PresetWindow));
            using (var reader = new StringReader("<PresetWindow><Width>800</Width><Height>600</Height></PresetWindow>"))
            {
                var window = (PresetWindow)serializer.Deserialize(reader);
                Assert.True(window.ViewGaps);
            }

            using (var writer = new StringWriter())
            {
                serializer.Serialize(writer, new PresetWindow { Width = 800, Height = 600, ViewGaps = false });
                using (var reader = new StringReader(writer.ToString()))
                    Assert.False(((PresetWindow)serializer.Deserialize(reader)).ViewGaps);
            }
        }
    }
}
