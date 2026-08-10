using System.Collections.Generic;
using System.Linq;
using WViewer.Data.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.Tests.Fakes
{
    internal class InMemoryPresetRepository : IPresetRepository
    {
        private List<StreamPreset> presets = new List<StreamPreset>();

        public bool SucceedsSave { get; set; } = true;

        public IReadOnlyList<StreamPreset> LoadPresets() => presets.ToList();

        public bool SavePresets(IEnumerable<StreamPreset> presets)
        {
            if (!SucceedsSave)
                return false;

            this.presets = (presets ?? Enumerable.Empty<StreamPreset>()).ToList();
            return true;
        }
    }
}
