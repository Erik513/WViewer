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
    // The grid of views and fullscreen of one of them.
    public partial class MainForm
    {
        private StreamPanel GetPanelBySlot(int slot) => streamLayoutPanel?.Controls.OfType<StreamPanel>()
            .FirstOrDefault(panel => panel.Tag is int index && index == slot);

        private StreamPanel GetActivePanel()
        {
            if (fullscreenController.IsActive)
                return fullscreenController.Panel;

            if (IsLayoutOneByOne())
                return GetPanelBySlot(0);

            return activeStreamPanel?.Parent == streamLayoutPanel ? activeStreamPanel : null;
        }

        // The view that has the keyboard focus is the active one again once a bar has closed.
        private void ActivateFocusedPanel()
        {
            var focused = streamLayoutPanel?.Controls.OfType<StreamPanel>().FirstOrDefault(panel => panel.ContainsFocus);
            if (focused != null)
                activeStreamPanel = focused;
        }

        private void CreateStreamLayoutArea()
        {
            streamLayoutPanel = UIStyles.TableLayoutPanels.CreateDark(columns, rows);
            UIStyles.Colors.Follow(streamLayoutPanel, () => streamLayoutPanel.BackColor = Color.Black);

            workspaceContent.Controls.Add(streamLayoutPanel);
            UpdateStreamLayoutPosition();
        }

        private static void SetRedraw(Control control, bool enabled)
        {
            if (control == null || !control.IsHandleCreated)
                return;

            SendMessage(
                control.Handle,
                WM_SETREDRAW,
                enabled ? new IntPtr(1) : IntPtr.Zero,
                IntPtr.Zero);

            if (enabled)
                control.Invalidate(true);
        }

        private StreamPanel CreateStreamPanel(string url, int index)
        {
            var streamPanel = new StreamPanel(urlValidator, youTubeUrlService, playerUrlResolver, streamSiteService, url)
            {
                Dock = DockStyle.Fill,
                Tag = index,
                Margin = new Padding(HalfGap),
                Padding = new Padding(0)
            };

            streamPanel.UrlChanged += OnStreamUrlChanged;
            streamPanel.BrowserStateChanged += (sender, args) => RefreshSettingsAddresses();
            streamPanel.ManageSiteRequested += ManageSites;
            streamPanel.PresetChosen += name => LoadPresetByName(name, false);
            streamPanel.ManagePresetsRequested += ManagePresets;
            streamPanel.LayoutChosen += ApplyLayoutSelection;
            streamPanel.SaveRequested += (sender, args) => OnSaveRequested(streamPanel);
            streamPanel.SwapClicked += (sender, args) => PickSwapPartner(streamPanel);
            streamPanel.CoverClicked += (sender, args) => OnCoverClicked(streamPanel);
            streamPanel.MoveDragged += OnCellMoveDragged;
            streamPanel.MoveDropped += OnCellMoveDropped;
            streamPanel.BrowserFocused += (sender, args) =>
            {
                if (!isUpdatingStreamLayout && streamPanel.Parent == streamLayoutPanel)
                    activeStreamPanel = streamPanel;
            };
            // The view whose bar is open counts as the active one, so that F11 and the other keys act on it
            // (the keyboard focus may still be in the page of another view).
            streamPanel.OverlayOpened += (sender, args) =>
            {
                if (!isUpdatingStreamLayout && streamPanel.Parent == streamLayoutPanel)
                    activeStreamPanel = streamPanel;
            };
            streamPanel.OverlayClosed += (sender, args) => ActivateFocusedPanel();
            streamPanel.BrowserKeyDown += (sender, args) =>
            {
                if (streamPanel.Parent == streamLayoutPanel && HandleBrowserShortcut(args.KeyData, GetActivePanel() ?? streamPanel))
                {
                    args.Handled = true;
                    args.SuppressKeyPress = true;
                }
            };

            streamPanel.FullscreenRequested += (s, e) =>
            {
                if (s is StreamPanel panel)
                {
                    ToggleStreamFullscreen(panel);
                }
            };

            return streamPanel;
        }

        private void UpdateStreamLayout()
        {
            if (streamLayoutPanel == null) return;

            CancelPick();
            var panelsToPreserve = streamLayoutPanel.Controls.OfType<StreamPanel>().OrderBy(panel => (int)panel.Tag).ToList();
            var reusedPanels = new HashSet<StreamPanel>();
            var panelsToDispose = new List<StreamPanel>();
            int totalCells = rows * columns;
            var layoutUrls = streamUrls
                .Select(url => url ?? string.Empty)
                .ToList();

            streamLayoutService.EnsureCapacity(layoutUrls, totalCells);

            ContentPanel.SuspendLayout();
            streamLayoutPanel.SuspendLayout();
            SetRedraw(streamLayoutPanel, false);
            isUpdatingStreamLayout = true;

            try
            {
                // Only the views that are too many leave; the others stay in place, so that their pages play on.
                foreach (var panel in panelsToPreserve.Skip(totalCells))
                    streamLayoutPanel.Controls.Remove(panel);
                ShapeGrid();
                PlacePanels(layoutUrls, panelsToPreserve, reusedPanels);

                panelsToDispose = panelsToPreserve
                    .Where(panel => !reusedPanels.Contains(panel))
                    .ToList();

                streamUrls = layoutUrls;
            }
            finally
            {
                isUpdatingStreamLayout = false;
                streamLayoutPanel.ResumeLayout(true);
                ContentPanel.ResumeLayout(true);
                SetRedraw(streamLayoutPanel, true);
            }

            foreach (var panel in panelsToDispose)
                SafeDispose.Run(panel);
            if (activeStreamPanel?.Parent != streamLayoutPanel)
                activeStreamPanel = null;
            UpdateStartPage();
            UpdateMinimumSize();
        }

        // The rows and columns of the grid; every one has the same share.
        private void ShapeGrid()
        {
            streamLayoutPanel.RowStyles.Clear();
            streamLayoutPanel.ColumnStyles.Clear();
            streamLayoutPanel.RowCount = rows;
            streamLayoutPanel.ColumnCount = columns;

            for (int r = 0; r < rows; r++)
                streamLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));

            for (int c = 0; c < columns; c++)
                streamLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        }

        // The views that were there keep their place in the order and take over the address of it; missing ones are made.
        private void PlacePanels(IReadOnlyList<string> layoutUrls, IReadOnlyList<StreamPanel> existing, ISet<StreamPanel> reused)
        {
            int panelIndex = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    string url = panelIndex < layoutUrls.Count ? layoutUrls[panelIndex] : "";
                    StreamPanel streamPanel;

                    if (panelIndex < existing.Count)
                    {
                        streamPanel = existing[panelIndex];
                        reused.Add(streamPanel);
                        streamPanel.StreamUrl = url;
                    }
                    else
                    {
                        streamPanel = CreateStreamPanel(url, panelIndex);
                    }

                    streamPanel.Tag = panelIndex;
                    if (streamPanel.Parent == streamLayoutPanel)
                        streamLayoutPanel.SetCellPosition(streamPanel, new TableLayoutPanelCellPosition(c, r));
                    else
                        streamLayoutPanel.Controls.Add(streamPanel, c, r);
                    panelIndex++;
                }
            }
        }

        // One view may be smaller than the whole window of a 2x2 layout; the window never gets smaller than its views need.
        private void UpdateMinimumSize()
        {
            var views = WindowMinimum.For(rows, columns, 2 * HalfGap, 2 * HalfGap, HalfGap);
            var frame = Size - ClientSize;
            var minimum = new Size(views.Width + frame.Width, views.Height + TOP_BAR_EXPANDED_HEIGHT + frame.Height);
            // Not more than the monitor offers.
            Rectangle area = (IsHandleCreated ? Screen.FromControl(this) : Screen.PrimaryScreen).WorkingArea;
            MinimumSize = new Size(Math.Min(minimum.Width, area.Width), Math.Min(minimum.Height, area.Height));
        }

        private void UpdateStreamUrlsList()
        {
            if (streamLayoutPanel == null)
                return;

            int cellCount = streamLayoutPanel.RowCount * streamLayoutPanel.ColumnCount;
            streamLayoutService.EnsureCapacity(streamUrls, cellCount);
            foreach (StreamPanel panel in streamLayoutPanel.Controls.OfType<StreamPanel>())
            {
                if (panel.Tag is int slot && slot >= 0 && slot < streamUrls.Count)
                    streamUrls[slot] = panel.StreamUrl ?? string.Empty;
            }

            WViewer.Diagnostics.UiLog.WriteLine($"Stream URLs updated: {streamUrls.Count} URLs");
        }

        private void UpdateStreamLayoutPosition()
        {
            if (streamLayoutPanel == null) return;

            int x = HalfGap;
            int y = HalfGap;
            int width = workspaceContent.ClientSize.Width - (2 * HalfGap);
            int height = workspaceContent.ClientSize.Height - y - HalfGap;

            streamLayoutPanel.Location = new Point(x, y);
            streamLayoutPanel.Size = new Size(Math.Max(0, width), Math.Max(0, height));
        }

        private void OnStreamUrlChanged(object sender, string newUrl)
        {
            if (isUpdatingStreamLayout)
                return;

            WViewer.Diagnostics.UiLog.WriteLine($"Stream URL geändert: {newUrl}");

            UpdateStreamUrlsList();
            UpdateStartPage();
        }

        internal void ApplyLayoutSelection(StreamLayoutOption dimensions)
        {
            if (isRestoringPreset)
                return;

            if (dimensions == null)
                return;

            ExitStreamFullscreen();

            UpdateStreamUrlsList();
            currentLayoutName = dimensions.DisplayName;
            rows = dimensions.Rows;
            columns = dimensions.Columns;

            UpdateStreamLayout();
            RefreshSettingsFormState();
        }

        public void ToggleStreamFullscreen(StreamPanel panel)
        {
            if (fullscreenController.IsActive && (panel == null || panel == fullscreenController.Panel))
            {
                ExitStreamFullscreen();
                return;
            }
            if (panel == null || panel.Parent != streamLayoutPanel || string.IsNullOrWhiteSpace(panel.StreamUrl))
                return;

            CancelPick();
            if (settingsSidebar?.Visible == true)
                HideSettingsSidebar();
            fullscreenController.Toggle(streamLayoutPanel, panel);
            panel.SetFullscreen(fullscreenController.IsActive && fullscreenController.Panel == panel);
            FullScreen = fullscreenController.IsActive && fullscreenTarget == FullscreenTarget.Screen;
            panel.StreamControl?.FocusBrowser();
        }

        private void ExitStreamFullscreen()
        {
            if (!fullscreenController.IsActive)
                return;

            var left = fullscreenController.Panel;
            fullscreenController.ExitIfActive(streamLayoutPanel);
            left?.SetFullscreen(false);
            FullScreen = false;
        }

        public bool IsLayoutOneByOne() => rows == 1 && columns == 1;
    }
}
