using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ErikwnkWFUI;
using TitleBarControl = ErikwnkWFUI.Controls.TitleBarControl;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;
using WViewer.UI.Controls;
using WViewer.UI.Notifications;

namespace WViewer.UI.Forms
{
    public partial class MainForm : WViewerStyledForm
    {
        // ========== FIELDS ==========
        // UI Elements
        private TitleBarControl lblTitle;
        private Button btnSettings;
        internal event Action<Form> WebsiteWindowRequested;
        private WorkspaceSettingsSidebar settingsSidebar;
        private Button updateButton;
        private Panel workspace;
        private Panel workspaceContent;
        private TableLayoutPanel streamLayoutPanel;
        private Panel startupGuidePanel;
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

            this.BackColor = UIStyles.Colors.Black;
            this.MinimumSize = new Size(640, 360);
            this.Size = new Size(1024, 768);
            this.CenterToScreen();

            LoadPresetState(preset ?? StreamPreset.CreateEmptyStartupPreset());
            isPresetLoaded = !string.IsNullOrWhiteSpace(activePresetName);
            CreateIntegratedUI();

        }
        private static WViewerStyledFormOptions CreateFormOptions()
        {
            return new WViewerStyledFormOptions
            {
                Borderless = true,
                BorderSize = 3,
                Resizable = true,
                Title = "WViewer",
                Icon = SettingsSidebar.AppLogo,
                TitleTextAlign = ContentAlignment.MiddleCenter,
                ShowMinimizeButton = true,
                ShowMaximizeButton = true,
                ShowCloseButton = true,
                AllowWindowSnapAndMaximize = true,
                TitleBarBackColor = UIStyles.Colors.BackgroundDark
            };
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
                    ToastNotification.Show($"Preset saved: {activePresetName}", this);
            }
            else if (showToast && !isFormClosing)
            {
                ShowInfoMessage(errorMessage ?? "The preset could not be saved.", "Save preset");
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

            if (isPresetLoaded)
            {
                CreateStreamLayoutArea();
                UpdateStreamLayout();
            }
            else
            {
                CreateStartupGuidePage();
            }

            UpdateStreamLayoutPosition();
            UpdateTopBarAutoHideState();
        }

        private void ClearContentPanelControls()
        {
            if (workspaceContent == null)
                return;

            DetachContentPanelDragHandlers();
            ClearControlCollection(workspaceContent);
            streamLayoutPanel = null;
            startupGuidePanel = null;
        }

        private static void ClearControlCollection(Control parent)
        {
            if (parent == null)
                return;

            foreach (Control control in parent.Controls.Cast<Control>().ToList())
            {
                parent.Controls.Remove(control);
                control.Dispose();
            }
        }

        private void CreateLblTitle()
        {
            lblTitle = this.TitleBar;
            UpdateWindowTitle();
            lblTitle.TitleTextAlign = ContentAlignment.MiddleCenter;
            lblTitle.BackColor = UIStyles.Colors.BackgroundDark;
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

        private void CreateStartupGuidePage()
        {
            startupGuidePanel = UIStyles.Panels.CreateDark();
            startupGuidePanel.Padding = new Padding(36);
            var layout = UIStyles.TableLayoutPanels.CreateTransparent(1, 4);
            layout.Dock = DockStyle.Fill;

            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60f));

