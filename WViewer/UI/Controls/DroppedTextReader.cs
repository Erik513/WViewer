using System.IO;
using System.Text;
using System.Windows.Forms;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Reads the best available text out of a drag-and-drop <see cref="IDataObject"/>, preferring
    /// a browser-supplied URL over plain text or a dropped file path.
    /// </summary>
    internal static class DroppedTextReader
    {
        public static string GetText(IDataObject data)
        {
            string browserUrl = GetBrowserUrl(data);
            if (!string.IsNullOrWhiteSpace(browserUrl))
                return browserUrl;

            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])data.GetData(DataFormats.FileDrop);
                return files.Length > 0 ? $"file:///{files[0].Replace("\\", "/")}" : "";
            }

            return data.GetDataPresent(DataFormats.Text) ? (string)data.GetData(DataFormats.Text) : "";
        }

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
