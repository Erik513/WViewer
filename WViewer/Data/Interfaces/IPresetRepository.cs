using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Data.Interfaces
{
    public interface IPresetRepository
    {
        IReadOnlyList<StreamPreset> LoadPresets();
        void SavePresets(IEnumerable<StreamPreset> presets);
    }
}
