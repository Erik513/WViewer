using System;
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

        /// <summary>Dragging the text of the field starts a drag of its link, unless the field is being edited.</summary>
        internal static void EnableSource(TextBox field)
        {
            Point? pressed = null;
            field.MouseDown += (sender, args) =>
                pressed = args.Button == MouseButtons.Left && !field.Focused && field.Text.Length > 0 ? args.Location : (Point?)null;
            field.MouseUp += (sender, args) => pressed = null;
            field.MouseMove += (sender, args) =>
            {
                if (pressed == null || (args.Button & MouseButtons.Left) == 0)
                    return;

                var size = SystemInformation.DragSize;
                if (Math.Abs(args.X - pressed.Value.X) <= size.Width && Math.Abs(args.Y - pressed.Value.Y) <= size.Height)
                    return;

                pressed = null;
                Begin(field, field.Text);
            };
        }

        /// <summary>Starts the drag of the link of <paramref name="field"/> (also from a handle next to it).</summary>
        internal static void Begin(TextBox field, string text, bool allowEmpty = false)
        {
            if (string.IsNullOrWhiteSpace(text) && !allowEmpty)
                return;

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
