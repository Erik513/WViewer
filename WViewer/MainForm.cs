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
using WViewer.Helpers;
using static System.Windows.Forms.LinkLabel;

namespace WViewer
{
    public partial class MainForm : BorderlessResizableForm
    {
        private DraggableControl draggableControl;
        private List<(string TabPageID, int TlpId, string Url)> streamUrls = new List<(string, int, string)>();
        private StreamPanel selectedPanel;
        private Panel selectedContainer;
        public MainForm()
        {
            InitializeComponent();
            this.MinimumSize = new Size(600, 500);
            this.Size = new Size(600, 500);
            this.TopMost = true;
            this.CenterToScreen();

            draggableControl = new DraggableControl(lblTitle);

            CreateUI();

            // Window buttons
            btnMinimize.Click += (e, s) => this.WindowState = FormWindowState.Minimized;
            btnMaximize.Click += (s, e) => this.WindowState = this.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            btnClose.Click += (s, e) => this.Close();

            btnAddLink.Click += (s,e) => AddOrRenameLink();
            btnOpenStream.Click += (s,e) => OpenOrUpdateLayoutForm();
            
            cmbLayout.Items.AddRange(new string[]
            {
                "1x1", "1x2", "2x1", "2x2", "2x3", "3x2",
                "3x3", "1x3", "3x1", "4x1", "1x4", "4x2",
                "2x4", "4x3", "3x4", "4x4"
            });
            cmbLayout.SelectedIndex = 0;
            cmbLayout.SelectedIndexChanged += CmbLayout_SelectedIndexChanged;

            tabControlLinks.SelectedIndexChanged += (s, e) => UpdateBtnOpenStreamStatus();

            tlpLinks.Click += PnlLinks_Click;
            
            txtLink.AllowDrop = true;
            txtLink.KeyDown += TxtLink_KeyDown;
            DragDropHelper.EnableTextDragDrop(txtLink, text =>
            {
                txtLink.Text = text;
            });

            GenerateLinkCells(1, 1);
            OpenOrUpdateLayoutForm();
        }

        private void CreateUI()
        {
            //In Tabpage:
            //paneltop -> txtLink, btnAddLink, cmbLayout
            //tlpLinks
            //tlpLinks mit Streampanel füllen
        }

        // Diese Methode sammelt alle aktuellen URLs und teilt sie den LayoutForms mit
        private void UpdateLayoutForms(bool keepStreams = true, bool refreshUi = true)
        {
            int rows = tlpLinks.RowCount;
            int cols = tlpLinks.ColumnCount;

            List<StreamCell> cells = tlpLinks.Controls
                .OfType<Panel>()
                .Select(p => p.Controls.OfType<StreamPanel>().FirstOrDefault())
                .Select(panel =>
                {
                    string embedUrl = StreamHelper.ConvertToEmbedUrl(panel?.StreamUrl ?? "");
                    return new StreamCell
                    {
                        Url = embedUrl,
                        IsValid = !string.IsNullOrEmpty(embedUrl)
                    };
                }).ToList();

            foreach (var layoutForm in Application.OpenForms.OfType<LayoutForm>())
            {
                if (!keepStreams)
                    layoutForm.UpdateLayout(rows, cols, cells); // komplette Neuanordnung
                else if (refreshUi)
                    layoutForm.RefreshPanels(cells); // Labels, Fokus, etc. aktualisieren
                else
                    layoutForm.UpdatePanelUrls(cells); // Nur URLs aktualisieren
            }
        }
        // Build the link grid dynamically
        private void GenerateLinkCells(int rows, int cols)
        {
            // Alte URLs speichern
            var previousUrls = tlpLinks.Controls
                                       .OfType<Panel>()
                                       .Select(p => GetStreamPanelFromContainer(p)?.StreamUrl ?? "")
                                       .ToList();

            tlpLinks.Controls.Clear();
            selectedPanel = null;
            tlpLinks.RowStyles.Clear();
            tlpLinks.ColumnStyles.Clear();
            tlpLinks.RowCount = rows;
            tlpLinks.ColumnCount = cols;

            for (int r = 0; r < rows; r++)
                tlpLinks.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                tlpLinks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            int totalCells = rows * cols;
            if (streamUrls.Count == 0)
            {
                for (int i = 0; i < totalCells; i++)
                    streamUrls.Add((tlpLinks.Name, i, i < previousUrls.Count ? previousUrls[i] : ""));
            }
            else
            {
                while (streamUrls.Count < totalCells)
                    streamUrls.Add((tlpLinks.Name, streamUrls.Count, ""));
                while (streamUrls.Count > totalCells)
                    streamUrls.RemoveAt(streamUrls.Count - 1);
            }

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    var container = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2), Padding = new Padding(3), BackColor = Color.Black };
                    var sp = new StreamPanel { StreamUrl = streamUrls[idx].Url };

