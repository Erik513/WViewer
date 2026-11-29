using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using WViewer.Diagnostics;

namespace WViewer.Data.SystemServices
{
    public sealed class WebsiteSize
    {
        public string Name { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }

        public override string ToString() => Name;
    }

    internal static class WebsiteSizeStore
    {
        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WViewer", "website-sizes.xml");
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(List<WebsiteSize>));

        internal static IReadOnlyList<WebsiteSize> Load()
        {
            try
            {
                return ReadSizes();
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not load website sizes", ex);
                return Array.Empty<WebsiteSize>();
            }
        }

        internal static bool Save(WebsiteSize format)
        {
            string temporaryPath = FilePath + ".tmp";
            try
            {
                var sizes = ReadSizes();
                sizes.RemoveAll(item => string.Equals(item.Name, format.Name, StringComparison.OrdinalIgnoreCase));
                sizes.Add(format);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (var output = File.Create(temporaryPath))
                    Serializer.Serialize(output, sizes);

                if (File.Exists(FilePath))
                    File.Replace(temporaryPath, FilePath, null);
                else
                    File.Move(temporaryPath, FilePath);

                return true;
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not save website size", ex);
                return false;
            }
        }

        private static List<WebsiteSize> ReadSizes()
        {
            if (!File.Exists(FilePath))
                return new List<WebsiteSize>();

            using (var input = File.OpenRead(FilePath))
            {
                var sizes = (List<WebsiteSize>)Serializer.Deserialize(input);
                sizes.RemoveAll(item => item == null || string.IsNullOrWhiteSpace(item.Name)
                    || item.Width < 320 || item.Width > 7680 || item.Height < 240 || item.Height > 4320);
                return sizes;
            }
        }
    }
}
