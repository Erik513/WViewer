using System;
using System.Collections.Generic;
using System.Linq;
using WViewer.Logic.Models;

namespace WViewer.Logic.Services
{
    /// <summary>The order in which quick links are shown, by the same modes as the presets.</summary>
    public static class SiteOrder
    {
        public static List<StreamSite> Apply(IEnumerable<StreamSite> sites, PresetSortMode mode)
        {
            var list = sites.Where(site => site != null).ToList();
            switch (mode)
            {
                case PresetSortMode.Name:
                    return list.OrderBy(site => site.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                case PresetSortMode.LastUsed:
                    return list.OrderByDescending(site => site.LastUsedTicks).ToList();
                default:
                    return list;
            }
        }
    }
}