            var address = UIStyles.TextBoxes.CreateStandard("", "https://example.com");
            address.AccessibleName = "Website address";
            address.Dock = DockStyle.Fill;
            address.Margin = new Padding(0, 0, 8, 0);
            var open = UIStyles.Buttons.CreatePrimary("Open website", "Open a website in its own window", new Size(128, 32));
            open.Dock = DockStyle.Fill;
            open.Margin = Padding.Empty;
            open.Click += (s, e) => OpenWebsite(address.Text);
            address.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter)
                    return;
                e.SuppressKeyPress = true;
                OpenWebsite(address.Text);
            };

            var websiteRow = UIStyles.TableLayoutPanels.CreateTransparent(2, 1);
            websiteRow.Dock = DockStyle.Fill;
            websiteRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            websiteRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
            websiteRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            websiteRow.Controls.Add(address, 0, 0);
            websiteRow.Controls.Add(open, 1, 0);

            var actions = UIStyles.FlowLayoutPanels.CreateTransparent();
            actions.MinimumSize = Size.Empty;
            actions.Dock = DockStyle.Fill;
            actions.AutoSize = false;
            actions.Padding = new Padding(0, 8, 0, 0);
            var multiview = UIStyles.Buttons.CreateStandard("Multiview", "Open the multiview workspace", new Size(120, 32));
            multiview.Margin = new Padding(0, 0, 8, 0);
            multiview.Click += (s, e) => LoadPresetIntoWindow(StreamPreset.CreateEmptyStartupPreset(), false);

            var btnOpenPresetList = UIStyles.Buttons.CreateStandard("Presets", "Open preset list", new Size(110, 32));
            btnOpenPresetList.Margin = Padding.Empty;
            btnOpenPresetList.Click += (s, e) => ShowSettingsSidebar(true);

            actions.Controls.Add(multiview);
            actions.Controls.Add(btnOpenPresetList);
            layout.Controls.Add(websiteRow, 0, 1);
            layout.Controls.Add(actions, 0, 2);

            startupGuidePanel.Controls.Add(layout);
            workspaceContent.Controls.Add(startupGuidePanel);
        }

        private void OpenWebsite(string address)
        {
            if (!WebsiteForm.TryGetAddress(address, out Uri uri))
            {
                ErrorNotification.ShowWarning("Enter a valid HTTP or HTTPS address.", "Website", this);
                return;
            }

            WebsiteWindowRequested?.Invoke(new WebsiteForm(uri));
        }

        private Control CreateWorkspaceToolbar()
        {
            var toolbar = UIStyles.FlowLayoutPanels.CreateTransparent();
            toolbar.MinimumSize = Size.Empty;
            toolbar.AutoSize = false;
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 44;
            toolbar.Padding = new Padding(8, 6, 8, 6);

            btnSettings = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Settings, "Settings", new Size(32, 32));
            btnSettings.AccessibleName = "Settings";
            btnSettings.Margin = new Padding(0, 0, 8, 0);
            btnSettings.Click += (sender, args) =>
            {
                if (settingsSidebar?.Visible == true)
                    HideSettingsSidebar();
                else
                    ShowSettingsSidebar();
            };

            var newWebsite = UIStyles.Buttons.CreateStandard("New website", "Open a website window", new Size(116, 32));
            newWebsite.Margin = Padding.Empty;
            newWebsite.Click += (sender, args) =>
            {
                using (var dialog = UIStyles.Forms.CreateInputStandard("Website address", "New website", placeholder: "https://example.com"))
                {
                    dialog.StartPosition = FormStartPosition.CenterParent;
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        OpenWebsite(dialog.InputTextBox.Text);
                }
            };

            toolbar.Controls.Add(btnSettings);
            toolbar.Controls.Add(newWebsite);
            return toolbar;
        }

        private void ShowSettingsSidebar(bool focusPresets = false)
        {
            if (settingsSidebar == null)
            {
                settingsSidebar = new WorkspaceSettingsSidebar(streamLayoutService.SupportedLayouts);
                settingsSidebar.CloseRequested += (sender, args) => HideSettingsSidebar();
                settingsSidebar.NonePresetSelected += (sender, args) => ReturnToStartupPage();
                settingsSidebar.CreatePresetRequested += (sender, args) => CreateNewPresetFromUserInput();
                settingsSidebar.PresetSelected += SettingsForm_PresetSelected;
                settingsSidebar.RenamePresetRequested += SettingsForm_RenamePresetRequested;
                settingsSidebar.DeletePresetRequested += SettingsForm_DeletePresetRequested;
                settingsSidebar.LayoutSelected += SettingsForm_LayoutSelected;
                settingsSidebar.TopMostChanged += topMost => TopMost = topMost;
                workspace.Controls.Add(settingsSidebar);
            }

            RefreshSettingsFormState();
            if (updateButton == null)
            {
                updateButton = CompositionRoot.CreateUpdateAvailableButtonIfAvailable(this);
                if (updateButton != null)
                    settingsSidebar.AddRow(updateButton);
            }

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

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void RefreshSettingsFormState()
        {
            if (settingsSidebar == null)
                return;

            settingsSidebar.SetPresets(presetService.LoadPresets(), activePresetName, isPresetLoaded);
            settingsSidebar.SetSelectedLayout(currentLayoutName);
            settingsSidebar.SetTopMost(TopMost);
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

            string newName = PromptForPresetName("Rename preset", "Preset name", presetName, "Rename");
            if (string.IsNullOrWhiteSpace(newName))
            {
                RefreshSettingsFormState();
                return;
            }

            newName = newName.Trim();
            if (IsReservedPresetName(newName))
            {
                ShowInfoMessage("This preset name is reserved.", "Invalid name");
                RefreshSettingsFormState();
                return;
            }

            if (!presetService.RenamePreset(presetName, newName, out string errorMessage))
            {
                ShowInfoMessage(errorMessage ?? "The preset could not be renamed.", "Rename preset");
                RefreshSettingsFormState();
                return;
            }

            if (string.Equals(activePresetName, presetName, StringComparison.OrdinalIgnoreCase))
            {
                activePresetName = newName;
                UpdateWindowTitle();
            }

            RefreshSettingsFormState();
            ToastNotification.Show($"Preset renamed: {newName}", this);
        }

        private void SettingsForm_DeletePresetRequested(string presetName)
        {
            if (string.IsNullOrWhiteSpace(presetName))
                return;

            var result = ErikwnkWFUI.Forms.MessageBox.Show(
                $"Delete preset \"{presetName}\"?",
                "Delete preset",
                ErikwnkWFUI.Forms.MessageBoxButtons.YesNo,
                ErikwnkWFUI.Forms.MessageBoxIcon.Warning,
                this,
                ErikwnkWFUI.Forms.MessageBoxSize.Small);

            if (result != DialogResult.Yes)
            {
                RefreshSettingsFormState();
                return;
            }

            bool deletedActivePreset = string.Equals(activePresetName, presetName, StringComparison.OrdinalIgnoreCase);

            if (!presetService.DeletePreset(presetName))
            {
                ShowInfoMessage("The preset could not be deleted.", "Delete preset");
                RefreshSettingsFormState();
                return;
            }

            ToastNotification.Show($"Preset deleted: {presetName}", this);

            if (deletedActivePreset)
                ReturnToStartupPage(false, false);
            else
                RefreshSettingsFormState();
        }

        private void LoadPresetIntoWindow(StreamPreset preset, bool showToast = true)
        {
            if (preset == null)
                return;

            fullscreenController.ExitIfActive(streamLayoutPanel);

            isRestoringPreset = true;

            try
            {
                isPresetLoaded = true;
                LoadPresetState(preset);
                EnsureStreamLayoutAreaVisible();
                UpdateWindowTitle();
                RefreshSettingsFormState();
                UpdateStreamLayout();
                NotifyAllFloatingBars();
                UpdateTopBarAutoHideState();
                if (showToast)
                    ToastNotification.Show($"Preset loaded: {activePresetName}", this);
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

            fullscreenController.ExitIfActive(streamLayoutPanel);

            isRestoringPreset = true;

            try
            {
                ResetDragState();
                LoadPresetState(StreamPreset.CreateEmptyStartupPreset());
                isPresetLoaded = false;
                activePresetName = string.Empty;
                ClearContentPanelControls();
                CreateStartupGuidePage();
                UpdateWindowTitle();
                RefreshSettingsFormState();
                UpdateTopBarAutoHideState();

                if (showToast)
                    ToastNotification.Show("No preset selected", this);
            }
            finally
            {
                isRestoringPreset = false;
            }
        }

        private void EnsureStreamLayoutAreaVisible()
        {
            if (streamLayoutPanel != null)
                return;

            ClearContentPanelControls();
            CreateStreamLayoutArea();
        }

        private void CreateNewPresetFromUserInput()
        {
            string presetName = PromptForPresetName("New preset", "Preset name", string.Empty, "Create");
            if (string.IsNullOrWhiteSpace(presetName))
            {
                RefreshSettingsFormState();
                return;
            }

            presetName = presetName.Trim();

            if (IsReservedPresetName(presetName))
            {
                ShowInfoMessage("This preset name is reserved.", "Invalid name");
                RefreshSettingsFormState();
                return;
            }

            if (presetService.LoadPresets().Any(item => string.Equals(item.Name, presetName, StringComparison.OrdinalIgnoreCase)))
            {
                ShowInfoMessage("A preset with this name already exists.", "Preset exists");
                RefreshSettingsFormState();
                return;
            }

            var preset = new StreamPreset
            {
                Name = presetName,
                LayoutName = currentLayoutName,
                StreamUrls = isPresetLoaded && string.IsNullOrWhiteSpace(activePresetName)
                    ? new List<string>(streamUrls)
                    : new List<string>()
            };

            if (!streamLayoutService.TryGetLayout(preset.LayoutName, out var layout))
            {
                layout = streamLayoutService.SupportedLayouts.First();
                preset.LayoutName = layout.DisplayName;
            }

            streamLayoutService.EnsureCapacity(preset.StreamUrls, layout.Rows * layout.Columns);

            if (!presetService.SavePreset(preset, out string errorMessage))
            {
                ShowInfoMessage(errorMessage ?? "The preset could not be created.", "Create preset");
                RefreshSettingsFormState();
                return;
            }

            ToastNotification.Show($"Preset created: {presetName}", this);

            RefreshSettingsFormState();
            LoadPresetIntoWindow(preset, false);
        }

        private string PromptForPresetName(string title, string labelText, string initialName, string acceptText)
        {
            using (var dialog = UIStyles.Forms.CreateOptionsStandard(title))
            using (var textBox = UIStyles.TextBoxes.CreateStandard(initialName ?? string.Empty, "Preset name"))
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.SaveButtonText = acceptText;
                dialog.PropertyTable.AddRow(labelText, textBox);
                dialog.FitToContent();

                dialog.Shown += (s, e) =>
                {
                    textBox.Focus();
                    textBox.SelectAll();
                };

                return dialog.ShowDialog(this) == DialogResult.OK
                    ? textBox.Text
                    : string.Empty;
            }
        }

        private static bool IsReservedPresetName(string presetName)
        {
            return string.Equals(presetName, WorkspaceSettingsSidebar.NonePresetText, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(presetName, WorkspaceSettingsSidebar.CreatePresetText, StringComparison.OrdinalIgnoreCase);
        }

        private void ShowInfoMessage(string message, string title)
        {
            ErikwnkWFUI.Forms.MessageBox.Show(
                message,
                title,
                ErikwnkWFUI.Forms.MessageBoxButtons.OK,
                ErikwnkWFUI.Forms.MessageBoxIcon.Info,
                this,
                ErikwnkWFUI.Forms.MessageBoxSize.Small);
        }

        private void CreateStreamLayoutArea()
        {
            workspaceContent.AllowDrop = true;
            AttachContentPanelDragHandlers();

            streamLayoutPanel = UIStyles.TableLayoutPanels.CreateDark(columns, rows);
            streamLayoutPanel.BackColor = UIStyles.Colors.Black;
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
            {
                control.Invalidate(true);
                control.Update();
            }
        }

        // ========== 3. STREAM MANAGEMENT ==========
        private StreamPanel CreateStreamPanel(string url, int index)
        {
            var streamPanel = new StreamPanel(urlValidator, youTubeUrlService, playerUrlResolver, streamSiteService, url)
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
        }
        private void UpdateStreamUrlsList()
        {
            if (streamLayoutPanel == null)
                return;

            int cellCount = streamLayoutPanel.RowCount * streamLayoutPanel.ColumnCount;
            streamLayoutService.EnsureCapacity(streamUrls, cellCount);
            for (int r = 0; r < streamLayoutPanel.RowCount; r++)
            {
                for (int c = 0; c < streamLayoutPanel.ColumnCount; c++)
                {
                    var panel = streamLayoutPanel.GetControlFromPosition(c, r) as StreamPanel;
                    streamUrls[(r * streamLayoutPanel.ColumnCount) + c] = panel?.StreamUrl ?? string.Empty;
                }
            }

            WViewer.Diagnostics.UiLog.WriteLine($"Stream URLs updated: {streamUrls.Count} URLs");
        }
        private bool HasActiveStreams()
        {
            if (streamLayoutPanel == null)
                return false;

            return streamLayoutPanel.Controls.OfType<StreamPanel>()
                .Any(p => streamLayoutService.IsActiveStream(p.StreamUrl));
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
        private void OnStreamAdded(object sender, string streamUrl)
        {
            if (isUpdatingStreamLayout)
                return;

            WViewer.Diagnostics.UiLog.WriteLine($"Stream hinzugefügt: {streamUrl}");
            UpdateStreamUrlsList();
            UpdateTopBarAutoHideState();
        }
        private void OnStreamUrlChanged(object sender, string newUrl)
        {
            if (isUpdatingStreamLayout)
                return;

            WViewer.Diagnostics.UiLog.WriteLine($"Stream URL geändert: {newUrl}");

            UpdateStreamUrlsList();
            UpdateTopBarAutoHideState();
            SavePresetState();
        }
        private void OnStreamRemoved(object sender, EventArgs e)
        {
            UpdateStreamUrlsList();
            UpdateTopBarAutoHideState();
            SavePresetState();
        }
        private void UpdateTopBarAutoHideState()
        {
            TopBarAutoHideEnabled = HasActiveStreams();
        }
        // ========== 5. LAYOUT MANAGEMENT ==========
        private void ApplyLayoutSelection(StreamLayoutOption dimensions)
        {
            if (isRestoringPreset)
                return;

            if (dimensions == null)
                return;

            fullscreenController.ExitIfActive(streamLayoutPanel);

            UpdateStreamUrlsList();
            currentLayoutName = dimensions.DisplayName;
            rows = dimensions.Rows;
            columns = dimensions.Columns;

            if (!isPresetLoaded)
            {
                isPresetLoaded = true;
                EnsureStreamLayoutAreaVisible();
            }
            UpdateStreamLayout();

            NotifyAllFloatingBars();
            RefreshSettingsFormState();
            UpdateTopBarAutoHideState();
            SavePresetState();
        }
        private void NotifyAllFloatingBars()
        {
            if (streamLayoutPanel == null)
                return;

            foreach (Control control in streamLayoutPanel.Controls)
            {
                if (control is StreamPanel panel)
                {
                    panel.UpdateStreamOverlayButtons();
                }
            }
        }

        // ========== 6. FULLSCREEN METHODS ==========
        public void ToggleStreamFullscreen(StreamPanel panel)
        {
            fullscreenController.Toggle(streamLayoutPanel, panel);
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
