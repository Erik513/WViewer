using System;
using WViewer.Localization;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Logic.Interfaces;
using WViewer.UI.Notifications;

namespace WViewer.UI.Controls
{
    public partial class StreamPanel : Panel
    {
        // ========== FIELDS ==========
        private readonly IUrlValidator urlValidator;
        private readonly IYouTubeUrlService youTubeUrlService;
        private readonly IPlayerUrlResolver playerUrlResolver;
        private readonly IStreamSiteService streamSiteService;
        private StreamOverlay streamOverlay;
        private StreamControl streamControl;
        private bool settingsPanelOpenScheduled;
        private readonly bool openEmptySettings;
        private bool useCellOverlay = true;
        internal event EventHandler BrowserFocused;
        internal event KeyEventHandler BrowserKeyDown;
        internal event EventHandler BrowserStateChanged;

        internal bool UseCellOverlay
        {
            get => useCellOverlay;
            set
            {
                useCellOverlay = value;
                if (streamControl != null)
                    streamControl.UsePlayerView = value;
                if (!value)
                    streamOverlay.SetState(StreamOverlay.BarState.Collapsed, false);
                streamOverlay.Visible = value;
            }
        }

        public StreamControl StreamControl { get; private set; }
        public StreamOverlay StreamOverlay => streamOverlay;
        public bool HasPlayerMode => streamControl?.HasPlayerMode ?? false;
        public bool IsPlayerModeActive => streamControl?.IsPlayerModeActive ?? false;
        public event EventHandler FullscreenRequested;

        // ========== EVENTS ==========
        public event EventHandler Deselected;
        public event EventHandler<string> UrlChanged;
        public event EventHandler<string> StreamAdded;
        public event EventHandler ExternalDragCompleted;
        public event DragEventHandler ExternalDragOver;
        public event DragEventHandler ExternalDragDrop;
        public event EventHandler ExternalDragLeave;

        // ========== PROPERTIES ==========
        private string streamUrl;
        public string StreamUrl
        {
            get => streamUrl;
            set
            {
                if (streamUrl != value)
                {
                    string previousUrl = streamUrl ?? string.Empty;
                    streamUrl = value ?? "";
                    UpdateDisplay();
                    OnUrlChanged(streamUrl);

                    if (string.IsNullOrWhiteSpace(previousUrl) && !string.IsNullOrWhiteSpace(streamUrl))
                        StreamAdded?.Invoke(this, streamUrl);

                    UpdateStreamOverlayButtons();
                }
            }
        }

        // ========== CONSTRUCTOR ==========
        public StreamPanel(
            IUrlValidator urlValidator,
            IYouTubeUrlService youTubeUrlService,
            IPlayerUrlResolver playerUrlResolver = null,
            IStreamSiteService streamSiteService = null,
            string initialUrl = "",
            bool openEmptySettings = true,
            bool useCellOverlay = true)
        {
            this.urlValidator = urlValidator;
            this.youTubeUrlService = youTubeUrlService;
            this.playerUrlResolver = playerUrlResolver;
            this.streamSiteService = streamSiteService;
            this.openEmptySettings = openEmptySettings;
            this.useCellOverlay = useCellOverlay;
            this.streamUrl = initialUrl ?? string.Empty;
            this.DoubleBuffered = true;
            this.Dock = DockStyle.Fill;
            this.BackColor = UIStyles.Colors.Transparent;
            UIStyles.Colors.Follow(this, ApplyBackground);
            this.AllowDrop = true;
            AttachDropHandlers(this);

            InitializeFloatingBar();

            UpdateDisplay();
        }

        public void UpdateStreamOverlayButtons()
        {
            if (streamOverlay != null)
            {
                streamOverlay.RefreshButtonVisibility();
            }
        }

