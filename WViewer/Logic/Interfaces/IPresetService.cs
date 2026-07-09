using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Logic.Interfaces
{
    public interface IPresetService
    {
        IReadOnlyList<StreamPreset> LoadPresets();
        void SavePreset(StreamPreset preset);
        bool RenamePreset(string currentName, string newName, out string errorMessage);
        bool DeletePreset(string presetName);
    }
}
