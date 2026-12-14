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
        private const int TOP_BAR_EXPANDED_HEIGHT = 30;
        // The gap between two views and between a view and the window edge: the same everywhere. A view keeps half of it on each
        // side, and so does the area around them all.
        private const int ViewGap = 2;
        private const int WM_SETREDRAW = 0x000B;

        private readonly IStreamLayoutService streamLayoutService;
        private readonly IPresetService presetService;
        private readonly IUrlValidator urlValidator;
        private readonly IYouTubeUrlService youTubeUrlService;
        private readonly IPlayerUrlResolver playerUrlResolver;
        private readonly IStreamSiteService streamSiteService;
        private readonly FullscreenController fullscreenController = new FullscreenController();
        private readonly ViewSettingsStore viewSettings = new ViewSettingsStore();
        private FullscreenTarget fullscreenTarget;

        private TitleBarControl lblTitle;
        private Panel workspace;
        private Panel workspaceContent;
        private TableLayoutPanel streamLayoutPanel;
        private StreamPanel activeStreamPanel;
        private WorkspaceSettingsSidebar settingsSidebar;
        private LibraryView library;
        private bool libraryOpen;

        // What the window holds.
        private int rows = 1;
        private int columns = 1;
        private string activePresetName = "Default";
        private string currentLayoutName = "1x1";
        private List<string> streamUrls = new List<string>();
        private bool isRestoringPreset = false;
        private bool isPresetLoaded = false;
        private bool isUpdatingStreamLayout = false;
        private bool isPresetModified;
        // The stored loaded preset was edited: the window takes it over when the page closes and must not save over it.
        private bool activePresetStale;

        internal event Action<MainForm, StreamPreset> PresetWindowRequested;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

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
            this.presetService = new WindowPresets(presetService);
            this.urlValidator = urlValidator;
            this.youTubeUrlService = youTubeUrlService;
            this.playerUrlResolver = playerUrlResolver;
            this.streamSiteService = streamSiteService;

            InitializeComponent();
            InitializeCellTracking();

            this.AllowDrop = true;

            UIStyles.Colors.Follow(this, () => BackColor = Color.Black);
            RememberBoundsKey = "Main";
            this.Size = new Size(1024, 768);

            LoadPresetState(preset ?? StreamPreset.CreateEmptyStartupPreset());
            isPresetLoaded = !string.IsNullOrWhiteSpace(activePresetName);
            fullscreenTarget = viewSettings.LoadFullscreenTarget();
            hideTitleBar = viewSettings.LoadHideTitleBar();
            maximizeCoversTaskbar = viewSettings.LoadMaximizeCoversTaskbar();
            ApplyViewGaps(viewSettings.LoadViewGaps());
            PlayerFullscreen = viewSettings.LoadPlayerFullscreen();
            CreateIntegratedUI();
            FollowOtherWindows();
            openAs = preset?.Window;
            opensPreset = preset != null && !string.IsNullOrEmpty(preset.Name);
            ApplyWindowSwitches(openAs);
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

        private void CreateIntegratedUI()
        {
            workspace = UIStyles.Panels.CreateDark();
            workspaceContent = UIStyles.Panels.CreateDark();
            workspace.Controls.Add(workspaceContent);
            ContentPanel.Controls.Add(workspace);
            // Around and between the views it is black in every theme, never a shade of gray.
            foreach (var surface in new Control[] { ContentPanel, workspace, workspaceContent })
                UIStyles.Colors.Follow(surface, () => surface.BackColor = Color.Black);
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
            CreateTitleSettingsButton();
            FullScreenChanged += OnFullScreenChanged;
        }

        // The library has no place for own buttons in its title bar: the gear is put next to the logo.
        private void CreateTitleSettingsButton()
        {
            var button = UIStyles.Buttons.CreateSymbol(
                UIStyles.Buttons.Presets.Settings.WithColors(null).WithSymbol(UIStyles.Symbols.Settings), Loc.S("Settings"), new Size(42, 30));
            Loc.BindButtonToolTip(button, "Settings");
            UIStyles.Localize(button, b => b.AccessibleName = Loc.S("Settings"));
            button.FlatAppearance.BorderSize = 0;
            UIStyles.Colors.Follow(button, () => button.BackColor = UIStyles.Colors.BackgroundBlack);
            button.Click += (sender, args) => ToggleSettingsSidebar();

            var bar = TitleBar;
            void Place()
            {
                int width = LogicalToDeviceUnits(42);
                button.Bounds = new Rectangle((bar.IconImage == null ? 0 : bar.Height) + LogicalToDeviceUnits(8), 0, width, bar.Height);
                button.BringToFront();
            }

            bar.Controls.Add(button);
            bar.SizeChanged += (sender, args) => Place();
            Place();
        }

        private void UpdateWindowTitle()
        {
            // The star: the window differs from the preset it shows.
            string title = isPresetLoaded && !string.IsNullOrWhiteSpace(activePresetName)
                ? $"WViewer - {activePresetName}{(isPresetModified ? " *" : "")}"
                : "WViewer";

            Text = title;

            if (lblTitle != null)
                lblTitle.Title = title;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && pickSource != null)
            {
                CancelPick();
                return true;
            }

            // Escape closes the editing page first, then the settings.
            if (keyData == Keys.Escape && libraryOpen)
            {
                HideLibrary();
                return true;
            }

            if (keyData == Keys.Escape && (settingsSidebar?.ContainsFocus == true || library?.ContainsFocus == true))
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

        /// <summary>The monitor to open on; null takes the one with the mouse.</summary>
        internal Screen OpenOn { get; set; }

        // A window opens not maximized, in the size of its preset, in the middle of the monitor the mouse is on.
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            Rectangle area = (OpenOn ?? Screen.FromPoint(Cursor.Position)).WorkingArea;
            // A new window is usually moved to its place first: its title bar stays for that.
            keepTitleBarUntil = Environment.TickCount64 + NewWindowTitleBarMs;

            WindowState = FormWindowState.Normal;
            if (opensPreset)
                ApplyPresetWindowSize(openAs, area);
            else
                ApplyWindowSize(openAs, area);
            Location = new Point(
                area.Left + Math.Max(0, (area.Width - Width) / 2),
                area.Top + Math.Max(0, (area.Height - Height) / 2));
        }

        /// <summary>Asks about unsaved changes before the window goes away; false when it has to stay.</summary>
        internal bool SaveOrDiscardChanges() => AskAboutChanges(false);

        /// <summary>Asks about unsaved changes before another preset takes the place of this one; false when it has to stay.</summary>
        private bool SaveOrDiscardBeforeSwitch() => AskAboutChanges(true);

        private bool AskAboutChanges(bool switching)
        {
            HideLibrary();
            // Without a preset the views are asked about always: there is no preset to switch the question off in.
            if (HasUnsavedViews())
            {
                bool? saveViews = ErrorNotification.AskToSave(Loc.S("The views of this window are not saved as a preset."), this, switching);
                return saveViews == false || (saveViews == true && SaveWindowAsNewPreset());
            }

            if (FindPreset(activePresetName)?.AskToSave == false || !HasUnsavedChanges())
                return true;

            bool? save = ErrorNotification.AskToSave(
                Loc.S("The changes of preset \"{0}\" are not saved.", activePresetName), this, switching);
            return save == false || (save == true && Store(activePresetName));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Saves what is typed on a page and lets the window take its changes over before comparing.
            HideLibrary();

            // Only here: when an update ends the program it has asked before, and a dialog would not work then.
            if (e.CloseReason == CloseReason.UserClosing && !SaveOrDiscardChanges())
            {
                e.Cancel = true;
                return;
            }

            // The window position is remembered on closing: not the one of a fullscreen view.
            ExitStreamFullscreen();
            base.OnFormClosing(e);
        }

        // The next start shows the preset of the window used last.
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            RememberWindow();
            viewSettings.SaveLastPreset(isPresetLoaded ? activePresetName : string.Empty);
            base.OnFormClosed(e);
        }
    }
}
