using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WViewer
{
    public partial class StreamPanel : Panel
    {
        public Panel topBar;
        public Label lblLink;

        public Button btnOpenBrowser;
        public Button btnCopyLink;
        public Button btnPasteLink;

        public Button btnRefresh;
        public Button btnClose;
        public Button btnFullscreen;

        public event EventHandler<string> LinkClicked;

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
            this.Font = new Font("Segoe UI", 10);
            this.Dock = DockStyle.Fill;
            this.BorderStyle = BorderStyle.None;
            this.BackColor = Color.Gray;

            // --- Top Panel für Buttons ---
            topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 30,
                BackColor = Color.DarkGray
            };
            topBar.Click += (s, e) => LinkClicked?.Invoke(this, null);
            this.Controls.Add(topBar);

            // Top-Bar Buttons

            // Links
            btnOpenBrowser = new Button { Text = "🌐", Size = new Size(25, 25), Dock = DockStyle.Left };
            btnCopyLink = new Button { Text = "📋", Size = new Size(25, 25), Dock = DockStyle.Left };
            btnPasteLink = new Button { Text = "📥", Size = new Size(25, 25), Dock = DockStyle.Left };

            // Rechte Buttons
            btnRefresh = new Button { Text = "🔄", Size = new Size(25, 25), Dock = DockStyle.Right };
            btnFullscreen = new Button { Text = "⛶", Size = new Size(25, 25), Dock = DockStyle.Right };
            btnClose = new Button { Text = "✖", Size = new Size(25, 25), Dock = DockStyle.Right };

            // Borders hinzufügen
            AddButtonBorders(btnOpenBrowser);
            AddButtonBorders(btnCopyLink);
            AddButtonBorders(btnPasteLink);
            AddButtonBorders(btnRefresh);
            AddButtonBorders(btnFullscreen);
            AddButtonBorders(btnClose);

            // ToolTip erstellen
            ToolTip tt = new ToolTip
            {
                AutoPopDelay = 5000,
                InitialDelay = 500,
                ReshowDelay = 200,
                ShowAlways = true
            };

            // **WICHTIG: Reihenfolge beim Hinzufügen zu Controls**
            // Links (Openbrowser, Copylink, Pastelink)
            topBar.Controls.Add(btnPasteLink);
            topBar.Controls.Add(btnCopyLink);
            topBar.Controls.Add(btnOpenBrowser);

            tt.SetToolTip(btnOpenBrowser, "Open link in browser");
            tt.SetToolTip(btnCopyLink, "Copy link to clipboard");
            tt.SetToolTip(btnPasteLink, "Paste clipboard text");

            // Rechts (Refresh, Fullscreen, Close)
            topBar.Controls.Add(btnRefresh);
            topBar.Controls.Add(btnFullscreen);
            topBar.Controls.Add(btnClose);

            tt.SetToolTip(btnRefresh, "Refresh stream");
            tt.SetToolTip(btnFullscreen, "Fullscreen mode");
            tt.SetToolTip(btnClose, "Close stream");

            // Label für Link
            lblLink = new Label
            {
                Text = "",
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White,
                AutoEllipsis = true,
                AllowDrop = true,
                AutoSize = false, // wichtig, sonst nur Textfläche
            };
            lblLink.MouseHover += (s, e) =>
            {
                tt.SetToolTip(lblLink, lblLink.Text);
            };
            lblLink.Click += (s, e) => LinkClicked?.Invoke(this, StreamUrl);
            lblLink.DragEnter += LblLink_DragEnter;
            lblLink.DragDrop += LblLink_DragDrop;
            this.Controls.Add(lblLink);
            lblLink.BringToFront(); // sicherstellen, dass Label sichtbar ist

            // Button Events
            btnClose.Click += (s, e) => StreamUrl = "";
            btnRefresh.Click += (s, e) => { /* Refresh Stream */ };
            btnFullscreen.Click += (s, e) => { /* Fullscreen */ };

            btnOpenBrowser.Click += (s, e) => OpenInBrowser();
            btnCopyLink.Click += (s, e) => CopyLink();
            btnPasteLink.Click += (s, e) => PasteLink();

            this.Resize += (s, e) => CenterLabel();
        }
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

        private void AddButtonBorders(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0; // no Standard-border

            btn.Paint += (s, e) =>
            {
                using (Pen pen = new Pen(Color.Black, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, btn.Width - 1, btn.Height - 1);
            };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(Color.Black, 3))
                e.Graphics.DrawRectangle(pen, 0, 0, this.Width - 1, this.Height - 1);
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
            if (!string.IsNullOrWhiteSpace(StreamUrl))
            {
                Clipboard.SetText(StreamUrl);
            }
        }

        private void PasteLink()
        {
            if (Clipboard.ContainsText())
            {
                StreamUrl = Clipboard.GetText();
            }
        }
    }
}
