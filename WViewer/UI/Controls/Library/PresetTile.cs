using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Models;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// A preset as a card: the grid of its layout, its name, how many sites it has and their logos. A click loads it, the
    /// symbol in the corner (or the right mouse button) opens the menu, dragging puts it in another place. The keyboard
    /// does the same: Enter loads, Ctrl+Arrow moves, Del deletes, Shift+F10 opens the menu.
    /// </summary>
    internal sealed class PresetTile : Control
    {
        internal const int TileWidth = 216;
        internal const int TileHeight = 124;
        private const int MenuSize = 28;

        private StreamPreset preset;
        private StreamLayoutOption layout;
        private bool active, hovered, overMenu;
        private Point? pressed;
        private bool dragging;

        internal event Action<PresetTile> Activated;
        internal event Action<PresetTile, Point> MenuRequested;
        internal event Action<PresetTile, int> MoveRequested;
        internal event Action<PresetTile> DeleteRequested;
        internal event Action<PresetTile, Point> Dragged;
        internal event Action<PresetTile> Dropped;

        internal PresetTile()
        {
            Size = new Size(TileWidth, TileHeight);
            Margin = new Padding(0, 0, 12, 12);
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
            UIStyles.Colors.Follow(this, Invalidate);
            SiteLogos.Loaded += OnLogosLoaded;
        }

        internal string PresetName => preset?.Name ?? string.Empty;

        internal bool Active
        {
            get => active;
            set
            {
                if (active == value)
                    return;
                active = value;
                Invalidate();
            }
        }

        internal void Set(StreamPreset value, StreamLayoutOption option, bool isActive)
        {
            preset = value;
            layout = option;
            active = isActive;
            AccessibleName = value.Name;
            Invalidate();
        }

        private Rectangle MenuBounds => new Rectangle(Width - MenuSize - 6, 6, MenuSize, MenuSize);

        private void OnLogosLoaded()
        {
            if (!IsDisposed && !InvokeRequired)
                Invalidate();
        }

        private static GraphicsPath Round(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UIStyles.Colors.BackgroundDark);
            if (preset == null)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(1, 1, Width - 3, Height - 3);
            bool lit = hovered || Focused;
            using (var path = Round(bounds, 8))
            {
                using (var fill = new SolidBrush(lit ? UIStyles.Colors.BackgroundMediumElevated : UIStyles.Colors.BackgroundDarkElevated))
                    g.FillPath(fill, path);
                using (var pen = new Pen(active ? UIStyles.Colors.Primary : lit ? UIStyles.Colors.BorderLight : UIStyles.Colors.BorderMedium, active ? 2 : 1))
                    g.DrawPath(pen, path);
            }

            g.SmoothingMode = SmoothingMode.None;
            if (layout != null)
                LayoutPicker.DrawGrid(g, new Rectangle(16, 16, 56, 36), layout.Rows, layout.Columns,
                    active ? UIStyles.Colors.PrimaryLight : Color.Gray);

            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left;
            if (active)
                TextRenderer.DrawText(g, Loc.S("In use"), Font, new Rectangle(82, 16, Width - 82 - MenuSize - 12, 36),
                    UIStyles.Colors.PrimaryLight, flags);

            using (var bold = new Font(Font, FontStyle.Bold))
                TextRenderer.DrawText(g, preset.Name, bold, new Rectangle(16, 58, Width - 32, 22), UIStyles.Colors.TextPrimary, flags);

            int sites = preset.StreamUrls.Count(url => !string.IsNullOrWhiteSpace(url));
            string detail = (layout?.DisplayName ?? preset.LayoutName) + "  ·  " + Loc.S("Sites: {0}", sites);
            TextRenderer.DrawText(g, detail, Font, new Rectangle(16, 80, Width - 32, 18), UIStyles.Colors.TextSecondary, flags);

            // The logos of the first sites, each only once.
            int left = 16;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            foreach (var logo in preset.StreamUrls.Where(url => !string.IsNullOrWhiteSpace(url))
                .Select(url => SiteLogos.Find(url, this)).Where(image => image != null).Distinct().Take(6))
            {
                g.DrawImage(logo, new Rectangle(left, 100, 16, 16));
                left += 22;
            }

            if (lit || overMenu)
            {
                var menu = MenuBounds;
                if (overMenu)
                    using (var path = Round(menu, 5))
                    using (var back = new SolidBrush(UIStyles.Colors.BackgroundLight))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.FillPath(back, path);
                    }

                TextRenderer.DrawText(g, "", SymbolFont, menu, UIStyles.Colors.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private static readonly Font SymbolFont = new Font("Segoe MDL2 Assets", 11f);

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = overMenu = false;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool over = MenuBounds.Contains(e.Location);
            if (over != overMenu)
            {
                overMenu = over;
                Invalidate();
            }

            if (pressed == null)
                return;

            var size = SystemInformation.DragSize;
            dragging |= Math.Abs(e.X - pressed.Value.X) > size.Width || Math.Abs(e.Y - pressed.Value.Y) > size.Height;
            Cursor = dragging ? Cursors.SizeAll : Cursors.Hand;
            if (dragging)
                Dragged?.Invoke(this, PointToScreen(e.Location));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button == MouseButtons.Left && !MenuBounds.Contains(e.Location))
                pressed = e.Location;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool moved = dragging, started = pressed != null;
            pressed = null;
            dragging = false;
            Cursor = Cursors.Hand;
            if (e.Button == MouseButtons.Right || (e.Button == MouseButtons.Left && MenuBounds.Contains(e.Location)))
                MenuRequested?.Invoke(this, PointToScreen(e.Location));
            else if (moved)
                Dropped?.Invoke(this);
            else if (e.Button == MouseButtons.Left && started && ClientRectangle.Contains(e.Location))
                Activated?.Invoke(this);
        }

        protected override bool IsInputKey(Keys keyData) =>
            (keyData & ~Keys.Modifiers) == Keys.Left || (keyData & ~Keys.Modifiers) == Keys.Right || base.IsInputKey(keyData);

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Focused)
            {
                switch (keyData)
                {
                    case Keys.Enter:
                        Activated?.Invoke(this);
                        return true;
                    case Keys.Delete:
                        DeleteRequested?.Invoke(this);
                        return true;
                    case Keys.Control | Keys.Left:
                    case Keys.Control | Keys.Up:
                        MoveRequested?.Invoke(this, -1);
                        return true;
                    case Keys.Control | Keys.Right:
                    case Keys.Control | Keys.Down:
                        MoveRequested?.Invoke(this, 1);
                        return true;
                    case Keys.Apps:
                    case Keys.Shift | Keys.F10:
                        MenuRequested?.Invoke(this, PointToScreen(new Point(MenuBounds.Left, MenuBounds.Bottom)));
                        return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                SiteLogos.Loaded -= OnLogosLoaded;
            base.Dispose(disposing);
        }
    }
}
