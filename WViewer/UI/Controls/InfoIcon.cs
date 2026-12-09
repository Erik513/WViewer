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
            Size = new Size(24, 24);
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
            TextRenderer.DrawText(e.Graphics, UIStyles.Symbols.Info, font, ClientRectangle,
                hovered ? UIStyles.Colors.TextPrimary : UIStyles.Colors.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                font.Dispose();
            base.Dispose(disposing);
        }
    }
}
