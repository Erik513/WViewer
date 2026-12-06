using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using ErikwnkWFUI.Helpers;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Reads the best available text out of a drag-and-drop <see cref="IDataObject"/>, preferring
    /// a browser-supplied URL over plain text or a dropped file path.
    /// </summary>
    internal static class DroppedTextReader
    {
        internal static void EnableLinkDrop(TextBox target, Action<string> onDrop, bool allowFiles = false)
        {
            TextDragDropHelper.EnableTextDragDrop(target, text => onDrop(text.Trim()));
            target.DragEnter += AllowAdditionalFormats;
            target.DragOver += AllowAdditionalFormats;
            target.DragDrop += (sender, args) =>
            {
                if (string.IsNullOrWhiteSpace(ReadPlainText(args.Data)))
                {
                    string text = GetText(args.Data, allowFiles);
                    if (!string.IsNullOrWhiteSpace(text))
                        onDrop(text.Trim());
                }
            };

            void AllowAdditionalFormats(object sender, DragEventArgs args)
            {
                args.Effect = CanRead(args.Data, allowFiles) && (args.AllowedEffect & DragDropEffects.Copy) != 0
                    ? DragDropEffects.Copy
                    : DragDropEffects.None;
            }
        }

        internal static bool CanRead(IDataObject data, bool allowFiles = true) =>
            data != null && (data.GetDataPresent(DataFormats.Text)
                || data.GetDataPresent("UniformResourceLocatorW")
                || data.GetDataPresent("UniformResourceLocator")
                || (allowFiles && data.GetDataPresent(DataFormats.FileDrop)));

        public static string GetText(IDataObject data, bool allowFiles = true)
        {
            if (data == null)
                return string.Empty;

            string browserUrl = GetBrowserUrl(data);
            if (!string.IsNullOrWhiteSpace(browserUrl))
                return browserUrl;

            string text = ReadPlainText(data);
            if (!string.IsNullOrWhiteSpace(text))
                return text;

            if (allowFiles && data.GetDataPresent(DataFormats.FileDrop)
                && data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                return $"file:///{files[0].Replace("\\", "/")}";

            return string.Empty;
        }

        private static string ReadPlainText(IDataObject data) => data?.GetData(DataFormats.Text) as string;

        private static string GetBrowserUrl(IDataObject data)
        {
            if (data == null)
                return string.Empty;

            string url = GetDataObjectString(data, "UniformResourceLocatorW", Encoding.Unicode);
            if (!string.IsNullOrWhiteSpace(url))
                return url;

            return GetDataObjectString(data, "UniformResourceLocator", Encoding.Default);
        }

        private static string GetDataObjectString(IDataObject data, string format, Encoding encoding)
        {
            if (!data.GetDataPresent(format))
                return string.Empty;

            object value = data.GetData(format);
            if (value is string text)
                return text.TrimEnd('\0', '\r', '\n').Trim();

            if (value is MemoryStream stream)
            {
                using (var reader = new StreamReader(stream, encoding, true, 1024, true))
                {
                    stream.Position = 0;
                    return reader.ReadToEnd().TrimEnd('\0', '\r', '\n').Trim();
                }
            }

            return value?.ToString()?.Trim() ?? string.Empty;
        }
    }
}
