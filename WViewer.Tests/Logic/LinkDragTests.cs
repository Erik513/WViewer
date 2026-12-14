using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.UI.Controls;
using Xunit;

namespace WViewer.Tests.Logic
{
    public sealed class LinkDragTests
    {
        private const int Move = 0x0200, Down = 0x0201, Up = 0x0202;

        private static Message Mouse(TextBox box, int msg, Point at, bool left = true) => new Message
        {
            HWnd = box.Handle,
            Msg = msg,
            WParam = (IntPtr)(left ? 1 : 0),
            LParam = (IntPtr)((at.Y << 16) | (at.X & 0xFFFF))
        };

        private static bool Send(TextBox box, int msg, Point at, bool left = true)
        {
            var message = Mouse(box, msg, at, left);
            return LinkDrag.PreFilter(ref message);
        }

        private static void Run(Action test)
        {
            Exception failure = null;
            var thread = new Thread(() => { try { test(); } catch (Exception ex) { failure = ex; } });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.True(failure == null, failure?.ToString());
        }

        [Fact]
        public void AClickSelectsTheWholeLinkAndPressingOnItCarriesItWithoutLosingTheSelection()
        {
            Run(() =>
            {
                var dragged = new List<string>();
                LinkDrag.BeginHook = (field, text) => dragged.Add(text);
                try
                {
                    using (var host = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000) })
                    {
                        var box = UIStyles.TextBoxes.CreateStandard("https://example.com/a", "x");
                        var other = new TextBox { Top = 40 };
                        host.Controls.Add(box);
                        host.Controls.Add(other);
                        host.Show();
                        other.Focus();
                        LinkDrag.EnableSource(box, selectOnClick: true);

                        // The first click: the press is taken, the click selects all.
                        Assert.True(Send(box, Down, new Point(10, 5)));
                        Assert.True(Send(box, Up, new Point(10, 5), left: false));
                        Assert.True(box.TextLength == box.SelectionLength, $"sel={box.SelectionLength} focused={box.Focused}");

                        // Pressing on the selected link and moving away carries it; the selection stays.
                        Assert.True(Send(box, Down, new Point(10, 5)));
                        Assert.Equal(box.TextLength, box.SelectionLength);
                        Assert.True(Send(box, Move, new Point(11, 5)));
                        Assert.Empty(dragged);
                        Assert.True(Send(box, Move, new Point(60, 40)));
                        Assert.Equal(new[] { "https://example.com/a" }, dragged);
                        Assert.Equal(box.TextLength, box.SelectionLength);
                    }
                }
                finally { LinkDrag.BeginHook = null; }
            });
        }
    }
}
