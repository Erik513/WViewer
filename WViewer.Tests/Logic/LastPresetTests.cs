using System;
using System.IO;
using WViewer.Data.Repositories;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class LastPresetTests
    {
        [Fact]
        public void TheLastPresetIsKeptWhileOtherSettingsChange()
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
            try
            {
                var settings = new ViewSettingsStore(path);
                settings.SaveLastPreset("Evening");
                settings.SaveHideTitleBar(true);

                Assert.Equal("Evening", settings.LoadLastPreset());
                Assert.True(settings.LoadHideTitleBar());
            }
            finally { File.Delete(path); }
        }
    }
}
