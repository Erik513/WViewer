using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using Button = System.Windows.Forms.Button;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// One quick link of the list: the logo of its site (a letter where there is none), its name and its address, with the
    /// buttons to edit and delete. It is dragged to another place; the keyboard does the same with Ctrl+Up/Down, edits
    /// with Enter and deletes with Del.
    /// </summary>
    internal sealed class QuickLinkRow : System.Windows.Forms.Panel
    {
        private const int RowHeight = 52;
        private const int GripWidth = 28;
        private const int AvatarSize = 32;

        private readonly Button edit, delete;
        private bool active;
        private Point? pressed;
        private bool dragging;

        internal event Action EditRequested;
        internal event Action DeleteRequested;
        internal event Action<int> MoveRequested;
        internal event Action<QuickLinkRow, Point> Dragged;
        internal event Action<QuickLinkRow> Dropped;

        internal QuickLinkRow(StreamSite site)
        {
            Site = site;
            Height = RowHeight;
            Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Margin = new Padding(0, 0, 0, 6);
            DoubleBuffered = true;
            ResizeRedraw = true;
            TabStop = true;
            SetStyle(ControlStyles.Selectable, true);
            AccessibleName = site.Name;

            edit = LibraryControls.Symbol(UIStyles.Buttons.Presets.Edit, "Edit site", () => EditRequested?.Invoke());
            delete = LibraryControls.Symbol(UIStyles.Buttons.Presets.Delete, "Delete site", () => DeleteRequested?.Invoke());
            foreach (var button in new[] { edit, delete })
            {
                button.Size = new Size(32, 32);
                button.Cursor = Cursors.Default;
                button.MouseLeave += (sender, args) => UpdateHighlight();
                Controls.Add(button);
            }

            SiteLogos.Loaded += OnLogosLoaded;
            UIStyles.Colors.Follow(this, UpdateHighlight);
        }

        internal StreamSite Site { get; }

        private void OnLogosLoaded()
        {
            if (!IsDisposed && !InvokeRequired)
                Invalidate();
        }

        private void UpdateHighlight()
        {
            if (IsDisposed)
                return;

            active = ContainsFocus || (IsHandleCreated && ClientRectangle.Contains(PointToClient(Cursor.Position)));
            BackColor = UIStyles.Colors.BackgroundDark;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (delete == null)
                return;

            delete.Location = new Point(ClientSize.Width - delete.Width - 10, (ClientSize.Height - delete.Height) / 2);
            edit.Location = new Point(delete.Left - edit.Width - 4, delete.Top);
        }

        private static string Domain(string address) =>
            Uri.TryCreate(address, UriKind.Absolute, out Uri uri) && uri.Host.Length > 0
                ? (uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host.Substring(4) : uri.Host) +
                  (uri.AbsolutePath.Length > 1 ? uri.AbsolutePath.TrimEnd('/') : string.Empty)
                : address;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(UIStyles.Colors.BackgroundDark);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            {
                using (var fill = new SolidBrush(active ? UIStyles.Colors.BackgroundMediumElevated : UIStyles.Colors.BackgroundDarkElevated))
                    g.FillPath(fill, path);
                using (var pen = new Pen(active ? UIStyles.Colors.BorderLight : UIStyles.Colors.BorderMedium))
                    g.DrawPath(pen, path);
            }

            // The grip: two columns of dots.
            using (var dots = new SolidBrush(active ? UIStyles.Colors.TextSecondary : UIStyles.Colors.TextMuted))
                for (int row = 0; row < 3; row++)
                    for (int column = 0; column < 2; column++)
                        g.FillEllipse(dots, 10 + column * 6, Height / 2 - 10 + row * 7, 3, 3);

            var avatar = new Rectangle(GripWidth + 4, (Height - AvatarSize) / 2, AvatarSize, AvatarSize);
            var logo = SiteLogos.Find(Site.Url, this);
            if (logo != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(logo, Rectangle.Inflate(avatar, -4, -4));
            }
            else
            {
                using (var path = RoundedRectangle(avatar, 8))
                using (var fill = new SolidBrush(UIStyles.Colors.PrimaryDark))
                    g.FillPath(fill, path);
                string letter = string.IsNullOrEmpty(Site.Name) ? "?" : Site.Name.Substring(0, 1).ToUpperInvariant();
                TextRenderer.DrawText(g, letter, Font, avatar, UIStyles.Colors.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left;
            int left = avatar.Right + 12, width = Math.Max(0, edit.Left - left - 8);
            using (var bold = new Font(Font, FontStyle.Bold))
                TextRenderer.DrawText(g, Site.Name, bold, new Rectangle(left, 6, width, 20), UIStyles.Colors.TextPrimary, flags);
            TextRenderer.DrawText(g, Domain(Site.Url), Font, new Rectangle(left, 26, width, 20), UIStyles.Colors.TextSecondary, flags);
        }

        private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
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

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            UpdateHighlight();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            UpdateHighlight();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            UpdateHighlight();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            UpdateHighlight();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
                return;

            Focus();
            pressed = e.Location;
        }

        // The pointer says "move" over the grip and while a link is carried; elsewhere the row is no handle.
        private void UpdateCursor(Point location) =>
            Cursor = dragging || location.X < GripWidth + AvatarSize ? Cursors.SizeAll : Cursors.Default;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressed != null)
                dragging |= Math.Abs(e.Y - pressed.Value.Y) > SystemInformation.DragSize.Height;
            UpdateCursor(e.Location);
            if (pressed != null && dragging)
                Dragged?.Invoke(this, PointToScreen(e.Location));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool moved = dragging;
            pressed = null;
            dragging = false;
            UpdateCursor(e.Location);
            if (moved)
                Dropped?.Invoke(this);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left)
                EditRequested?.Invoke();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (Focused)
            {
                switch (keyData)
                {
                    case Keys.Control | Keys.Up:
                        MoveRequested?.Invoke(-1);
                        return true;
                    case Keys.Control | Keys.Down:
                        MoveRequested?.Invoke(1);
                        return true;
                    case Keys.Enter:
                        EditRequested?.Invoke();
                        return true;
                    case Keys.Delete:
                        DeleteRequested?.Invoke();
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
