using WViewer.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using WViewer.Data.Interfaces;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.Logic.Services
{
    public class PresetService : IPresetService
    {
        private const string DefaultPresetName = "Default";
        private const string DefaultLayoutName = "1x1";

        private readonly IPresetRepository presetRepository;
        private readonly IStreamLayoutService streamLayoutService;

        public PresetService(IPresetRepository presetRepository, IStreamLayoutService streamLayoutService)
        {
            this.presetRepository = presetRepository;
            this.streamLayoutService = streamLayoutService;
        }

        public event Action<string, string> Changed;

        public IReadOnlyList<StreamPreset> LoadPresets()
        {
            var presets = presetRepository
                .LoadPresets()
                .Select(NormalizePreset)
                .GroupBy(preset => preset.Name, System.StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();

            return presets;
        }

        public bool SavePreset(StreamPreset preset, out string errorMessage)
        {
            errorMessage = null;
            var normalizedPreset = NormalizePreset(preset);
            var presets = presetRepository
                .LoadPresets()
                .Select(NormalizePreset)
                .Where(item => !string.Equals(
                    item.Name,
                    normalizedPreset.Name,
                    System.StringComparison.OrdinalIgnoreCase))
                .ToList();

            presets.Insert(0, normalizedPreset);

            if (!presetRepository.SavePresets(presets))
            {
                errorMessage = Loc.S("The preset could not be saved.");
                return false;
            }

            Changed?.Invoke(normalizedPreset.Name, normalizedPreset.Name);
            return true;
        }

        public bool RenamePreset(string currentName, string newName, out string errorMessage)
        {
            errorMessage = null;
            currentName = currentName?.Trim();
            newName = newName?.Trim();

            if (string.IsNullOrWhiteSpace(currentName))
            {
                errorMessage = Loc.S("No preset is selected.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(newName))
            {
                errorMessage = Loc.S("Preset name cannot be empty.");
                return false;
            }

            var presets = presetRepository
                .LoadPresets()
                .Select(NormalizePreset)
                .ToList();

            var preset = presets.FirstOrDefault(item =>
                string.Equals(item.Name, currentName, System.StringComparison.OrdinalIgnoreCase));

            if (preset == null)
            {
                errorMessage = Loc.S("The selected preset no longer exists.");
                return false;
            }

            bool duplicateExists = presets.Any(item =>
                !string.Equals(item.Name, currentName, System.StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.Name, newName, System.StringComparison.OrdinalIgnoreCase));

            if (duplicateExists)
            {
                errorMessage = Loc.S("A preset with this name already exists.");
                return false;
            }

            preset.Name = newName;

            if (!presetRepository.SavePresets(presets))
            {
                errorMessage = Loc.S("The preset could not be renamed.");
                return false;
            }

            Changed?.Invoke(currentName, newName);
            return true;
        }

        public bool DeletePreset(string presetName)
        {
            if (string.IsNullOrWhiteSpace(presetName))
                return false;

            var presets = presetRepository
                .LoadPresets()
                .Select(NormalizePreset)
                .ToList();

            int removedCount = presets.RemoveAll(item =>
                string.Equals(item.Name, presetName.Trim(), System.StringComparison.OrdinalIgnoreCase));

            if (removedCount <= 0 || !presetRepository.SavePresets(presets))
                return false;

            Changed?.Invoke(presetName.Trim(), null);
            return true;
        }

        private StreamPreset NormalizePreset(StreamPreset preset)
        {
            if (preset == null)
                preset = StreamPreset.CreateDefault();

            string layoutName = string.IsNullOrWhiteSpace(preset.LayoutName)
                ? DefaultLayoutName
                : preset.LayoutName;

            if (!streamLayoutService.TryGetLayout(layoutName, out _))
                layoutName = DefaultLayoutName;

            return new StreamPreset
            {
                Name = string.IsNullOrWhiteSpace(preset.Name) ? DefaultPresetName : preset.Name,
                LayoutName = layoutName,
                Window = preset.Window,
                AskToSave = preset.AskToSave,
                StreamUrls = (preset.StreamUrls ?? new List<string>())
                    .Select(url => url ?? string.Empty)
                    .ToList()
            };
        }
    }
}
