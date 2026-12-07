using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WViewer.Logic.Models;

namespace WViewer.UI.Forms
{
    // Place, size and the window switches belong to a preset. They are kept without asking: only layout and
    // websites count as changes of a preset.
    public partial class MainForm
    {
        // Applied when the window is shown first.
        private PresetWindow openAs;

        private void ApplyWindowSwitches(PresetWindow stored)
        {
            if (stored == null)
                return;

            TopMost = stored.TopMost;
            settingsSidebar?.SetTopMost(stored.TopMost);
            ApplyHideTitleBar(stored.HideTitleBar);
            settingsSidebar?.SetHideTitleBar(stored.HideTitleBar);
            ApplyMaximizeCoversTaskbar(stored.CoverTaskbar);
            settingsSidebar?.SetCoverTaskbar(stored.CoverTaskbar);
        }

        // False where nothing is stored or it is on a monitor that is gone.
        private bool ApplyWindowPlace(PresetWindow stored)
        {
            if (stored == null || stored.Width <= 0 || stored.Height <= 0)
                return false;

            var bounds = new Rectangle(stored.X, stored.Y, stored.Width, stored.Height);
            // Enough of the title bar to take hold of.
            var title = new Rectangle(bounds.X, bounds.Y, bounds.Width, 32);
            if (!Screen.AllScreens.Any(screen =>
            {
                var seen = Rectangle.Intersect(screen.WorkingArea, title);
                return seen.Width >= 100 && seen.Height >= 16;
            }))
                return false;

            WindowState = FormWindowState.Normal;
            Bounds = bounds;
            return true;
        }

        private PresetWindow CaptureWindow(PresetWindow before)
        {
            // A fullscreen view says nothing about where the window belongs.
            Rectangle bounds = FullScreen && before != null
                ? new Rectangle(before.X, before.Y, before.Width, before.Height)
                : WindowState == FormWindowState.Normal && !FullScreen ? Bounds : RestoreBounds;
            return new PresetWindow
            {
                X = bounds.X,
                Y = bounds.Y,
                Width = bounds.Width,
                Height = bounds.Height,
                TopMost = TopMost,
                HideTitleBar = hideTitleBar,
                CoverTaskbar = maximizeCoversTaskbar
            };
        }

        // Writes the window into the stored preset and leaves its layout and websites as they are.
        private void RememberWindow()
        {
            if (!isPresetLoaded)
                return;

            var preset = FindPreset(activePresetName);
            if (preset == null)
                return;

            preset.Window = CaptureWindow(preset.Window);
            presetService.SavePreset(preset, out _);
        }
    }
}
