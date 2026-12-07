using WViewer.UI.Notifications;
using Microsoft.Web.WebView2.WinForms;
using WViewer.Localization;
using Microsoft.Web.WebView2.Core;
using ErikwnkWFUI;
using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Logic.Interfaces;

namespace WViewer.UI.Controls
{
    public partial class StreamControl : UserControl
    {
        private WebView2 webView;
        private bool webViewInitialized = false;
        private string currentUrl;
        private bool isYouTubeUrl = false;
        private int navigationVersion = 0;
        private long lastRecovery = -30000;
        private bool coreWebViewConfigured = false;
        private bool isPlayerModeActive = false;
        private bool autoOpenPlayerAfterNormalLoad = false;
        private string normalNavigationUrl = string.Empty;
        private string playerNavigationUrl = string.Empty;
        private readonly IYouTubeUrlService youTubeUrlService;
        private readonly IPlayerUrlResolver playerUrlResolver;

        public string Url => currentUrl;
        /// <summary>The page the browser shows outside the player, once it has got there; else null.</summary>
        internal string VisitedAddress { get; private set; }

        internal void Adopt(string url)
        {
            currentUrl = url;
            ResolveNavigationTargets(url);
        }

        // Where the entered address ended up: sites add "www.", a language or the like on their own.
        private string landedAddress;

        /// <summary>The user has gone on to another page than the address of this view leads to.</summary>
        internal bool HasBrowsedAway => VisitedAddress != null && landedAddress != null &&
            !SameAddress(VisitedAddress, landedAddress) && !SameAddress(VisitedAddress, currentUrl);

        internal static bool SameAddress(string left, string right) => Logic.Services.WebsiteAddress.SamePage(left, right);
        // Decided by the page that is shown, not by the address that was entered: sites like Twitch change their
        // page without a new address from us.
        public bool HasPlayerMode => isPlayerModeActive || TryResolveCurrentPlayer(out _);
        public bool IsPlayerModeActive => isPlayerModeActive;
        public event EventHandler PlayerModeChanged;
        internal event EventHandler BrowserFocused;
        internal event KeyEventHandler BrowserKeyDown;
        internal event EventHandler BrowserStateChanged;
        internal bool UsePlayerView { get; set; } = true;
        internal Uri CurrentAddress => webView?.Source;
        /// <summary>The browser of this view is still being set up.</summary>
        internal bool IsStarting => webView != null && webView.CoreWebView2 == null;
        internal string PageTitle => webView?.CoreWebView2?.DocumentTitle;
        internal bool CanGoBack => webView?.CanGoBack == true;
        internal bool CanGoForward => webView?.CanGoForward == true;
        internal bool CanReload => webView?.CoreWebView2 != null;
        internal void GoBack() { if (CanGoBack) webView.GoBack(); }
        internal void GoForward() { if (CanGoForward) webView.GoForward(); }
        internal void FocusBrowser() => webView?.Focus();

        public StreamControl(IYouTubeUrlService youTubeUrlService, IPlayerUrlResolver playerUrlResolver = null)
        {
            this.youTubeUrlService = youTubeUrlService;
            this.playerUrlResolver = playerUrlResolver;
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.Black;

            CreateWebView();
        }

        public StreamControl(
            string url,
            IYouTubeUrlService youTubeUrlService,
            IPlayerUrlResolver playerUrlResolver = null,
            bool usePlayerView = true)
            : this(youTubeUrlService, playerUrlResolver)
        {
            UsePlayerView = usePlayerView;
            Initialize(url);
        }
        private void CreateWebView()
        {
            if (IsDisposed)
                return;

            if (webView != null && !webView.IsDisposed)
                return;

            webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.Black,
                AllowExternalDrop = true
            };

            webView.Enter += (sender, args) => BrowserFocused?.Invoke(this, EventArgs.Empty);
            webView.KeyDown += (sender, args) => BrowserKeyDown?.Invoke(this, args);
            webView.SourceChanged += (sender, args) =>
            {
                // A link inside the player leads somewhere else: that is no longer the player.
                if (isPlayerModeActive && !IsSamePage(webView?.Source, playerNavigationUrl))
                    isPlayerModeActive = false;
                if (!isPlayerModeActive && Logic.Services.WebsiteAddress.IsWebUri(webView?.Source))
                    VisitedAddress = webView.Source.AbsoluteUri;
                BrowserStateChanged?.Invoke(this, EventArgs.Empty);
            };
            webView.NavigationCompleted += WebView_NavigationCompleted;

