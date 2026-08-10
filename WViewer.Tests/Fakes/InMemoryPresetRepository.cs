using System.Collections.Generic;
using System.Linq;
using WViewer.Data.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.Tests.Fakes
{
    internal class InMemoryPresetRepository : IPresetRepository
    {
        private List<StreamPreset> presets = new List<StreamPreset>();

        public IReadOnlyList<StreamPreset> LoadPresets() => presets.ToList();

        public void SavePresets(IEnumerable<StreamPreset> presets)
        {
            this.presets = (presets ?? Enumerable.Empty<StreamPreset>()).ToList();
        }
    }
}
