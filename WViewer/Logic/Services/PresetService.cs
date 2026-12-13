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
        public event Action OrderChanged;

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
            var stored = presetRepository.LoadPresets().Select(NormalizePreset).ToList();
            // A preset keeps its place; a new one comes last. What the saved one does not say is taken over.
            int place = stored.FindIndex(item => string.Equals(item.Name, normalizedPreset.Name, System.StringComparison.OrdinalIgnoreCase));
            var presets = stored;
            if (place >= 0)
            {
                if (normalizedPreset.LastUsedTicks == 0)
                    normalizedPreset.LastUsedTicks = stored[place].LastUsedTicks;
                presets[place] = normalizedPreset;
            }
            else
                presets.Add(normalizedPreset);
            presets.RemoveAll(item => !ReferenceEquals(item, normalizedPreset) &&
                string.Equals(item.Name, normalizedPreset.Name, System.StringComparison.OrdinalIgnoreCase));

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

        public bool ReorderPresets(IReadOnlyList<string> names)
        {
            var presets = presetRepository.LoadPresets().Select(NormalizePreset).ToList();
            var ordered = new List<StreamPreset>();
            foreach (string name in names ?? new List<string>())
            {
                var preset = presets.FirstOrDefault(item => string.Equals(item.Name, name, System.StringComparison.OrdinalIgnoreCase));
                if (preset != null && !ordered.Contains(preset))
                    ordered.Add(preset);
            }

            ordered.AddRange(presets.Where(item => !ordered.Contains(item)));
            if (!presetRepository.SavePresets(ordered))
                return false;

            OrderChanged?.Invoke();
            return true;
        }

        public bool MarkUsed(string presetName)
        {
            var presets = presetRepository.LoadPresets().Select(NormalizePreset).ToList();
            var preset = presets.FirstOrDefault(item => string.Equals(item.Name, presetName?.Trim(), System.StringComparison.OrdinalIgnoreCase));
            if (preset == null)
                return false;

            // Ticks of a clock that never goes back: two loads in the same moment keep their order.
            preset.LastUsedTicks = Math.Max(DateTime.UtcNow.Ticks, presets.Max(item => item.LastUsedTicks) + 1);
            if (!presetRepository.SavePresets(presets))
                return false;

            OrderChanged?.Invoke();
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
                LastUsedTicks = preset.LastUsedTicks,
                StreamUrls = (preset.StreamUrls ?? new List<string>())
                    .Select(url => url ?? string.Empty)
                    .ToList()
            };
        }
    }
}
