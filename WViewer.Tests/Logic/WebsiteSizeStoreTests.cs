using System;
using System.IO;
using WViewer.Data.SystemServices;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class WebsiteSizeStoreTests : IDisposable
    {
        private readonly string directory = Path.Combine(Path.GetTempPath(), "WViewer.Tests", Guid.NewGuid().ToString("N"));
        private string FilePath => Path.Combine(directory, "website-sizes.xml");

        [Fact]
        public void SaveReplacesMatchingNameAndDeleteKeepsOtherFormats()
        {
            var store = new WebsiteSizeStore(FilePath);
            Assert.True(store.Save(new WebsiteSize { Name = "Portrait", Width = 400, Height = 800, Mobile = true }));
            Assert.True(store.Save(new WebsiteSize { Name = "Wide", Width = 1280, Height = 720 }));
            Assert.True(store.Save(new WebsiteSize { Name = "portrait", Width = 420, Height = 800, Mobile = true }));

            var reloaded = new WebsiteSizeStore(FilePath);
            Assert.Equal(2, reloaded.Load().Count);
            Assert.Contains(reloaded.Load(), item => item.Name == "portrait" && item.Width == 420 && item.Mobile);
            Assert.True(reloaded.Delete("PORTRAIT"));
            Assert.False(reloaded.Delete("portrait"));
            Assert.Equal("Wide", Assert.Single(new WebsiteSizeStore(FilePath).Load()).Name);
        }

        [Fact]
        public void ExistingFormatsWithoutMobileFieldContinueToLoad()
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(FilePath, "<ArrayOfWebsiteSize><WebsiteSize><Name>Legacy</Name><Width>640</Width><Height>480</Height></WebsiteSize></ArrayOfWebsiteSize>");

            var format = Assert.Single(new WebsiteSizeStore(FilePath).Load());
            Assert.Equal("Legacy", format.Name);
            Assert.False(format.Mobile);
        }

        [Fact]
        public void RejectsInvalidSizeBeforeWriting()
        {
            var store = new WebsiteSizeStore(FilePath);
            Assert.False(store.Save(new WebsiteSize { Name = "Invalid", Width = 10, Height = 480 }));
            Assert.False(File.Exists(FilePath));
        }

        public void Dispose()
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
