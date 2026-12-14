using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Models;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Shows where a view is in its layout: the grid with the place of the view lit and its number next to it. Dragging
    /// it onto another view swaps the two.
    /// </summary>
    internal sealed class ViewSlotIcon : Control
    {
        private readonly TextBox field;
        private readonly StreamLayoutOption layout;
        private readonly int slot;
        private readonly ToolTip toolTip = UIStyles.ToolTips.CreateToolTip();
        private Point? pressed;

        internal ViewSlotIcon(TextBox field, StreamLayoutOption layout, int slot)
        {
            this.field = field;
            this.layout = layout;
            this.slot = slot;
            Size = new Size(72, 32);
            Cursor = Cursors.SizeAll;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            toolTip.SetToolTip(this, Loc.S("Drag onto another view to swap them"));
            AccessibleName = Loc.S("View {0}", slot + 1);
            UIStyles.Colors.Follow(this, Invalidate);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var back = UIStyles.Colors.BackgroundDark;
            g.Clear(back);
            var grid = new Rectangle(0, 2, 44, 28);
            LayoutPicker.DrawGrid(g, grid, layout.Rows, layout.Columns, Color.Gray);

            // The place of this view, lit.
            const int gap = 2;
            int row = slot / layout.Columns, column = slot % layout.Columns;
            int left = grid.Left + column * (grid.Width + gap) / layout.Columns;
            int top = grid.Top + row * (grid.Height + gap) / layout.Rows;
            int right = grid.Left + (column + 1) * (grid.Width + gap) / layout.Columns - gap;
            int bottom = grid.Top + (row + 1) * (grid.Height + gap) / layout.Rows - gap;
            using (var brush = new SolidBrush(UIStyles.Colors.Primary))
                g.FillRectangle(brush, left, top, right - left, bottom - top);

            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (var brush = new SolidBrush(UIStyles.Colors.TextPrimary))
            using (var format = new StringFormat { LineAlignment = StringAlignment.Center })
                g.DrawString((slot + 1).ToString(), Font, brush, new Rectangle(50, 0, 22, Height), format);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressed = e.Button == MouseButtons.Left ? e.Location : (Point?)null;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            pressed = null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressed == null || (e.Button & MouseButtons.Left) == 0)
                return;

            var size = SystemInformation.DragSize;
            if (Math.Abs(e.X - pressed.Value.X) <= size.Width && Math.Abs(e.Y - pressed.Value.Y) <= size.Height)
                return;

            pressed = null;
            LinkDrag.Begin(field, field.Text, allowEmpty: true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                toolTip.Dispose();
            base.Dispose(disposing);
        }
    }
}
