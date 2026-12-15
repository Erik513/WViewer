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

        // The save button of a view panel. With a loaded preset there are two ways to save.
        private void OnSaveRequested(StreamPanel source)
        {
            if (!isPresetLoaded)
            {
                SaveWindowAsNewPreset();
                return;
            }

            var menu = UIStyles.ContextMenuStrips.CreateStandard();
            menu.ShowImageMargin = false;
            var save = menu.Items.Add(Loc.S("Save changes to \"{0}\"", activePresetName), null, (sender, args) => SaveWindowAsPreset());
            // Nothing changed: nothing to save.
            save.Enabled = HasUnsavedChanges();
            menu.Items.Add(Loc.S("Save as new preset"), null, (sender, args) => SaveWindowAsNewPreset());
            menu.Closed += (sender, args) => BeginInvoke(new Action(menu.Dispose));
            menu.Show(Cursor.Position);
        }

        // The window never changes a preset on its own; saving is always asked for.
        private void SaveWindowAsPreset()
        {
            if (!isPresetLoaded)
                SaveWindowAsNewPreset();
            else
                Store(activePresetName);
        }

        // A new preset gets its name from the user, who is told when it is empty or taken.
        private bool SaveWindowAsNewPreset()
        {
            string name = ErikwnkWFUI.Forms.InputBox.Show(
                Loc.S("Name of the new preset"),
                Loc.S("Save as new preset"),
                PresetsPage.FreeName(presetService),
                owner: this,
                maxLength: 60,
                trim: true,
                validate: text => PresetNameTaken(text) ? Loc.S("A preset with this name already exists.") : null);
            return name != null && Store(name);
        }

        private bool PresetNameTaken(string name) =>
            presetService.LoadPresets().Any(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));

        private bool Store(string name)
        {
            // What the user has browsed to is what gets saved.
            foreach (var cell in Cells())
                cell.AdoptCurrentAddress();
            CaptureViews();
            var preset = new StreamPreset
            {
                Name = name,
                LayoutName = currentLayoutName,
                StreamUrls = streamUrls.Take(rows * columns).Select(url => url ?? string.Empty).ToList(),
                Window = CaptureWindow(FindPreset(name)?.Window),
                AskToSave = FindPreset(name)?.AskToSave ?? true
            };

            if (!presetService.SavePreset(preset, out string problem))
            {
                ToastNotification.Show(problem ?? Loc.S("The preset could not be saved."), this, ToastIcon.Error);
                return false;
            }

            activePresetName = preset.Name;
            isPresetLoaded = true;
            UpdateSaveState();
            RememberLastPreset();
            ToastNotification.Show(Loc.S("Preset saved: {0}", activePresetName), this);
            return true;
        }

        private void CaptureViews()
        {
            if (!fullscreenController.IsActive || fullscreenController.Panel == null)
            {
                UpdateStreamUrlsList();
                return;
            }

            streamLayoutService.EnsureCapacity(streamUrls, rows * columns);
            int index = (fullscreenController.OriginalRow * columns) + fullscreenController.OriginalColumn;
            if (index >= 0 && index < streamUrls.Count)
                streamUrls[index] = fullscreenController.Panel.StreamUrl ?? string.Empty;
        }

        // Tells the views what is saved for them, and marks a preset that differs.
        private void UpdateSaveState()
        {
            if (streamLayoutPanel == null || isRestoringPreset)
                return;

            CaptureViews();
            var shown = streamUrls.Take(rows * columns).ToList();
            var stored = isPresetLoaded ? FindPreset(activePresetName) : null;
            // Gone in another window: what is shown is no preset anymore and can be saved as a new one. The page
            // of this window reports its own deletion on closing.
            if (isPresetLoaded && stored == null && !activePresetStale)
            {
                isPresetLoaded = false;
                activePresetName = string.Empty;
            }
            isPresetModified = stored != null && (stored.LayoutName != currentLayoutName ||
                Enumerable.Range(0, shown.Count).Any(slot => !WebsiteAddress.SamePage(shown[slot],
                    slot < stored.StreamUrls.Count ? stored.StreamUrls[slot] ?? string.Empty : string.Empty)));
            foreach (var cell in Cells())
            {
                int slot = cell.Tag is int index ? index : -1;
                cell.SavedUrl = stored != null && slot >= 0 && slot < stored.StreamUrls.Count ? stored.StreamUrls[slot] : string.Empty;
            }
            RefreshSettingsAddresses();
            // A loaded preset that is as it was stored, or views with nothing in them, give nothing to save.
            settingsSidebar?.SetCanSave(isPresetLoaded ? isPresetModified || Cells().Any(cell => cell.CanSave) : Cells().Any(cell => !cell.IsEmpty));
            UpdateWindowTitle();
        }

        // Also a page that was browsed to inside a view is a change.
        // Views that were put together without a preset: they are gone with the window unless they are saved.
        private bool HasUnsavedViews() => !isPresetLoaded && Cells().Any(cell => !cell.IsEmpty);

        private bool HasUnsavedChanges()
        {
            UpdateSaveState();
            return isPresetLoaded && (isPresetModified || Cells().Any(cell => cell.CanSave));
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

        // An empty window of one view is the start page: presets and a few layouts next to the quick links.
        private static readonly string[] StartLayouts = { "1x2", "2x1", "2x2", "3x3" };

        private void UpdateStartPage()
        {
            if (streamLayoutPanel == null)
                return;

            var cells = Cells();
            bool start = cells.Length == 1 && string.IsNullOrWhiteSpace(cells[0].StreamUrl);
            IReadOnlyList<string> names = start
                ? PresetOrder.Names(presetService.LoadPresets(), viewSettings.LoadPresetSort())
                : (IReadOnlyList<string>)Array.Empty<string>();
            var layouts = start
                ? streamLayoutService.SupportedLayouts.Where(layout => StartLayouts.Contains(layout.DisplayName)).ToList()
                : new List<StreamLayoutOption>();
            foreach (var cell in cells)
                cell.SetStartPage(names, layouts);
            RefreshSettingsPresets();
            UpdateSaveState();
        }

        // Another window may have changed the presets.
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            UpdateStartPage();
            RememberLastPreset();
        }

        // The next start shows the preset of the window used last. Kept while it is used, not only on closing: the
        // program can also end without closing its windows (stopped, crashed, the computer switched off).
        private void RememberLastPreset()
        {
            if (Visible)
                viewSettings.SaveLastPreset(isPresetLoaded ? activePresetName : string.Empty);
        }

        // From the preset list of the settings: the views and the layout, and the switches of the preset (they have to be taken over: the
        // preset is written back with the switches of the window on closing, which would overwrite its own). The settings stay open and the
        // size of the window stays as it is.
        private void LoadPresetViews(string name)
        {
            if (ShowWindowOf(name))
                return;

            var preset = FindPreset(name);
            if (preset == null || !SaveOrDiscardBeforeSwitch())
                return;

            presetService.MarkUsed(name);
            LoadPresetIntoWindow(preset);
            ApplyWindowSwitches(preset.Window);
            ReturnToPresetPages();
        }

        private void LoadPresetByName(string name, bool newWindow)
        {
            if (ShowWindowOf(name))
                return;

            var preset = FindPreset(name);
            // Changes of the preset that is left: asked for, if the preset wants that, before anything is replaced.
            if (preset == null || (!newWindow && !SaveOrDiscardBeforeSwitch()))
                return;

            // Loading shows the views: the pages and the settings make way.
            HideLibrary();
            settingsSidebar?.Hide();

            presetService.MarkUsed(name);
            if (newWindow)
            {
                PresetWindowRequested?.Invoke(this, preset);
                return;
            }

            RememberWindow();
            LoadPresetIntoWindow(preset);
            ReturnToPresetPages();
            ApplyWindowSwitches(preset.Window);
            // A new set of views: the title bar stays a while, as in a new window.
            keepTitleBarUntil = Environment.TickCount64 + NewWindowTitleBarMs;
            ApplyPresetWindowSize(preset.Window, Screen.FromControl(this).WorkingArea);
            KeepOnScreen();
        }

        // A view keeps its page when its address stays the same, also one the user has gone on from there.
        private void ReturnToPresetPages()
        {
            foreach (var cell in Cells().Where(cell => cell.StreamControl?.HasBrowsedAway == true))
                cell.StreamControl.UpdateUrl(cell.StreamUrl, true);
            UpdateSaveState();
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

            UpdateSaveState();
            RememberLastPreset();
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
                OnViewSettingsChanged();
                UpdateStreamLayout();
                UpdateWindowTitle();
                RefreshSettingsFormState();

                ToastNotification.Show(Loc.S("No preset selected"), this, ToastIcon.Info);
            }
            finally
            {
                isRestoringPreset = false;
            }

            UpdateSaveState();
        }
    }
}
