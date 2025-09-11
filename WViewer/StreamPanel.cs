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
        public Label lblLink;
        public Button btnRefresh;
        public Button btnClose;
        public Button btnFullscreen;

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

            int btnSize = 25;

            lblLink = new Label
            {
                Text = "",
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleCenter
            };
            this.Controls.Add(lblLink);

            // Buttons
            btnClose = new Button { Text = "X", Size = new Size(btnSize, btnSize) };
            btnRefresh = new Button { Text = "R", Size = new Size(btnSize, btnSize) };
            btnFullscreen = new Button { Text = "F", Size = new Size(btnSize, btnSize) };

            AddButtonBorders(btnRefresh);
            AddButtonBorders(btnClose);
            AddButtonBorders(btnFullscreen);

            btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRefresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnFullscreen.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

            this.Controls.Add(btnClose);
            this.Controls.Add(btnRefresh);
            this.Controls.Add(btnFullscreen);

            // Positionierung beim Resize
            this.Resize += (s, e) =>
            {
                PositionButtons();
                CenterLabel();
            };

            // Button Events
            btnClose.Click += BtnClose_Click;
            btnRefresh.Click += BtnRefresh_Click;
            btnFullscreen.Click += BtnFullscreen_Click;

            this.AllowDrop = true;
        }
        public void CenterLabel()
        {
            if (lblLink == null) return;

            lblLink.AutoSize = true;
            lblLink.Location = new Point(
                (this.Width - lblLink.Width) / 2,
                (this.Height - lblLink.Height) / 2
            );
        }
        private void StreamPanel_Resize(object sender, EventArgs e) => PositionButtons();
        private void PositionButtons()
        {
            int spacing = 5;
            int btnSize = 25;
            int panelWidth = this.ClientSize.Width;
            int panelHeight = this.ClientSize.Height;

            btnClose.Location = new Point(panelWidth - btnSize - spacing, spacing);
            btnRefresh.Location = new Point(panelWidth - 2 * (btnSize + spacing), spacing);
            btnFullscreen.Location = new Point(panelWidth - btnSize - spacing, panelHeight - btnSize - spacing);
        }
        private void AddButtonBorders(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0; // no Standard-border

            btn.Paint += (s, e) =>
            {
                using (Pen pen = new Pen(Color.Black, 2))
                    e.Graphics.DrawRectangle(pen, 0, 0, btn.Width - 1, btn.Height - 1);
            };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(Color.Black, 3))
                e.Graphics.DrawRectangle(pen, 0, 0, this.Width - 1, this.Height - 1);
        }


        private void BtnClose_Click(object sender, EventArgs e)
        {
            StreamUrl = null;
            //lblLink.Text = "";
            // Optional: WebView2 entfernen / leeren
        }

        private void BtnRefresh_Click(object sender, EventArgs e)
        {
            // Optional: Stream neu laden
        }

        private void BtnFullscreen_Click(object sender, EventArgs e)
        {
            // Optional: Fullscreen Logik
        }
    }

}
