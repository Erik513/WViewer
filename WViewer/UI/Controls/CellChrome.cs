using WViewer.Logic.Services;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ErikwnkWFUI;

namespace WViewer.UI.Controls
{
    /// <summary>The collapsed overlay of a cell: a small pill at the top edge. Covers as little of the page as possible.</summary>
    internal sealed class CellHandle : Control
    {
        internal static readonly Size HandleSize = new Size(56, 10);

        internal CellHandle()
        {
            Size = HandleSize;
            Cursor = Cursors.Hand;
            Visible = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            SetStyle(ControlStyles.Selectable, false);
            Rounded.Apply(this, HandleSize.Height / 2);
            UIStyles.Colors.Follow(this, Invalidate);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(UIStyles.Colors.BackgroundDark);
            using (var brush = new SolidBrush(UIStyles.Colors.TextPrimary))
                e.Graphics.FillRectangle(brush, (Width - 24) / 2, (Height - 2) / 2, 24, 2);
        }
    }

    /// <summary>
    /// Lies over a whole cell while something is dragged: a link from outside (it receives the drop, which the page
    /// underneath would otherwise swallow) or another cell that is about to change places with this one.
    /// </summary>
    internal sealed class DropCover : Control
    {
        private string caption = string.Empty;

        internal DropCover()
        {
            Dock = DockStyle.Fill;
            Visible = false;
            AllowDrop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal string Caption => caption;

        /// <summary>The logo of the platform under the cover; owned by <see cref="SiteLogos"/>.</summary>
        internal Image Logo { get; set; }

        /// <summary>What is under the cover: its name and perhaps its title; none shows the caption alone.</summary>
        internal string[] Details { get; private set; } = Array.Empty<string>();

        internal void ShowCaption(string text, params string[] details)
        {
            caption = text;
            Details = details;
            Logo = null;
            Visible = true;
            BringToFront();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(UIStyles.Colors.BackgroundDark);
            using (var pen = new Pen(UIStyles.Colors.TextPrimary, 2) { DashStyle = DashStyle.Dash })
                e.Graphics.DrawRectangle(pen, 6, 6, Math.Max(0, Width - 13), Math.Max(0, Height - 13));

            // One line each, cut at the end where the view is narrow. The first detail names the page and stands out;
            // the caption follows it.
            const TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int width = Math.Max(0, Width - 24);
            using (var large = new Font(Font.FontFamily, Font.Size * 1.8f, FontStyle.Bold))
            {
                int line = Font.Height + 6;
                int head = Details.Length > 0 ? large.Height + 8 : 0;
                int top = (Height - head - line * Math.Max(1, Details.Length)) / 2;
                if (Details.Length > 0)
                {
                    var area = new Rectangle(12, top, width, head);
                    string name = Details[0];
                    if (Logo != null)
                    {
                        // The logo stands for the platform: it goes in front of the channel, both in the middle.
                        int split = name.IndexOf(PageName.Separator, StringComparison.Ordinal);
                        if (split >= 0)
                            name = name.Substring(split + PageName.Separator.Length);
                        int icon = large.Height, space = 10;
                        int text = Math.Min(TextRenderer.MeasureText(name, large).Width, Math.Max(0, width - icon - space));
                        int left = (Width - icon - space - text) / 2;
                        e.Graphics.DrawImage(Logo, new Rectangle(left, top + (head - icon) / 2, icon, icon));
                        area = new Rectangle(left + icon + space, top, text, head);
                    }

                    TextRenderer.DrawText(e.Graphics, name, large, area, UIStyles.Colors.TextPrimary, flags);
                }
                top += head;
                for (int i = 1; i < Details.Length; i++, top += line)
                    TextRenderer.DrawText(e.Graphics, Details[i], Font, new Rectangle(12, top, width, line), UIStyles.Colors.TextSecondary, flags);
                TextRenderer.DrawText(e.Graphics, caption, Font, new Rectangle(12, top, width, line), UIStyles.Colors.TextPrimary, flags);
            }
        }
    }

    internal static class Rounded
    {
        internal static void Apply(Control control, int radius)
        {
            int diameter = Math.Max(2, radius * 2);
            var bounds = new Rectangle(0, 0, control.Width, control.Height);
            using (var path = new GraphicsPath())
            {
                path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
                path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
                path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
                path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
                path.CloseFigure();

                var previous = control.Region;
                control.Region = new Region(path);
                previous?.Dispose();
            }
        }
    }
}
