using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class ToolbarOrderTests
    {
        [Theory]
        [InlineData(900)]
        [InlineData(260)]
        public void FullscreenIsAlwaysTheButtonAtTheRightEdge(int width)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var host = new Form())
                    using (var toolbar = new CellToolbar { Visible = true })
                    {
                        host.Controls.Add(toolbar);
                        toolbar.Arrange(width, true, true, true, true, true, "https://example.com/");
                        host.Opacity = 0;
                        host.ShowInTaskbar = false;
                        host.StartPosition = FormStartPosition.Manual;
                        host.Location = new System.Drawing.Point(-32000, -32000);
                        host.Show();
                        var rightmost = toolbar.Controls.OfType<Button>().Where(b => b.Visible).OrderBy(b => b.Right).Last();
                        Assert.Equal("Fullscreen (F11)", rightmost.AccessibleName);
                        Assert.Equal(width - 4, rightmost.Right);
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }
    }
}
