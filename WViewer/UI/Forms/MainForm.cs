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
    public partial class MainForm : AppForm
    {
        // ========== FIELDS ==========
        // UI Elements
        private TitleBarControl lblTitle;

        // Nothing asks for a separate website window at the moment; the way to it stays for later.
#pragma warning disable CS0067
        internal event Action<Form> WebsiteWindowRequested;
#pragma warning restore CS0067
        private WorkspaceSettingsSidebar settingsSidebar;
        private Panel workspace;
        private Panel workspaceContent;
        private TableLayoutPanel streamLayoutPanel;
        private StreamPanel activeStreamPanel;
        private readonly IStreamLayoutService streamLayoutService;
        private readonly IPresetService presetService;
        private readonly IUrlValidator urlValidator;
        private readonly IYouTubeUrlService youTubeUrlService;
        private readonly IPlayerUrlResolver playerUrlResolver;
        private readonly IStreamSiteService streamSiteService;

        // Fullscreen
        private readonly FullscreenController fullscreenController = new FullscreenController();

        // Drag & Drop

        // Layout Management
        private int rows = 1;
        private int columns = 1;
        private string activePresetName = "Default";
        private string currentLayoutName = "1x1";
        private List<string> streamUrls = new List<string>();
        private bool isRestoringPreset = false;
        private bool isPresetLoaded = false;
        private bool isUpdatingStreamLayout = false;
        private bool isFormClosing = false;

        // Constants
        private const int TOP_BAR_EXPANDED_HEIGHT = 30;
        private const int OUTER_MARGIN = 2;
        private const int CELL_HORIZONTAL_MARGIN = 1;
        private const int CELL_VERTICAL_MARGIN = 2;
        private const int WM_SETREDRAW = 0x000B;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        // ========== CONSTRUCTOR ==========
        public MainForm(
            IStreamLayoutService streamLayoutService,
            IPresetService presetService,
            StreamPreset preset,
            IUrlValidator urlValidator,
            IYouTubeUrlService youTubeUrlService,
            IPlayerUrlResolver playerUrlResolver = null,
            IStreamSiteService streamSiteService = null)
            : base(CreateFormOptions())
        {
            this.streamLayoutService = streamLayoutService;
            this.presetService = presetService;
            this.urlValidator = urlValidator;
            this.youTubeUrlService = youTubeUrlService;
            this.playerUrlResolver = playerUrlResolver;
            this.streamSiteService = streamSiteService;

            InitializeComponent();
            InitializeCellTracking();

            this.AllowDrop = true;

            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundBlack);
            RememberBoundsKey = "Main";
            this.MinimumSize = new Size(640, 360);
            this.Size = new Size(1024, 768);
            this.CenterToScreen();

            LoadPresetState(preset ?? StreamPreset.CreateEmptyStartupPreset());
            isPresetLoaded = !string.IsNullOrWhiteSpace(activePresetName);
            fullscreenTarget = viewSettings.LoadFullscreenTarget();
            CreateIntegratedUI();
            Shown += (sender, args) =>
            {
                if (IsLayoutOneByOne() && string.IsNullOrWhiteSpace(GetPanelBySlot(0)?.StreamUrl))
                    GetPanelBySlot(0).EditAddress();
            };

        }
        private static FormOptions CreateFormOptions()
        {
            return FormOptions.CreateStandard("WViewer", icon: SettingsSidebar.AppLogo);
        }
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
            if (isRestoringPreset || !isPresetLoaded || string.IsNullOrWhiteSpace(activePresetName) || presetService == null)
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
                ShowInfoMessage(errorMessage ?? Loc.S("The preset could not be saved."), Loc.S("Save preset"));
            }
        }

        // ========== 1. UI CREATION METHODS ==========
        private void CreateIntegratedUI()
        {
            workspace = UIStyles.Panels.CreateDark();
            workspaceContent = UIStyles.Panels.CreateDark();
            workspace.Controls.Add(workspaceContent);
            ContentPanel.Controls.Add(workspace);
            workspaceContent.Resize += (sender, args) => UpdateStreamLayoutPosition();
            CreateLblTitle();

            lblTitle.Height = TOP_BAR_EXPANDED_HEIGHT;

            CreateStreamLayoutArea();
            UpdateStreamLayout();
            UpdateStreamLayoutPosition();
        }


        private void CreateLblTitle()
        {
            lblTitle = this.TitleBar;
            UpdateWindowTitle();
            lblTitle.TitleTextAlign = ContentAlignment.MiddleCenter;
            lblTitle.Height = TOP_BAR_EXPANDED_HEIGHT;
        }

        private void UpdateWindowTitle()
        {
            string title = isPresetLoaded && !string.IsNullOrWhiteSpace(activePresetName)
                ? $"WViewer - {activePresetName}"
                : "WViewer";

            Text = title;

            if (lblTitle != null)
                lblTitle.Title = title;
        }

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

        private bool TrySetPanelAddress(int slot, string input)
        {
            var panel = GetPanelBySlot(slot);
            if (panel == null)
                return false;

            if (string.IsNullOrWhiteSpace(input))
            {
                if (fullscreenController.Panel == panel)
                    ExitStreamFullscreen();
                panel.ApplyAddress(string.Empty);
                return true;
            }

            if (!WebsiteAddress.TryParse(input, out Uri uri))
            {
                ErrorNotification.ShowWarning(Loc.S("Enter a valid HTTP or HTTPS address."), Loc.S("Website"), this);
                return false;
            }

            panel.ApplyAddress(uri.AbsoluteUri);
            activeStreamPanel = panel;
            return true;
        }

        private void ToggleSettingsSidebar()
        {
            if (settingsSidebar?.Visible == true)
            {
                HideSettingsSidebar();
                return;
            }

            ShowSettingsSidebar();
        }

        private void ShowSettingsSidebar(bool focusPresets = false)
        {
            if (settingsSidebar == null)
            {
                settingsSidebar = new WorkspaceSettingsSidebar(streamLayoutService.SupportedLayouts);
                settingsSidebar.NonePresetSelected += (sender, args) => ReturnToStartupPage();
                settingsSidebar.CreatePresetRequested += (sender, args) => CreateNewPresetFromUserInput();
                settingsSidebar.PresetSelected += SettingsForm_PresetSelected;
                settingsSidebar.RenamePresetRequested += SettingsForm_RenamePresetRequested;
                settingsSidebar.DeletePresetRequested += SettingsForm_DeletePresetRequested;
                settingsSidebar.LayoutSelected += SettingsForm_LayoutSelected;
                settingsSidebar.TopMostChanged += topMost => TopMost = topMost;
                settingsSidebar.CloseRequested += (sender, args) => HideSettingsSidebar();
                settingsSidebar.SetFullscreenTarget(fullscreenTarget);
                settingsSidebar.FullscreenTargetChanged += target =>
                {
                    fullscreenTarget = target;
                    viewSettings.SaveFullscreenTarget(target);
                    // A view that is in fullscreen stays so and changes over to the new kind at once.
                    FullScreen = fullscreenController.IsActive && target == FullscreenTarget.Screen;
                };
                settingsSidebar.StreamAddressSubmitted += (slot, input) =>
                {
                    if (TrySetPanelAddress(slot, input))
                        settingsSidebar.SetStreamAddress(slot, GetPanelBySlot(slot)?.StreamUrl);
                };
                workspace.Controls.Add(settingsSidebar);
            }

            RefreshSettingsFormState();
            CompositionRoot.ShowPendingUpdate(settingsSidebar.VersionBar);

            settingsSidebar.Show();
            if (focusPresets)
                settingsSidebar.FocusPresets();
        }

        private void HideSettingsSidebar()
        {
            settingsSidebar.Hide();
            GetActivePanel()?.StreamControl?.FocusBrowser();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && settingsSidebar?.ContainsFocus == true)
            {
                HideSettingsSidebar();
                return true;
            }

            return HandleBrowserShortcut(keyData, GetActivePanel()) || base.ProcessCmdKey(ref msg, keyData);
        }

        private bool HandleBrowserShortcut(Keys keyData, StreamPanel panel)
        {
            if (keyData == Keys.F5)
            {
                panel?.StreamControl?.RefreshStream();
                return true;
            }

            if (keyData == Keys.F11)
            {
                ToggleStreamFullscreen(panel);
                return true;
            }

            if (keyData == Keys.Escape && fullscreenController.IsActive)
            {
                ExitStreamFullscreen();
                return true;
            }

            if (keyData == (Keys.Control | Keys.L))
            {
                (panel ?? GetPanelBySlot(0))?.EditAddress();
                return true;
            }

            return false;
        }

        private void RefreshSettingsFormState()
        {
            if (settingsSidebar == null)
                return;

            settingsSidebar.SetPresets(presetService.LoadPresets(), activePresetName, isPresetLoaded);
            settingsSidebar.SetSelectedLayout(currentLayoutName);
            settingsSidebar.SetTopMost(TopMost);
            settingsSidebar.SetStreamAddresses(streamUrls, rows * columns);
        }

        private void SettingsForm_PresetSelected(string selectedPresetName)
        {
            if (isRestoringPreset || string.IsNullOrWhiteSpace(selectedPresetName))
                return;

            var preset = presetService
                .LoadPresets()
                .FirstOrDefault(item => string.Equals(item.Name, selectedPresetName, StringComparison.OrdinalIgnoreCase));

            if (preset == null)
                return;

            LoadPresetIntoWindow(preset);
        }

        private void SettingsForm_LayoutSelected(StreamLayoutOption layout)
        {
            if (layout == null)
                return;

            ApplyLayoutSelection(layout);
        }

        private void SettingsForm_RenamePresetRequested(string presetName)
        {
            if (string.IsNullOrWhiteSpace(presetName))
                return;

            string newName = PromptForPresetName(Loc.S("Rename preset"), Loc.S("Preset name"), presetName, Loc.S("Rename"));
            if (string.IsNullOrWhiteSpace(newName))
            {
                RefreshSettingsFormState();
                return;
            }

            newName = newName.Trim();
            if (IsReservedPresetName(newName))
            {
                ShowInfoMessage(Loc.S("This preset name is reserved."), Loc.S("Invalid name"));
                RefreshSettingsFormState();
                return;
            }

            if (!presetService.RenamePreset(presetName, newName, out string errorMessage))
            {
                ShowInfoMessage(errorMessage ?? Loc.S("The preset could not be renamed."), Loc.S("Rename preset"));
                RefreshSettingsFormState();
                return;
            }

            if (string.Equals(activePresetName, presetName, StringComparison.OrdinalIgnoreCase))
            {
                activePresetName = newName;
                UpdateWindowTitle();
            }

            RefreshSettingsFormState();
            ToastNotification.Show(Loc.S("Preset renamed: {0}", newName), this);
        }

        private void SettingsForm_DeletePresetRequested(string presetName)
        {
            if (string.IsNullOrWhiteSpace(presetName))
                return;

            var result = ErikwnkWFUI.Forms.MessageBox.Show(
                Loc.S("Delete preset \"{0}\"?", presetName),
                Loc.S("Delete preset"),
                ErikwnkWFUI.Forms.MessageBoxButtons.YesNo,
                ErikwnkWFUI.Forms.MessageBoxIcon.Warning,
                this,
                size: ErikwnkWFUI.Forms.FormSize.Small);

            if (result != DialogResult.Yes)
            {
                RefreshSettingsFormState();
                return;
            }

            bool deletedActivePreset = string.Equals(activePresetName, presetName, StringComparison.OrdinalIgnoreCase);

            if (!presetService.DeletePreset(presetName))
            {
                ShowInfoMessage(Loc.S("The preset could not be deleted."), Loc.S("Delete preset"));
                RefreshSettingsFormState();
                return;
            }

            ToastNotification.Show(Loc.S("Preset deleted: {0}", presetName), this);

            if (deletedActivePreset)
                ReturnToStartupPage(false, false);
            else
                RefreshSettingsFormState();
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

        private void ReturnToStartupPage(bool showToast = true, bool saveCurrentPreset = true)
        {
            if (isRestoringPreset)
                return;

            if (saveCurrentPreset && isPresetLoaded)
                SavePresetState(false);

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

                if (showToast)
                    ToastNotification.Show(Loc.S("No preset selected"), this);
            }
            finally
            {
                isRestoringPreset = false;
            }
        }


        private void CreateNewPresetFromUserInput()
        {
            string presetName = PromptForPresetName(Loc.S("New preset"), Loc.S("Preset name"), string.Empty, Loc.S("Create"));
            if (string.IsNullOrWhiteSpace(presetName))
            {
                RefreshSettingsFormState();
                return;
            }

            presetName = presetName.Trim();

            if (IsReservedPresetName(presetName))
            {
                ShowInfoMessage(Loc.S("This preset name is reserved."), Loc.S("Invalid name"));
                RefreshSettingsFormState();
                return;
            }

            if (presetService.LoadPresets().Any(item => string.Equals(item.Name, presetName, StringComparison.OrdinalIgnoreCase)))
            {
                ShowInfoMessage(Loc.S("A preset with this name already exists."), Loc.S("Preset exists"));
                RefreshSettingsFormState();
                return;
            }

            var preset = new StreamPreset
            {
                Name = presetName,
                LayoutName = currentLayoutName,
                StreamUrls = new List<string>(streamUrls)
            };

            if (!streamLayoutService.TryGetLayout(preset.LayoutName, out var layout))
            {
                layout = streamLayoutService.SupportedLayouts.First();
                preset.LayoutName = layout.DisplayName;
            }

            streamLayoutService.EnsureCapacity(preset.StreamUrls, layout.Rows * layout.Columns);

            if (!presetService.SavePreset(preset, out string errorMessage))
            {
                ShowInfoMessage(errorMessage ?? Loc.S("The preset could not be created."), Loc.S("Create preset"));
                RefreshSettingsFormState();
                return;
            }

            ToastNotification.Show(Loc.S("Preset created: {0}", presetName), this);

            RefreshSettingsFormState();
            LoadPresetIntoWindow(preset, false);
        }

        private string PromptForPresetName(string title, string labelText, string initialName, string acceptText)
        {
            using (var dialog = UIStyles.Forms.CreateInputStandard(labelText, title, initialName ?? string.Empty, placeholder: Loc.S("Preset name")))
            {
                dialog.OkButtonText = acceptText;
                dialog.TrimValue = true;
                dialog.Validator = name => IsReservedPresetName(name) ? Loc.S("This preset name is reserved.") : null;

                return dialog.ShowDialog(this) == DialogResult.OK
                    ? dialog.Value
                    : string.Empty;
            }
        }

        private static bool IsReservedPresetName(string presetName)
        {
            // The names the sidebar shows for "no preset" in either language.
            return new[] { WorkspaceSettingsSidebar.NonePresetText, WorkspaceSettingsSidebar.CreatePresetText, "Keine", "Neues Preset..." }
                .Any(reserved => string.Equals(presetName, reserved, StringComparison.OrdinalIgnoreCase));
        }

        private void ShowInfoMessage(string message, string title)
        {
            ErikwnkWFUI.Forms.MessageBox.Show(
                message,
                title,
                ErikwnkWFUI.Forms.MessageBoxButtons.OK,
                ErikwnkWFUI.Forms.MessageBoxIcon.Info,
                this,
                size: ErikwnkWFUI.Forms.FormSize.Small);
        }

        private void CreateStreamLayoutArea()
        {
            streamLayoutPanel = UIStyles.TableLayoutPanels.CreateDark(columns, rows);
            UIStyles.Colors.Follow(streamLayoutPanel, () => streamLayoutPanel.BackColor = UIStyles.Colors.BackgroundBlack);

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

        // ========== 3. STREAM MANAGEMENT ==========
        private StreamPanel CreateStreamPanel(string url, int index)
        {
            var streamPanel = new StreamPanel(urlValidator, youTubeUrlService, playerUrlResolver, streamSiteService, url,
                usePlayerView: !IsLayoutOneByOne())
            {
                Dock = DockStyle.Fill,
                Tag = index,
                Margin = new Padding(
                    CELL_HORIZONTAL_MARGIN,
                    CELL_VERTICAL_MARGIN,
                    CELL_HORIZONTAL_MARGIN,
                    CELL_VERTICAL_MARGIN),
                Padding = new Padding(0)
            };

            streamPanel.UrlChanged += OnStreamUrlChanged;
            streamPanel.SettingsRequested += (sender, args) => ToggleSettingsSidebar();
            streamPanel.MoveDragged += OnCellMoveDragged;
            streamPanel.MoveDropped += OnCellMoveDropped;
            streamPanel.BrowserFocused += (sender, args) =>
            {
                if (!isUpdatingStreamLayout && streamPanel.Parent == streamLayoutPanel)
                    activeStreamPanel = streamPanel;
            };
            streamPanel.BrowserKeyDown += (sender, args) =>
            {
                if (streamPanel.Parent == streamLayoutPanel && HandleBrowserShortcut(args.KeyData, streamPanel))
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
                streamLayoutPanel.Controls.Clear();
                streamLayoutPanel.RowStyles.Clear();
                streamLayoutPanel.ColumnStyles.Clear();

                streamLayoutPanel.RowCount = rows;
                streamLayoutPanel.ColumnCount = columns;

                for (int r = 0; r < rows; r++)
                    streamLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));

                for (int c = 0; c < columns; c++)
                    streamLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));

                int panelIndex = 0;
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        string url = panelIndex < layoutUrls.Count ? layoutUrls[panelIndex] : "";

                        StreamPanel streamPanel;

                        if (panelIndex < panelsToPreserve.Count)
                        {
                            streamPanel = panelsToPreserve[panelIndex];
                            reusedPanels.Add(streamPanel);
                            streamPanel.UsePlayerView = totalCells > 1;
                            streamPanel.StreamUrl = url;
                        }
                        else
                        {
                            streamPanel = CreateStreamPanel(url, panelIndex);
                        }

                        streamPanel.Tag = panelIndex;
                        streamLayoutPanel.Controls.Add(streamPanel, c, r);
                        panelIndex++;
                    }
                }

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
                panel.Dispose();
            if (activeStreamPanel?.Parent != streamLayoutPanel)
                activeStreamPanel = null;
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

            int x = OUTER_MARGIN;
            int y = OUTER_MARGIN;
            int width = workspaceContent.ClientSize.Width - (2 * OUTER_MARGIN);
            int height = workspaceContent.ClientSize.Height - y - OUTER_MARGIN;

            streamLayoutPanel.Location = new Point(x, y);
            streamLayoutPanel.Size = new Size(Math.Max(0, width), Math.Max(0, height));
        }

        // ========== 4. STREAM EVENTS ==========
        private void OnStreamUrlChanged(object sender, string newUrl)
        {
            if (isUpdatingStreamLayout)
                return;

            WViewer.Diagnostics.UiLog.WriteLine($"Stream URL geändert: {newUrl}");

            UpdateStreamUrlsList();
            if (sender is StreamPanel changed && changed.Tag is int slot)
                settingsSidebar?.SetStreamAddress(slot, newUrl);
            SavePresetState();
        }
        // ========== 5. LAYOUT MANAGEMENT ==========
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
            SavePresetState();
        }

        // ========== 6. FULLSCREEN METHODS ==========
        public void ToggleStreamFullscreen(StreamPanel panel)
        {
            if (fullscreenController.IsActive && (panel == null || panel == fullscreenController.Panel))
            {
                ExitStreamFullscreen();
                return;
            }
            if (panel == null || panel.Parent != streamLayoutPanel || string.IsNullOrWhiteSpace(panel.StreamUrl))
                return;

            if (settingsSidebar?.Visible == true)
                HideSettingsSidebar();
            fullscreenController.Toggle(streamLayoutPanel, panel);
            FullScreen = fullscreenController.IsActive && fullscreenTarget == FullscreenTarget.Screen;
            panel.StreamControl?.FocusBrowser();
        }

        private void ExitStreamFullscreen()
        {
            if (!fullscreenController.IsActive)
                return;

            fullscreenController.ExitIfActive(streamLayoutPanel);
            FullScreen = false;
        }
        private readonly ViewSettingsStore viewSettings = new ViewSettingsStore();
        private FullscreenTarget fullscreenTarget;

        public bool IsLayoutOneByOne() => rows == 1 && columns == 1;

        // ========== 9. DISPOSE ==========
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            isFormClosing = true;
            SavePresetState(false);
            base.OnFormClosing(e);
        }

    }
}
