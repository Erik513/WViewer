using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CustomWFUI;
using CustomWFUI.Controls;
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
        private WViewerSettingsForm settingsForm;
        private ToolTip toolTip;
        private bool isSettingsDialogOpen;
        private TableLayoutPanel streamLayoutPanel;
        private Panel startupGuidePanel;
        private readonly IStreamLayoutService streamLayoutService;
        private readonly IPresetService presetService;
        private readonly IUrlValidator urlValidator;
        private readonly IYouTubeUrlService youTubeUrlService;
        private readonly IPlayerUrlResolver playerUrlResolver;
        private readonly IStreamSiteService streamSiteService;

        // Fullscreen
        private bool isFullscreenMode = false;
        private StreamPanel streamPanel = null;
        private Control fullscreenPanelOriginalParent;
        private int fullscreenPanelOriginalRow;
        private int fullscreenPanelOriginalColumn;
        private TableLayoutPanelLayout fullscreenOriginalLayout;

        // Drag & Drop
        private StreamPanel _currentDragTargetPanel;
        private bool _isExternalDragActive;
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
        private const int TOOLBAR_INNER_PADDING = 8;
        private const int DRAG_TRACKING_INTERVAL_MS = 25;
        private const int WM_SETREDRAW = 0x000B;
        private const string SettingsIcon = "\uE713";
        private const string IconFontName = "Segoe MDL2 Assets";

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        // Hilfsklasse für Layout-Speicherung
        private class TableLayoutPanelLayout
        {
            public int RowCount { get; set; }
            public int ColumnCount { get; set; }
            public List<RowStyle> RowStyles { get; set; } = new List<RowStyle>();
            public List<ColumnStyle> ColumnStyles { get; set; } = new List<ColumnStyle>();
            public Dictionary<Control, (int row, int col)> ControlPositions { get; set; } = new Dictionary<Control, (int, int)>();

        }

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

            this.Resize += MainForm_Resize;
            this.Move += MainForm_Move;
            this.ContentPanel.Resize += MainForm_Resize;

        }
        private static WViewerStyledFormOptions CreateFormOptions()
        {
            return new WViewerStyledFormOptions
            {
                Borderless = true,
                BorderSize = 3,
                Resizable = true,
                Title = "WViewer",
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

            if (!ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            TrackExternalDrag(new Point(e.X, e.Y));
        }
        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);

            if (!ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            DropOnStreamAt(new Point(e.X, e.Y), e.Data);
        }
        private void TrackExternalDrag(Point screenPos)
            => TrackExternalDrag(null, screenPos);

        private void TrackExternalDrag(StreamPanel fallbackPanel, Point screenPos)
        {
            StartExternalDragTracking();
            SetDragTargetPanel(GetPanelFromScreenPosition(screenPos) ?? fallbackPanel);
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
            _isExternalDragActive = true;

            if (dragTrackingTimer != null && !dragTrackingTimer.Enabled)
                dragTrackingTimer.Start();
        }

        private void DragTrackingTimer_Tick(object sender, EventArgs e)
        {
            if (!_isExternalDragActive)
            {
                dragTrackingTimer.Stop();
                return;
            }

            if (IsDisposed || streamLayoutPanel == null || streamLayoutPanel.IsDisposed)
            {
                ResetDragState();
                return;
            }

            StreamPanel panel = GetPanelFromScreenPosition(Cursor.Position);
            if (panel == null)
                ResetDragState();
            else
                SetDragTargetPanel(panel);
        }

        private StreamPanel GetPanelFromScreenPosition(Point screenPos)
        {
            if (streamLayoutPanel == null || streamLayoutPanel.IsDisposed)
                return null;

            Point tlpClient = streamLayoutPanel.PointToClient(screenPos);
            if (!streamLayoutPanel.ClientRectangle.Contains(tlpClient))
                return null;

            return GetPanelFromPosition(tlpClient);
        }

        private StreamPanel GetPanelFromPosition(Point clientPos)
        {
            if (streamLayoutPanel == null ||
                streamLayoutPanel.RowCount <= 0 ||
                streamLayoutPanel.ColumnCount <= 0)
            {
                return null;
            }

            int column = GetIndexAtOffset(clientPos.X, streamLayoutPanel.GetColumnWidths());
            int row = GetIndexAtOffset(clientPos.Y, streamLayoutPanel.GetRowHeights());

            if (row < 0 || column < 0)
                return null;

            return streamLayoutPanel.GetControlFromPosition(column, row) as StreamPanel;
        }

        private static int GetIndexAtOffset(int offset, int[] sizes)
        {
            if (offset < 0 || sizes == null)
                return -1;

            int current = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                current += Math.Max(0, sizes[i]);
                if (offset < current)
                    return i;
            }

            return -1;
        }

        private void SetDragTargetPanel(StreamPanel panel)
        {
            if (_currentDragTargetPanel == panel)
            {
                if (panel?.StreamOverlay?.CurrentState != StreamOverlay.BarState.Settings)
                    panel?.PreviewExternalDrop();
                return;
            }

            CollapseDragTarget(_currentDragTargetPanel);
            _currentDragTargetPanel = panel;
            _currentDragTargetPanel?.PreviewExternalDrop();
        }

        private static void CollapseDragTarget(StreamPanel panel)
        {
            if (panel == null)
                return;

            if (string.IsNullOrWhiteSpace(panel.StreamUrl))
                panel.PreviewExternalDrop();
            else
                panel.StreamOverlay?.SetState(StreamOverlay.BarState.Collapsed, false);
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
            if (isRestoringPreset || !isPresetLoaded || presetService == null)
                return;

            if (isFullscreenMode && streamPanel != null)
            {
                streamLayoutService.EnsureCapacity(streamUrls, rows * columns);
                int index = (fullscreenPanelOriginalRow * columns) + fullscreenPanelOriginalColumn;

                if (index >= 0 && index < streamUrls.Count)
                    streamUrls[index] = streamPanel.StreamUrl ?? string.Empty;
            }
            else if (streamLayoutPanel != null)
            {
                UpdateStreamUrlsList();
            }

            int cellCount = rows * columns;
            var preset = new StreamPreset
            {
                Name = activePresetName,
                LayoutName = currentLayoutName,
                StreamUrls = streamUrls
                    .Take(cellCount)
                    .Select(url => url ?? string.Empty)
                    .ToList()
            };

            presetService.SavePreset(preset);

            if (showToast && !isFormClosing)
                ToastNotification.Show($"Preset saved: {activePresetName}", this);
        }

        // ========== 1. UI CREATION METHODS ==========
        private void CreateIntegratedUI()
        {
            ClearContentPanelControls();
            ClearControlCollection(this.TitleBarControlsPanel);
            streamLayoutPanel = null;
            startupGuidePanel = null;
            CreateLblTitle();
            CreateTitleBarControls();
            CreateToolTips();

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

            UpdateTitleBarControlsLayout();
            UpdateStreamLayoutPosition();
            UpdateTopBarAutoHideState();
        }

        private void ClearContentPanelControls()
        {
            if (ContentPanel == null)
                return;

            DetachContentPanelDragHandlers();
            ClearControlCollection(ContentPanel);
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
            startupGuidePanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UIStyles.Colors.BackgroundBlack,
                Padding = new Padding(36)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = UIStyles.Colors.BackgroundBlack,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 74f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60f));

            var title = new Label
            {
                Text = "Welcome to WViewer",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.BottomCenter,
                ForeColor = Color.White,
                BackColor = UIStyles.Colors.BackgroundBlack,
                Font = new Font(Font.FontFamily, 18f, FontStyle.Bold)
            };

            var copy = new Label
            {
                Text = "Create a preset or load an existing one to start arranging stream views.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.Gainsboro,
                BackColor = UIStyles.Colors.BackgroundBlack,
                Font = new Font(Font.FontFamily, 10f, FontStyle.Regular)
            };

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = false,
                BackColor = UIStyles.Colors.BackgroundBlack,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            var btnCreatePreset = UIStyles.Buttons.CreatePrimary("New preset", "Create a new preset", new Size(120, 32));
            btnCreatePreset.Click += (s, e) => CreateNewPresetFromUserInput();

            var btnOpenPresetList = UIStyles.Buttons.CreateStandard("Presets", "Open preset list", new Size(110, 32));
            btnOpenPresetList.Click += (s, e) => ShowSettingsForm(true);

            actions.Controls.Add(btnCreatePreset);
            actions.Controls.Add(btnOpenPresetList);
            actions.Resize += (s, e) =>
            {
                int totalWidth = actions.Controls.Cast<Control>().Sum(control => control.Width + control.Margin.Horizontal);
                actions.Padding = new Padding(Math.Max(0, (actions.ClientSize.Width - totalWidth) / 2), 6, 0, 0);
            };

            layout.Controls.Add(title, 0, 1);
            layout.Controls.Add(copy, 0, 2);
            layout.Controls.Add(actions, 0, 3);

            startupGuidePanel.Controls.Add(layout);
            ContentPanel.Controls.Add(startupGuidePanel);
        }

        private void CreateTitleBarControls()
        {
            btnSettings = UIStyles.Buttons.CreateStandard(SettingsIcon, "Open settings", new Size(30, 26));
            btnSettings.Font = new Font(IconFontName, 10f, FontStyle.Regular);
            btnSettings.TextAlign = ContentAlignment.MiddleCenter;
            btnSettings.Padding = new Padding(0);
            btnSettings.AccessibleName = "Settings";
            btnSettings.Click += (s, e) => ToggleSettingsForm();
            this.TitleBarControlsPanel.Controls.Add(btnSettings);
            UpdateTitleBarControlsLayout();
        }

        private void ToggleSettingsForm()
        {
            ShowSettingsForm();
        }

        private void ShowSettingsForm(bool openPresetDropDown = false)
        {
            if (isSettingsDialogOpen)
            {
                settingsForm?.Activate();
                return;
            }

            EnsureSettingsForm();
            RefreshSettingsFormState();
            PositionSettingsForm();

            settingsForm.TopMost = TopMost;

            if (openPresetDropDown)
                settingsForm.OpenPresetDropDown();

            isSettingsDialogOpen = true;

            try
            {
                settingsForm.ShowDialog(this);
            }
            finally
            {
                isSettingsDialogOpen = false;
                RefreshSettingsFormState();
            }
        }

        private void EnsureSettingsForm()
        {
            if (settingsForm != null && !settingsForm.IsDisposed)
                return;

            settingsForm = new WViewerSettingsForm(streamLayoutService.SupportedLayouts);
            settingsForm.NonePresetSelected += (s, e) => ReturnToStartupPage();
            settingsForm.CreatePresetRequested += (s, e) => CreateNewPresetFromUserInput();
            settingsForm.PresetSelected += SettingsForm_PresetSelected;
            settingsForm.RenamePresetRequested += SettingsForm_RenamePresetRequested;
            settingsForm.DeletePresetRequested += SettingsForm_DeletePresetRequested;
            settingsForm.LayoutSelected += SettingsForm_LayoutSelected;
            settingsForm.TopMostChanged += SettingsForm_TopMostChanged;
            settingsForm.FormClosed += (s, e) => settingsForm = null;
        }

        private void RefreshSettingsFormState()
        {
            if (settingsForm == null || settingsForm.IsDisposed)
                return;

            settingsForm.SetPresets(presetService.LoadPresets(), activePresetName, isPresetLoaded);
            settingsForm.SetSelectedLayout(currentLayoutName);
            settingsForm.SetTopMost(TopMost);
        }

        private void PositionSettingsForm()
        {
            if (settingsForm == null || settingsForm.IsDisposed)
                return;

            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            Rectangle ownerBounds = WindowState == FormWindowState.Minimized
                ? RestoreBounds
                : Bounds;

            int x = ownerBounds.Left + ((ownerBounds.Width - settingsForm.Width) / 2);
            int y = ownerBounds.Top + ((ownerBounds.Height - settingsForm.Height) / 2);

            settingsForm.Location = new Point(
                Math.Max(workingArea.Left, Math.Min(x, workingArea.Right - settingsForm.Width)),
                Math.Max(workingArea.Top, Math.Min(y, workingArea.Bottom - settingsForm.Height)));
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

            var result = CustomWFUI.Forms.CustomMessageBox.Show(
                $"Delete preset \"{presetName}\"?",
                "Delete preset",
                CustomWFUI.Forms.CustomMessageBoxButtons.YesNo,
                CustomWFUI.Forms.CustomMessageBoxIcon.Warning,
                GetDialogOwnerForm(),
                CustomWFUI.Forms.CustomMessageBoxSize.Small);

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

        private void SettingsForm_TopMostChanged(bool topMost)
        {
            TopMost = topMost;

            if (settingsForm != null && !settingsForm.IsDisposed)
                settingsForm.TopMost = topMost;
        }

        private void LoadPresetIntoWindow(StreamPreset preset, bool showToast = true)
        {
            if (preset == null)
                return;

            if (isFullscreenMode)
                ExitStreamFullscreen();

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

            if (isFullscreenMode)
                ExitStreamFullscreen();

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
                StreamUrls = new List<string>()
            };

            if (!streamLayoutService.TryGetLayout(preset.LayoutName, out var layout))
            {
                layout = streamLayoutService.SupportedLayouts.First();
                preset.LayoutName = layout.DisplayName;
            }

            streamLayoutService.EnsureCapacity(preset.StreamUrls, layout.Rows * layout.Columns);
            presetService.SavePreset(preset);
            ToastNotification.Show($"Preset created: {presetName}", this);

            RefreshSettingsFormState();
            LoadPresetIntoWindow(preset, false);
        }

        private string PromptForPresetName(string title, string labelText, string initialName, string acceptText)
        {
            using (var dialog = new CustomWFUI.Forms.StyledForm(CreateDialogOptions(title)))
            using (var textBox = UIStyles.TextBoxes.CreateStandard(initialName ?? string.Empty, "Preset name"))
            using (var btnCreate = UIStyles.Buttons.CreatePrimary(acceptText, acceptText, new Size(88, 30)))
            using (var btnCancel = UIStyles.Buttons.CreateStandard("Cancel", "Cancel", new Size(88, 30)))
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(400, 170);
                dialog.ContentPanel.BackColor = UIStyles.Colors.BackgroundDark;
                dialog.ContentPanel.Padding = new Padding(12);

                var layout = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 3,
                    BackColor = UIStyles.Colors.BackgroundDark
                };
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

                var label = new Label
                {
                    Text = labelText,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    ForeColor = Color.White,
                    BackColor = UIStyles.Colors.BackgroundDark
                };

                textBox.Dock = DockStyle.Fill;
                textBox.Text = initialName ?? string.Empty;
                textBox.Margin = new Padding(0, 0, 0, 8);

                var buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.RightToLeft,
                    WrapContents = false,
                    BackColor = UIStyles.Colors.BackgroundDark
                };

                btnCreate.DialogResult = DialogResult.OK;
                btnCancel.DialogResult = DialogResult.Cancel;
                buttons.Controls.Add(btnCancel);
                buttons.Controls.Add(btnCreate);

                layout.Controls.Add(label, 0, 0);
                layout.Controls.Add(textBox, 0, 1);
                layout.Controls.Add(buttons, 0, 2);

                dialog.ContentPanel.Controls.Add(layout);
                dialog.AcceptButton = btnCreate;
                dialog.CancelButton = btnCancel;
                dialog.Shown += (s, e) =>
                {
                    textBox.Focus();
                    textBox.SelectAll();
                };

                return dialog.ShowDialog(GetDialogOwnerForm()) == DialogResult.OK
                    ? textBox.Text
                    : string.Empty;
            }
        }

        private Form GetDialogOwnerForm()
        {
            return settingsForm != null && !settingsForm.IsDisposed && settingsForm.Visible
                ? (Form)settingsForm
                : this;
        }

        private static bool IsReservedPresetName(string presetName)
        {
            return string.Equals(presetName, WViewerSettingsForm.NonePresetText, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(presetName, WViewerSettingsForm.CreatePresetText, StringComparison.OrdinalIgnoreCase);
        }

        private void ShowInfoMessage(string message, string title)
        {
            CustomWFUI.Forms.CustomMessageBox.Show(
                message,
                title,
                CustomWFUI.Forms.CustomMessageBoxButtons.OK,
                CustomWFUI.Forms.CustomMessageBoxIcon.Info,
                GetDialogOwnerForm(),
                CustomWFUI.Forms.CustomMessageBoxSize.Small);
        }

        private static CustomWFUI.Forms.StyledFormOptions CreateDialogOptions(string title)
        {
            return new CustomWFUI.Forms.StyledFormOptions
            {
                Type = CustomWFUI.Forms.StyledFormType.Dialog,
                Borderless = true,
                BorderSize = 2,
                Resizable = false,
                Title = title,
                TitleTextAlign = ContentAlignment.MiddleCenter,
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true,
                AllowWindowSnapAndMaximize = false,
                TitleBarBackColor = UIStyles.Colors.BackgroundDark
            };
        }

        private void CreateStreamLayoutArea()
        {
            this.ContentPanel.AllowDrop = true;
            AttachContentPanelDragHandlers();

            streamLayoutPanel = new TableLayoutPanel
            {
                BackColor = UIStyles.Colors.Black,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.None,
                Margin = new Padding(0),
                Padding = new Padding(0),
                AllowDrop = true
            };
            streamLayoutPanel.DragOver += StreamLayoutPanel_DragOver;
            streamLayoutPanel.DragLeave += StreamLayoutPanel_DragLeave;
            streamLayoutPanel.DragEnter += StreamLayoutPanel_DragEnter;
            streamLayoutPanel.DragDrop += StreamLayoutPanel_DragDrop;

            this.ContentPanel.Controls.Add(streamLayoutPanel);
            UpdateStreamLayoutPosition();
        }

        private void AttachContentPanelDragHandlers()
        {
            DetachContentPanelDragHandlers();
            this.ContentPanel.DragOver += StreamLayoutPanel_DragOver;
            this.ContentPanel.DragLeave += StreamLayoutPanel_DragLeave;
            this.ContentPanel.DragEnter += StreamLayoutPanel_DragEnter;
            this.ContentPanel.DragDrop += StreamLayoutPanel_DragDrop;
        }

        private void DetachContentPanelDragHandlers()
        {
            this.ContentPanel.DragOver -= StreamLayoutPanel_DragOver;
            this.ContentPanel.DragLeave -= StreamLayoutPanel_DragLeave;
            this.ContentPanel.DragEnter -= StreamLayoutPanel_DragEnter;
            this.ContentPanel.DragDrop -= StreamLayoutPanel_DragDrop;
        }
        private void StreamLayoutPanel_DragOver(object sender, DragEventArgs e)
        {
            if (!ContainsSupportedDropData(e.Data))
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
            if (!ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            TrackExternalDrag(sender as StreamPanel, new Point(e.X, e.Y));
        }

        private void OnStreamPanelExternalDragDrop(object sender, DragEventArgs e)
        {
            if (!ContainsSupportedDropData(e.Data))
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
            if (!ContainsSupportedDropData(e.Data))
            {
                ResetDragState();
                return;
            }

            e.Effect = DragDropEffects.Copy;
            DropOnStreamAt(new Point(e.X, e.Y), e.Data);
        }

        private void StreamLayoutPanel_DragEnter(object sender, DragEventArgs e)
        {
            if (!ContainsSupportedDropData(e.Data))
                return;

            e.Effect = DragDropEffects.Copy;
            TrackExternalDrag(new Point(e.X, e.Y));
        }

        private void ResetDragState()
        {
            CollapseDragTarget(_currentDragTargetPanel);
            _currentDragTargetPanel = null;
            _isExternalDragActive = false;
            _dragLeaveCheckPending = false;

            if (dragTrackingTimer != null)
                dragTrackingTimer.Stop();
        }

        private void ScheduleDragLeaveCheck()
        {
            if (!_isExternalDragActive || _dragLeaveCheckPending || !IsHandleCreated || IsDisposed)
                return;

            _dragLeaveCheckPending = true;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    _dragLeaveCheckPending = false;

                    if (IsDisposed || !_isExternalDragActive)
                        return;

                    StreamPanel panel = GetPanelFromScreenPosition(Cursor.Position);
                    if (panel == null)
                        ResetDragState();
                    else
                        SetDragTargetPanel(panel);
                }));
            }
            catch (InvalidOperationException)
            {
                _dragLeaveCheckPending = false;
            }
        }

        private static bool ContainsSupportedDropData(IDataObject data)
        {
            return data != null &&
                   (data.GetDataPresent(DataFormats.Text) ||
                    data.GetDataPresent("UniformResourceLocator") ||
                    data.GetDataPresent(DataFormats.FileDrop));
        }

        private void DropOnStreamAt(Point screenPos, IDataObject data)
            => DropOnStreamAt(null, screenPos, data);

        private void DropOnStreamAt(StreamPanel fallbackPanel, Point screenPos, IDataObject data)
        {
            if (!ContainsSupportedDropData(data))
            {
                ResetDragState();
                return;
            }

            StreamPanel targetPanel =
                GetPanelFromScreenPosition(screenPos) ??
                fallbackPanel ??
                _currentDragTargetPanel;

            targetPanel?.AcceptDroppedData(data);
            ResetDragState();
        }



        private void CreateToolTips()
        {
            toolTip?.Dispose();
            toolTip = UIStyles.ToolTips.CreateToolTip();
            toolTip.SetToolTip(btnSettings, "Open settings");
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

            var panelsToPreserve = streamLayoutPanel.Controls.OfType<StreamPanel>().ToList();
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

                streamUrls = layoutUrls
                    .Take(totalCells)
                    .Select(url => url ?? string.Empty)
                    .ToList();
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
            streamUrls.Clear();

            if (streamLayoutPanel == null)
                return;

            for (int r = 0; r < streamLayoutPanel.RowCount; r++)
            {
                for (int c = 0; c < streamLayoutPanel.ColumnCount; c++)
                {
                    var panel = streamLayoutPanel.GetControlFromPosition(c, r) as StreamPanel;
                    streamUrls.Add(panel?.StreamUrl ?? string.Empty);
                }
            }

            WViewer.UI.Diagnostics.UiLog.WriteLine($"Stream URLs updated: {streamUrls.Count} URLs");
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
            int width = this.ContentPanel.ClientSize.Width - (2 * OUTER_MARGIN);
            int height = this.ContentPanel.ClientSize.Height - y - OUTER_MARGIN;

            streamLayoutPanel.Location = new Point(x, y);
            streamLayoutPanel.Size = new Size(Math.Max(0, width), Math.Max(0, height));
        }

        // ========== 4. STREAM EVENTS ==========
        private void OnStreamAdded(object sender, string streamUrl)
        {
            if (isUpdatingStreamLayout)
                return;

            WViewer.UI.Diagnostics.UiLog.WriteLine($"Stream hinzugefügt: {streamUrl}");
            UpdateStreamUrlsList();
            UpdateTopBarAutoHideState();
        }
        private void OnStreamUrlChanged(object sender, string newUrl)
        {
            if (isUpdatingStreamLayout)
                return;

            WViewer.UI.Diagnostics.UiLog.WriteLine($"Stream URL geändert: {newUrl}");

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

            if (isFullscreenMode)
                ExitStreamFullscreen();

            UpdateStreamUrlsList();
            currentLayoutName = dimensions.DisplayName;
            rows = dimensions.Rows;
            columns = dimensions.Columns;

            if (isPresetLoaded)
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
            if (panel == null || string.IsNullOrWhiteSpace(panel.StreamUrl))
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine("Fullscreen not possible without a stream URL");
                return;
            }

            if (!isFullscreenMode)
                EnterStreamFullscreen(panel);
            else if (streamPanel == panel)
                ExitStreamFullscreen();
            else if (isFullscreenMode && streamPanel != panel)
            {
                ExitStreamFullscreen();
                EnterStreamFullscreen(panel);
            }
        }
        public bool IsLayoutOneByOne() => rows == 1 && columns == 1;
        private void EnterStreamFullscreen(StreamPanel panel)
        {
            try
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Entering fullscreen for panel");

                SaveCurrentLayout();

                streamPanel = panel;
                fullscreenPanelOriginalParent = panel.Parent;

                var position = streamLayoutPanel.GetPositionFromControl(panel);
                fullscreenPanelOriginalRow = position.Row;
                fullscreenPanelOriginalColumn = position.Column;

                streamLayoutPanel.Controls.Remove(panel);

                foreach (Control control in streamLayoutPanel.Controls)
                {
                    control.Visible = false;
                }

                streamLayoutPanel.SuspendLayout();
                streamLayoutPanel.RowCount = 1;
                streamLayoutPanel.ColumnCount = 1;
                streamLayoutPanel.RowStyles.Clear();
                streamLayoutPanel.ColumnStyles.Clear();
                streamLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                streamLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

                streamLayoutPanel.Controls.Add(panel, 0, 0);
                panel.Dock = DockStyle.Fill;
                streamLayoutPanel.ResumeLayout(true);

                if (panel.StreamOverlay != null)
                {
                    panel.StreamOverlay.Visible = true;
                    panel.StreamOverlay.BringToFront();
                    panel.StreamOverlay.UpdatePosition();
                }

                isFullscreenMode = true;
                WViewer.UI.Diagnostics.UiLog.WriteLine("Entered fullscreen mode");
            }
            catch (Exception ex)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Error entering fullscreen: {ex.Message}");
                ExitStreamFullscreen();
            }
        }
        private void ExitStreamFullscreen()
        {
            try
            {
                if (streamPanel == null) return;

                WViewer.UI.Diagnostics.UiLog.WriteLine("Exiting fullscreen");

                streamLayoutPanel.Controls.Remove(streamPanel);
                RestoreSavedLayout();

                streamLayoutPanel.Controls.Add(streamPanel,
                    fullscreenPanelOriginalColumn, fullscreenPanelOriginalRow);
                streamPanel.Dock = DockStyle.Fill;

                foreach (Control control in streamLayoutPanel.Controls)
                {
                    control.Visible = true;
                }

                if (streamPanel.StreamOverlay != null)
                {
                    streamPanel.StreamOverlay.Visible = true;
                    streamPanel.StreamOverlay.UpdatePosition();
                }

                streamPanel = null;
                isFullscreenMode = false;
                WViewer.UI.Diagnostics.UiLog.WriteLine("Exited fullscreen mode");
            }
            catch (Exception ex)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Error exiting fullscreen: {ex.Message}");
            }
        }

        // ========== 7. LAYOUT SAVE/RESTORE ==========
        private void SaveCurrentLayout()
        {
            fullscreenOriginalLayout = new TableLayoutPanelLayout
            {
                RowCount = streamLayoutPanel.RowCount,
                ColumnCount = streamLayoutPanel.ColumnCount
            };

            foreach (RowStyle style in streamLayoutPanel.RowStyles)
            {
                fullscreenOriginalLayout.RowStyles.Add(new RowStyle(style.SizeType, style.Height));
            }

            foreach (ColumnStyle style in streamLayoutPanel.ColumnStyles)
            {
                fullscreenOriginalLayout.ColumnStyles.Add(new ColumnStyle(style.SizeType, style.Width));
            }

            foreach (Control control in streamLayoutPanel.Controls)
            {
                var position = streamLayoutPanel.GetPositionFromControl(control);
                fullscreenOriginalLayout.ControlPositions[control] = (position.Row, position.Column);
            }
        }
        private void RestoreSavedLayout()
        {
            if (fullscreenOriginalLayout == null) return;

            streamLayoutPanel.SuspendLayout();

            streamLayoutPanel.RowCount = fullscreenOriginalLayout.RowCount;
            streamLayoutPanel.ColumnCount = fullscreenOriginalLayout.ColumnCount;

            streamLayoutPanel.RowStyles.Clear();
            foreach (var style in fullscreenOriginalLayout.RowStyles)
            {
                streamLayoutPanel.RowStyles.Add(new RowStyle(style.SizeType, style.Height));
            }

            streamLayoutPanel.ColumnStyles.Clear();
            foreach (var style in fullscreenOriginalLayout.ColumnStyles)
            {
                streamLayoutPanel.ColumnStyles.Add(new ColumnStyle(style.SizeType, style.Width));
            }

            streamLayoutPanel.ResumeLayout(true);
        }

        // ========== 8. EVENT HANDLERS ==========
        private void MainForm_Resize(object sender, EventArgs e)
        {
            UpdateTitleBarControlsLayout();
            UpdateStreamLayoutPosition();

            if (settingsForm?.Visible == true)
                PositionSettingsForm();
        }
        private void MainForm_Move(object sender, EventArgs e)
        {
            if (settingsForm?.Visible == true)
                PositionSettingsForm();
        }
        private void UpdateTitleBarControlsLayout()
        {
            if (btnSettings == null)
                return;

            int top = Math.Max(0, (TOP_BAR_EXPANDED_HEIGHT - btnSettings.Height) / 2);
            btnSettings.Location = new Point(TOOLBAR_INNER_PADDING, top);

            SetTitleBarControlsWidth(btnSettings.Right + TOOLBAR_INNER_PADDING);
        }

        // ========== 9. DISPOSE ==========
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            isFormClosing = true;
            SavePresetState(false);
            toolTip?.Dispose();
            toolTip = null;
            DisposeSettingsForm();
            base.OnFormClosing(e);
        }

        private void DisposeSettingsForm()
        {
            var formToDispose = settingsForm;
            settingsForm = null;

            if (formToDispose != null && !formToDispose.IsDisposed)
                formToDispose.Dispose();
        }
    }
}
