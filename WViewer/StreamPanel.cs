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

        // Property to get/set the displayed URL
        public string StreamUrl
        {
            get => lblLink.Text;
            set
            {
                lblLink.Text = value ?? "";
                CenterLabel();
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
            topBar.Click += (s, e) => LinkClicked?.Invoke(this, null);
            this.Controls.Add(topBar);

            // Initialize buttons
            btnOpenBrowser = CreateButton("🌐", DockStyle.Left);
            btnCopyLink = CreateButton("📋", DockStyle.Left);
            btnPasteLink = CreateButton("📥", DockStyle.Left);
            btnRefresh = CreateButton("🔄", DockStyle.Right);
            btnFullscreen = CreateButton("⛶", DockStyle.Right);
            btnClose = CreateButton("✖", DockStyle.Right);

            // Add buttons to topBar (left side first, then right side)
            topBar.Controls.Add(btnPasteLink);
            topBar.Controls.Add(btnCopyLink);
            topBar.Controls.Add(btnOpenBrowser);
            topBar.Controls.Add(btnRefresh);
            topBar.Controls.Add(btnFullscreen);
            topBar.Controls.Add(btnClose);

            // Tooltips
            ToolTip tt = CreateToolTip();
            tt.SetToolTip(btnOpenBrowser, "Open link in browser");
            tt.SetToolTip(btnCopyLink, "Copy link to clipboard");
            tt.SetToolTip(btnPasteLink, "Paste clipboard text");
            tt.SetToolTip(btnRefresh, "Refresh stream");
            tt.SetToolTip(btnFullscreen, "Fullscreen mode");
            tt.SetToolTip(btnClose, "Close stream");

            // Button events
            btnClose.Click += (s, e) =>
            {
                StreamUrl = null;
                LinkClicked?.Invoke(this, StreamUrl);
            };
            btnRefresh.Click += (s, e) => { /* TODO: implement refresh */ };
            btnFullscreen.Click += (s, e) => { /* TODO: implement fullscreen */ };
            btnOpenBrowser.Click += (s, e) => OpenInBrowser();
            btnCopyLink.Click += (s, e) => CopyLink();
            btnPasteLink.Click += (s, e) => PasteLink();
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
            lblLink.Click += (s, e) => LinkClicked?.Invoke(this, StreamUrl);
            DragDropHelper.EnableTextDragDrop(lblLink, text =>
            {
                StreamUrl = text;
                LinkClicked?.Invoke(this, StreamUrl);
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

        #region Drag & Drop Handlers
        private void LblLink_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.Text))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void LblLink_DragDrop(object sender, DragEventArgs e)
        {
            string droppedText = (string)e.Data.GetData(DataFormats.Text);
            if (!string.IsNullOrWhiteSpace(droppedText))
            {
                StreamUrl = droppedText;
                LinkClicked?.Invoke(this, StreamUrl);
            }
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

        private void PasteLink()
        {
            if (Clipboard.ContainsText()) StreamUrl = Clipboard.GetText();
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
