using FolderSync;
using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Security.Policy;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static System.Windows.Forms.LinkLabel;

namespace WViewer
{
    public partial class MainForm : BorderlessResizableForm
    {
        private DraggableControl draggableControl;
        private List<string> streamUrls = new List<string>();
        private StreamPanel selectedPanel;
        public MainForm()
        {
            InitializeComponent();
            this.CenterToScreen();
            this.MinimumSize = new Size(600, 500);
            this.Size = new Size(600, 500);
            cmbLayout.Items.AddRange(new string[]
            {
                "1x1", "1x2", "2x1", "2x2", "2x3", "3x2",
                "3x3", "1x3", "3x1", "4x1", "1x4", "4x2",
                "2x4", "4x3", "3x4", "4x4"
            });
            cmbLayout.SelectedIndex = 0;
            
            btnOpenStream.Click += BtnOpenStream_Click;
            btnMinimize.Click += (e, s) => this.WindowState = FormWindowState.Minimized;
            btnMaximize.Click += (s, e) => this.WindowState = this.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            btnClose.Click += (s, e) => this.Close();
            
            txtLink.AllowDrop = true;

            txtLink.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.Text))
                    e.Effect = DragDropEffects.Copy;
                else
                    e.Effect = DragDropEffects.None;
            };

            txtLink.DragDrop += (s, e) =>
            {
                string droppedText = (string)e.Data.GetData(DataFormats.Text);
                if (!string.IsNullOrWhiteSpace(droppedText))
                {
                    txtLink.Text = droppedText;
                }
            };
            txtLink.KeyDown += TxtLink_KeyDown;
            btnAddLink.Click += BtnAddLink_Click;
            pnlLinks.Click += PnlLinks_Click;

            cmbLayout.SelectedIndexChanged += CmbLayout_SelectedIndexChanged;
            draggableControl = new DraggableControl(lblTitle);
            GenerateLinkCells(1, 1);
        }

        private void StreamPanel_LinkClicked(object sender, string url)
        {
            txtLink.Text = url;
            selectedPanel = sender as StreamPanel;
        }

        private void TxtLink_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                AddOrRenameLink();
            }
        }

        private void PnlLinks_Click(object sender, EventArgs e)
        {
            var panel = sender as StreamPanel;
            if (panel == null) return;

            txtLink.Text = panel.Tag?.ToString() ?? "";
            selectedPanel = panel;            
        }

        private void BtnAddLink_Click(object sender, EventArgs e)
        {
            AddOrRenameLink();
        }

        private void AddOrRenameLink()
        {
            string link = txtLink.Text.Trim();
            if (string.IsNullOrEmpty(link)) return;

            // Wenn ein Panel ausgewählt ist → rename
            if (selectedPanel != null)
            {
                selectedPanel.StreamUrl = link;
                selectedPanel.CenterLabel();
                selectedPanel = null; // nach dem Ändern deselecten
                txtLink.Text = "";
                return;
            }

            // sonst erste leere Zelle nehmen
            var target = pnlLinks.Controls.OfType<StreamPanel>()
                             .FirstOrDefault(sp => string.IsNullOrEmpty(sp.StreamUrl));

            if (target == null) return;

            target.StreamUrl = link;
            target.CenterLabel();
            txtLink.Text = "";
        }

        public class StreamCell
        {
            public string Url { get; set; } = "";
            public bool IsEmpty => string.IsNullOrWhiteSpace(Url);
            public bool IsValid { get; set; } = true;
        }
        private void BtnOpenStream_Click(object sender, EventArgs e)
        {
            int rows = pnlLinks.RowCount;
            int cols = pnlLinks.ColumnCount;

            List<StreamCell> cells = new List<StreamCell>();

            foreach (var panel in pnlLinks.Controls.OfType<StreamPanel>())
            {
                string url = panel.StreamUrl ?? "";

                var cell = new StreamCell
                {
                    Url = url,
                    IsValid = string.IsNullOrWhiteSpace(url) ? true : ValidateUrl(url)
                };

                cells.Add(cell);
            }

            if (cells.All(c => c.IsEmpty))
            {
                MessageBox.Show("Bitte füge mindestens einen Link hinzu.");
                return;
            }

            var currentTab = tabControl1.SelectedTab;
            if (currentTab != null)
            {
                string tabName = currentTab.Text;
                // LayoutForm muss nun List<StreamCell> statt List<string> akzeptieren
                var layoutForm = new LayoutForm(tabName, rows, cols, cells);
                layoutForm.Show();
            }
        }

        private bool ValidateUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            return Uri.TryCreate(url, UriKind.Absolute, out _);
        }



        private void CmbLayout_SelectedIndexChanged(object sender, EventArgs e)
        {
            int rows = 1, cols = 1;
            switch (cmbLayout.SelectedItem.ToString())
            {
                case "1x1": rows = 1; cols = 1; break;
                case "1x2": rows = 1; cols = 2; break;
                case "2x1": rows = 2; cols = 1; break;
                case "2x2": rows = 2; cols = 2; break;
                case "2x3": rows = 2; cols = 3; break;
                case "3x2": rows = 3; cols = 2; break;
                case "3x3": rows = 3; cols = 3; break;
                case "1x3": rows = 1; cols = 3; break;
                case "3x1": rows = 3; cols = 1; break;
                case "4x1": rows = 4; cols = 1; break;
                case "1x4": rows = 1; cols = 4; break;
                case "4x2": rows = 4; cols = 2; break;
                case "2x4": rows = 2; cols = 4; break;
                case "4x3": rows = 4; cols = 3; break;
                case "3x4": rows = 3; cols = 4; break;
                case "4x4": rows = 4; cols = 4; break;
            }
            GenerateLinkCells(rows, cols);
        }
        private void GenerateLinkCells(int rows, int cols)
        {
            var previousLinks = new Dictionary<TableLayoutPanelCellPosition, string>();
            foreach (StreamPanel sp in pnlLinks.Controls.OfType<StreamPanel>())
            {
                var pos = pnlLinks.GetPositionFromControl(sp);
                previousLinks[pos] = sp.StreamUrl;
            }

            pnlLinks.Controls.Clear();
            selectedPanel = null;
            pnlLinks.RowStyles.Clear();
            pnlLinks.ColumnStyles.Clear();
            pnlLinks.RowCount = rows;
            pnlLinks.ColumnCount = cols;

            for (int r = 0; r < rows; r++)
                pnlLinks.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                pnlLinks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var sp = new StreamPanel();
                    sp.StreamUrl = ""; // optional initial leer
                    sp.LinkClicked += StreamPanel_LinkClicked; // Event abonnieren

                    pnlLinks.Controls.Add(sp, c, r);
                }
            }
        }
        private void StreamPanel_MouseDown(object sender, MouseEventArgs e)
        {
            selectedPanel = sender as StreamPanel;
            if (selectedPanel != null)
            {
                // Text vom Label ins Textfeld übernehmen
                txtLink.Text = selectedPanel.StreamUrl ?? "";
                txtLink.Focus();
            }
        }

        private void StreamPanel_DragEnter(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.Move;
        }

        private void StreamPanel_DragDrop(object sender, DragEventArgs e)
        {
            var target = sender as StreamPanel;
            if (selectedPanel == null || target == null || selectedPanel == target) return;

            var posSource = pnlLinks.GetPositionFromControl(selectedPanel);
            var posTarget = pnlLinks.GetPositionFromControl(target);

            pnlLinks.SetCellPosition(selectedPanel, posTarget);
            pnlLinks.SetCellPosition(target, posSource);

            // Optionale: Streams tauschen
            var tempUrl = selectedPanel.StreamUrl;
            selectedPanel.StreamUrl = target.StreamUrl;
            target.StreamUrl = tempUrl;

            selectedPanel.lblLink.Text = selectedPanel.StreamUrl;
            target.lblLink.Text = target.StreamUrl;
        }

    }
}
