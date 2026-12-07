using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Forms;
using TitleBarControl = ErikwnkWFUI.Controls.TitleBarControl;
using WViewer.Logic.Interfaces;
using WViewer.Localization;
using WViewer.Logic.Models;
using WViewer.Data.Repositories;
using WViewer.Logic.Services;
using WViewer.UI.Controls;
using WViewer.UI.Notifications;

namespace WViewer.UI.Forms
{
    // What the window holds as a preset: loading, saving and the choice on the start page.
    public partial class MainForm
    {
        private void LoadPresetState(StreamPreset preset)
        {
            activePresetName = preset.Name ?? string.Empty;
            currentLayoutName = string.IsNullOrWhiteSpace(preset.LayoutName) ? "1x1" : preset.LayoutName;

            if (!streamLayoutService.TryGetLayout(currentLayoutName, out var layout))
            {
                layout = streamLayoutService.SupportedLayouts.First();
                currentLayoutName = layout.DisplayName;
            }

            rows = layout.Rows;
            columns = layout.Columns;
            streamUrls = (preset.StreamUrls ?? new List<string>())
                .Select(url => url ?? string.Empty)
                .ToList();

            streamLayoutService.EnsureCapacity(streamUrls, rows * columns);
        }

        private void SavePresetState(bool showToast = true)
        {
            if (isRestoringPreset || activePresetStale || !isPresetLoaded || string.IsNullOrWhiteSpace(activePresetName) || presetService == null)
                return;

            if (fullscreenController.IsActive && fullscreenController.Panel != null)
            {
                streamLayoutService.EnsureCapacity(streamUrls, rows * columns);
                int index = (fullscreenController.OriginalRow * columns) + fullscreenController.OriginalColumn;

                if (index >= 0 && index < streamUrls.Count)
                    streamUrls[index] = fullscreenController.Panel.StreamUrl ?? string.Empty;
            }
            else if (streamLayoutPanel != null)
            {
                UpdateStreamUrlsList();
            }

            var preset = new StreamPreset
            {
                Name = activePresetName,
                LayoutName = currentLayoutName,
                StreamUrls = streamUrls
                    .Select(url => url ?? string.Empty)
                    .ToList()
            };

            if (presetService.SavePreset(preset, out string errorMessage))
            {
                if (showToast && !isFormClosing)
                    ToastNotification.Show(Loc.S("Preset saved: {0}", activePresetName), this);
            }
            else if (showToast && !isFormClosing)
            {
                ToastNotification.Show(errorMessage ?? Loc.S("The preset could not be saved."), this, ToastIcon.Error);
            }
        }

        private void ApplyPresetChanges()
        {
            if (!activePresetStale)
                return;

            activePresetStale = false;
            var preset = FindPreset(activePresetName);
            if (preset == null)
                ReturnToStartupPage();
            else
                LoadPresetIntoWindow(preset, false);
        }

        private StreamPreset FindPreset(string name) => presetService.LoadPresets()
            .FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));

        // An empty window of one view offers the presets next to the quick links.
        private void UpdateStartPage()
        {
            if (streamLayoutPanel == null)
                return;

            var cells = Cells();
            bool start = cells.Length == 1 && string.IsNullOrWhiteSpace(cells[0].StreamUrl);
            IReadOnlyList<string> names = start
                ? presetService.LoadPresets().Select(preset => preset.Name)
                    .Where(name => !string.IsNullOrWhiteSpace(name)).OrderBy(name => name).ToList()
                : (IReadOnlyList<string>)Array.Empty<string>();
            foreach (var cell in cells)
                cell.SetStartPresets(names);
        }

        // Another window may have changed the presets.
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            UpdateStartPage();
        }

        private void LoadPresetByName(string name, bool newWindow)
        {
            HideLibrary();
            var preset = FindPreset(name);
            if (preset == null)
                return;

            if (newWindow)
                PresetWindowRequested?.Invoke(this, preset);
            else
                LoadPresetIntoWindow(preset);
        }

        private void LoadPresetIntoWindow(StreamPreset preset, bool showToast = true)
        {
            if (preset == null)
                return;

            ExitStreamFullscreen();

            isRestoringPreset = true;

            try
            {
                isPresetLoaded = true;
                LoadPresetState(preset);
                UpdateWindowTitle();
                UpdateStreamLayout();
                RefreshSettingsFormState();
                if (showToast)
                    ToastNotification.Show(Loc.S("Preset loaded: {0}", activePresetName), this);
            }
            finally
            {
                isRestoringPreset = false;
            }
        }

        private void ReturnToStartupPage()
        {
            if (isRestoringPreset)
                return;

            ExitStreamFullscreen();

            isRestoringPreset = true;

            try
            {
                LoadPresetState(StreamPreset.CreateEmptyStartupPreset());
                isPresetLoaded = false;
                activePresetName = string.Empty;
                UpdateStreamLayout();
                UpdateWindowTitle();
                RefreshSettingsFormState();

                ToastNotification.Show(Loc.S("No preset selected"), this, ToastIcon.Info);
            }
            finally
            {
                isRestoringPreset = false;
            }
        }
    }
}