        // ========== INITIALIZATION ==========
        private void InitializeFloatingBar()
        {
            streamOverlay = new StreamOverlay(urlValidator, streamSiteService)
            {
                Parent = this,
                AllowDrop = true
            };
            AttachDropHandlers(streamOverlay);
            streamOverlay.SetPosition(this.Height);

            // Events verbinden
            streamOverlay.FullscreenRequested += OnStreamFullscreenRequested;
            streamOverlay.EditRequested += OnStreamEditRequested;
            streamOverlay.RefreshRequested += OnStreamRefreshRequested;
            streamOverlay.PlayerModeToggleRequested += OnStreamPlayerModeToggleRequested;
            streamOverlay.SettingsSaved += FloatingBar_SettingsSaved;

            this.Controls.Add(streamOverlay);
            streamOverlay.BringToFront();
        }

        // ========== FLOATINGBAR EVENTS ==========
        private void FloatingBar_SettingsSaved(object sender, string newUrl)
        {
            WViewer.Diagnostics.UiLog.WriteLine("========== STREAMPANEL SETTINGSSAVED START ==========");
            WViewer.Diagnostics.UiLog.WriteLine($"newUrl: '{newUrl}'");
            WViewer.Diagnostics.UiLog.WriteLine($"current streamUrl: '{streamUrl}'");

            // Leere URL - Stream deaktivieren (WebView ausblenden)
            if (string.IsNullOrWhiteSpace(newUrl))
            {
                WViewer.Diagnostics.UiLog.WriteLine("Empty URL received - disabling stream");

                if (!string.IsNullOrEmpty(streamUrl))
                {
                    StreamUrl = ""; // Leere URL setzen
                                    // WebView ausblenden - das macht ShowPanel() automatisch
                }

                ExternalDragCompleted?.Invoke(this, EventArgs.Empty);
                return;
            }

            // Nur für nicht-leere URLs validieren und verarbeiten
            WViewer.Diagnostics.UiLog.WriteLine($"Validating non-empty URL: '{newUrl}'");
            var validationResult = urlValidator.ValidateAndRepairUrl(newUrl, false);
            WViewer.Diagnostics.UiLog.WriteLine($"Validation result - IsValid: {validationResult.IsValid}, RepairedUrl: '{validationResult.RepairedUrl}'");

            if (!validationResult.IsValid)
            {
                WViewer.Diagnostics.UiLog.WriteLine($"Validation failed: {validationResult.ErrorMessage}");
                ErrorNotification.ShowError(validationResult.ErrorMessage, Loc.S("Invalid URL"), this);
                return;
            }

            string finalUrl = validationResult.RepairedUrl;
            WViewer.Diagnostics.UiLog.WriteLine($"Final URL to use: '{finalUrl}'");

            if (finalUrl != streamUrl)
            {
                WViewer.Diagnostics.UiLog.WriteLine($"URL changed: '{streamUrl}' -> '{finalUrl}'");
                StreamUrl = finalUrl;
                WViewer.Diagnostics.UiLog.WriteLine($"StreamUrl set to: '{StreamUrl}'");
            }
            else
            {
                WViewer.Diagnostics.UiLog.WriteLine("URL unchanged, no action needed");
            }

            ExternalDragCompleted?.Invoke(this, EventArgs.Empty);
            WViewer.Diagnostics.UiLog.WriteLine("========== STREAMPANEL SETTINGSSAVED END ==========");
        }
        private void OnStreamFullscreenRequested(object sender, EventArgs e)
        {
            WViewer.Diagnostics.UiLog.WriteLine("Fullscreen requested from FloatingBar");
            FullscreenRequested?.Invoke(this, EventArgs.Empty);
        }


        private void OnStreamEditRequested(object sender, EventArgs e)
            => WViewer.Diagnostics.UiLog.WriteLine("Edit requested");

        private void OnStreamRefreshRequested(object sender, EventArgs e)
            => streamControl?.RefreshStream();

        private void OnStreamPlayerModeToggleRequested(object sender, EventArgs e)
            => streamControl?.TogglePlayerMode();

