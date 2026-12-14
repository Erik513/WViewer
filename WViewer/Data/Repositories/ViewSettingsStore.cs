using System;
using System.IO;
using WViewer.Diagnostics;
using WViewer.Logic.Models;

namespace WViewer.Data.Repositories
{
    /// <summary>What "fullscreen" of a view fills.</summary>
    internal enum FullscreenTarget
    {
        /// <summary>The whole screen, over the taskbar.</summary>
        Screen,

        /// <summary>Only the window.</summary>
        Window
    }

    /// <summary>Remembers how views are shown and what was open, next to the presets in the user's app data.</summary>
    internal sealed class ViewSettingsStore
    {
        private readonly string path;

        /// <summary>One of the settings that all windows share was changed.</summary>
        internal static event Action Changed;

        internal ViewSettingsStore(string path = null)
        {
            this.path = path ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WViewer", "view-settings.txt");
        }

        // One value per line: the fullscreen target, whether the title bar hides itself, whether maximizing covers the taskbar,
        // the preset of the window that was closed last, whether players are put into fullscreen, whether ads are blocked,
        // whether the views are set apart by a gap.
        internal FullscreenTarget LoadFullscreenTarget() =>
            Enum.TryParse(ReadLine(0), true, out FullscreenTarget target) ? target : FullscreenTarget.Screen;

        internal bool LoadHideTitleBar() => bool.TryParse(ReadLine(1), out bool hide) && hide;

        internal bool LoadMaximizeCoversTaskbar() => bool.TryParse(ReadLine(2), out bool covers) && covers;

        internal string LoadLastPreset() => ReadLine(3);

        // Whether the views are set apart by a gap (the default) or touch each other.
        internal bool LoadViewGaps() => !bool.TryParse(ReadLine(6), out bool gaps) || gaps;

        internal void SaveViewGaps(bool gaps)
        {
            Save(LoadFullscreenTarget(), LoadHideTitleBar(), LoadMaximizeCoversTaskbar(), viewGaps: gaps);
            Changed?.Invoke();
        }

        // How the presets are sorted in the lists.
        internal PresetSortMode LoadPresetSort() =>
            Enum.TryParse(ReadLine(7), true, out PresetSortMode mode) ? mode : PresetSortMode.Manual;

        internal void SavePresetSort(PresetSortMode mode)
        {
            Save(LoadFullscreenTarget(), LoadHideTitleBar(), LoadMaximizeCoversTaskbar(), presetSort: mode);
            Changed?.Invoke();
        }

        // How the quick links are sorted in the lists.
        internal PresetSortMode LoadSiteSort() =>
            Enum.TryParse(ReadLine(8), true, out PresetSortMode mode) ? mode : PresetSortMode.Manual;

        internal void SaveSiteSort(PresetSortMode mode)
        {
            Save(LoadFullscreenTarget(), LoadHideTitleBar(), LoadMaximizeCoversTaskbar(), siteSort: mode);
            Changed?.Invoke();
        }

        internal bool LoadAdBlocker() => bool.TryParse(ReadLine(5), out bool block) && block;

        internal void SaveAdBlocker(bool block)
        {
            Save(LoadFullscreenTarget(), LoadHideTitleBar(), LoadMaximizeCoversTaskbar(), adBlocker: block);
            Changed?.Invoke();
        }

        internal bool LoadPlayerFullscreen() => !bool.TryParse(ReadLine(4), out bool show) || show;

        internal void SavePlayerFullscreen(bool show)
        {
            Save(LoadFullscreenTarget(), LoadHideTitleBar(), LoadMaximizeCoversTaskbar(), playerFullscreen: show);
            Changed?.Invoke();
        }

        internal void SaveLastPreset(string name) =>
            Save(LoadFullscreenTarget(), LoadHideTitleBar(), LoadMaximizeCoversTaskbar(), name ?? string.Empty);

        internal void SaveFullscreenTarget(FullscreenTarget target)
        {
            Save(target, LoadHideTitleBar(), LoadMaximizeCoversTaskbar());
            Changed?.Invoke();
        }

        internal void SaveHideTitleBar(bool hide)
        {
            Save(LoadFullscreenTarget(), hide, LoadMaximizeCoversTaskbar());
            Changed?.Invoke();
        }

        internal void SaveMaximizeCoversTaskbar(bool covers)
        {
            Save(LoadFullscreenTarget(), LoadHideTitleBar(), covers);
            Changed?.Invoke();
        }

        private string ReadLine(int index)
        {
            try
            {
                if (!File.Exists(path))
                    return string.Empty;

                string[] lines = File.ReadAllLines(path);
                return index < lines.Length ? lines[index].Trim() : string.Empty;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                UiLog.LogError("Could not read the view settings", ex);
                return string.Empty;
            }
        }

        private void Save(FullscreenTarget target, bool hideTitleBar, bool coversTaskbar, string lastPreset = null, bool? playerFullscreen = null, bool? adBlocker = null, bool? viewGaps = null, PresetSortMode? presetSort = null, PresetSortMode? siteSort = null)
        {
            lastPreset = lastPreset ?? LoadLastPreset();
            bool player = playerFullscreen ?? LoadPlayerFullscreen();
            bool block = adBlocker ?? LoadAdBlocker();
            bool gaps = viewGaps ?? LoadViewGaps();
            PresetSortMode sort = presetSort ?? LoadPresetSort();
            PresetSortMode sites = siteSort ?? LoadSiteSort();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllLines(path, new[] { target.ToString(), hideTitleBar.ToString(), coversTaskbar.ToString(), lastPreset, player.ToString(), block.ToString(), gaps.ToString(), sort.ToString(), sites.ToString() });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                UiLog.LogError("Could not save the view settings", ex);
            }
        }
    }
}
