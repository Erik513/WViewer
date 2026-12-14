using System;
using System.IO;
using WViewer.Data.Repositories;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class XmlFileTests : IDisposable
    {
        public class Sample
        {
            public string Name { get; set; }
        }

        private readonly string folder = Path.Combine(Path.GetTempPath(), "WViewerXmlFile-" + Guid.NewGuid().ToString("N"));

        private string PathOf(string name) => Path.Combine(folder, name);

        public void Dispose()
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }

        [Fact]
        public void ASavedFileComesBackAsItWas()
        {
            string path = PathOf("data.xml");

            Assert.True(XmlFile.Save(path, new Sample { Name = "Fußball" }));

            Assert.Equal("Fußball", XmlFile.Load<Sample>(path).Name);
        }

        [Fact]
        public void SavingCreatesTheFolderAndLeavesNoTemporaryFile()
        {
            string path = PathOf(Path.Combine("deeper", "data.xml"));

            XmlFile.Save(path, new Sample { Name = "a" });

            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));
        }

        [Fact]
        public void SavingAgainReplacesTheContent()
        {
            string path = PathOf("data.xml");
            XmlFile.Save(path, new Sample { Name = "first" });

            XmlFile.Save(path, new Sample { Name = "second" });

            Assert.Equal("second", XmlFile.Load<Sample>(path).Name);
        }

        [Fact]
        public void ALackingFileGivesNothing()
        {
            Assert.Null(XmlFile.Load<Sample>(PathOf("none.xml")));
        }

        [Fact]
        public void ABrokenFileGivesNothingAndIsKeptAsACopy()
        {
            Directory.CreateDirectory(folder);
            string path = PathOf("data.xml");
            File.WriteAllText(path, "this is not xml");

            Assert.Null(XmlFile.Load<Sample>(path));

            Assert.Equal("this is not xml", File.ReadAllText(path + XmlFile.DamagedSuffix));
        }

        [Fact]
        public void AFileThatCannotBeWrittenReportsIt()
        {
            Directory.CreateDirectory(folder);
            // A folder in the place of the file cannot be replaced by it.
            Directory.CreateDirectory(PathOf("data.xml"));

            Assert.False(XmlFile.Save(PathOf("data.xml"), new Sample { Name = "a" }));
        }
    }
}
