using System;
using System.Collections.Generic;
using System.Linq;
using WViewer.Logic.Models;

namespace WViewer.Logic.Services
{
    /// <summary>The order in which presets are shown: the lists of the library and of the start page follow the same mode.</summary>
    public static class PresetOrder
    {
        public static List<StreamPreset> Apply(IEnumerable<StreamPreset> presets, PresetSortMode mode)
        {
            var named = presets.Where(preset => preset != null && !string.IsNullOrWhiteSpace(preset.Name));
            switch (mode)
            {
                case PresetSortMode.Name:
                    return named.OrderBy(preset => preset.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                case PresetSortMode.LastUsed:
                    // The ones never used keep the order of the store behind the used ones (the sort is stable).
                    return named.OrderByDescending(preset => preset.LastUsedTicks).ToList();
                default:
                    return named.ToList();
            }
        }

        /// <summary>The names of <paramref name="presets"/> in the order of <paramref name="mode"/>.</summary>
        public static List<string> Names(IEnumerable<StreamPreset> presets, PresetSortMode mode) =>
            Apply(presets, mode).Select(preset => preset.Name).ToList();
    }
}
