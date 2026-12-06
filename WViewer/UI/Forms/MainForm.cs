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
        private Button btnSettings;
        internal event Action<Form> WebsiteWindowRequested;
        private WorkspaceSettingsSidebar settingsSidebar;
        private Panel workspace;
        private Panel workspaceContent;
        private TableLayoutPanel streamLayoutPanel;
        private TableLayoutPanel workspaceToolbar;
        private TextBox workspaceAddress;
        private Button backButton, forwardButton, refreshButton, fullscreenButton;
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
        private readonly ExternalDragTracker dragTracker = new ExternalDragTracker();
        private bool _dragLeaveCheckPending;
        private Timer dragTrackingTimer;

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
        private const int DRAG_TRACKING_INTERVAL_MS = 25;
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
            InitializeDragTracking();

            this.AllowDrop = true;

            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundBlack);
            RememberBoundsKey = "Main";
            this.MinimumSize = new Size(640, 360);
            this.Size = new Size(1024, 768);
            this.CenterToScreen();

            LoadPresetState(preset ?? StreamPreset.CreateEmptyStartupPreset());
            isPresetLoaded = !string.IsNullOrWhiteSpace(activePresetName);
            CreateIntegratedUI();
            Shown += (sender, args) =>
            {
                if (IsLayoutOneByOne() && string.IsNullOrWhiteSpace(GetPanelBySlot(0)?.StreamUrl))
                    workspaceAddress.Focus();
            };

        }
        private static FormOptions CreateFormOptions()
        {
            return FormOptions.CreateStandard("WViewer", icon: SettingsSidebar.AppLogo);
        }
        protected override void OnDragLeave(EventArgs e)
        {
            base.OnDragLeave(e);
            ScheduleDragLeaveCheck();
        }
        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);

            if (!ExternalDragTracker.ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            TrackExternalDrag(new Point(e.X, e.Y));
        }
        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);

            if (!ExternalDragTracker.ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            DropOnStreamAt(new Point(e.X, e.Y), e.Data);
        }
        private void TrackExternalDrag(Point screenPos)
            => TrackExternalDrag(null, screenPos);

        private void TrackExternalDrag(StreamPanel fallbackPanel, Point screenPos)
        {
            StartExternalDragTracking();
            dragTracker.SetTargetPanel(ExternalDragTracker.FindPanelAt(streamLayoutPanel, screenPos) ?? fallbackPanel);
        }

        private void InitializeDragTracking()
        {
            dragTrackingTimer = new Timer(components)
            {
                Interval = DRAG_TRACKING_INTERVAL_MS
            };
            dragTrackingTimer.Tick += DragTrackingTimer_Tick;
        }

        private void StartExternalDragTracking()
        {
            dragTracker.Activate();

            if (dragTrackingTimer != null && !dragTrackingTimer.Enabled)
                dragTrackingTimer.Start();
        }

        private void DragTrackingTimer_Tick(object sender, EventArgs e)
        {
            if (!dragTracker.IsActive)
            {
                dragTrackingTimer.Stop();
                return;
            }

            if (IsDisposed || streamLayoutPanel == null || streamLayoutPanel.IsDisposed)
            {
                ResetDragState();
                return;
            }

            StreamPanel panel = ExternalDragTracker.FindPanelAt(streamLayoutPanel, Cursor.Position);
            if (panel == null)
                ResetDragState();
            else
                dragTracker.SetTargetPanel(panel);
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
            ContentPanel.Controls.Add(CreateWorkspaceToolbar());
            workspaceContent.Resize += (sender, args) => UpdateStreamLayoutPosition();
            CreateLblTitle();

            lblTitle.Height = TOP_BAR_EXPANDED_HEIGHT;

            CreateStreamLayoutArea();
            UpdateStreamLayout();
            UpdateStreamLayoutPosition();
            UpdateWorkspaceToolbar();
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

        private Control CreateWorkspaceToolbar()
        {
            workspaceToolbar = UIStyles.TableLayoutPanels.CreateDark(6, 1);
            workspaceToolbar.Dock = DockStyle.Top;
            workspaceToolbar.Height = 44;
            workspaceToolbar.Padding = new Padding(8, 6, 8, 6);
            workspaceToolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            btnSettings = CreateToolbarButton(UIStyles.Buttons.Presets.Settings, "Settings", () =>
            {
                if (settingsSidebar?.Visible == true)
                    HideSettingsSidebar();
                else
                    ShowSettingsSidebar();
            });

            backButton = CreateToolbarButton(UIStyles.Buttons.Presets.Back, "Back", () => GetActivePanel()?.StreamControl?.GoBack());
            forwardButton = CreateToolbarButton(UIStyles.Buttons.Presets.Forward, "Forward", () => GetActivePanel()?.StreamControl?.GoForward());
            refreshButton = CreateToolbarButton(UIStyles.Buttons.Presets.Settings.WithSymbol(UIStyles.Symbols.Refresh), "Reload (F5)", () => GetActivePanel()?.StreamControl?.RefreshStream());
            fullscreenButton = CreateToolbarButton(UIStyles.Buttons.Presets.Fullscreen, "Fullscreen (F11)", () => ToggleStreamFullscreen(GetActivePanel()));

            workspaceAddress = UIStyles.TextBoxes.CreateStandard("", "https://example.com");
            workspaceAddress.AccessibleName = Loc.S("Website address");
            workspaceAddress.AutoSize = false;
            workspaceAddress.Dock = DockStyle.Fill;
            workspaceAddress.Margin = new Padding(0, 0, 4, 0);
            DroppedTextReader.EnableLinkDrop(workspaceAddress, text =>
            {
                workspaceAddress.Text = text;
                SubmitWorkspaceAddress();
            });
            workspaceAddress.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter || !IsLayoutOneByOne())
                    return;

                args.SuppressKeyPress = true;
                SubmitWorkspaceAddress();
            };

            var controls = new Control[] { btnSettings, backButton, forwardButton, refreshButton, workspaceAddress, fullscreenButton };
            for (int index = 0; index < controls.Length; index++)
            {
                workspaceToolbar.ColumnStyles.Add(index == 4
                    ? new ColumnStyle(SizeType.Percent, 100)
                    : new ColumnStyle(SizeType.Absolute, 36));
                workspaceToolbar.Controls.Add(controls[index], index, 0);
            }

            return workspaceToolbar;
        }

        private static Button CreateToolbarButton(ErikwnkWFUI.Styles.UIButtonPreset preset, string label, Action action)
        {
            var button = UIStyles.Buttons.CreateSymbol(preset, Loc.S(label), new Size(32, 32));
            Loc.BindButtonToolTip(button, label);
            UIStyles.Localize(button, b => b.AccessibleName = Loc.S(label));
            button.Margin = new Padding(0, 0, 4, 0);
            button.Click += (sender, args) => action();
            return button;
        }

        private void UpdateWorkspaceToolbar()
        {
            if (workspaceToolbar == null)
                return;

            var panel = GetActivePanel();
            var browser = panel?.StreamControl;
            bool single = IsLayoutOneByOne();
            workspaceToolbar.SuspendLayout();
            try
            {
                backButton.Enabled = browser?.CanGoBack == true;
                forwardButton.Enabled = browser?.CanGoForward == true;
                refreshButton.Enabled = browser?.CanReload == true;
                fullscreenButton.Enabled = !string.IsNullOrWhiteSpace(panel?.StreamUrl);
                workspaceAddress.Visible = single;
                if (single && !workspaceAddress.ContainsFocus)
                {
                    Uri uri = browser?.CurrentAddress;
                    workspaceAddress.Text = WebsiteAddress.IsWebUri(uri) ? uri.AbsoluteUri : panel?.StreamUrl ?? "";
                }
            }
            finally
            {
                workspaceToolbar.ResumeLayout();
            }
        }

        private StreamPanel GetPanelBySlot(int slot) => streamLayoutPanel?.Controls.OfType<StreamPanel>()
            .FirstOrDefault(panel => panel.Tag is int index && index == slot);

        private void SubmitWorkspaceAddress()
        {
            if (IsLayoutOneByOne() && TrySetPanelAddress(0, workspaceAddress.Text))
                GetActivePanel()?.StreamControl?.FocusBrowser();
        }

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
            UpdateWorkspaceToolbar();
            return true;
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
                settingsSidebar.StreamAddressSubmitted += (slot, input) =>
                {
                    if (TrySetPanelAddress(slot, input))
                        settingsSidebar.SetStreamAddress(slot, GetPanelBySlot(slot)?.StreamUrl);
                };
                var openWindow = UIStyles.Buttons.CreateStandard(Loc.S("Open active page in new window"), Loc.S("Open a separate website window"), new Size(200, 32));
                Loc.Bind(openWindow, "Open active page in new window");
                Loc.BindButtonToolTip(openWindow, "Open a separate website window");
                openWindow.Click += (sender, args) =>
                {
                    var panel = GetActivePanel();
                    Uri uri = panel?.StreamControl?.CurrentAddress;
                    if (WebsiteAddress.IsWebUri(uri) || WebsiteAddress.TryParse(panel?.StreamUrl, out uri))
                        WebsiteWindowRequested?.Invoke(new WebsiteForm(uri));
                };
                settingsSidebar.AddRow(openWindow);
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
            btnSettings.Focus();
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
                if (IsLayoutOneByOne())
                {
                    ExitStreamFullscreen();
                    UpdateWorkspaceToolbar();
                    workspaceAddress.Focus();
                    workspaceAddress.SelectAll();
                }
                else
                {
                    ExitStreamFullscreen();
                    ShowSettingsSidebar();
                    if (panel?.Tag is int slot)
                        settingsSidebar.FocusStreamAddress(slot);
                }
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
                ResetDragState();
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
            workspaceContent.AllowDrop = true;
            AttachContentPanelDragHandlers();

            streamLayoutPanel = UIStyles.TableLayoutPanels.CreateDark(columns, rows);
            UIStyles.Colors.Follow(streamLayoutPanel, () => streamLayoutPanel.BackColor = UIStyles.Colors.BackgroundBlack);
            streamLayoutPanel.AllowDrop = true;
            streamLayoutPanel.DragOver += StreamLayoutPanel_DragOver;
            streamLayoutPanel.DragLeave += StreamLayoutPanel_DragLeave;
            streamLayoutPanel.DragEnter += StreamLayoutPanel_DragEnter;
            streamLayoutPanel.DragDrop += StreamLayoutPanel_DragDrop;

            workspaceContent.Controls.Add(streamLayoutPanel);
            UpdateStreamLayoutPosition();
        }

        private void AttachContentPanelDragHandlers()
        {
            DetachContentPanelDragHandlers();
            workspaceContent.DragOver += StreamLayoutPanel_DragOver;
            workspaceContent.DragLeave += StreamLayoutPanel_DragLeave;
            workspaceContent.DragEnter += StreamLayoutPanel_DragEnter;
            workspaceContent.DragDrop += StreamLayoutPanel_DragDrop;
        }

        private void DetachContentPanelDragHandlers()
        {
            workspaceContent.DragOver -= StreamLayoutPanel_DragOver;
            workspaceContent.DragLeave -= StreamLayoutPanel_DragLeave;
            workspaceContent.DragEnter -= StreamLayoutPanel_DragEnter;
            workspaceContent.DragDrop -= StreamLayoutPanel_DragDrop;
        }
        private void StreamLayoutPanel_DragOver(object sender, DragEventArgs e)
        {
            if (!ExternalDragTracker.ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            TrackExternalDrag(new Point(e.X, e.Y));
        }

        private void StreamLayoutPanel_DragLeave(object sender, EventArgs e)
        {
            ScheduleDragLeaveCheck();
        }

        private void OnStreamPanelExternalDragOver(object sender, DragEventArgs e)
        {
            if (!ExternalDragTracker.ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            TrackExternalDrag(sender as StreamPanel, new Point(e.X, e.Y));
        }

        private void OnStreamPanelExternalDragDrop(object sender, DragEventArgs e)
        {
            if (!ExternalDragTracker.ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            DropOnStreamAt(sender as StreamPanel, new Point(e.X, e.Y), e.Data);
        }

        private void OnStreamPanelExternalDragLeave(object sender, EventArgs e)
        {
            ScheduleDragLeaveCheck();
        }

        private void OnStreamPanelExternalDragCompleted(object sender, EventArgs e)
        {
            ResetDragState();
        }

        private void StreamLayoutPanel_DragDrop(object sender, DragEventArgs e)
        {
            if (!ExternalDragTracker.ContainsSupportedDropData(e.Data))
            {
                ResetDragState();
                return;
            }

            e.Effect = DragDropEffects.Copy;
            DropOnStreamAt(new Point(e.X, e.Y), e.Data);
        }

        private void StreamLayoutPanel_DragEnter(object sender, DragEventArgs e)
        {
            if (!ExternalDragTracker.ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            TrackExternalDrag(new Point(e.X, e.Y));
        }

        private void ResetDragState()
        {
            dragTracker.Reset();
            _dragLeaveCheckPending = false;

            if (dragTrackingTimer != null)
                dragTrackingTimer.Stop();
        }

        private void ScheduleDragLeaveCheck()
        {
            if (!dragTracker.IsActive || _dragLeaveCheckPending || !IsHandleCreated || IsDisposed)
                return;

            _dragLeaveCheckPending = true;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    _dragLeaveCheckPending = false;

                    if (IsDisposed || !dragTracker.IsActive)
                        return;

                    StreamPanel panel = ExternalDragTracker.FindPanelAt(streamLayoutPanel, Cursor.Position);
                    if (panel == null)
                        ResetDragState();
                    else
                        dragTracker.SetTargetPanel(panel);
                }));
            }
            catch (InvalidOperationException)
            {
                _dragLeaveCheckPending = false;
            }
        }

        private void DropOnStreamAt(Point screenPos, IDataObject data)
            => DropOnStreamAt(null, screenPos, data);

        private void DropOnStreamAt(StreamPanel fallbackPanel, Point screenPos, IDataObject data)
        {
            if (!ExternalDragTracker.ContainsSupportedDropData(data))
            {
                ResetDragState();
                return;
            }

            StreamPanel targetPanel = dragTracker.ResolveTarget(streamLayoutPanel, fallbackPanel, screenPos);

            targetPanel?.AcceptDroppedData(data);
            ResetDragState();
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
                openEmptySettings: false, useCellOverlay: !IsLayoutOneByOne())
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
            streamPanel.Deselected += OnStreamRemoved;
            streamPanel.ExternalDragCompleted += OnStreamPanelExternalDragCompleted;
            streamPanel.ExternalDragOver += OnStreamPanelExternalDragOver;
            streamPanel.ExternalDragDrop += OnStreamPanelExternalDragDrop;
            streamPanel.ExternalDragLeave += OnStreamPanelExternalDragLeave;
            streamPanel.BrowserFocused += (sender, args) =>
            {
                if (isUpdatingStreamLayout || streamPanel.Parent != streamLayoutPanel)
                    return;

                activeStreamPanel = streamPanel;
                UpdateWorkspaceToolbar();
            };
            streamPanel.BrowserStateChanged += (sender, args) =>
            {
                if (!isUpdatingStreamLayout && GetActivePanel() == streamPanel)
                    UpdateWorkspaceToolbar();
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

            ResetDragState();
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
                            streamPanel.UseCellOverlay = totalCells > 1;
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
            UpdateWorkspaceToolbar();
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
            UpdateWorkspaceToolbar();
            SavePresetState();
        }
        private void OnStreamRemoved(object sender, EventArgs e)
        {
            UpdateStreamUrlsList();
            UpdateWorkspaceToolbar();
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
            FullScreen = fullscreenController.IsActive;
            workspaceToolbar.Visible = !FullScreen;
            panel.StreamControl?.FocusBrowser();
        }

        private void ExitStreamFullscreen()
        {
            if (!fullscreenController.IsActive)
                return;

            fullscreenController.ExitIfActive(streamLayoutPanel);
            FullScreen = false;
            workspaceToolbar.Show();
            UpdateWorkspaceToolbar();
        }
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
