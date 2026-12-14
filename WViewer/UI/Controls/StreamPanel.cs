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
        // The handle sits at the right edge, over the buttons that matter most when the bar opens (fullscreen, quick links).
        private const int HandleInset = 4;

        private readonly IUrlValidator urlValidator;
        private readonly IYouTubeUrlService youTubeUrlService;
        private readonly IPlayerUrlResolver playerUrlResolver;
        private readonly CellOverlayState overlayState = new CellOverlayState();
        private readonly CellHandle handle = new CellHandle();
        private bool overlayOpened;
        // The bar and the card are built when first needed: a view with a page starts with its browser alone.
        private CellToolbar toolbarInstance;
        private readonly DropCover cover = new DropCover();
        private LinkCard linkCardInstance;
        private readonly IUrlValidator cardValidator;
        private System.Collections.Generic.IReadOnlyList<string> startPresets = Array.Empty<string>();
        private System.Collections.Generic.IReadOnlyList<StreamLayoutOption> startLayouts = Array.Empty<StreamLayoutOption>();
        private bool built;
        private string streamUrl;
        private string savedUrl = string.Empty;
        private readonly IStreamSiteService siteService;
        private readonly MenuToggle quickLinksToggle = new MenuToggle();
        private string closedUrl;

        internal event EventHandler BrowserFocused;
        /// <summary>The bar of this view opened over its page or went away again.</summary>
        internal event EventHandler OverlayOpened, OverlayClosed;
        internal event KeyEventHandler BrowserKeyDown;
        internal event EventHandler BrowserStateChanged;
        internal event Action<StreamSite, bool> ManageSiteRequested;
        internal event Action<string> PresetChosen;
        internal event Action ManagePresetsRequested;

        internal event EventHandler SaveRequested;
        internal event EventHandler SwapClicked;
        internal event EventHandler CoverClicked;

        /// <summary>Takes the page the user has browsed to as the address of this view, without loading it anew.</summary>
        internal void AdoptCurrentAddress()
        {
            string visited = StreamControl?.VisitedAddress;
            if (string.IsNullOrWhiteSpace(visited))
                return;

            streamUrl = visited;
            StreamControl.Adopt(visited);
        }

        internal event Action<StreamLayoutOption> LayoutChosen;

        internal void SetStartPage(System.Collections.Generic.IReadOnlyList<string> presets,
            System.Collections.Generic.IReadOnlyList<StreamLayoutOption> layouts)
        {
            startPresets = presets;
            startLayouts = layouts;
            linkCardInstance?.SetStartPage(presets, layouts);
        }

        /// <summary>The address the loaded preset has for this place; empty without one.</summary>
        internal string SavedUrl
        {
            get => savedUrl;
            set
            {
                savedUrl = value ?? string.Empty;
                ApplyOverlayMode();
            }
        }

        /// <summary>The link of this view is another one than the saved one: only then there is something to save.</summary>
        internal bool CanSave => !UI.Controls.StreamControl.SameAddress(ShownAddress, savedUrl) &&
            (!UI.Controls.StreamControl.SameAddress(streamUrl, savedUrl) || StreamControl?.HasBrowsedAway == true);

        internal event Action<StreamPanel, Point> MoveDragged;
        internal event Action<StreamPanel, Point> MoveDropped;

        public event EventHandler FullscreenRequested;
        public event EventHandler<string> UrlChanged;

        public StreamPanel(
            IUrlValidator urlValidator,
            IYouTubeUrlService youTubeUrlService,
            IPlayerUrlResolver playerUrlResolver = null,
            IStreamSiteService streamSiteService = null,
            string initialUrl = "")
        {
            this.urlValidator = urlValidator;
            this.youTubeUrlService = youTubeUrlService;
            this.playerUrlResolver = playerUrlResolver;
            streamUrl = initialUrl ?? string.Empty;
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            UIStyles.Colors.Follow(this, ApplyBackground);

            siteService = streamSiteService;
            cardValidator = urlValidator;
            WireCover();
            handle.Click += (sender, args) =>
            {
                overlayState.Open(Environment.TickCount64);
                ApplyOverlayMode();
            };

            Controls.Add(handle);
            Controls.Add(cover);

            UpdateDisplay();
            built = true;
            ApplyOverlayMode();
        }

        public StreamControl StreamControl { get; private set; }

        private CellToolbar toolbar => toolbarInstance ?? CreateToolbar();

        private LinkCard linkCard => linkCardInstance ?? CreateLinkCard();

        private CellToolbar CreateToolbar()
        {
            toolbarInstance = new CellToolbar();
            WireToolbar();
            AddPart(toolbarInstance);
            return toolbarInstance;
        }

        private LinkCard CreateLinkCard()
        {
            linkCardInstance = new LinkCard(cardValidator, siteService);
            linkCardInstance.AddressChosen += address =>
            {
                ApplyAddress(address);
            };
            linkCardInstance.ManageSiteRequested += (site, delete) => ManageSiteRequested?.Invoke(site, delete);
            linkCardInstance.PresetChosen += name => PresetChosen?.Invoke(name);
            linkCardInstance.ManagePresetsRequested += () => ManagePresetsRequested?.Invoke();
            linkCardInstance.LayoutChosen += layout => LayoutChosen?.Invoke(layout);
            linkCardInstance.CloseRequested += (sender, args) => HideLinkCard();
            AddPart(linkCardInstance);
            linkCardInstance.SetClosedPage(closedUrl);
            linkCardInstance.SetStartPage(startPresets, startLayouts);
            return linkCardInstance;
        }

        // The cover of a drop or a swap stays on top of what is added later.
        private void AddPart(Control part)
        {
            Controls.Add(part);
            part.BringToFront();
            if (cover.Visible)
                cover.BringToFront();
        }


        /// <summary>Whether the cell can change places (not in a single view or in fullscreen).</summary>
        internal bool CanMove { get; set; }

        internal bool IsEmpty => string.IsNullOrWhiteSpace(streamUrl);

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

                // A closed page can be brought back.
                closedUrl = value.Length == 0 ? streamUrl : null;
                streamUrl = value;
                linkCardInstance?.SetClosedPage(closedUrl);
                UpdateDisplay();
                UrlChanged?.Invoke(this, streamUrl);
            }
        }

        /// <summary>The page that is to be seen now, also after browsing on from the entered link.</summary>
        internal string ShownAddress => IsEmpty ? string.Empty
            : StreamControl?.CurrentAddress is Uri page && WebsiteAddress.IsWebUri(page) ? page.AbsoluteUri : streamUrl;

        internal void ApplyAddress(string address)
        {
            // The link of this view once more, after browsing elsewhere: it is wanted back.
            if (address == streamUrl && StreamControl != null && !UI.Controls.StreamControl.SameAddress(ShownAddress, address))
                StreamControl.UpdateUrl(address, true);
            StreamUrl = address;
            if (!string.IsNullOrWhiteSpace(streamUrl))
                linkCardInstance?.Hide();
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

            // A link from another program leaves this window inactive, and the browser gives no fullscreen to an inactive window.
            FindForm()?.Activate();
            ApplyAddress(result.RepairedUrl);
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

        /// <summary>The cover while a view to swap with is picked by click.</summary>
        // With the page named, as the cover hides it.
        internal void ShowPickTarget(string caption)
        {
            if (IsEmpty)
            {
                cover.ShowCaption(caption, Loc.S("Empty view"));
                return;
            }

            string address = StreamControl?.CurrentAddress is Uri page && WebsiteAddress.IsWebUri(page) ? page.AbsoluteUri : streamUrl;
            string title = StreamControl?.PageTitle;
            string name = PageName.From(address);
            cover.ShowCaption(caption, string.IsNullOrWhiteSpace(title) ? new[] { name } : new[] { name, title });
            cover.Logo = SiteLogos.Find(address, cover);
        }

        internal void HideDropTarget() => cover.Visible = false;

        /// <summary>The address has the focus, the view is dragged or a menu is open over the bar.</summary>
        internal bool IsToolbarBusy { get; private set; }

        /// <summary>The pointer is on the bar or the bar is busy.</summary>
        internal bool IsToolbarInUse { get; private set; }

        /// <summary>Whether this view fills the screen or the window (the button of its bar then leaves fullscreen).</summary>
        internal void SetFullscreen(bool on) => toolbar.SetFullscreen(on);

        private int HandleLeft => ClientSize.Width - handle.Width - HandleInset;

        internal void UpdateOverlay(Point screen, bool pointerOver, bool moved, bool menuOpen = false)
        {
            Point point = PointToClient(screen);
            // Also over a tooltip of the bar, which is a window of its own.
            bool barShown = toolbarInstance?.Visible == true;
            bool onBar = barShown && toolbarInstance.Bounds.Contains(point) && (pointerOver || PointerProbe.IsOverOwnProcess(screen));
            IsToolbarBusy = barShown && (toolbarInstance.IsBusy || menuOpen);
            IsToolbarInUse = IsToolbarBusy || onBar;
            if (toolbarInstance != null)
                toolbarInstance.Hold = IsToolbarInUse;
            var pointer = new CellPointer
            {
                InCell = pointerOver,
                InHandleZone = pointerOver && point.Y < HandleZoneHeight && Math.Abs(point.X - (HandleLeft + handle.Width / 2)) <= HandleZoneWidth / 2,
                InBar = onBar,
                Moved = moved,
                Locked = IsToolbarBusy
            };

            // Over a page that is not there yet there is nothing to operate.
            if (!IsEmpty && StreamControl?.IsStarting != true)
                overlayState.Update(pointer, Environment.TickCount64);

            ApplyOverlayMode();
        }

        internal void CancelMove() => toolbarInstance?.CancelDrag();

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
            bool opened = !IsEmpty && mode == CellOverlayMode.Bar;
            if (opened != overlayOpened)
            {
                overlayOpened = opened;
                (opened ? OverlayOpened : OverlayClosed)?.Invoke(this, EventArgs.Empty);
            }

            if (mode == CellOverlayMode.Bar)
            {
                toolbar.Arrange(
                    ClientSize.Width,
                    !IsEmpty,
                    CanMove,
                    StreamControl?.CanGoBack == true,
                    StreamControl?.CanGoForward == true,
                    ShownAddress,
                    CanSave);
            }

            if (mode == CellOverlayMode.Bar || toolbarInstance != null)
                toolbar.SlideTo(mode == CellOverlayMode.Bar, animate: !IsEmpty);
            if (IsEmpty && linkCardInstance?.Visible == true)
                linkCard.FitBelow(toolbar.Height, toolbar.ShowsAddress);

            if (mode == CellOverlayMode.Handle)
                handle.Location = new Point(HandleLeft, 0);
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

        // The saved links, to put one into this view without leaving the bar.
        private void ShowQuickLinks(Control button)
        {
            if (!quickLinksToggle.ShouldOpen())
                return;

            var menu = UIStyles.ContextMenuStrips.CreateStandard();
            menu.ShowImageMargin = false;
            foreach (var site in siteService?.LoadSites() ?? Array.Empty<StreamSite>())
            {
                string url = site.Url;
                menu.Items.Add(site.Name.Replace("&", "&&"), null, (sender, args) =>
                {
                    CloseOverlay();
                    ApplyAddress(url);
                });
            }

            if (menu.Items.Count > 0)
                menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Loc.S("Manage quick links"), null, (sender, args) => ManageSiteRequested?.Invoke(null, false));
            quickLinksToggle.Watch(menu, button);
            menu.Closed += (sender, args) => BeginInvoke(new Action(menu.Dispose));
            ShowWithinView(menu, button);
        }

        // The button is at the right edge of the view, so the menu grows to the left from it and never leaves the view
        // (a view at the edge of the window would otherwise show it on the next monitor). A menu wider than the view is narrowed.
        private void ShowWithinView(ContextMenuStrip menu, Control button)
        {
            Rectangle view = RectangleToScreen(ClientRectangle);
            menu.MaximumSize = new Size(Math.Max(120, view.Width), 0);
            int width = Math.Min(menu.PreferredSize.Width, menu.MaximumSize.Width);
            Rectangle anchor = button.RectangleToScreen(button.ClientRectangle);
            menu.Show(new Point(MenuLeft(view, anchor.Right, width), anchor.Bottom));
        }

        /// <summary>The left edge of a menu of <paramref name="width"/> that ends at <paramref name="anchorRight"/>, kept inside the view.</summary>
        internal static int MenuLeft(Rectangle view, int anchorRight, int width) =>
            Math.Max(view.Left, Math.Min(anchorRight - width, view.Right - width));

        private void WireToolbar()
        {
            toolbar.QuickLinksClicked += ShowQuickLinks;
            toolbar.MoveClicked += (sender, args) => SwapClicked?.Invoke(this, EventArgs.Empty);
            toolbar.SaveClicked += (sender, args) => SaveRequested?.Invoke(this, EventArgs.Empty);
            toolbar.BackClicked += (sender, args) => StreamControl?.GoBack();
            toolbar.ForwardClicked += (sender, args) => StreamControl?.GoForward();
            toolbar.ReloadClicked += (sender, args) => StreamControl?.RefreshStream();
            toolbar.LinkClicked += (sender, args) => ShowLinkCard();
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
        }

        private void WireCover()
        {
            cover.Click += (sender, args) => CoverClicked?.Invoke(this, EventArgs.Empty);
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
                linkCardInstance?.Hide();
                if (StreamControl == null)
                {
                    var control = new StreamControl(streamUrl, youTubeUrlService, playerUrlResolver) { Dock = DockStyle.Fill };
                    control.BrowserFocused += (sender, args) => BrowserFocused?.Invoke(this, args);
                    control.BrowserKeyDown += (sender, args) => BrowserKeyDown?.Invoke(this, args);
                    control.BrowserStateChanged += (sender, args) =>
                    {
                        TakeBackSavedAddress();
                        BrowserStateChanged?.Invoke(this, args);
                    };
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

        // Browsed back to the saved page: the view shows what is saved again, also if another link was entered before.
        private void TakeBackSavedAddress()
        {
            string visited = StreamControl?.VisitedAddress;
            if (visited == null || savedUrl.Length == 0 || streamUrl == savedUrl || !UI.Controls.StreamControl.SameAddress(visited, savedUrl))
                return;

            streamUrl = savedUrl;
            StreamControl.Adopt(savedUrl);
            UrlChanged?.Invoke(this, streamUrl);
        }

        private void ApplyBackground()
        {
            // Shows around the page and while it loads.
            BackColor = Color.Black;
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
            // Nothing to arrange while the view is being set up or taken down.
            if (!built || IsDisposed || Disposing)
                return;

            ApplyOverlayMode();
            if (linkCardInstance?.Visible == true)
                linkCardInstance.Arrange();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                DisposeStreamControl();
            base.Dispose(disposing);
        }
    }
}
