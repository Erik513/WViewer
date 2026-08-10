using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Logic.Interfaces
{
    public interface IPresetService
    {
        IReadOnlyList<StreamPreset> LoadPresets();
        bool SavePreset(StreamPreset preset, out string errorMessage);
        bool RenamePreset(string currentName, string newName, out string errorMessage);
        bool DeletePreset(string presetName);
    }
}