            this.Controls.Add(webView);
        }
        private void DisposeWebView()
        {
            navigationVersion++;

            if (webView == null)
                return;

            if (webView.CoreWebView2 != null)
            {
                webView.CoreWebView2.NewWindowRequested -= CoreWebView2_NewWindowRequested;
                webView.CoreWebView2.HistoryChanged -= CoreWebView2_HistoryChanged;
                webView.CoreWebView2.ProcessFailed -= CoreWebView2_ProcessFailed;
            }

            webView.NavigationCompleted -= WebView_NavigationCompleted;
            this.Controls.Remove(webView);
            webView.Dispose();
            webView = null;
            webViewInitialized = false;
            coreWebViewConfigured = false;
        }
        private async Task EnsureWebViewInitializedAsync()
        {
            if (IsDisposed)
                return;

            CreateWebView();

            if (webView == null || webView.IsDisposed)
                return;

            if (!webViewInitialized)
            {
                var initializingView = webView;
                await BrowserEnvironment.InitializeAsync(initializingView);
                if (IsDisposed || !ReferenceEquals(initializingView, webView) || initializingView.IsDisposed)
                    return;

                webViewInitialized = true;
            }

            ConfigureCoreWebView2();
        }

        private void ConfigureCoreWebView2()
        {
            if (coreWebViewConfigured || webView?.CoreWebView2 == null)
                return;

            // The address of a hovered link would float over the window, also over a page that covers the view.
            webView.CoreWebView2.Settings.IsStatusBarEnabled = false;
            webView.CoreWebView2.NewWindowRequested -= CoreWebView2_NewWindowRequested;
            webView.CoreWebView2.NewWindowRequested += CoreWebView2_NewWindowRequested;
            webView.CoreWebView2.HistoryChanged += CoreWebView2_HistoryChanged;
            webView.CoreWebView2.ProcessFailed += CoreWebView2_ProcessFailed;
            coreWebViewConfigured = true;
        }

        private void CoreWebView2_HistoryChanged(object sender, object e) =>
            BrowserStateChanged?.Invoke(this, EventArgs.Empty);

        // A crashed page would stay blank. Once in a while it is loaded again; a page that keeps crashing is left alone.
        private void CoreWebView2_ProcessFailed(object sender, CoreWebView2ProcessFailedEventArgs e)
        {
            Diagnostics.UiLog.LogError("Browser process failed: " + e.ProcessFailedKind);
            bool browserGone = e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited;
            if (!browserGone && e.ProcessFailedKind != CoreWebView2ProcessFailedKind.RenderProcessExited)
                return;

            if (Environment.TickCount64 - lastRecovery < 30000 || !IsHandleCreated)
                return;

            lastRecovery = Environment.TickCount64;
            // Not from inside the event of the view that may be disposed.
            BeginInvoke(new Action(() =>
            {
                if (browserGone)
                {
                    DisposeWebView();
                    UpdateUrl(currentUrl, true);
                }
                else
                    webView?.CoreWebView2?.Reload();
            }));
        }

        private void CoreWebView2_NewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            // A popup with a size of its own (signing in with Twitch, Google ...) is left to the browser: it opens a
            // window that shares the logins and can talk to the page. A mere "open in a new tab" stays in the view.
            if (e.WindowFeatures.HasSize || e.WindowFeatures.HasPosition)
                return;

