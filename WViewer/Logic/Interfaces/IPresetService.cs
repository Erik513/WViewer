using System;
using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Logic.Interfaces
{
    public interface IPresetService
    {
        /// <summary>A preset was saved (both names the same), renamed, or deleted (no new name).</summary>
        event Action<string, string> Changed;

        IReadOnlyList<StreamPreset> LoadPresets();
        bool SavePreset(StreamPreset preset, out string errorMessage);
        bool RenamePreset(string currentName, string newName, out string errorMessage);
        bool DeletePreset(string presetName);
    }
}
