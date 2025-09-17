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

            draggableControl = new DraggableControl(lblTitle);

            // Window buttons
            btnMinimize.Click += (e, s) => this.WindowState = FormWindowState.Minimized;
            btnMaximize.Click += (s, e) => this.WindowState = this.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            btnClose.Click += (s, e) => this.Close();

            btnAddLink.Click += (s,e) => AddOrRenameLink();
            btnOpenStream.Click += BtnOpenStream_Click;
            
            cmbLayout.Items.AddRange(new string[]
            {
                "1x1", "1x2", "2x1", "2x2", "2x3", "3x2",
                "3x3", "1x3", "3x1", "4x1", "1x4", "4x2",
                "2x4", "4x3", "3x4", "4x4"
            });
            cmbLayout.SelectedIndex = 0;
            cmbLayout.SelectedIndexChanged += CmbLayout_SelectedIndexChanged;
            
            tlpLinks.Click += PnlLinks_Click;
            
            txtLink.AllowDrop = true;
            txtLink.KeyDown += TxtLink_KeyDown;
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

            GenerateLinkCells(1, 1);
        }
        // Build the link grid dynamically
        private void GenerateLinkCells(int rows, int cols)
        {
            // Store existing links before regenerating grid
            var previousLinks = new Dictionary<TableLayoutPanelCellPosition, string>();
            foreach (StreamPanel sp in tlpLinks.Controls.OfType<StreamPanel>())
            {
                var pos = tlpLinks.GetPositionFromControl(sp);
                previousLinks[pos] = sp.StreamUrl;
            }

            tlpLinks.Controls.Clear();
            selectedPanel = null;
            tlpLinks.RowStyles.Clear();
            tlpLinks.ColumnStyles.Clear();
            tlpLinks.RowCount = rows;
            tlpLinks.ColumnCount = cols;

            // Define row/column sizes in %
            for (int r = 0; r < rows; r++)
                tlpLinks.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                tlpLinks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            // Add StreamPanels to each cell
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var sp = new StreamPanel
                    {
                        StreamUrl = "" // initially empty
                    };
                    sp.LinkClicked += StreamPanel_LinkClicked;

                    tlpLinks.Controls.Add(sp, c, r);
                }
            }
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
        // Add a new link or rename the selected panel
        private void AddOrRenameLink()
        {
            string link = txtLink.Text.Trim();
            if (string.IsNullOrEmpty(link)) return;

            // Rename existing panel
            if (selectedPanel != null)
            {
                selectedPanel.StreamUrl = link;
                selectedPanel.CenterLabel();
                selectedPanel = null; // deselect after update
                txtLink.Text = "";
                return;
            }

            // Otherwise, take the first empty cell
            var target = tlpLinks.Controls.OfType<StreamPanel>()
                             .FirstOrDefault(sp => string.IsNullOrEmpty(sp.StreamUrl));

            if (target == null) return;

            target.StreamUrl = link;
            target.CenterLabel();
            txtLink.Text = "";
        }
        private void BtnOpenStream_Click(object sender, EventArgs e)
        {
            int rows = tlpLinks.RowCount;
            int cols = tlpLinks.ColumnCount;
            List<StreamCell> cells = new List<StreamCell>();
            foreach (var panel in tlpLinks.Controls.OfType<StreamPanel>())
            {
                string url = panel.StreamUrl ?? "";

                var cell = new StreamCell
                {
                    Url = url,
                    IsValid = string.IsNullOrWhiteSpace(url) ? true : ValidateUrl(url)
                };

                cells.Add(cell);
            }
            // Prevent opening if all cells are empty
            if (cells.All(c => c.IsEmpty))
            {
                MessageBox.Show("Please add at least one link.");
                return;
            }
            var currentTab = tabControl1.SelectedTab;
            if (currentTab != null)
            {
                string tabName = currentTab.Text;
                var layoutForm = new LayoutForm(tabName, rows, cols, cells);
                layoutForm.Show();
            }
        }
        // Check if URL is valid
        private bool ValidateUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return false;

            return Uri.TryCreate(url, UriKind.Absolute, out _);
        }
        private void CmbLayout_SelectedIndexChanged(object sender, EventArgs e)
        {
            // Dictionary mapping layout string to (rows, cols)
            var layouts = new Dictionary<string, (int rows, int cols)>
            {
                { "1x1", (1, 1) },
                { "1x2", (1, 2) },
                { "2x1", (2, 1) },
                { "2x2", (2, 2) },
                { "2x3", (2, 3) },
                { "3x2", (3, 2) },
                { "3x3", (3, 3) },
                { "1x3", (1, 3) },
                { "3x1", (3, 1) },
                { "4x1", (4, 1) },
                { "1x4", (1, 4) },
                { "4x2", (4, 2) },
                { "2x4", (2, 4) },
                { "4x3", (4, 3) },
                { "3x4", (3, 4) },
                { "4x4", (4, 4) }
            };

            if (cmbLayout.SelectedItem != null && layouts.TryGetValue(cmbLayout.SelectedItem.ToString(), out var layout))
            {
                GenerateLinkCells(layout.rows, layout.cols);
            }
        }
        // Data class for each grid cell
        public class StreamCell
        {
            public string Url { get; set; } = "";
            public bool IsEmpty => string.IsNullOrWhiteSpace(Url);
            public bool IsValid { get; set; } = true;
        }
    }
}
