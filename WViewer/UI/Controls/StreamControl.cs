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
        private bool coreWebViewConfigured = false;
        private bool isPlayerModeActive = false;
        private bool autoOpenPlayerAfterNormalLoad = false;
        private string normalNavigationUrl = string.Empty;
        private string playerNavigationUrl = string.Empty;
        private readonly IYouTubeUrlService youTubeUrlService;
        private readonly IPlayerUrlResolver playerUrlResolver;

        public string Url => currentUrl;
        public bool HasPlayerMode => !string.IsNullOrWhiteSpace(playerNavigationUrl) &&
                                     !string.Equals(playerNavigationUrl, normalNavigationUrl, StringComparison.OrdinalIgnoreCase);
        public bool IsPlayerModeActive => isPlayerModeActive;
        public event DragEventHandler StreamDragEnter;
        public event DragEventHandler StreamDragOver;
        public event DragEventHandler StreamDragDrop;
        public event EventHandler StreamDragLeave;
        public event EventHandler PlayerModeChanged;
        internal event EventHandler BrowserFocused;
        internal event KeyEventHandler BrowserKeyDown;
        internal event EventHandler BrowserStateChanged;
        internal bool UsePlayerView { get; set; } = true;
        internal Uri CurrentAddress => webView?.Source;
        internal bool CanGoBack => webView?.CanGoBack == true;
        internal bool CanGoForward => webView?.CanGoForward == true;
        internal bool CanReload => webView?.CoreWebView2 != null;
        internal void GoBack() { if (CanGoBack) webView.GoBack(); }
        internal void GoForward() { if (CanGoForward) webView.GoForward(); }
        internal void FocusBrowser() => webView?.Focus();

        private const string DropForwardingScript = @"