                    sp.LinkClicked += StreamPanel_LinkClicked;
                    sp.Deselected += StreamPanel_Deselected;
                    sp.UrlChanged += (s, newUrl) =>
                    {
                        // Update URL in central list
                        int panelIndex = GetPanelIndex(sp);
                        if (panelIndex >= 0) streamUrls[panelIndex] = (tlpLinks.Name, panelIndex, newUrl);

                        UpdateLayoutForms(keepStreams: true, refreshUi: true);
                        OpenOrUpdateLayoutForm();
                    };

                    container.Controls.Add(sp);
                    tlpLinks.Controls.Add(container, c, r);
                }
            }
        }

        private void OnRefreshClicked(StreamPanel panel)
        {
            if (panel == null || string.IsNullOrEmpty(panel.StreamUrl))
                return;

            var originalUrl = panel.StreamUrl;
            panel.StreamUrl = "";          // kurz leeren
            panel.StreamUrl = originalUrl;
        }

        private void OpenOrUpdateLayoutForm()
        {
            int rows = tlpLinks.RowCount;
            int cols = tlpLinks.ColumnCount;

            // 1. Alle StreamPanels sammeln
            var panels = tlpLinks.Controls
                .OfType<Panel>()
                .Select(p => p.Controls.OfType<StreamPanel>().FirstOrDefault())
                .ToList();

            // 2. Prüfen, ob mindestens ein Link existiert
            if (!panels.Any(p => !string.IsNullOrEmpty(p?.StreamUrl)))
                return; // kein Link -> LayoutForm nicht öffnen

            // 3. StreamCell Liste erstellen
            List<StreamCell> cells = panels
                .Select(panel => new StreamCell
                {
                    Url = StreamHelper.ConvertToEmbedUrl(panel?.StreamUrl ?? ""),
                    IsValid = !string.IsNullOrEmpty(panel?.StreamUrl)
                }).ToList();

            var currentTab = tabControlLinks.SelectedTab;
            if (currentTab != null)
            {
                string tabName = currentTab.Text;
                var layoutForm = Application.OpenForms.OfType<LayoutForm>().FirstOrDefault(f => f.Tag?.ToString() == tabName);

                if (layoutForm == null)
                {
                    layoutForm = new LayoutForm(tabName, rows, cols, cells) { Tag = tabName };
                    layoutForm.FormClosed += (s, e) => UpdateBtnOpenStreamStatus();
                    layoutForm.Show();
                }
                else
                {
                    layoutForm.RefreshPanels(cells); // Labels & URLs aktualisieren, Streams bleiben geladen
                }
            }
            this.BringToFront();
        }
        private void UpdateBtnOpenStreamStatus()
        {
            var currentTab = tabControlLinks.SelectedTab;
            if (currentTab == null)
            {
                btnOpenStream.Enabled = false;
                return;
            }

            string tabName = currentTab.Text;
            bool layoutFormOpen = Application.OpenForms.OfType<LayoutForm>()
                                      .Any(f => f.Tag?.ToString() == tabName);

            btnOpenStream.Enabled = !layoutFormOpen;
        }

        private int GetPanelIndex(StreamPanel panel)
    {
        if (panel == null) return -1;
        var container = panel.Parent as Panel;
        if (container == null) return -1;
        var pos = tlpLinks.GetPositionFromControl(container);
        if (tlpLinks.ColumnCount <= 0) return -1;
        return pos.Row * tlpLinks.ColumnCount + pos.Column;
    }

    private void SelectPanel(StreamPanel panel)
    {
        selectedPanel = panel;
        selectedContainer = GetContainerFromStreamPanel(panel);
        selectedContainer.BackColor = Color.Green;
        txtLink.Text = panel.StreamUrl ?? "";
        txtLink.SelectAll();
        txtLink.Focus();
    }

    private void DeselectPanel()
    {
        if (selectedContainer != null)
            selectedContainer.BackColor = Color.Black;
        selectedPanel = null;
        selectedContainer = null;
        txtLink.Text = "";
    }
        private StreamPanel GetStreamPanelFromContainer(Panel container) => container?.Controls.OfType<StreamPanel>().FirstOrDefault();
        private Panel GetContainerFromStreamPanel(StreamPanel panel) => panel?.Parent as Panel;
        private void StreamPanel_LinkClicked(object sender, string url)
        {
            var panel = sender as StreamPanel;
            if (panel == null) return;
            var container = GetContainerFromStreamPanel(panel);
            string tlpName = tabControlLinks.SelectedTab?.Text ?? "default";

            if (selectedContainer == null)
            {
                SelectPanel(panel);
                return;
            }

            if (selectedContainer == container)
            {
                DeselectPanel();
                return;
            }

            var otherPanel = container.Controls.OfType<StreamPanel>().FirstOrDefault();
            if (otherPanel != null && selectedPanel != null)
            {
                int id1 = GetPanelIndex(selectedPanel);
                int id2 = GetPanelIndex(otherPanel);

                // Tauschen in der streamUrls-Liste
                SwapStreamUrls(tlpName, id1, id2);

                var pos1 = tlpLinks.GetPositionFromControl(GetContainerFromStreamPanel(selectedPanel));
                var pos2 = tlpLinks.GetPositionFromControl(GetContainerFromStreamPanel(otherPanel));
                tlpLinks.SetCellPosition(GetContainerFromStreamPanel(selectedPanel), new TableLayoutPanelCellPosition(pos2.Column, pos2.Row));
                tlpLinks.SetCellPosition(GetContainerFromStreamPanel(otherPanel), new TableLayoutPanelCellPosition(pos1.Column, pos1.Row));

                // Nur Labels der Panels aktualisieren, keine Streams neu laden
                selectedPanel.CenterLabel();
                otherPanel.CenterLabel();

                // Physisch in LayoutForm tauschen
                foreach (var layout in Application.OpenForms.OfType<LayoutForm>().Where(f => f.Tag?.ToString() == tlpName))
                    layout.SwapPanels(id1, id2);
            }

            OpenOrUpdateLayoutForm();
            DeselectPanel();
        }
        private void SwapStreamUrls(string tlpName, int id1, int id2)
        {
            int index1 = streamUrls.FindIndex(t => t.TabPageID == tlpName && t.TlpId == id1);
            int index2 = streamUrls.FindIndex(t => t.TabPageID == tlpName && t.TlpId == id2);
            if (index1 < 0 || index2 < 0) return;

            var temp = streamUrls[index1];
            streamUrls[index1] = streamUrls[index2];
            streamUrls[index2] = temp;
        }
        private void StreamPanel_Deselected(object sender, EventArgs e)
        {
            DeselectPanel();
            UpdateLayoutForms(keepStreams: true, refreshUi: true);
            OpenOrUpdateLayoutForm();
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

            
            txtLink.Text = panel.StreamUrl ?? "";
            selectedPanel = panel;
        }
        // Add a new link or rename the selected panel
        private void AddOrRenameLink()
        {
            string link = txtLink.Text.Trim();
            if (string.IsNullOrEmpty(link)) return;

            if (selectedPanel != null)
            {
                selectedPanel.StreamUrl = link;
                selectedPanel.CenterLabel();

                int idx = GetPanelIndex(selectedPanel);
                if (idx >= 0) streamUrls[idx] = (tlpLinks.Name, idx, link);

                selectedPanel = null;
                txtLink.Text = "";

                UpdateLayoutForms(keepStreams: true, refreshUi: true);
                OpenOrUpdateLayoutForm();
                return;
            }

            var target = tlpLinks.Controls.OfType<StreamPanel>().FirstOrDefault(sp => string.IsNullOrEmpty(sp.StreamUrl));
            if (target == null) return;

            target.StreamUrl = link;
            target.CenterLabel();
            int targetIdx = GetPanelIndex(target);
            if (targetIdx >= 0) streamUrls[targetIdx] = (tlpLinks.Name, targetIdx, link);

            txtLink.Text = "";
            UpdateLayoutForms(keepStreams: true, refreshUi: true);
            OpenOrUpdateLayoutForm();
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
                GenerateLinkCells(layout.rows, layout.cols);  // Hauptform: neues Grid
                UpdateLayoutForms(keepStreams: false);        // LayoutForm: komplette Neuanordnung inkl. neuer Größe
                OpenOrUpdateLayoutForm();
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
