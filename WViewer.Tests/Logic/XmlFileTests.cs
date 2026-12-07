using System;
using System.IO;
using WViewer.Data.Repositories;
using WViewer.Logic.Models;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class XmlFileTests
    {
        [Fact]
        public void ADamagedFileIsKeptBeforeItIsOverwritten()
        {
            string path = Path.Combine(Path.GetTempPath(), "wviewer-" + Guid.NewGuid() + ".xml");
            try
            {
                File.WriteAllText(path, "<WViewerPresets><Preset>");
                var repository = new XmlPresetRepository(path);

                Assert.Empty(repository.LoadPresets());
                Assert.True(repository.SavePresets(new[] { new StreamPreset { Name = "New" } }));

                Assert.Equal("<WViewerPresets><Preset>", File.ReadAllText(path + ".damaged"));
                Assert.Equal("New", Assert.Single(repository.LoadPresets()).Name);
                Assert.False(File.Exists(path + ".tmp"));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".damaged");
            }
        }
    }
}
