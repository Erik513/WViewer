using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Links between text fields: the link of a field is dragged out of it without selecting it first, and a field
    /// that takes links swaps its link with the field a link was dragged from.
    /// </summary>
    internal static class LinkDrag
    {
        private const string FieldFormat = "WViewer.LinkField";

        /// <summary>
        /// Dragging the text of a field starts a drag of its link, unless the field is being edited. With
        /// <paramref name="selectOnClick"/> a click into the field selects the whole link, which can then be dragged at once.
        /// </summary>
        /// <remarks>
        /// The box moves its caret in the very press, before any event: the press that is to start a drag is therefore
        /// taken before the box sees it (and given to it again as a caret placement when no drag follows).
        /// </remarks>
        internal static void EnableSource(TextBox field, bool selectOnClick = false)
        {
            if (!Filter.Fields.ContainsKey(field))
                Filter.Fields[field] = selectOnClick;
            if (!Filter.Installed)
            {
                Filter.Installed = true;
                Filter.Instance = new Filter();
                Application.AddMessageFilter(Filter.Instance);
            }

            field.Disposed += (sender, args) => Filter.Fields.Remove(field);
        }

        /// <summary>What the message loop does with every message: true when a field took it. For tests, which send none.</summary>
        internal static bool PreFilter(ref Message m) => Filter.Instance != null && Filter.Instance.PreFilterMessage(ref m);

        /// <summary>The hook of a test in place of the real drag, which does not return before it is over.</summary>
        internal static Action<TextBox, string> BeginHook;

        private sealed class Filter : IMessageFilter
        {
            private const int WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, MK_LBUTTON = 1;

            internal static bool Installed;
            internal static Filter Instance;
            internal static readonly Dictionary<TextBox, bool> Fields = new Dictionary<TextBox, bool>();

            private TextBox tracked;
            private Point start;
            private bool fromOutside, selectOnClick;

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_LBUTTONDOWN && m.Msg != WM_MOUSEMOVE && m.Msg != WM_LBUTTONUP)
                    return false;

                var point = new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF));
                if (m.Msg == WM_LBUTTONDOWN)
                    return Press(m.HWnd, point);

                if (tracked == null || tracked.IsDisposed || !tracked.IsHandleCreated || m.HWnd != tracked.Handle)
                    return false;

                if (m.Msg == WM_MOUSEMOVE)
                {
                    if (((long)m.WParam & MK_LBUTTON) == 0)
                    {
                        Release();
                        return false;
                    }

                    var size = SystemInformation.DragSize;
                    if (Math.Abs(point.X - start.X) <= size.Width && Math.Abs(point.Y - start.Y) <= size.Height)
                        return true;

                    var field = tracked;
                    bool select = selectOnClick;
                    Release();
                    Begin(field, field.Text);
                    if (select && !field.IsDisposed && field.Focused)
                        field.SelectAll();
                    return true;
                }

                // Released without a drag: a click.
                var clicked = tracked;
                bool keepAll = fromOutside && selectOnClick;
                Release();
                if (!keepAll)
                    clicked.Select(clicked.GetCharIndexFromPosition(point), 0);
                return true;
            }

            private bool Press(IntPtr handle, Point point)
            {
                TextBox field = null;
                foreach (var pair in Fields)
                    if (pair.Key.IsHandleCreated && pair.Key.Handle == handle)
                    {
                        field = pair.Key;
                        break;
                    }

                if (field == null || !field.Enabled || field.TextLength == 0)
                    return false;

                bool outside = !field.Focused;
                bool select = Fields[field];
                bool whole = field.SelectionLength == field.TextLength;
                if (!outside && !(select && whole))
                    return false;

                if (outside)
                {
                    field.Focus();
                    if (select)
                        field.SelectAll();
                }

                tracked = field;
                start = point;
                fromOutside = outside;
                selectOnClick = select;
                field.Capture = true;
                return true;
            }

            private void Release()
            {
                if (tracked != null && !tracked.IsDisposed)
                    tracked.Capture = false;
                tracked = null;
            }
        }

        /// <summary>Starts the drag of the link of <paramref name="field"/> (also from a handle next to it).</summary>
        internal static void Begin(TextBox field, string text, bool allowEmpty = false)
        {
            if (string.IsNullOrWhiteSpace(text) && !allowEmpty)
                return;

            if (BeginHook != null)
            {
                BeginHook(field, text);
                return;
            }

            var data = new DataObject();
            if (!string.IsNullOrWhiteSpace(text))
                data.SetText(text.Trim());
            data.SetData(FieldFormat, field);
            field.DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move);
        }

        /// <summary>
        /// The field takes a link dropped on it; when it is one dragged from another field, <paramref name="swap"/> is
        /// called with that field instead.
        /// </summary>
        internal static void EnableTarget(TextBox field, Action<string> onDrop, Action<TextBox> swap, bool allowFiles = true)
        {
            field.AllowDrop = true;
            DragEventHandler over = (sender, args) =>
            {
                bool own = Source(args.Data) != null;
                args.Effect = own && Source(args.Data) != field ? DragDropEffects.Move
                    : !own && DroppedTextReader.CanRead(args.Data, allowFiles) ? DragDropEffects.Copy
                    : DragDropEffects.None;
            };
            field.DragEnter += over;
            field.DragOver += over;
            field.DragDrop += (sender, args) =>
            {
                var source = Source(args.Data);
                if (source == field)
                    return;

                if (source != null)
                    swap?.Invoke(source);
                else
                {
                    string text = DroppedTextReader.GetText(args.Data, allowFiles);
                    if (!string.IsNullOrWhiteSpace(text))
                        onDrop(text.Trim());
                }
            };
        }

        private static TextBox Source(IDataObject data) =>
            data != null && data.GetDataPresent(FieldFormat) ? data.GetData(FieldFormat) as TextBox : null;
    }
}
