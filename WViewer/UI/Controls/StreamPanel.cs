using System;
using WViewer.Logic.Models;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Services;
using WViewer.UI.Notifications;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// One cell of the grid: the web view and its overlay (handle, toolbar, link card, drop cover). The window
    /// tells the cell where the pointer is (<see cref="UpdateOverlay"/>); the web view itself reports nothing.
    /// </summary>
    public class StreamPanel : Panel
    {
        private const int HandleZoneHeight = 18;
        private const int HandleZoneWidth = 120;

        private readonly IUrlValidator urlValidator;
        private readonly IYouTubeUrlService youTubeUrlService;
        private readonly IPlayerUrlResolver playerUrlResolver;
        private readonly CellOverlayState overlayState = new CellOverlayState();
        private readonly CellHandle handle = new CellHandle();
        private readonly CellToolbar toolbar = new CellToolbar();
        private readonly DropCover cover = new DropCover();
        private readonly LinkCard linkCard;
        private bool usePlayerView;
        private string streamUrl;
        private bool canSave;

        internal event EventHandler BrowserFocused;
        internal event KeyEventHandler BrowserKeyDown;
        internal event EventHandler BrowserStateChanged;
        internal event EventHandler AddressCompleted;
        internal event EventHandler SettingsRequested;
        internal event Action<StreamSite, bool> ManageSiteRequested;
        internal event Action<string> PresetChosen;

        internal event EventHandler SaveRequested;
        internal event Action<StreamLayoutOption> LayoutChosen;

        internal void SetStartPage(System.Collections.Generic.IReadOnlyList<string> presets,
            System.Collections.Generic.IReadOnlyList<StreamLayoutOption> layouts) => linkCard.SetStartPage(presets, layouts);

        /// <summary>Whether the window holds something that no preset has yet.</summary>
        internal bool CanSave
        {
            get => canSave;
            set
            {
                if (canSave == value)
                    return;

                canSave = value;
                ApplyOverlayMode();
            }
        }
        internal event Action<StreamPanel, Point> MoveDragged;
        internal event Action<StreamPanel, Point> MoveDropped;

        public event EventHandler FullscreenRequested;
        public event EventHandler<string> UrlChanged;

        public StreamPanel(
            IUrlValidator urlValidator,
            IYouTubeUrlService youTubeUrlService,
            IPlayerUrlResolver playerUrlResolver = null,
            IStreamSiteService streamSiteService = null,
            string initialUrl = "",
            bool usePlayerView = true)
        {
            this.urlValidator = urlValidator;
            this.youTubeUrlService = youTubeUrlService;
            this.playerUrlResolver = playerUrlResolver;
            this.usePlayerView = usePlayerView;
            streamUrl = initialUrl ?? string.Empty;
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            UIStyles.Colors.Follow(this, ApplyBackground);

            linkCard = new LinkCard(urlValidator, streamSiteService);
            linkCard.AddressChosen += address =>
            {
                ApplyAddress(address);
                AddressCompleted?.Invoke(this, EventArgs.Empty);
            };
            linkCard.ManageSiteRequested += (site, delete) => ManageSiteRequested?.Invoke(site, delete);
            linkCard.PresetChosen += name => PresetChosen?.Invoke(name);
            linkCard.LayoutChosen += layout => LayoutChosen?.Invoke(layout);
            linkCard.CloseRequested += (sender, args) => HideLinkCard();

            WireToolbar();
            handle.Click += (sender, args) =>
            {
                overlayState.Open(Environment.TickCount64);
                ApplyOverlayMode();
            };

            Controls.Add(handle);
            Controls.Add(toolbar);
            Controls.Add(linkCard);
            Controls.Add(cover);

            UpdateDisplay();
        }

        public StreamControl StreamControl { get; private set; }

        public bool HasPlayerMode => StreamControl?.HasPlayerMode ?? false;

        /// <summary>Whether the cell can change places (not in a single view or in fullscreen).</summary>
        internal bool CanMove { get; set; }

        internal bool UsePlayerView
        {
            get => usePlayerView;
            set
            {
                usePlayerView = value;
                if (StreamControl != null)
                    StreamControl.UsePlayerView = value;
            }
        }

        private bool IsEmpty => string.IsNullOrWhiteSpace(streamUrl);

        /// <summary>Hides the cell behind another one in fullscreen; its page stays loaded.</summary>
        internal void SetCovered(bool covered)
        {
            Visible = !covered;
            StreamControl?.SetBackground(covered);
        }

        /// <summary>Puts the cursor into the address of this cell.</summary>
        internal void EditAddress()
        {
            overlayState.Open(Environment.TickCount64);
            ApplyOverlayMode();
            if (toolbar.ShowsAddress)
                toolbar.FocusAddress();
            else
                ShowLinkCard();
        }

        public string StreamUrl
        {
            get => streamUrl;
            set
            {
                value = value ?? string.Empty;
                if (streamUrl == value)
                    return;

                streamUrl = value;
                UpdateDisplay();
                UrlChanged?.Invoke(this, streamUrl);
            }
        }

        internal void ApplyAddress(string address)
        {
            StreamUrl = address;
            if (!string.IsNullOrWhiteSpace(streamUrl))
                linkCard.Visible = false;
        }

        public bool AcceptDroppedData(IDataObject data)
        {
            string dropped = DroppedTextReader.GetText(data);
            if (string.IsNullOrWhiteSpace(dropped))
                return false;

            var result = urlValidator.ValidateAndRepairUrl(dropped, false);
            if (!result.IsValid)
            {
                ErrorNotification.ShowWarning(result.ErrorMessage, Loc.S("Invalid URL"), this);
                return false;
            }

            ApplyAddress(result.RepairedUrl);
            AddressCompleted?.Invoke(this, EventArgs.Empty);
            return true;
        }

        /// <summary>The cover that takes a link dragged from outside.</summary>
        internal void ShowDropTarget()
        {
            if (!cover.Visible)
                cover.ShowCaption(Loc.S("Drop the link here"));
        }

        internal void ShowSwapTarget()
        {
            if (!cover.Visible)
                cover.ShowCaption(Loc.S("Swap positions"));
        }

        internal void HideDropTarget() => cover.Visible = false;

        internal void UpdateOverlay(Point screen, bool pointerOver, bool moved)
        {
            Point point = pointerOver || toolbar.IsBusy ? PointToClient(screen) : new Point(-1, -1);
            var pointer = new CellPointer
            {
                InCell = pointerOver,
                InHandleZone = pointerOver && point.Y < HandleZoneHeight && Math.Abs(point.X - Width / 2) <= HandleZoneWidth / 2,
                InBar = pointerOver && toolbar.Visible && toolbar.Bounds.Contains(point),
                Moved = moved,
                Locked = toolbar.IsBusy
            };

            if (!IsEmpty)
                overlayState.Update(pointer, Environment.TickCount64);

            ApplyOverlayMode();
        }

        internal void CancelMove() => toolbar.CancelDrag();

        internal void CloseOverlay()
        {
            overlayState.Close();
            ApplyOverlayMode();
        }

        internal void ShowLinkCard()
        {
            CloseOverlay();
            linkCard.ShowFor(StreamControl?.CurrentAddress?.AbsoluteUri ?? streamUrl, !IsEmpty);
            linkCard.FitBelow(IsEmpty ? toolbar.Height : 0, IsEmpty && toolbar.ShowsAddress);
            linkCard.FocusAddress();
        }

        private void HideLinkCard()
        {
            if (string.IsNullOrWhiteSpace(streamUrl))
                return;

            linkCard.Visible = false;
            StreamControl?.FocusBrowser();
        }

        private void ApplyOverlayMode()
        {
            // The panel of an empty cell stays; over a page it comes and goes.
            var mode = IsEmpty ? CellOverlayMode.Bar : overlayState.Mode;
            if (mode == CellOverlayMode.Bar)
            {
                Uri current = StreamControl?.CurrentAddress;
                toolbar.Arrange(
                    ClientSize.Width,
                    !IsEmpty,
                    HasPlayerMode,
                    CanMove,
                    StreamControl?.CanGoBack == true,
                    StreamControl?.CanGoForward == true,
                    IsEmpty ? string.Empty : WebsiteAddress.IsWebUri(current) ? current.AbsoluteUri : streamUrl,
                    canSave);
            }

            toolbar.SlideTo(mode == CellOverlayMode.Bar, animate: !IsEmpty);
            if (IsEmpty && linkCard.Visible)
                linkCard.FitBelow(toolbar.Height, toolbar.ShowsAddress);

            if (mode == CellOverlayMode.Handle)
                handle.Location = new Point((ClientSize.Width - handle.Width) / 2, 0);
            SetShown(handle, mode == CellOverlayMode.Handle);
        }

        private static void SetShown(Control control, bool shown)
        {
            if (control.Visible == shown)
                return;

            control.Visible = shown;
            if (shown)
                control.BringToFront();
        }

        private void WireToolbar()
        {
            toolbar.SettingsClicked += (sender, args) => SettingsRequested?.Invoke(this, EventArgs.Empty);
            toolbar.SaveClicked += (sender, args) => SaveRequested?.Invoke(this, EventArgs.Empty);
            toolbar.BackClicked += (sender, args) => StreamControl?.GoBack();
            toolbar.ForwardClicked += (sender, args) => StreamControl?.GoForward();
            toolbar.ReloadClicked += (sender, args) => StreamControl?.RefreshStream();
            toolbar.LinkClicked += (sender, args) => ShowLinkCard();
            toolbar.PlayerClicked += (sender, args) => StreamControl?.TogglePlayerMode();
            toolbar.FullscreenClicked += (sender, args) =>
            {
                CloseOverlay();
                FullscreenRequested?.Invoke(this, EventArgs.Empty);
            };
            toolbar.ClearClicked += (sender, args) =>
            {
                StreamUrl = string.Empty;
            };
            toolbar.AddressSubmitted += input =>
            {
                var result = urlValidator.ValidateAndRepairUrl(input, true);
                if (!result.IsValid)
                {
                    ErrorNotification.ShowWarning(result.ErrorMessage, Loc.S("Invalid URL"), this);
                    return;
                }

                CloseOverlay();
                ApplyAddress(string.IsNullOrWhiteSpace(input) ? string.Empty : result.RepairedUrl);
                StreamControl?.FocusBrowser();
            };
            toolbar.MoveDragged += screen => MoveDragged?.Invoke(this, screen);
            toolbar.MoveDropped += screen => MoveDropped?.Invoke(this, screen);

            cover.DragEnter += Cover_DragOver;
            cover.DragOver += Cover_DragOver;
            cover.DragDrop += (sender, args) =>
            {
                HideDropTarget();
                AcceptDroppedData(args.Data);
            };
        }

        private void Cover_DragOver(object sender, DragEventArgs e)
        {
            e.Effect = DroppedTextReader.CanRead(e.Data) && (e.AllowedEffect & (DragDropEffects.Copy | DragDropEffects.Link)) != 0
                ? ((e.AllowedEffect & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.Link)
                : DragDropEffects.None;
        }

        private void UpdateDisplay()
        {
            if (string.IsNullOrWhiteSpace(streamUrl))
            {
                DisposeStreamControl();
                linkCard.ShowFor(string.Empty, false);
            }
            else
            {
                linkCard.Visible = false;
                if (StreamControl == null)
                {
                    var control = new StreamControl(streamUrl, youTubeUrlService, playerUrlResolver, usePlayerView) { Dock = DockStyle.Fill };
                    control.BrowserFocused += (sender, args) => BrowserFocused?.Invoke(this, args);
                    control.BrowserKeyDown += (sender, args) => BrowserKeyDown?.Invoke(this, args);
                    control.BrowserStateChanged += (sender, args) => BrowserStateChanged?.Invoke(this, args);
                    StreamControl = control;
                    Controls.Add(control);
                }
                else
                    StreamControl.UpdateUrl(streamUrl, false);

                StreamControl.SendToBack();
            }

            ApplyBackground();
            if (!IsEmpty)
                overlayState.Close();
            ApplyOverlayMode();
        }

        private void ApplyBackground()
        {
            BackColor = string.IsNullOrWhiteSpace(streamUrl) ? UIStyles.Colors.BackgroundBlack : UIStyles.Colors.BackgroundDark;
        }

        private void DisposeStreamControl()
        {
            var control = StreamControl;
            if (control == null)
                return;

            StreamControl = null;
            Controls.Remove(control);
            control.Dispose();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (toolbar == null || linkCard == null)
                return;

            ApplyOverlayMode();
            if (linkCard.Visible)
                linkCard.Arrange();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                DisposeStreamControl();
            base.Dispose(disposing);
        }
    }
}
