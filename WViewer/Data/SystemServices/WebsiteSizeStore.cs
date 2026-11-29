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
        public bool Mobile { get; set; }

        public override string ToString() => Name;
    }

    internal sealed class WebsiteSizeStore
    {
        internal static WebsiteSizeStore Default { get; } = new WebsiteSizeStore(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WViewer", "website-sizes.xml"));
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(List<WebsiteSize>));
        private readonly string filePath;

        internal WebsiteSizeStore(string filePath)
        {
            this.filePath = filePath;
        }

        internal IReadOnlyList<WebsiteSize> Load()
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

        internal bool Save(WebsiteSize format)
        {
            if (!IsValid(format))
                return false;

            return Update(sizes =>
            {
                sizes.RemoveAll(item => SameName(item, format.Name));
                sizes.Add(format);
                return true;
            });
        }

        internal bool Delete(string name)
        {
            return Update(sizes => sizes.RemoveAll(item => SameName(item, name)) != 0);
        }

        private bool Update(Func<List<WebsiteSize>, bool> change)
        {
            string temporaryPath = filePath + ".tmp";
            try
            {
                var sizes = ReadSizes();
                if (!change(sizes))
                    return false;

                Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                using (var output = File.Create(temporaryPath))
                    Serializer.Serialize(output, sizes);

                if (File.Exists(filePath))
                    File.Replace(temporaryPath, filePath, null);
                else
                    File.Move(temporaryPath, filePath);

                return true;
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not update website sizes", ex);
                return false;
            }
        }

        private static bool SameName(WebsiteSize format, string name) =>
            string.Equals(format.Name, name, StringComparison.OrdinalIgnoreCase);

        private static bool IsValid(WebsiteSize format) =>
            format != null && !string.IsNullOrWhiteSpace(format.Name)
            && format.Width >= 320 && format.Width <= 7680 && format.Height >= 240 && format.Height <= 4320;

        private List<WebsiteSize> ReadSizes()
        {
            if (!File.Exists(filePath))
                return new List<WebsiteSize>();

            using (var input = File.OpenRead(filePath))
            {
                var sizes = (List<WebsiteSize>)Serializer.Deserialize(input);
                sizes.RemoveAll(item => !IsValid(item));
                return sizes;
            }
        }
    }
}