            e.Handled = true;
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri uri)
                && Logic.Services.WebsiteAddress.IsWebUri(uri) && webView?.CoreWebView2 != null)
                webView.CoreWebView2.Navigate(uri.AbsoluteUri);
        }

        private void Initialize(string url)
        {
            UpdateUrl(url, false);
        }

        private void ConfigureWebViewForYouTube()
        {
            ConfigureCoreWebView2();
        }

        private void LoadStream()
        {
            if (string.IsNullOrEmpty(currentUrl))
            {
                ShowEmptyMessage();
                return;
            }

            if (webView == null)
            {
                ShowErrorMessage(Loc.S("Browser view is not initialized."));
                return;
            }

            try
            {
                ResolveNavigationTargets(currentUrl);
                isPlayerModeActive = false;
                autoOpenPlayerAfterNormalLoad = !string.Equals(playerNavigationUrl, normalNavigationUrl, StringComparison.OrdinalIgnoreCase);
                webView.Source = new Uri(normalNavigationUrl);
                OnPlayerModeChanged();
            }
            catch (Exception ex)
            {
                ShowErrorMessage(Loc.S("Error while loading: {0}", ex.Message));
            }
        }

        private void ResolveNavigationTargets(string url)
        {
            normalNavigationUrl = GetNormalNavigationUrl(url);
            playerNavigationUrl = string.Empty;

            if (UsePlayerView && playerUrlResolver != null &&
                playerUrlResolver.TryResolvePlayerUrl(url, out string resolvedPlayerUrl) &&
                !string.IsNullOrWhiteSpace(resolvedPlayerUrl))
            {
                playerNavigationUrl = resolvedPlayerUrl;
            }

            if (string.IsNullOrWhiteSpace(playerNavigationUrl))
                playerNavigationUrl = normalNavigationUrl;
        }

        private string GetNormalNavigationUrl(string url)
        {
            if (UsePlayerView && isYouTubeUrl)
            {
                string videoId = youTubeUrlService.ExtractVideoId(url);
                if (!string.IsNullOrWhiteSpace(videoId))
                    return youTubeUrlService.BuildWatchUrl(videoId);
            }

            return url;
        }

        private void WebView_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            WViewer.Diagnostics.UiLog.WriteLine($"Navigation completed: {e.IsSuccess}");
            if (e.IsSuccess && landedAddress == null && !isPlayerModeActive)
                landedAddress = VisitedAddress;
            BrowserStateChanged?.Invoke(this, EventArgs.Empty);

            if (!e.IsSuccess || !autoOpenPlayerAfterNormalLoad)
                return;

            autoOpenPlayerAfterNormalLoad = false;
            NavigateToPlayerMode();
        }

        private void ShowEmptyMessage()
        {
            DisposeWebView();
            this.Controls.Clear();
        }

        private void ShowErrorMessage(string message)
        {
            DisposeWebView();
            this.Controls.Clear();
            var lbl = UIStyles.Labels.CreateStandard(message);
            lbl.ForeColor = UIStyles.Colors.RedLight;
            lbl.Dock = DockStyle.Fill;
            lbl.TextAlign = ContentAlignment.MiddleCenter;
            this.Controls.Add(lbl);
            // The text stays in the view, the toast says that something just happened.
            ToastNotification.Show(message, FindForm(), ErikwnkWFUI.Forms.ToastIcon.Error);
        }

        public async void UpdateUrl(string newUrl, bool forceReload = false)
        {
            newUrl = newUrl ?? string.Empty;

            if (newUrl == currentUrl && !forceReload)
                return;

            int requestedNavigationVersion = ++navigationVersion;
            currentUrl = newUrl;
            VisitedAddress = null;
            landedAddress = null;
            bool wasYouTube = isYouTubeUrl;
            isYouTubeUrl = youTubeUrlService.IsYouTubeUrl(newUrl);
            isPlayerModeActive = false;
            autoOpenPlayerAfterNormalLoad = false;
            normalNavigationUrl = string.Empty;
            playerNavigationUrl = string.Empty;
            OnPlayerModeChanged();

            if (string.IsNullOrEmpty(currentUrl))
            {
                LoadStream();
                return;
            }

            try
            {
                await EnsureWebViewInitializedAsync();
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing && requestedNavigationVersion == navigationVersion)
                    ShowErrorMessage(Loc.S("Error while initializing browser view: {0}", ex.Message));
                return;
            }

            if (IsDisposed || requestedNavigationVersion != navigationVersion)
                return;

            // Bei Wechsel von YouTube zu normal oder umgekehrt
            if (wasYouTube != isYouTubeUrl)
            {
                if (isYouTubeUrl)
                {
                    ConfigureWebViewForYouTube();
                }
            }

            LoadStream();
        }

        public void RefreshStream()
        {
            if (webViewInitialized && webView?.CoreWebView2 != null)
            {
                webView.CoreWebView2.Reload();
            }
        }

        public void TogglePlayerMode()
        {
            if (isPlayerModeActive)
            {
                NavigateToNormalMode();
                return;
            }

            if (!TryResolveCurrentPlayer(out string player))
                return;

            normalNavigationUrl = webView.Source.AbsoluteUri;
            playerNavigationUrl = player;
            NavigateToPlayerMode();
        }

        private bool TryResolveCurrentPlayer(out string player)
        {
            player = string.Empty;
            Uri current = webView?.Source;
            return Logic.Services.WebsiteAddress.IsWebUri(current)
                && playerUrlResolver != null
                && playerUrlResolver.TryResolvePlayerUrl(current.AbsoluteUri, out player)
                && !string.Equals(player, current.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSamePage(Uri current, string expected) =>
            current != null && Uri.TryCreate(expected, UriKind.Absolute, out Uri uri)
            && string.Equals(current.Host, uri.Host, StringComparison.OrdinalIgnoreCase)
            && current.AbsolutePath == uri.AbsolutePath;

        /// <summary>A view that is covered asks its browser to use less memory; the page keeps running.</summary>
        internal void SetBackground(bool background)
        {
            if (webView?.CoreWebView2 != null)
                webView.CoreWebView2.MemoryUsageTargetLevel = background
                    ? CoreWebView2MemoryUsageTargetLevel.Low
                    : CoreWebView2MemoryUsageTargetLevel.Normal;
        }

        private void NavigateToPlayerMode()
        {
            if (string.IsNullOrWhiteSpace(playerNavigationUrl) || webView?.CoreWebView2 == null)
                return;

            isPlayerModeActive = true;
            autoOpenPlayerAfterNormalLoad = false;
            webView.Source = new Uri(playerNavigationUrl);
            OnPlayerModeChanged();
        }

        private void NavigateToNormalMode()
        {
            if (webView?.CoreWebView2 == null || string.IsNullOrWhiteSpace(normalNavigationUrl))
                return;

            isPlayerModeActive = false;
            autoOpenPlayerAfterNormalLoad = false;
            webView.Source = new Uri(normalNavigationUrl);
            OnPlayerModeChanged();
        }

        private void OnPlayerModeChanged()
            => PlayerModeChanged?.Invoke(this, EventArgs.Empty);

    }
}
