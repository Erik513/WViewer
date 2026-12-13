using System;
using System.Collections.Generic;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.UI.Forms
{
    /// <summary>The shared presets as one window uses them: it knows which changes are its own.</summary>
    internal sealed class WindowPresets : IPresetService
    {
        private readonly IPresetService shared;

        internal WindowPresets(IPresetService shared) => this.shared = shared;

        internal IPresetService Shared => shared;

        /// <summary>True while this window writes.</summary>
        internal bool IsWriting { get; private set; }

        public event Action<string, string> Changed
        {
            add => shared.Changed += value;
            remove => shared.Changed -= value;
        }

        public event Action OrderChanged
        {
            add => shared.OrderChanged += value;
            remove => shared.OrderChanged -= value;
        }

        public IReadOnlyList<StreamPreset> LoadPresets() => shared.LoadPresets();

        public bool ReorderPresets(IReadOnlyList<string> names) => shared.ReorderPresets(names);

        public bool MarkUsed(string presetName) => shared.MarkUsed(presetName);

        public bool SavePreset(StreamPreset preset, out string errorMessage)
        {
            IsWriting = true;
            try { return shared.SavePreset(preset, out errorMessage); }
            finally { IsWriting = false; }
        }

        public bool RenamePreset(string currentName, string newName, out string errorMessage)
        {
            IsWriting = true;
            try { return shared.RenamePreset(currentName, newName, out errorMessage); }
            finally { IsWriting = false; }
        }

        public bool DeletePreset(string presetName)
        {
            IsWriting = true;
            try { return shared.DeletePreset(presetName); }
            finally { IsWriting = false; }
        }
    }
}
