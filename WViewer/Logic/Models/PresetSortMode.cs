namespace WViewer.Logic.Models
{
    /// <summary>In which order the presets are shown.</summary>
    public enum PresetSortMode
    {
        /// <summary>The order the user made by dragging (the order of the store).</summary>
        Manual,
        /// <summary>By name.</summary>
        Name,
        /// <summary>The preset used last first.</summary>
        LastUsed
    }
}
