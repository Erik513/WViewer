using System;
using System.Drawing;
using System.Windows.Forms;
using CustomWFUI.Controls;
using CustomWFUI.Helpers;

namespace WViewer.UI.Forms
{
    public class WViewerStyledForm : Form
    {
        private readonly Panel titleBarHost;
        private readonly Panel titleBarControlsPanel;
        private readonly TitleBarControl titleBar;
        private readonly Panel contentPanel;
        private readonly BorderlessResizeHandler resizeHandler;

        private Timer topBarInactivityTimer;
        private Timer topBarMouseMonitorTimer;
        private Timer topBarAnimationTimer;
        private bool topBarAutoHideEnabled;
        private bool topBarExpanded = true;
        private int topBarTargetHeight = DefaultTopBarHeight;
        private int topBarReservedHeight = DefaultTopBarHeight;

        private const int DefaultTopBarHeight = 30;
        private const int DefaultCollapseDelay = 5000;
        private const int DefaultMouseMonitorInterval = 100;
        private const int DefaultRevealZoneHeight = 20;

        public Panel ContentPanel => contentPanel;
        public Panel TitleBarControlsPanel => titleBarControlsPanel;
        public TitleBarControl TitleBar => titleBar;

        public int TopBarExpandedHeight { get; set; } = DefaultTopBarHeight;
        public int TopBarCollapsedHeight { get; set; } = 0;
        public int TopBarCollapseDelay { get; set; } = DefaultCollapseDelay;
        public int TopBarRevealZoneHeight { get; set; } = DefaultRevealZoneHeight;

        public bool TopBarAutoHideEnabled
        {
            get => topBarAutoHideEnabled;
            set => SetTopBarAutoHideEnabled(value);
        }

        public string FormTitle
        {
            get => titleBar.Title;
            set
            {
                Text = value ?? string.Empty;
                titleBar.Title = value ?? string.Empty;
            }
        }

