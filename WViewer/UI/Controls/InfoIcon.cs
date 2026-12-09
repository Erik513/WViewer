using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;

namespace WViewer.UI.Controls
{
    /// <summary>A small "i" next to a setting; an info popup attached to it explains the setting on hover.</summary>
    internal sealed class InfoIcon : Control
    {
        private readonly Font font;
        private bool hovered;

        internal InfoIcon()
        {
            Size = new Size(28, 28);
            TabStop = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            font = new Font(UIStyles.Symbols.GetFontName(UIStyles.Symbols.Info), 12f, GraphicsUnit.Point);
            UIStyles.Colors.Follow(this, Invalidate);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            // Smooth grey edges: the colored ones of ClearType look cut off on a transparent background.
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (var brush = new SolidBrush(hovered ? UIStyles.Colors.TextPrimary : UIStyles.Colors.TextSecondary))
            using (var format = new StringFormat(StringFormat.GenericTypographic)
                { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                e.Graphics.DrawString(UIStyles.Symbols.Info, font, brush, new RectangleF(0, 0, Width, Height), format);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                font.Dispose();
            base.Dispose(disposing);
        }
    }
}
