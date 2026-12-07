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

        internal void ShowCaption(string text)
        {
            caption = text;
            Visible = true;
            BringToFront();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(UIStyles.Colors.BackgroundDark);
            using (var pen = new Pen(UIStyles.Colors.TextPrimary, 2) { DashStyle = DashStyle.Dash })
                e.Graphics.DrawRectangle(pen, 6, 6, Math.Max(0, Width - 13), Math.Max(0, Height - 13));

            TextRenderer.DrawText(e.Graphics, caption, Font, ClientRectangle, UIStyles.Colors.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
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