        private void StreamControl_PlayerModeChanged(object sender, EventArgs e)
            => streamOverlay?.RefreshButtonVisibility();

        // ========== DISPLAY MANAGEMENT ==========
        private void UpdateDisplay()
        {
            if (string.IsNullOrWhiteSpace(streamUrl))
                ShowPanel();
            else
                ShowStream();
        }

        private void ShowStream()
        {
            if (streamControl == null)
            {
                streamControl = new StreamControl(streamUrl, youTubeUrlService, playerUrlResolver, useCellOverlay) { Dock = DockStyle.Fill };
                AttachStreamControlDropHandlers(streamControl);
                streamControl.PlayerModeChanged += StreamControl_PlayerModeChanged;
                streamControl.BrowserFocused += (sender, args) => BrowserFocused?.Invoke(this, args);
                streamControl.BrowserKeyDown += (sender, args) => BrowserKeyDown?.Invoke(this, args);
                streamControl.BrowserStateChanged += (sender, args) => BrowserStateChanged?.Invoke(this, args);
                StreamControl = streamControl;
                this.Controls.Add(streamControl);
                streamControl.SendToBack();
            }
            else
            {
                streamControl.Visible = true;
                streamControl.UpdateUrl(streamUrl, false);
            }

            streamOverlay?.SyncSettingsWithStreamUrl();
            if (streamOverlay?.CurrentState == StreamOverlay.BarState.Settings)
                streamOverlay.SetState(StreamOverlay.BarState.Collapsed, false);

            streamOverlay.Visible = useCellOverlay;
            UpdateControlLayers();
            ApplyBackground();
        }

        private void ApplyBackground()
        {
            BackColor = string.IsNullOrWhiteSpace(streamUrl) ? UIStyles.Colors.BackgroundBlack : UIStyles.Colors.BackgroundDark;
        }

        private void ShowPanel()
        {
            if (streamControl != null)
                DisposeStreamControl();

            streamOverlay.Visible = useCellOverlay;
            streamOverlay.SyncSettingsWithStreamUrl();
            UpdateControlLayers();
            ApplyBackground();

            ScheduleSettingsPanelOpen();
        }