        public WViewerStyledForm(WViewerStyledFormOptions options = null)
        {
            options = options ?? WViewerStyledFormOptions.CreateStandard();

            Text = options.Title;
            BackColor = CustomWFUI.UIStyles.Colors.Black;
            DoubleBuffered = true;

            if (options.Borderless)
                FormBorderStyle = FormBorderStyle.None;

            Padding = new Padding(options.Borderless && options.Resizable ? options.BorderSize : 0);

            titleBarHost = new Panel
            {
                Height = TopBarExpandedHeight,
                BackColor = options.TitleBarBackColor,
                Margin = new Padding(0),
                Padding = new Padding(0),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            titleBar = new TitleBarControl(
                options.Icon,
                options.Title,
                options.TitleTextAlign,
                options.ShowMinimizeButton,
                options.ShowMaximizeButton,
                options.ShowCloseButton,
                options.AllowWindowSnapAndMaximize,
                options.TitleBarBackColor)
            {
                Dock = DockStyle.Fill,
                Height = TopBarExpandedHeight
            };

            titleBarControlsPanel = new Panel
            {
                BackColor = Color.Transparent,
                Location = Point.Empty,
                Size = new Size(0, TopBarExpandedHeight),
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            contentPanel = new Panel
            {
                BackColor = CustomWFUI.UIStyles.Colors.BackgroundMedium,
                Margin = new Padding(0),
                Padding = new Padding(0),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            titleBarHost.Controls.Add(titleBar);
            titleBarHost.Controls.Add(titleBarControlsPanel);
            titleBarControlsPanel.BringToFront();

            Controls.Add(contentPanel);
            Controls.Add(titleBarHost);
            titleBarHost.BringToFront();
            LayoutSurface();

            if (options.Borderless && options.Resizable)
                resizeHandler = new BorderlessResizeHandler(this);

            InitializeTopBarAutoHide();

            Resize += (s, e) =>
            {
                titleBar.UpdateMaximizeButton(WindowState == FormWindowState.Maximized);
                LayoutSurface();
                LayoutTitleBarControlsPanel();
            };
        }

        public void LayoutTitleBarControlsPanel()
        {
            if (titleBarControlsPanel == null)
                return;

            titleBarControlsPanel.Location = Point.Empty;
            titleBarControlsPanel.Height = Math.Max(0, titleBarHost.Height);
            titleBarControlsPanel.BringToFront();
        }

        public void SetTitleBarControlsWidth(int width)
        {
            titleBarControlsPanel.Width = Math.Max(0, width);
            LayoutTitleBarControlsPanel();
        }

        private void LayoutTopBarHost()
        {
            if (titleBarHost == null)
                return;

            int height = Math.Max(0, titleBarHost.Height);
            int width = Math.Max(0, ClientSize.Width - Padding.Left - Padding.Right);
            titleBarHost.Bounds = new Rectangle(Padding.Left, Padding.Top, width, height);
            titleBarHost.BringToFront();
        }

        private void LayoutContentPanel()
        {
            if (contentPanel == null)
                return;

            int reservedTop = Math.Max(0, topBarReservedHeight);
            int x = Padding.Left;
            int y = Padding.Top + reservedTop;
            int width = Math.Max(0, ClientSize.Width - Padding.Left - Padding.Right);
            int height = Math.Max(0, ClientSize.Height - Padding.Top - Padding.Bottom - reservedTop);

            contentPanel.Bounds = new Rectangle(x, y, width, height);
        }

        private void LayoutSurface()
        {
            LayoutContentPanel();
            LayoutTopBarHost();
        }

        private void SetTopBarReservedHeight(int height)
        {
            height = Math.Max(0, height);

            if (topBarReservedHeight == height)
                return;

            topBarReservedHeight = height;
            LayoutContentPanel();
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            resizeHandler?.TryHandleMessage(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                topBarInactivityTimer?.Dispose();
                topBarMouseMonitorTimer?.Dispose();
                topBarAnimationTimer?.Dispose();
            }

            base.Dispose(disposing);
        }

        private void InitializeTopBarAutoHide()
        {
            topBarInactivityTimer = new Timer { Interval = TopBarCollapseDelay };
            topBarInactivityTimer.Tick += (s, e) =>
            {
                topBarInactivityTimer.Stop();
                CollapseTopBar();
            };

            topBarMouseMonitorTimer = new Timer { Interval = DefaultMouseMonitorInterval };
            topBarMouseMonitorTimer.Tick += (s, e) => MonitorTopBarMouse();
        }

        private void SetTopBarAutoHideEnabled(bool enabled)
        {
            if (topBarAutoHideEnabled == enabled)
                return;

            topBarAutoHideEnabled = enabled;

            if (!enabled)
            {
                topBarInactivityTimer.Stop();
                topBarMouseMonitorTimer.Stop();
                ExpandTopBar(true);
                return;
            }

            topBarMouseMonitorTimer.Start();
            StartTopBarInactivityTimerIfNeeded();
        }

        private void MonitorTopBarMouse()
        {
            if (!topBarAutoHideEnabled || IsDisposed || !IsHandleCreated)
                return;

            if (!topBarExpanded)
            {
                if (IsMouseInRevealZone())
                    ExpandTopBar();

                return;
            }

            if (ShouldKeepTopBarOpen())
            {
                topBarInactivityTimer.Stop();
                return;
            }

            StartTopBarInactivityTimerIfNeeded();
        }

        private void StartTopBarInactivityTimerIfNeeded()
        {
            if (!topBarAutoHideEnabled || !topBarExpanded || ShouldKeepTopBarOpen())
                return;

            if (topBarInactivityTimer.Enabled)
                return;

            topBarInactivityTimer.Interval = TopBarCollapseDelay;
            topBarInactivityTimer.Start();
        }

        private bool ShouldKeepTopBarOpen()
        {
            return IsMouseOverControl(titleBarHost) || IsMouseInRevealZone();
        }

        private bool IsMouseInRevealZone()
        {
            if (!IsHandleCreated)
                return false;

            Point mousePos = PointToClient(Cursor.Position);

            int left = Padding.Left;
            int right = ClientSize.Width - Padding.Right;
            int top = Padding.Top;
            int bottom = Padding.Top + TopBarRevealZoneHeight;

            return mousePos.X >= left &&
                   mousePos.X <= right &&
                   mousePos.Y >= top &&
                   mousePos.Y <= bottom;
        }

        private static bool IsMouseOverControl(Control control)
        {
            if (control == null || !control.Visible || !control.IsHandleCreated)
                return false;

            Point mousePos = control.PointToClient(Cursor.Position);
            return control.ClientRectangle.Contains(mousePos);
        }

        private void ExpandTopBar(bool force = false)
        {
            if (topBarExpanded && !force)
                return;

            topBarInactivityTimer.Stop();
            topBarExpanded = true;
            AnimateTopBarHeight(TopBarExpandedHeight);
            ScheduleTopBarReservedHeight(TopBarExpandedHeight);
        }

        private void CollapseTopBar()
        {
            if (!topBarAutoHideEnabled || !topBarExpanded || ShouldKeepTopBarOpen())
                return;

            topBarExpanded = false;
            AnimateTopBarHeight(TopBarCollapsedHeight, () =>
            {
                SetTopBarReservedHeight(TopBarCollapsedHeight);
            });
        }

        private void AnimateTopBarHeight(int targetHeight, Action onCompleted = null)
        {
            targetHeight = Math.Max(0, targetHeight);

            if (topBarAnimationTimer != null && topBarTargetHeight == targetHeight)
                return;

            topBarTargetHeight = targetHeight;

            if (titleBarHost.Height == targetHeight)
            {
                onCompleted?.Invoke();
                return;
            }

            topBarAnimationTimer?.Stop();
            topBarAnimationTimer?.Dispose();

            int startHeight = titleBarHost.Height;
            int steps = 8;
            int currentStep = 0;

            if (targetHeight > 0)
            {
                titleBarHost.Visible = true;
                titleBarHost.BringToFront();

                if (startHeight == 0)
                {
                    SetTopBarHeight(1);
                    startHeight = 1;
                }
            }

            topBarAnimationTimer = new Timer { Interval = 16 };
            topBarAnimationTimer.Tick += (s, e) =>
            {
                if (currentStep >= steps)
                {
                    topBarAnimationTimer.Stop();
                    topBarAnimationTimer.Dispose();
                    topBarAnimationTimer = null;
                    SetTopBarHeight(targetHeight);
                    onCompleted?.Invoke();
                    return;
                }

                float progress = (float)(currentStep + 1) / steps;
                progress = progress * progress * (3f - (2f * progress));
                int height = startHeight + (int)((targetHeight - startHeight) * progress);
                SetTopBarHeight(height);
                currentStep++;
            };

            topBarAnimationTimer.Start();
        }

        private void SetTopBarHeight(int height)
        {
            height = Math.Max(0, height);
            titleBarHost.Height = height;
            titleBarHost.Visible = height > 0;
            LayoutTopBarHost();
            LayoutTitleBarControlsPanel();
        }

        private void ScheduleTopBarReservedHeight(int height)
        {
            if (IsDisposed)
                return;

            if (!IsHandleCreated)
            {
                SetTopBarReservedHeight(height);
                return;
            }

            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed)
                        SetTopBarReservedHeight(height);
                }));
            }
            catch (InvalidOperationException)
            {
            }
        }
    }

    public class WViewerStyledFormOptions
    {
        public bool Borderless { get; set; } = true;
        public int BorderSize { get; set; } = 2;
        public bool Resizable { get; set; } = true;
        public string Title { get; set; } = string.Empty;
        public ContentAlignment TitleTextAlign { get; set; } = ContentAlignment.MiddleCenter;
        public Image Icon { get; set; }
        public bool ShowMinimizeButton { get; set; } = true;
        public bool ShowMaximizeButton { get; set; } = true;
        public bool ShowCloseButton { get; set; } = true;
        public bool AllowWindowSnapAndMaximize { get; set; } = true;
        public Color TitleBarBackColor { get; set; } = CustomWFUI.UIStyles.Colors.BackgroundDark;

        public static WViewerStyledFormOptions CreateStandard(string title = "")
        {
            return new WViewerStyledFormOptions
            {
                Title = title
            };
        }
    }
}
