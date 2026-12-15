using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WViewer.Data.Repositories;
using WViewer.Logic.Models;

namespace WViewer.UI.Forms
{
    // Size and the window switches belong to a preset. They are kept without asking: only layout and
    // websites count as changes of a preset.
    public partial class MainForm
    {
        // Applied when the window is shown first.
        private PresetWindow openAs;
        private bool opensPreset;
        // The size the window had when it was last neither maximized, fullscreen nor minimized.
        private Size normalSize;

        // Only this is ever kept: no window opens as large as a screen.
        private bool IsNormal => WindowState == FormWindowState.Normal && !FullScreen && !CoversScreen(Size);

        private static bool CoversScreen(Size size) => Screen.AllScreens.All(screen => Covers(size, screen.WorkingArea));

        private static bool Covers(Size size, Rectangle area) => size.Width >= area.Width && size.Height >= area.Height;

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Visible && IsNormal)
                normalSize = Size;
        }

        /// <summary>Players of streams and videos are put into fullscreen in their view.</summary>
        internal bool PlayerFullscreen { get; private set; }

        private void ApplyPlayerFullscreen(bool show)
        {
            if (PlayerFullscreen == show)
                return;

            PlayerFullscreen = show;
            if (streamLayoutPanel != null)
                foreach (var cell in Cells())
                    cell.StreamControl?.ApplyPlayerSetting();
        }

        private void SetPlayerFullscreen(bool show)
        {
            ApplyPlayerFullscreen(show);
            if (isPresetLoaded)
                RememberWindow();
            else
                viewSettings.SavePlayerFullscreen(show);
        }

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
            ApplyPlayerFullscreen(stored.PlayerFullscreen);
            settingsSidebar?.SetPlayerFullscreen(stored.PlayerFullscreen);
            if (stored.FullscreenInWindow is bool inWindow)
            {
                var target = inWindow ? FullscreenTarget.Window : FullscreenTarget.Screen;
                SetFullscreenTarget(target);
                settingsSidebar?.SetFullscreenTarget(target);
            }

            ApplyViewGaps(stored.ViewGaps);
            settingsSidebar?.SetViewGaps(stored.ViewGaps);
        }

        // The size of a window that loads a preset that has none stored: roomier than the plain window, never larger than most of the screen.
        private static readonly Size DefaultPresetWindow = new Size(1280, 760);

        private void ApplyPresetWindowSize(PresetWindow stored, Rectangle area)
        {
            if (stored != null && stored.Width > 0 && stored.Height > 0)
            {
                ApplyWindowSize(stored, area);
                return;
            }

            if (WindowState != FormWindowState.Normal || FullScreen)
                return;

            // Only larger: a window the user made bigger stays.
            Size = new Size(Math.Max(Width, Math.Min(DefaultPresetWindow.Width, area.Width * 9 / 10)),
                Math.Max(Height, Math.Min(DefaultPresetWindow.Height, area.Height * 9 / 10)));
        }

        // The size only: where a window appears is decided by the monitor of the mouse. A maximized window stays so.
        private void ApplyWindowSize(PresetWindow stored, Rectangle area)
        {
            if (stored == null || stored.Width <= 0 || stored.Height <= 0 || WindowState != FormWindowState.Normal || FullScreen)
                return;

            var size = new Size(Math.Min(stored.Width, area.Width), Math.Min(stored.Height, area.Height));
            // From a larger monitor: still a window, not one that fills this one.
            if (Covers(size, area))
                size = new Size(area.Width * 9 / 10, area.Height * 9 / 10);
            Size = size;
        }

        private PresetWindow CaptureWindow(PresetWindow before)
        {
            Size size = IsNormal ? Size
                : !normalSize.IsEmpty ? normalSize
                : before != null ? new Size(before.Width, before.Height)
                : Size.Empty;
            return new PresetWindow
            {
                Width = size.Width,
                Height = size.Height,
                TopMost = TopMost,
                HideTitleBar = hideTitleBar,
                CoverTaskbar = maximizeCoversTaskbar,
                PlayerFullscreen = PlayerFullscreen,
                ViewGaps = viewGaps,
                FullscreenInWindow = fullscreenTarget == FullscreenTarget.Window
            };
        }

        // A window that was resized in place stays on its monitor.
        private void KeepOnScreen()
        {
            if (!Visible || WindowState != FormWindowState.Normal)
                return;

            Rectangle area = Screen.FromControl(this).WorkingArea;
            Location = new Point(
                Math.Max(area.Left, Math.Min(Left, area.Right - Width)),
                Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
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