(function() {
    if (window.__wviewerDropForwarderInstalled) {
        return;
    }

    window.__wviewerDropForwarderInstalled = true;
    var lastOver = 0;

    function post(kind, text) {
        if (!window.chrome || !window.chrome.webview) {
            return;
        }

        window.chrome.webview.postMessage('wviewer-dragdrop|' + kind + '|' + encodeURIComponent(text || ''));
    }

    function readDropText(event) {
        if (!event.dataTransfer) {
            return '';
        }

        return cleanDropText(
            event.dataTransfer.getData('text/uri-list') ||
            event.dataTransfer.getData('text/plain') ||
            event.dataTransfer.getData('URL') ||
            '');
    }

    function cleanDropText(text) {
        if (!text) {
            return '';
        }

        var lines = text.split(/\r?\n/);
        for (var i = 0; i < lines.length; i++) {
            var line = (lines[i] || '').trim();
            if (line && line.charAt(0) !== '#') {
                return line;
            }
        }

        return text.trim();
    }

    document.addEventListener('dragover', function(event) {
        event.preventDefault();
        event.stopPropagation();

        var now = Date.now();
        if (now - lastOver > 80) {
            lastOver = now;
            post('over', '');
        }
    }, true);

    document.addEventListener('drop', function(event) {
        event.preventDefault();
        event.stopPropagation();
        post('drop', readDropText(event));
    }, true);

    document.addEventListener('dragleave', function(event) {
        post('leave', '');
    }, true);
})();";

        public StreamControl(IYouTubeUrlService youTubeUrlService, IPlayerUrlResolver playerUrlResolver = null)
        {
            this.youTubeUrlService = youTubeUrlService;
            this.playerUrlResolver = playerUrlResolver;
            this.Dock = DockStyle.Fill;
            this.BackColor = Color.Black;
            this.AllowDrop = true;
            ConfigureDragForwarding(this);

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

            ConfigureDragForwarding(webView);
            webView.Enter += (sender, args) => BrowserFocused?.Invoke(this, EventArgs.Empty);
            webView.KeyDown += (sender, args) => BrowserKeyDown?.Invoke(this, args);
            webView.SourceChanged += (sender, args) => BrowserStateChanged?.Invoke(this, EventArgs.Empty);
            webView.NavigationCompleted += WebView_NavigationCompleted;

            this.Controls.Add(webView);
        }
        private void ConfigureDragForwarding(Control control)
        {
            control.DragEnter += (s, e) => StreamDragEnter?.Invoke(this, e);
            control.DragOver += (s, e) => StreamDragOver?.Invoke(this, e);
            control.DragDrop += (s, e) => StreamDragDrop?.Invoke(this, e);
            control.DragLeave += (s, e) => StreamDragLeave?.Invoke(this, EventArgs.Empty);
        }
        private void DisposeWebView()
        {
            navigationVersion++;

            if (webView == null)
                return;

            if (webView.CoreWebView2 != null)
            {
                webView.CoreWebView2.NewWindowRequested -= CoreWebView2_NewWindowRequested;
                webView.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
                webView.CoreWebView2.HistoryChanged -= CoreWebView2_HistoryChanged;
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

            webView.CoreWebView2.NewWindowRequested -= CoreWebView2_NewWindowRequested;
            webView.CoreWebView2.NewWindowRequested += CoreWebView2_NewWindowRequested;
            webView.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
            webView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
            webView.CoreWebView2.HistoryChanged += CoreWebView2_HistoryChanged;
            webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(DropForwardingScript);
            webView.CoreWebView2.ExecuteScriptAsync(DropForwardingScript);
            coreWebViewConfigured = true;
        }

        private void CoreWebView2_HistoryChanged(object sender, object e) =>
            BrowserStateChanged?.Invoke(this, EventArgs.Empty);

        private void CoreWebView2_NewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri uri)
                && Logic.Services.WebsiteAddress.IsWebUri(uri) && webView?.CoreWebView2 != null)
                webView.CoreWebView2.Navigate(uri.AbsoluteUri);
        }

        private void CoreWebView2_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string message;
            try
            {
                message = e.TryGetWebMessageAsString();
            }
            catch
            {
                return;
            }

            if (string.IsNullOrEmpty(message) ||
                !message.StartsWith("wviewer-dragdrop|", StringComparison.Ordinal))
            {
                return;
            }

            string[] parts = message.Split(new[] { '|' }, 3);
            if (parts.Length < 2)
                return;

            string kind = parts[1];
            string text = parts.Length == 3 ? Uri.UnescapeDataString(parts[2]) : string.Empty;

            if (kind == "over")
                RaiseSyntheticStreamDragOver();
            else if (kind == "drop")
                RaiseSyntheticStreamDrop(text);
            else if (kind == "leave")
                StreamDragLeave?.Invoke(this, EventArgs.Empty);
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
                autoOpenPlayerAfterNormalLoad = HasPlayerMode;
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
            BrowserStateChanged?.Invoke(this, EventArgs.Empty);

            if (!e.IsSuccess || !autoOpenPlayerAfterNormalLoad || !HasPlayerMode)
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
        }

        public async void UpdateUrl(string newUrl, bool forceReload = false)
        {
            newUrl = newUrl ?? string.Empty;

            if (newUrl == currentUrl && !forceReload)
                return;

            int requestedNavigationVersion = ++navigationVersion;
            currentUrl = newUrl;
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
            if (!HasPlayerMode)
                return;

            if (isPlayerModeActive)
                NavigateToNormalMode();
            else
                NavigateToPlayerMode();
        }

        private void NavigateToPlayerMode()
        {
            if (!HasPlayerMode || webView?.CoreWebView2 == null)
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

        private void RaiseSyntheticStreamDragOver()
        {
            var dataObject = new DataObject();
            dataObject.SetData(DataFormats.Text, currentUrl ?? string.Empty);
            Point screenPoint = Cursor.Position;

            var args = new DragEventArgs(
                dataObject,
                0,
                screenPoint.X,
                screenPoint.Y,
                DragDropEffects.Copy,
                DragDropEffects.Copy);

            StreamDragOver?.Invoke(this, args);
        }

        private void RaiseSyntheticStreamDrop(string droppedText)
        {
            if (string.IsNullOrWhiteSpace(droppedText))
                return;

            var dataObject = new DataObject();
            dataObject.SetData(DataFormats.Text, droppedText);
            Point screenPoint = Cursor.Position;

            var args = new DragEventArgs(
                dataObject,
                0,
                screenPoint.X,
                screenPoint.Y,
                DragDropEffects.Copy,
                DragDropEffects.Copy);

            StreamDragDrop?.Invoke(this, args);
        }
    }
}
