using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using WViewer.Logic.Services;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class ViewPartsTests
    {
        [Fact]
        public void AnEmptyViewHasItsBarAndCardRightAway()
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var panel = new StreamPanel(new UrlValidator(), new YouTubeUrlService()))
                    {
                        var parts = panel.Controls.Cast<Control>().Select(part => part.GetType().Name).ToList();
                        Assert.Contains("CellToolbar", parts);
                        Assert.Contains("LinkCard", parts);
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
