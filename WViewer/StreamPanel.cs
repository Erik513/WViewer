using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Helpers;

namespace WViewer
{
    public partial class StreamPanel : Panel
    {
        // UI elements
        public Panel topBar;
        public Label lblLink;

        public Button btnOpenBrowser;
        public Button btnCopyLink;
        public Button btnPasteLink;
        public Button btnRefresh;
        public Button btnClose;
        public Button btnFullscreen;

        // Events
        public event EventHandler<string> LinkClicked;
        public event EventHandler Deselected;

        public event Action<StreamPanel> OnRefreshClicked;
        public event EventHandler<string> UrlChanged;

        private string streamUrl = "";
        // Property to get/set the displayed URL
        public string StreamUrl
        {
            get => streamUrl;
            set
            {
                streamUrl = value ?? "";
                lblLink.Text = value ?? "";
                CenterLabel();
                UrlChanged?.Invoke(this, lblLink.Text);
            }
        }

        public StreamPanel()
        {
            InitializeComponent();
            // Panel appearance
            this.Font = new Font("Segoe UI", 10);
            this.Dock = DockStyle.Fill;
            this.BorderStyle = BorderStyle.None;
            this.BackColor = Color.Gray;

            // Top bar for control buttons
            InitializeTopBar();

            // Label that displays the stream link
            InitializeLinkLabel();

            InitializeEvents();

            // Subscribe to resize event for keeping label centered
            this.Resize += (s, e) => CenterLabel();
        }
        #region Initialization

        private void InitializeTopBar()
        {
            topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 30,
                BackColor = Color.DarkGray
            };
            this.Controls.Add(topBar);

            // Initialize buttons
            btnOpenBrowser = CreateButton("🌐", DockStyle.Left);
            btnCopyLink = CreateButton("📋", DockStyle.Left);
            btnPasteLink = CreateButton("📥", DockStyle.Left);
            btnRefresh = CreateButton("🔄", DockStyle.Right);
            btnFullscreen = CreateButton("⛶", DockStyle.Right);
            btnClose = CreateButton("✖", DockStyle.Right);

            // Add buttons to topBar (left side first, then right side)
            topBar.Controls.AddRange(new Control[] 
            {
                btnPasteLink, btnCopyLink, btnOpenBrowser, btnRefresh, btnFullscreen, btnClose
            });

            // Tooltips
            ToolTip tt = CreateToolTip();
            tt.SetToolTip(btnOpenBrowser, "Open link in browser");
            tt.SetToolTip(btnCopyLink, "Copy link to clipboard");
            tt.SetToolTip(btnPasteLink, "Paste clipboard text");
            tt.SetToolTip(btnRefresh, "Refresh stream");
            tt.SetToolTip(btnFullscreen, "Fullscreen mode");
            tt.SetToolTip(btnClose, "Close stream");
        }
        private void InitializeEvents()
        {
            topBar.Click += (s, e) => LinkClicked?.Invoke(this, StreamUrl);
            lblLink.Click += (s, e) => LinkClicked?.Invoke(this, StreamUrl);

            Action deselect = () => Deselected?.Invoke(this, EventArgs.Empty);
            btnClose.Click += (s, e) =>
            {
                StreamUrl = ""; // URL löschen → löst UrlChanged aus
                Deselected?.Invoke(this, EventArgs.Empty); // Panel deselektieren
            };
            btnOpenBrowser.Click += (s, e) => { OpenInBrowser(); deselect(); };
            btnCopyLink.Click += (s, e) => { CopyLink(); deselect(); };
            btnPasteLink.Click += (s, e) =>
            {
                if (Clipboard.ContainsText())
                {
                    StreamUrl = Clipboard.GetText(); // löst UrlChanged aus
                }
            };
            btnRefresh.Click += (s, e) =>
            {
                OnRefreshClicked?.Invoke(this);
            };

            btnFullscreen.Click += (s, e) => { /* Fullscreen */ deselect(); };
        }
        private void OnUrlChanged(string newUrl)
        {
            UrlChanged?.Invoke(this, newUrl);
        }
        private void InitializeLinkLabel()
        {
            ToolTip tt = CreateToolTip();

            lblLink = new Label
            {
                Text = "",
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White,
                AutoEllipsis = true,
                AllowDrop = true,
                AutoSize = false
            };

            lblLink.MouseHover += (s, e) => tt.SetToolTip(lblLink, lblLink.Text);
            DragDropHelper.EnableTextDragDrop(lblLink, text =>
            {
                StreamUrl = text;
                OnUrlChanged(text);
            });

            this.Controls.Add(lblLink);
            lblLink.BringToFront();
        }

        #endregion

        #region Public Methods
        public void CenterLabel()
        {
            if (lblLink == null) return;
            int topBarHeight = topBar?.Height ?? 0;
            lblLink.Width = (int)(this.Width);
            lblLink.Height = (int)(this.Height - topBarHeight);
            lblLink.Location = new Point(
                (this.Width - lblLink.Width) / 2,
                topBarHeight + ((this.Height - topBarHeight - lblLink.Height) / 2)
            );
        }
        #endregion

        #region Private Helpers

        private Button CreateButton(string text, DockStyle dock)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(25, 25),
                Dock = dock,
                FlatStyle = FlatStyle.Flat
            };
            btn.FlatAppearance.BorderSize = 0;

            // Custom border
            btn.Paint += (s, e) =>
            {
                using (Pen pen = new Pen(Color.Black, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, btn.Width - 1, btn.Height - 1);
            };

            return btn;
        }
        private ToolTip CreateToolTip()
        {
            return new ToolTip
            {
                AutoPopDelay = 5000,
                InitialDelay = 500,
                ReshowDelay = 200,
                ShowAlways = true
            };
        }
        private void OpenInBrowser()
        {
            if (!string.IsNullOrWhiteSpace(StreamUrl))
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(StreamUrl) { UseShellExecute = true }); }
                catch { MessageBox.Show("Ungültige URL"); }
            }
        }
        private void CopyLink()
        {
            if (!string.IsNullOrWhiteSpace(StreamUrl)) Clipboard.SetText(StreamUrl);
        }
        #endregion

        #region Overrides

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(Color.Black, 3))
                e.Graphics.DrawRectangle(pen, 0, 0, this.Width - 1, this.Height - 1);
        }

        #endregion
    }
}
