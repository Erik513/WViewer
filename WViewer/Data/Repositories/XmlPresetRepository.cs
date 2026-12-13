using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using WViewer.Data.Interfaces;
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

        public IReadOnlyList<StreamPreset> LoadPresets() =>
            XmlFile.Load<PresetStoreFile>(filePath)?.Presets ?? new List<StreamPreset>();

        public bool SavePresets(IEnumerable<StreamPreset> presets) => XmlFile.Save(filePath, new PresetStoreFile
        {
            Presets = (presets ?? Enumerable.Empty<StreamPreset>())
                .Where(preset => preset != null)
                .Select(ClonePreset)
                .ToList()
        });

        private static StreamPreset ClonePreset(StreamPreset preset)
        {
            return new StreamPreset
            {
                Name = preset.Name,
                LayoutName = preset.LayoutName,
                Window = preset.Window,
                AskToSave = preset.AskToSave,
                LastUsedTicks = preset.LastUsedTicks,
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
