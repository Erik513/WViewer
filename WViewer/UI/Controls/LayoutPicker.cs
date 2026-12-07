using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Logic.Models;

namespace WViewer.UI.Controls
{
    /// <summary>The layouts as small pictures of their grid, one click chooses.</summary>
    internal sealed class LayoutPicker : Control
    {
        private const int TileWidth = 48;
        private const int TileHeight = 40;

        private readonly List<StreamLayoutOption> layouts;
        private readonly ToolTip toolTip = UIStyles.ToolTips.CreateToolTip();
        private readonly int columns;
        private string selected = "1x1";
        private int hovered = -1;

        internal event Action<StreamLayoutOption> LayoutChosen;

        internal LayoutPicker(IEnumerable<StreamLayoutOption> options, int columns = 4)
        {
            // By size, so that similar layouts stand next to each other.
            layouts = new List<StreamLayoutOption>(options);
            layouts.Sort((a, b) => a.CellCount != b.CellCount ? a.CellCount.CompareTo(b.CellCount) : a.Rows.CompareTo(b.Rows));
            this.columns = columns;
            Size = new Size(columns * TileWidth, ((layouts.Count + columns - 1) / columns) * TileHeight);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UIStyles.Colors.Follow(this, Invalidate);
        }

        internal string Selected
        {
            get => selected;
            set
            {
                selected = value;
                Invalidate();
            }
        }

        /// <summary>The grid of a layout, drawn into <paramref name="bounds"/>.</summary>
        internal static void DrawGrid(Graphics graphics, Rectangle bounds, int rows, int cols, Color color)
        {
            const int gap = 2;
            using (var brush = new SolidBrush(color))
            {
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int left = bounds.Left + c * (bounds.Width + gap) / cols;
                        int top = bounds.Top + r * (bounds.Height + gap) / rows;
                        int right = bounds.Left + (c + 1) * (bounds.Width + gap) / cols - gap;
                        int bottom = bounds.Top + (r + 1) * (bounds.Height + gap) / rows - gap;
                        graphics.FillRectangle(brush, left, top, right - left, bottom - top);
                    }
                }
            }
        }

        private Rectangle TileBounds(int index) =>
            new Rectangle(index % columns * TileWidth, index / columns * TileHeight, TileWidth, TileHeight);

        private int IndexAt(Point point)
        {
            for (int index = 0; index < layouts.Count; index++)
                if (TileBounds(index).Contains(point))
                    return index;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(UIStyles.Colors.BackgroundDark);
            for (int index = 0; index < layouts.Count; index++)
            {
                var layout = layouts[index];
                Rectangle tile = TileBounds(index);
                bool isSelected = layout.DisplayName == selected;

                if (index == hovered || isSelected)
                    using (var pen = new Pen(isSelected ? UIStyles.Colors.TextPrimary : UIStyles.Colors.BackgroundMedium, 2))
                        e.Graphics.DrawRectangle(pen, tile.X + 2, tile.Y + 2, tile.Width - 5, tile.Height - 5);

                Color color = isSelected || index == hovered ? UIStyles.Colors.TextPrimary : Color.Gray;
                DrawGrid(e.Graphics, Rectangle.Inflate(tile, -9, -9), layout.Rows, layout.Columns, color);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = IndexAt(e.Location);
            if (index == hovered)
                return;

            hovered = index;
            toolTip.SetToolTip(this, index < 0 ? string.Empty : layouts[index].DisplayName);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = -1;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int index = IndexAt(e.Location);
            if (e.Button != MouseButtons.Left || index < 0)
                return;

            Selected = layouts[index].DisplayName;
            LayoutChosen?.Invoke(layouts[index]);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                toolTip.Dispose();
            base.Dispose(disposing);
        }
    }
}
