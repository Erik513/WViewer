using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using WViewer.Logic.Services;
using WViewer.UI.Controls;
using WViewer.UI.Forms;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class ViewBehaviourTests
    {
        [Theory]
        [InlineData("https://www.twitch.tv/somebody", "channel=somebody")]
        [InlineData("https://m.twitch.tv/somebody/videos", "channel=somebody")]
        [InlineData("https://www.twitch.tv/somebody/clip/Funny", "clip=Funny")]
        [InlineData("https://clips.twitch.tv/Funny", "clip=Funny")]
        [InlineData("https://www.twitch.tv/moderator/somebody", "channel=somebody")]
        public void TwitchPagesHaveAPlayer(string url, string expected)
        {
            Assert.True(new PlayerUrlResolver(new YouTubeUrlService()).TryResolvePlayerUrl(url, out string player));
            Assert.Contains(expected, player);
        }

        [Theory]
        [InlineData("https://www.twitch.tv/")]
        [InlineData("https://player.twitch.tv/?channel=somebody")]
        [InlineData("https://clips.twitch.tv/embed?clip=Funny")]
        public void PagesWithoutAPlayerStayAsTheyAre(string url)
        {
            Assert.False(new PlayerUrlResolver(new YouTubeUrlService()).TryResolvePlayerUrl(url, out _));
        }

        [Fact]
        public void FullscreenInTheWindowCoversTheOtherCellsAndGivesThemBack() => OnUiThread(() =>
        {
            using (var grid = new TableLayoutPanel { Size = new Size(800, 600), RowCount = 2, ColumnCount = 2 })
            {
                for (int i = 0; i < 2; i++)
                {
                    grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                }

                var cells = Enumerable.Range(0, 4)
                    .Select(_ => new StreamPanel(new UrlValidator(), new YouTubeUrlService()) { Margin = Padding.Empty })
                    .ToArray();
                for (int i = 0; i < 4; i++)
                    grid.Controls.Add(cells[i], i % 2, i / 2);
                grid.CreateControl();
                grid.PerformLayout();

                var fullscreen = new FullscreenController();
                fullscreen.Enter(grid, cells[3]);
                grid.PerformLayout();
                Assert.Equal(new Size(800, 600), cells[3].Size);
                Assert.All(cells, cell => Assert.Same(grid, cell.Parent));

                fullscreen.ExitIfActive(grid);
                grid.PerformLayout();
                Assert.All(cells, cell => Assert.Equal(new Size(400, 300), cell.Size));
                Assert.Equal(new Point(400, 300), cells[3].Location);
            }
        });

        [Fact]
        public void TheSettingsScrollWhenTheyAreHigherThanThePanel() => OnUiThread(() =>
        {
            using (var host = new Form { ClientSize = new Size(900, 360) })
            {
                var sidebar = new WorkspaceSettingsSidebar(new StreamLayoutService().SupportedLayouts);
                host.Controls.Add(sidebar);
                sidebar.SetStreamAddresses(new string[16], 16);
                host.CreateControl();
                sidebar.PerformLayout();

                var scroll = (ScrollableControl)sidebar.Table.Parent;
                scroll.PerformLayout();
                Assert.True(sidebar.Table.Height > scroll.ClientSize.Height);
                Assert.True(scroll.VerticalScroll.Visible || scroll.DisplayRectangle.Height > scroll.ClientSize.Height);

                var close = sidebar.Controls.OfType<Control>().Single(c => c.Dock == DockStyle.Top).Controls.OfType<Button>().Single();
                Assert.True(close.Left > sidebar.Width / 2 && close.Right <= sidebar.Width, "close button at " + close.Bounds);
            }
        });

        private static void OnUiThread(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }
    }
}
