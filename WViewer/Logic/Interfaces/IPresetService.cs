using System;
using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Logic.Interfaces
{
    public interface IPresetService
    {
        /// <summary>A preset was saved (both names the same), renamed, or deleted (no new name).</summary>
        event Action<string, string> Changed;

        /// <summary>The order of the presets was changed, or a preset was used (the lists show them in that order).</summary>
        event Action OrderChanged;

        IReadOnlyList<StreamPreset> LoadPresets();
        bool SavePreset(StreamPreset preset, out string errorMessage);
        bool RenamePreset(string currentName, string newName, out string errorMessage);
        bool DeletePreset(string presetName);

        /// <summary>Stores the presets in the order of <paramref name="names"/>; presets that are not named stay behind them.</summary>
        bool ReorderPresets(IReadOnlyList<string> names);

        /// <summary>Notes that the preset was loaded into a window now.</summary>
        bool MarkUsed(string presetName);
    }
}
