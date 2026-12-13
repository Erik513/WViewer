using System;
using System.Collections.Generic;
using System.Linq;
using WViewer.Data.Repositories;
using WViewer.Localization;
using WViewer.Logic.Services;
using WViewer.UI.Notifications;

namespace WViewer.UI.Forms
{
    // Several windows share the presets and some settings: what one changes, the others take over.
    public partial class MainForm
    {
        private static readonly List<MainForm> windows = new List<MainForm>();

        private void FollowOtherWindows()
        {
            lock (windows)
                windows.Add(this);
            presetService.Changed += OnPresetsChanged;
            presetService.OrderChanged += OnPresetOrderChanged;
            ViewSettingsStore.Changed += OnViewSettingsChanged;
            Disposed += (sender, args) =>
            {
                lock (windows)
                    windows.Remove(this);
                presetService.Changed -= OnPresetsChanged;
                presetService.OrderChanged -= OnPresetOrderChanged;
                ViewSettingsStore.Changed -= OnViewSettingsChanged;
            };
        }

        // The other windows that work with the same presets.
        private List<MainForm> OtherWindows()
        {
            lock (windows)
                return windows.Where(window => window != this && !window.IsDisposed &&
                    ((WindowPresets)window.presetService).Shared == ((WindowPresets)presetService).Shared).ToList();
        }

        // A preset is open in one window only; asked for again, that window comes to the front.
        private bool ShowWindowOf(string preset)
        {
            var holder = OtherWindows().Concat(new[] { this }).FirstOrDefault(window =>
                window.isPresetLoaded && string.Equals(window.activePresetName, preset, StringComparison.OrdinalIgnoreCase));
            if (holder == null)
                return false;

            if (holder != this)
            {
                if (holder.WindowState == System.Windows.Forms.FormWindowState.Minimized)
                    holder.WindowState = System.Windows.Forms.FormWindowState.Normal;
                holder.Activate();
            }

            ToastNotification.Show(Loc.S("Preset is already open: {0}", holder.activePresetName), holder);
            return true;
        }

        // Another order of the presets, or one used: the start page lists them in that order.
        private void OnPresetOrderChanged()
        {
            if (!IsDisposed && !InvokeRequired)
                UpdateStartPage();
        }

        private void OnPresetsChanged(string oldName, string newName)
        {
            // What this window does itself it handles where it does it.
            if (IsDisposed || InvokeRequired || ((WindowPresets)presetService).IsWriting)
                return;

            if (isPresetLoaded && string.Equals(activePresetName, oldName, StringComparison.OrdinalIgnoreCase))
                TakeOverActivePreset(newName);

            if (libraryOpen)
                library.PresetsChanged(oldName, newName);
            UpdateStartPage();
        }

        private void TakeOverActivePreset(string newName)
        {
            if (newName == null)
            {
                // The views stay; they are no preset anymore and can be saved as a new one.
                isPresetLoaded = false;
                activePresetName = string.Empty;
                OnViewSettingsChanged();
                UpdateWindowTitle();
            }
            else if (!string.Equals(activePresetName, newName, StringComparison.OrdinalIgnoreCase))
            {
                activePresetName = newName;
                UpdateWindowTitle();
            }
            // Own changes (judged by what was saved before) are kept; otherwise the window shows the new state.
            else if (!isPresetModified && !Cells().Any(cell => cell.CanSave))
            {
                var preset = FindPreset(newName);
                if (preset != null && !Shows(preset.LayoutName, preset.StreamUrls))
                    LoadPresetIntoWindow(preset, false);
            }

            UpdateSaveState();
        }

        private bool Shows(string layout, System.Collections.Generic.IReadOnlyList<string> addresses)
        {
            CaptureViews();
            return layout == currentLayoutName && Enumerable.Range(0, rows * columns).All(slot => WebsiteAddress.SamePage(
                slot < streamUrls.Count ? streamUrls[slot] ?? string.Empty : string.Empty,
                slot < addresses.Count ? addresses[slot] ?? string.Empty : string.Empty));
        }

        private void OnViewSettingsChanged()
        {
            if (IsDisposed || InvokeRequired)
                return;

            settingsSidebar?.SetAdBlocker(viewSettings.LoadAdBlocker());
            UpdateStartPage();

            var target = viewSettings.LoadFullscreenTarget();
            if (target != fullscreenTarget)
            {
                SetFullscreenTarget(target);
                settingsSidebar?.SetFullscreenTarget(target);
            }

            // A window with a preset keeps the switches of that preset.
            if (isPresetLoaded)
                return;

            bool hide = viewSettings.LoadHideTitleBar();
            if (hide != hideTitleBar)
            {
                ApplyHideTitleBar(hide);
                settingsSidebar?.SetHideTitleBar(hide);
            }

            bool player = viewSettings.LoadPlayerFullscreen();
            if (player != PlayerFullscreen)
            {
                ApplyPlayerFullscreen(player);
                settingsSidebar?.SetPlayerFullscreen(player);
            }

            bool gaps = viewSettings.LoadViewGaps();
            if (gaps != viewGaps)
            {
                ApplyViewGaps(gaps);
                settingsSidebar?.SetViewGaps(gaps);
            }

            bool covers = viewSettings.LoadMaximizeCoversTaskbar();
            if (covers != maximizeCoversTaskbar)
            {
                ApplyMaximizeCoversTaskbar(covers);
                settingsSidebar?.SetCoverTaskbar(covers);
            }
        }

        private void SetFullscreenTarget(FullscreenTarget target)
        {
            fullscreenTarget = target;
            // A view that is in fullscreen stays so and changes over to the new kind at once.
            FullScreen = fullscreenController.IsActive && target == FullscreenTarget.Screen;
        }
    }
}
