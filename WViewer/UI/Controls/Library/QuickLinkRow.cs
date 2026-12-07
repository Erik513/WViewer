using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Logic.Models;
using Button = System.Windows.Forms.Button;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// One quick link of the list: name and address, with edit and delete under the pointer or the focus. It is
    /// dragged to another place; the keyboard does the same with Ctrl+Up/Down, edits with Enter and deletes with Del.
    /// </summary>
    internal sealed class QuickLinkRow : System.Windows.Forms.Panel
    {
        private const int RowHeight = 36;
        private const int GripWidth = 28;
        private const int NameWidth = 180;

        private readonly Button edit, delete;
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
            Margin = new Padding(0, 0, 0, 2);
            Cursor = Cursors.SizeNS;
            DoubleBuffered = true;
            ResizeRedraw = true;
            TabStop = true;
            SetStyle(ControlStyles.Selectable, true);
            AccessibleName = site.Name;

            edit = LibraryControls.Symbol(UIStyles.Buttons.Presets.Edit, "Edit site", () => EditRequested?.Invoke());
            delete = LibraryControls.Symbol(UIStyles.Buttons.Presets.Delete, "Delete site", () => DeleteRequested?.Invoke());
            foreach (var button in new[] { edit, delete })
            {
                button.Size = new Size(28, 28);
                button.Cursor = Cursors.Default;
                button.Visible = false;
                button.MouseLeave += (sender, args) => UpdateHighlight();
                button.LostFocus += (sender, args) => UpdateHighlight();
                Controls.Add(button);
            }

            UIStyles.Colors.Follow(this, UpdateHighlight);
        }

        internal StreamSite Site { get; }

        private void UpdateHighlight()
        {
            if (IsDisposed)
                return;

            bool active = ContainsFocus || (IsHandleCreated && ClientRectangle.Contains(PointToClient(Cursor.Position)));
            edit.Visible = delete.Visible = active;
            BackColor = active ? UIStyles.Colors.BackgroundDarkElevated : UIStyles.Colors.BackgroundDark;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (delete == null)
                return;

            delete.Location = new Point(ClientSize.Width - delete.Width - 4, (ClientSize.Height - delete.Height) / 2);
            edit.Location = new Point(delete.Left - edit.Width - 4, delete.Top);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics, "≡", Font, new Rectangle(0, 0, GripWidth, Height),
                UIStyles.Colors.TextMuted, flags | TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(e.Graphics, Site.Name, Font, new Rectangle(GripWidth, 0, NameWidth, Height),
                UIStyles.Colors.TextPrimary, flags);
            int left = GripWidth + NameWidth + 8;
            TextRenderer.DrawText(e.Graphics, Site.Url, Font,
                new Rectangle(left, 0, Math.Max(0, Width - left - 72), Height), UIStyles.Colors.TextSecondary, flags);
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

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressed == null)
                return;

            dragging |= Math.Abs(e.Y - pressed.Value.Y) > SystemInformation.DragSize.Height;
            if (dragging)
                Dragged?.Invoke(this, PointToScreen(e.Location));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool moved = dragging;
            pressed = null;
            dragging = false;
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
    }
}