        private void ScheduleSettingsPanelOpen()
        {
            if (!openEmptySettings || !useCellOverlay || IsDisposed || Disposing || streamOverlay == null || !string.IsNullOrWhiteSpace(streamUrl))
                return;

            if (!IsHandleCreated)
            {
                if (!settingsPanelOpenScheduled)
                {
                    settingsPanelOpenScheduled = true;
                    HandleCreated += StreamPanel_HandleCreatedOpenSettings;
                }

                return;
            }

            try
            {
                BeginInvoke(new Action(OpenSettingsPanelIfEmpty));
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void StreamPanel_HandleCreatedOpenSettings(object sender, EventArgs e)
        {
            HandleCreated -= StreamPanel_HandleCreatedOpenSettings;
            settingsPanelOpenScheduled = false;
            ScheduleSettingsPanelOpen();
        }

        private void OpenSettingsPanelIfEmpty()
        {
            if (!useCellOverlay || IsDisposed || Disposing || !IsHandleCreated || !string.IsNullOrWhiteSpace(streamUrl))
                return;

            streamOverlay?.SetState(StreamOverlay.BarState.Settings, false);
        }

        private void DisposeStreamControl()
        {
            if (streamControl == null)
                return;

            var controlToDispose = streamControl;
            DetachStreamControlDropHandlers(controlToDispose);
            controlToDispose.PlayerModeChanged -= StreamControl_PlayerModeChanged;
            streamControl = null;
            StreamControl = null;

            this.Controls.Remove(controlToDispose);
            controlToDispose.Dispose();
        }

        private void UpdateControlLayers()
        {
            streamControl?.SendToBack();
            if (streamOverlay?.Visible == true)
                streamOverlay.BringToFront();
        }

        private void OnUrlChanged(string newUrl)
            => UrlChanged?.Invoke(this, newUrl);

        private void AttachDropHandlers(Control control)
        {
            control.DragEnter += StreamDrop_DragEnter;
            control.DragOver += StreamDrop_DragOver;
            control.DragDrop += StreamDrop_DragDrop;
            control.DragLeave += StreamDrop_DragLeave;
        }

        private void AttachStreamControlDropHandlers(StreamControl control)
        {
            control.StreamDragEnter += StreamDrop_DragEnter;
            control.StreamDragOver += StreamDrop_DragOver;
            control.StreamDragDrop += StreamDrop_DragDrop;
            control.StreamDragLeave += StreamDrop_DragLeave;
        }

        private void DetachStreamControlDropHandlers(StreamControl control)
        {
            control.StreamDragEnter -= StreamDrop_DragEnter;
            control.StreamDragOver -= StreamDrop_DragOver;
            control.StreamDragDrop -= StreamDrop_DragDrop;
            control.StreamDragLeave -= StreamDrop_DragLeave;
        }

        private void StreamDrop_DragEnter(object sender, DragEventArgs e)
            => HandleStreamDragOver(e);

        private void StreamDrop_DragOver(object sender, DragEventArgs e)
            => HandleStreamDragOver(e);

        private void StreamDrop_DragDrop(object sender, DragEventArgs e)
        {
            if (!CanAcceptDroppedData(e.Data))
            {
                e.Effect = DragDropEffects.None;
                return;
            }

            e.Effect = DragDropEffects.Copy;
            if (ExternalDragDrop != null)
                ExternalDragDrop(this, e);
            else
                AcceptDroppedData(e.Data);
        }

        private void StreamDrop_DragLeave(object sender, EventArgs e)
        {
            ExternalDragLeave?.Invoke(this, EventArgs.Empty);
        }

        private void HandleStreamDragOver(DragEventArgs e)
        {
            if (!CanAcceptDroppedData(e.Data))
            {
                e.Effect = DragDropEffects.None;
                return;
            }

            e.Effect = DragDropEffects.Copy;
            if (ExternalDragOver != null)
                ExternalDragOver(this, e);
            else
                PreviewExternalDrop();
        }

        public bool CanAcceptDroppedData(IDataObject data)
        {
            return DroppedTextReader.CanRead(data);
        }

        public void PreviewExternalDrop()
        {
            if (!useCellOverlay)
                return;

            streamOverlay?.SetState(StreamOverlay.BarState.Settings, false);
            streamOverlay?.SyncSettingsWithStreamUrl();
        }

        public bool AcceptDroppedData(IDataObject data)
        {
            string droppedUrl = DroppedTextReader.GetText(data);
            if (string.IsNullOrWhiteSpace(droppedUrl))
                return false;

            var validationResult = urlValidator.ValidateAndRepairUrl(droppedUrl, false);
            if (!validationResult.IsValid)
            {
                PreviewExternalDrop();
                ErrorNotification.ShowWarning(
                    validationResult.ErrorMessage,
                    Loc.S("Invalid URL"),
                    this);
                return false;
            }

            ApplyAddress(validationResult.RepairedUrl);
            ExternalDragCompleted?.Invoke(this, EventArgs.Empty);
            return true;
        }

        internal void ApplyAddress(string address)
        {
            StreamUrl = address;
            streamOverlay?.SetState(StreamOverlay.BarState.Collapsed, false);
        }

        public void Deselect()
            => Deselected?.Invoke(this, EventArgs.Empty);

        // ========== LAYOUT ==========
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            streamOverlay?.UpdatePosition();
        }

        // ========== DISPOSE ==========
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                HandleCreated -= StreamPanel_HandleCreatedOpenSettings;
                DisposeStreamControl();
                streamOverlay?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
