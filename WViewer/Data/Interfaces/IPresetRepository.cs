using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Data.Interfaces
{
    public interface IPresetRepository
    {
        IReadOnlyList<StreamPreset> LoadPresets();

        /// <returns>true if the presets were persisted; false if the save failed (see the log for details).</returns>
        bool SavePresets(IEnumerable<StreamPreset> presets);
    }
}
