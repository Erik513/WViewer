using System;
using System.Drawing;
using System.Windows.Forms;
using WViewer.Logic.Services;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Shows only the site and the channel (in bold) of the address of a field while the field is not being edited;
    /// this lies on top of it and makes way for the full address on a click.
    /// </summary>
    internal sealed class AddressHighlight : Control
    {
        private readonly TextBox field;

        private AddressHighlight(TextBox field)
        {
            this.field = field;
            Dock = DockStyle.Fill;
            Cursor = Cursors.IBeam;
            AllowDrop = true;
            TabStop = false;
            SetStyle(ControlStyles.Selectable, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal static void Apply(TextBox field)
        {
            var highlight = new AddressHighlight(field);
            field.Controls.Add(highlight);
            field.TextChanged += (sender, args) => highlight.Refit(field.Focused);
            field.GotFocus += (sender, args) => highlight.Refit(true);
            field.LostFocus += (sender, args) => highlight.Refit(false);
            field.BackColorChanged += (sender, args) => highlight.Invalidate();
            field.ForeColorChanged += (sender, args) => highlight.Invalidate();
            SiteLogos.Loaded += highlight.OnLogoLoaded;
            highlight.Disposed += (sender, args) => SiteLogos.Loaded -= highlight.OnLogoLoaded;
            highlight.Refit(false);
        }

        private void OnLogoLoaded()
        {
            if (!IsDisposed && !InvokeRequired)
                Invalidate();
        }

        private void Refit(bool editing)
        {
            // Only where the address names a channel; every other link stays as it is.
            Visible = !editing && IsWebAddress(field.Text) && PageName.From(field.Text).Contains(PageName.Separator);
            Invalidate();
        }

        private static bool IsWebAddress(string text) =>
            Uri.TryCreate(text, UriKind.Absolute, out Uri uri) && WebsiteAddress.IsWebUri(uri);

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(field.BackColor);
            string described = PageName.From(field.Text);
            int split = described.IndexOf(PageName.Separator, StringComparison.Ordinal);
            string site = split < 0 ? string.Empty : described.Substring(0, split + PageName.Separator.Length);
            string name = described.Substring(site.Length);
            // The logo next to the field says which platform it is.
            if (split >= 0 && SiteLogos.Find(field.Text, field) != null)
                site = string.Empty;

            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            using (var bold = new Font(field.Font, FontStyle.Bold))
            {
                int x = 1 + (site.Length == 0 ? 0 : TextRenderer.MeasureText(e.Graphics, site, field.Font, new Size(int.MaxValue, Height),
                    flags & ~TextFormatFlags.EndEllipsis).Width);
                TextRenderer.DrawText(e.Graphics, site, field.Font, new Rectangle(1, 0, Math.Max(0, Width - 1), Height), field.ForeColor, flags);
                TextRenderer.DrawText(e.Graphics, name, bold, new Rectangle(x, 0, Math.Max(0, Width - x), Height), field.ForeColor, flags);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Visible = false;
            field.Focus();
            field.SelectAll();
        }

        // A link dragged here is meant for the field.
        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            Visible = false;
        }
    }
}
