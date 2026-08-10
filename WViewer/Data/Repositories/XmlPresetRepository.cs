using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using WViewer.Data.Interfaces;
using WViewer.Diagnostics;
using WViewer.Logic.Models;

namespace WViewer.Data.Repositories
{
    public class XmlPresetRepository : IPresetRepository
    {
        private readonly string filePath;

        public XmlPresetRepository()
            : this(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "WViewer",
                "presets.xml"))
        {
        }

        public XmlPresetRepository(string filePath)
        {
            this.filePath = filePath;
        }

        public IReadOnlyList<StreamPreset> LoadPresets()
        {
            try
            {
                if (!File.Exists(filePath))
                    return new List<StreamPreset>();

                using (var stream = File.OpenRead(filePath))
                {
                    var serializer = new XmlSerializer(typeof(PresetStoreFile));
                    var file = serializer.Deserialize(stream) as PresetStoreFile;
                    return file?.Presets ?? new List<StreamPreset>();
                }
            }
            catch (Exception ex)
            {
                UiLog.WriteLine($"Could not load presets: {ex.Message}");
                return new List<StreamPreset>();
            }
        }

        public void SavePresets(IEnumerable<StreamPreset> presets)
        {
            try
            {
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                var file = new PresetStoreFile
                {
                    Presets = (presets ?? Enumerable.Empty<StreamPreset>())
                        .Where(preset => preset != null)
                        .Select(ClonePreset)
                        .ToList()
                };

                using (var stream = File.Create(filePath))
                {
                    var serializer = new XmlSerializer(typeof(PresetStoreFile));
                    serializer.Serialize(stream, file);
                }
            }
            catch (Exception ex)
            {
                UiLog.WriteLine($"Could not save presets: {ex.Message}");
            }
        }

        private static StreamPreset ClonePreset(StreamPreset preset)
        {
            return new StreamPreset
            {
                Name = preset.Name,
                LayoutName = preset.LayoutName,
                StreamUrls = (preset.StreamUrls ?? new List<string>())
                    .Select(url => url ?? string.Empty)
                    .ToList()
            };
        }

        [Serializable]
        [XmlRoot("WViewerPresets")]
        public class PresetStoreFile
        {
            public PresetStoreFile()
            {
                Presets = new List<StreamPreset>();
            }

            [XmlElement("Preset")]
            public List<StreamPreset> Presets { get; set; }
        }
    }
}
