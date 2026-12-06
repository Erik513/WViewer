using System.Windows.Forms;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class DroppedTextReaderTests
    {
        [Fact]
        public void RecognizesBrowserUrlFormatsAndPrefersUnicodeUrl()
        {
            var data = new DataObject();
            data.SetData(DataFormats.Text, "Link title");
            data.SetData("UniformResourceLocator", "https://example.org/ansi");
            data.SetData("UniformResourceLocatorW", "https://example.org/unicode\0");

            Assert.True(DroppedTextReader.CanRead(data));
            Assert.Equal("https://example.org/unicode", DroppedTextReader.GetText(data));
        }

        [Fact]
        public void WebOnlyFieldsIgnoreFileDrops()
        {
            var data = new DataObject();
            data.SetData(DataFormats.FileDrop, new[] { @"C:\example.html" });

            Assert.False(DroppedTextReader.CanRead(data, allowFiles: false));
            Assert.Empty(DroppedTextReader.GetText(data, allowFiles: false));
            Assert.Equal("file:///C:/example.html", DroppedTextReader.GetText(data));
        }
    }
}
