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

        // UI Elements
        private Label lblTitle;
        private Button btnAddTab;
        private Button btnRemoveTab;
        private Button btnMinimize;
        private Button btnMaximize;
        private Button btnClose;

        public TabControl tabControlLinks;

        // Datenstruktur für Stream-URLs pro TabPage
        private Dictionary<string, List<(string TabPageID, int TlpId, string Url)>> tabStreamUrls =
            new Dictionary<string, List<(string, int, string)>>();

        // Aktuelle Auswahl pro TabPage
        private Dictionary<string, StreamPanel> selectedPanels = new Dictionary<string, StreamPanel>();
        private Dictionary<string, Panel> selectedContainers = new Dictionary<string, Panel>();

        // UI Elemente die pro TabPage erstellt werden
        private Dictionary<string, TableLayoutPanel> tabLayoutPanels = new Dictionary<string, TableLayoutPanel>();
        private Dictionary<string, TextBox> tabLinkTextBoxes = new Dictionary<string, TextBox>();
        private Dictionary<string, ComboBox> tabLayoutComboBoxes = new Dictionary<string, ComboBox>();
        private Dictionary<string, Button> tabAddLinkButtons = new Dictionary<string, Button>();
        private Dictionary<string, Button> tabOpenStreamButtons = new Dictionary<string, Button>();

        public MainForm()
        {
            InitializeComponent();
            this.MinimumSize = new Size(600, 500);
            this.Size = new Size(600, 500);
            this.TopMost = true;
            this.CenterToScreen();

            CreateDynamicUI();
        }
        private void CreateDynamicUI()
        {
            this.Controls.Clear();

            CreateLblTitle();
            CreateTabControlLinks();
            AddNewTabPage("1");
            CreateToolTips();
        }

        private void CreateToolTips()
        {
            ToolTip toolTip = new ToolTip
            {
                AutoPopDelay = 5000,
                InitialDelay = 500,
                ReshowDelay = 100,
                ShowAlways = true
            };
            // LblTitle
            toolTip.SetToolTip(btnAddTab, "Add new tab");
            toolTip.SetToolTip(btnRemoveTab, "Remove current tab");
            toolTip.SetToolTip(btnMinimize, "Minimize window");
            toolTip.SetToolTip(btnMaximize, "Maximize window");
            toolTip.SetToolTip(btnClose, "Close window");
        }

        // LblTitle
        private void CreateLblTitle()
        {
            lblTitle = new Label
            {
                Location = new Point(0, 0),
                Size = new Size(this.ClientSize.Width, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.Black,
                ForeColor = Color.White,
                Text = "WViewer",
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(10, 0, 0, 0),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10, FontStyle.Bold)
            };
            draggableControl = new DraggableControl(lblTitle);
            this.Controls.Add(lblTitle);
            CreateLblTitleButtons();
        }
        private void CreateLblTitleButtons()
        {
            int buttonWidth = 30;
            int buttonHeight = 28;
            int spacing = 0;
            int topOffset = 0;

            // + Button (Add New Tab)
            btnAddTab = new Button
            {
                Text = "+",
                Size = new Size(buttonWidth, buttonHeight),
                Location = new Point(0, topOffset),
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.White,
                Font = new Font("Segoe UI Symbol", 10, FontStyle.Regular),
                TabStop = false
            };
            btnAddTab.FlatAppearance.BorderSize = 0;
            btnAddTab.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 60, 60);
            btnAddTab.Click += (s, e) => AddNewTabPage((tabControlLinks.TabCount + 1).ToString());
            lblTitle.Controls.Add(btnAddTab);

            // - Button (Remove Tab)
            btnRemoveTab = new Button
            {
                Text = "−",
                Size = new Size(buttonWidth, buttonHeight),
                Location = new Point(0 + buttonWidth + spacing, topOffset),
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.White,
                Font = new Font("Segoe UI Symbol", 10, FontStyle.Regular),
                TabStop = false
            };
            btnRemoveTab.FlatAppearance.BorderSize = 0;
            btnRemoveTab.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 60, 60);
            btnRemoveTab.Click += (s, e) => RemoveCurrentTab();
            lblTitle.Controls.Add(btnRemoveTab);

            // Close Button
            btnClose = new Button
            {
                Text = "✕",
                Size = new Size(buttonWidth, buttonHeight),
                Location = new Point(lblTitle.Width - buttonWidth - spacing, topOffset),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.White,
                Font = new Font("Segoe UI Symbol", 10, FontStyle.Regular),
                TabStop = false
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 60, 60);
            btnClose.Click += (s, e) => this.Close();
            lblTitle.Controls.Add(btnClose);

            // Maximize Button
            btnMaximize = new Button
            {
                Text = "🗖",
                Size = new Size(buttonWidth, buttonHeight),
                Location = new Point(lblTitle.Width - (buttonWidth * 2) - spacing, topOffset),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.White,
                Font = new Font("Segoe UI Symbol", 9, FontStyle.Regular),
                TabStop = false
            };
            btnMaximize.FlatAppearance.BorderSize = 0;
            btnMaximize.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 60, 60);
            btnMaximize.Click += (s, e) =>
            {
                this.WindowState = this.WindowState == FormWindowState.Maximized
                    ? FormWindowState.Normal
                    : FormWindowState.Maximized;
            };
            lblTitle.Controls.Add(btnMaximize);

            // Minimize Button
            btnMinimize = new Button
            {
                Text = "🗕",
                Size = new Size(buttonWidth, buttonHeight),
                Location = new Point(lblTitle.Width - (buttonWidth * 3) - spacing, topOffset),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 30, 30),
                ForeColor = Color.White,
                Font = new Font("Segoe UI Symbol", 9, FontStyle.Regular),
                TabStop = false
            };
            btnMinimize.FlatAppearance.BorderSize = 0;
            btnMinimize.FlatAppearance.MouseOverBackColor = Color.FromArgb(60, 60, 60);
            btnMinimize.Click += (s, e) => this.WindowState = FormWindowState.Minimized;
            lblTitle.Controls.Add(btnMinimize);
        }

        // TabControlLinks
        private void CreateTabControlLinks()
        {
            tabControlLinks = new TabControl
            {
                Location = new Point(0, lblTitle.Bottom),
                Size = new Size(this.ClientSize.Width, this.ClientSize.Height - lblTitle.Bottom),
                //Location = new Point(0, tabButtonPanel.Bottom),
                //Size = new Size(this.ClientSize.Width, this.ClientSize.Height - tabButtonPanel.Bottom),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                ContextMenuStrip = CreateTabContextMenu()
            };

            tabControlLinks.SelectedIndexChanged += TabControlLinks_SelectedIndexChanged;
            tabControlLinks.ControlAdded += TabControlLinks_ControlAdded;
            tabControlLinks.ControlRemoved += TabControlLinks_ControlRemoved;
            this.Controls.Add(tabControlLinks);
            this.Resize += (s, e) =>
            {
                tabControlLinks.Size = new Size(this.ClientSize.Width, this.ClientSize.Height - lblTitle.Bottom);
            };
        }
        private ContextMenuStrip CreateTabContextMenu()
        {
            var menu = new ContextMenuStrip();

            var addItem = new ToolStripMenuItem("Add new Tab");
            addItem.Click += (s, e) => AddNewTabPage((tabControlLinks.TabCount + 1).ToString());
            menu.Items.Add(addItem);

            var removeItem = new ToolStripMenuItem("Remove Tab");
            removeItem.Click += (s, e) => RemoveCurrentTab();
            menu.Items.Add(removeItem);

            return menu;
        }
        // TabControl Events
        private void TabControlLinks_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (tabControlLinks.SelectedTab != null)
            {
                string tabName = tabControlLinks.SelectedTab.Text;
                UpdateBtnOpenStreamStatus(tabName);
            }
        }

        private void TabControlLinks_ControlAdded(object sender, ControlEventArgs e)
        {
            // Neue TabPage wurde hinzugefügt - kann für spätere Erweiterungen genutzt werden
            Console.WriteLine($"TabPage added: {e.Control.Text}");
        }

        private void TabControlLinks_ControlRemoved(object sender, ControlEventArgs e)
        {
            // TabPage wurde entfernt - Ressourcen aufräumen
            var tabPage = e.Control as TabPage;
            if (tabPage != null)
            {
                string tabName = tabPage.Text;
                CleanupTabPageResources(tabName);
            }
        }

        private void CleanupTabPageResources(string tabName)
        {
            tabStreamUrls.Remove(tabName);
            tabLayoutPanels.Remove(tabName);
            tabLinkTextBoxes.Remove(tabName);
            tabLayoutComboBoxes.Remove(tabName);
            tabAddLinkButtons.Remove(tabName);
            tabOpenStreamButtons.Remove(tabName);
            selectedPanels.Remove(tabName);
            selectedContainers.Remove(tabName);
        }
        private void CreateTabPageUI(TabPage tabPage)
        {
            var tabName = tabPage.Text;

            tabPage.Padding = new Padding(0);

            var containerPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0)
            };
            tabPage.Controls.Add(containerPanel);

            var tabTopPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 40,
                BackColor = Color.Gray,
                Padding = new Padding(5),
                Margin = new Padding(0)
            };
            containerPanel.Controls.Add(tabTopPanel);

            var tlpLinks = new TableLayoutPanel
            {
                Location = new Point(0, tabTopPanel.Height),
                Size = new Size(containerPanel.Width, containerPanel.Height - tabTopPanel.Height),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.DarkGray,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
                Margin = new Padding(0)
            };
            containerPanel.Controls.Add(tlpLinks);
            containerPanel.Resize += (s, e) =>
            {
                tlpLinks.Size = new Size(containerPanel.Width, containerPanel.Height - tabTopPanel.Height);
            };

            CreateTabTopPanelControls(tabName, tabTopPanel);

            tlpLinks.Click += (s, e) => PnlLinks_Click(tabName, s, e);
            tabLayoutPanels[tabName] = tlpLinks;
        }
        private void CreateTabTopPanelControls(string tabName, Panel tabTopPanel)
        {
            int xPos = 10;

            // Link TextBox
            var txtLink = new TextBox
            {
                //Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Size = new Size(200, 25),
                Location = new Point(xPos, 7),
                Text = "Enter stream URL...",
                BackColor = Color.White
            };
            txtLink.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                    AddOrRenameLink(tabName);
            };
            DragDropHelper.EnableTextDragDrop(txtLink, text => txtLink.Text = text);
            tabTopPanel.Controls.Add(txtLink);
            tabLinkTextBoxes[tabName] = txtLink;
            xPos += txtLink.Width + 10;

            // Add/Edit Button
            var btnAddEdit = new Button
            {
                //Anchor = AnchorStyles.Right,
                Text = "Add/Edit",
                Size = new Size(80, 25),
                Location = new Point(xPos, 7),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.LightGray
            };
            btnAddEdit.Click += (s, e) => AddOrRenameLink(tabName);
            tabTopPanel.Controls.Add(btnAddEdit);
            tabAddLinkButtons[tabName] = btnAddEdit;
            xPos += btnAddEdit.Width + 10;

            // Layout ComboBox
            var cmbLayout = new ComboBox
            {
                //Anchor = AnchorStyles.Right,
                Size = new Size(80, 25),
                Location = new Point(xPos, 7),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.White
            };
            cmbLayout.Items.AddRange(new string[]
            {
                "1x1", "1x2", "2x1", "2x2", "2x3", "3x2",
                "3x3", "1x3", "3x1", "4x1", "1x4", "4x2",
                "2x4", "4x3", "3x4", "4x4"
            });
            cmbLayout.SelectedIndex = 0;
            cmbLayout.SelectedIndexChanged += (s, e) => CmbLayout_SelectedIndexChanged(tabName);
            tabTopPanel.Controls.Add(cmbLayout);
            tabLayoutComboBoxes[tabName] = cmbLayout;
            xPos += cmbLayout.Width + 10;

            // Open Stream Button
            var btnOpenStream = new Button
            {
                //Anchor = AnchorStyles.Right,
                Text = "Open Stream",
                Size = new Size(100, 25),
                Location = new Point(xPos, 7),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.LightGray
            };
            btnOpenStream.Click += (s, e) => OpenOrUpdateLayoutForm(tabName);
            tabTopPanel.Controls.Add(btnOpenStream);
            tabOpenStreamButtons[tabName] = btnOpenStream;
        }
        
        private void AddNewTabPage(string tabName)
        {
            if (tabControlLinks.TabCount >= 14)
            {
                MessageBox.Show("Maximum of 14 tabs reached.\nPlease remove another tab first.",
                               "Maximum Number of Tabs",
                               MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var tabPage = new TabPage(tabName);
            tabControlLinks.TabPages.Add(tabPage);

            CreateTabPageUI(tabPage);
            tabStreamUrls[tabName] = new List<(string, int, string)>();

            GenerateLinkCells(tabName, 1, 1);
            tabControlLinks.SelectedTab = tabPage;

            UpdateBtnOpenStreamStatus(tabName);
        }
        
        private void RemoveCurrentTab()
        {
            if (tabControlLinks.SelectedTab != null && tabControlLinks.TabCount > 1)
            {
                var tabToRemove = tabControlLinks.SelectedTab;
                string tabName = tabToRemove.Text;
                int selectedIndex = tabControlLinks.SelectedIndex;

                // Ressourcen aufräumen
                CleanupTabPageResources(tabName);

                // Remove Tab
                tabControlLinks.TabPages.Remove(tabToRemove);
                RenumberTabs();

                if (tabControlLinks.TabCount > 0)
                {
                    int newSelectedIndex = (selectedIndex == 0) ? 0 : selectedIndex - 1;
                    tabControlLinks.SelectedIndex = newSelectedIndex;
                }
            }
            else if (tabControlLinks.TabCount == 1)
            {
                MessageBox.Show("At least one tab must be present.", "Information",
                               MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void RenumberTabs()
        {
            // Rename All Tabs beginning from 1
            for (int i = 0; i < tabControlLinks.TabCount; i++)
            {
                string newName = (i + 1).ToString();
                string oldName = tabControlLinks.TabPages[i].Text;

                if (oldName != newName)
                {
                    // Rename Data
                    if (tabStreamUrls.ContainsKey(oldName))
                    {
                        var data = tabStreamUrls[oldName];
                        tabStreamUrls.Remove(oldName);
                        tabStreamUrls[newName] = data;
                    }
                    // Rename UI
                    tabControlLinks.TabPages[i].Text = newName;

                    // Rename LayoutForm if exists
                    var layoutForm = Application.OpenForms.OfType<LayoutForm>()
                        .FirstOrDefault(f => f.Tag?.ToString() == oldName);
                    if (layoutForm != null)
                    {
                        layoutForm.Tag = newName;
                        layoutForm.Text = $"Layout - Tab {newName}";
                    }
                }
            }
        }

        private void GenerateLinkCells(string tabName, int rows, int cols)
        {
            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return;

            // Save old URLs from DATA STRUCTURE, not from UI
            var previousUrls = tabStreamUrls.ContainsKey(tabName)
                ? tabStreamUrls[tabName].Select(x => x.Url).ToList()
                : new List<string>();

            tlpLinks.Controls.Clear();
            DeselectPanel(tabName);

            tlpLinks.RowStyles.Clear();
            tlpLinks.ColumnStyles.Clear();
            tlpLinks.RowCount = rows;
            tlpLinks.ColumnCount = cols;

            for (int r = 0; r < rows; r++)
                tlpLinks.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                tlpLinks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            if (!tabStreamUrls.ContainsKey(tabName))
                tabStreamUrls[tabName] = new List<(string, int, string)>();

            var streamUrls = tabStreamUrls[tabName];
            int totalCells = rows * cols;

            // Datenstruktur korrekt aufbauen
            streamUrls.Clear();
            for (int i = 0; i < totalCells; i++)
            {
                string url = i < previousUrls.Count ? previousUrls[i] : "";
                streamUrls.Add((tabName, i, url));
            }

            // UI erstellen basierend auf der Datenstruktur
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    var container = new Panel
                    {
                        Dock = DockStyle.Fill,
                        Margin = new Padding(2),
                        Padding = new Padding(3),
                        BackColor = Color.Black
                    };

                    var sp = new StreamPanel
                    {
                        StreamUrl = streamUrls[idx].Url, // Aus Datenstruktur
                        Tag = tabName
                    };

                    sp.LinkClicked += (s, url) => StreamPanel_LinkClicked(tabName, s, url);
                    sp.Deselected += (s, e) => StreamPanel_Deselected(tabName, s, e);
                    sp.UrlChanged += (s, newUrl) =>
                    {
                        int panelIndex = GetPanelIndex(tabName, sp);
                        if (panelIndex >= 0)
                            streamUrls[panelIndex] = (tabName, panelIndex, newUrl);

                        UpdateLayoutForms(tabName, keepStreams: true, refreshUi: true);
                        OpenOrUpdateLayoutForm(tabName);
                    };

                    container.Controls.Add(sp);
                    tlpLinks.Controls.Add(container, c, r);
                }
            }
        }
        private int GetPanelIndex(string tabName, StreamPanel panel)
        {
            if (panel == null) return -1;
            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return -1;

            var container = panel.Parent as Panel;
            if (container == null) return -1;

            var pos = tlpLinks.GetPositionFromControl(container);
            if (tlpLinks.ColumnCount <= 0) return -1;

            return pos.Row * tlpLinks.ColumnCount + pos.Column;
        }

        private void SelectPanel(string tabName, StreamPanel panel)
        {
            selectedPanels[tabName] = panel;
            selectedContainers[tabName] = GetContainerFromStreamPanel(tabName, panel);
            selectedContainers[tabName].BackColor = Color.Green;

            if (tabLinkTextBoxes.ContainsKey(tabName))
            {
                tabLinkTextBoxes[tabName].Text = panel.StreamUrl ?? "";
                tabLinkTextBoxes[tabName].SelectAll();
                tabLinkTextBoxes[tabName].Focus();
            }
        }

        private void DeselectPanel(string tabName)
        {
            if (selectedContainers.ContainsKey(tabName) && selectedContainers[tabName] != null)
                selectedContainers[tabName].BackColor = Color.Black;

            if (selectedPanels.ContainsKey(tabName))
                selectedPanels[tabName] = null;
            if (selectedContainers.ContainsKey(tabName))
                selectedContainers[tabName] = null;

            if (tabLinkTextBoxes.ContainsKey(tabName))
                tabLinkTextBoxes[tabName].Text = "";
        }

        private StreamPanel GetStreamPanelFromContainer(Panel container) =>
            container?.Controls.OfType<StreamPanel>().FirstOrDefault();

        private Panel GetContainerFromStreamPanel(string tabName, StreamPanel panel)
        {
            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return null;

            return tlpLinks.Controls
                .OfType<Panel>()
                .FirstOrDefault(p => p.Controls.OfType<StreamPanel>().Contains(panel));
        }

        private void StreamPanel_LinkClicked(string tabName, object sender, string url)
        {
            var panel = sender as StreamPanel;
            if (panel == null) return;

            var container = GetContainerFromStreamPanel(tabName, panel);

            if (!selectedContainers.ContainsKey(tabName) || selectedContainers[tabName] == null)
            {
                SelectPanel(tabName, panel);
                return;
            }

            if (selectedContainers[tabName] == container)
            {
                DeselectPanel(tabName);
                return;
            }

            // Panels tauschen
            var otherPanel = container.Controls.OfType<StreamPanel>().FirstOrDefault();
            if (otherPanel != null && selectedPanels.ContainsKey(tabName) && selectedPanels[tabName] != null)
            {
                int id1 = GetPanelIndex(tabName, selectedPanels[tabName]);
                int id2 = GetPanelIndex(tabName, otherPanel);

                Console.WriteLine($"=== Tausch gestartet ===");
                Console.WriteLine($"MainForm: Tausche Positionen {id1} <-> {id2}");

                // 1. ZUERST: URLs in der Datenstruktur tauschen
                SwapStreamUrls(tabName, id1, id2);

                // 2. DANN: UI-Positionen in MainForm tauschen
                var pos1 = tabLayoutPanels[tabName].GetPositionFromControl(GetContainerFromStreamPanel(tabName, selectedPanels[tabName]));
                var pos2 = tabLayoutPanels[tabName].GetPositionFromControl(GetContainerFromStreamPanel(tabName, otherPanel));

                tabLayoutPanels[tabName].SetCellPosition(GetContainerFromStreamPanel(tabName, selectedPanels[tabName]),
                    new TableLayoutPanelCellPosition(pos2.Column, pos2.Row));
                tabLayoutPanels[tabName].SetCellPosition(GetContainerFromStreamPanel(tabName, otherPanel),
                    new TableLayoutPanelCellPosition(pos1.Column, pos1.Row));

                // 3. Labels aktualisieren
                selectedPanels[tabName].CenterLabel();
                otherPanel.CenterLabel();

                // 4. NUR: In LayoutForm die physischen Positionen tauschen
                // KEIN UpdateLayoutForms Aufruf mehr - die URLs bleiben an ihren Positionen!
                foreach (var layout in Application.OpenForms.OfType<LayoutForm>().Where(f => f.Tag?.ToString() == tabName))
                {
                    Console.WriteLine($"MainForm: Sende SwapPanels({id1}, {id2}) an LayoutForm");
                    layout.SwapPanels(id1, id2);
                }

                Console.WriteLine($"=== Tausch abgeschlossen ===\n");
            }

            // OpenOrUpdateLayoutForm nur aufrufen, wenn keine LayoutForm existiert
            var existingLayoutForm = Application.OpenForms.OfType<LayoutForm>().FirstOrDefault(f => f.Tag?.ToString() == tabName);
            if (existingLayoutForm == null)
            {
                OpenOrUpdateLayoutForm(tabName);
            }

            DeselectPanel(tabName);
        }
        private void StreamPanel_Deselected(string tabName, object sender, EventArgs e)
        {
            DeselectPanel(tabName);

            // Stattdessen nur OpenOrUpdateLayoutForm wenn nötig
            var existingLayoutForm = Application.OpenForms.OfType<LayoutForm>().FirstOrDefault(f => f.Tag?.ToString() == tabName);
            if (existingLayoutForm == null)
            {
                OpenOrUpdateLayoutForm(tabName);
            }
        }

        private void AddOrRenameLink(string tabName)
        {
            if (!tabLinkTextBoxes.ContainsKey(tabName)) return;

            string link = tabLinkTextBoxes[tabName].Text.Trim();
            if (string.IsNullOrEmpty(link)) return;

            if (selectedPanels.ContainsKey(tabName) && selectedPanels[tabName] != null)
            {
                selectedPanels[tabName].StreamUrl = link;
                selectedPanels[tabName].CenterLabel();

                int idx = GetPanelIndex(tabName, selectedPanels[tabName]);
                if (idx >= 0 && tabStreamUrls.ContainsKey(tabName))
                    tabStreamUrls[tabName][idx] = (tabName, idx, link);

                DeselectPanel(tabName);
                UpdateLayoutForms(tabName, keepStreams: true, refreshUi: true);
                OpenOrUpdateLayoutForm(tabName);
                return;
            }

            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return;

            var target = tlpLinks.Controls
                .OfType<Panel>()
                .Select(p => p.Controls.OfType<StreamPanel>().FirstOrDefault())
                .FirstOrDefault(sp => string.IsNullOrEmpty(sp?.StreamUrl));

            if (target == null) return;

            target.StreamUrl = link;
            target.CenterLabel();
            int targetIdx = GetPanelIndex(tabName, target);
            if (targetIdx >= 0 && tabStreamUrls.ContainsKey(tabName))
                tabStreamUrls[tabName][targetIdx] = (tabName, targetIdx, link);

            tabLinkTextBoxes[tabName].Text = "";
            UpdateLayoutForms(tabName, keepStreams: true, refreshUi: true);
            OpenOrUpdateLayoutForm(tabName);
        }

        private void CmbLayout_SelectedIndexChanged(string tabName)
        {
            if (!tabLayoutComboBoxes.ContainsKey(tabName)) return;

            var layouts = new Dictionary<string, (int rows, int cols)>
            {
                { "1x1", (1, 1) }, { "1x2", (1, 2) }, { "2x1", (2, 1) }, { "2x2", (2, 2) },
                { "2x3", (2, 3) }, { "3x2", (3, 2) }, { "3x3", (3, 3) }, { "1x3", (1, 3) },
                { "3x1", (3, 1) }, { "4x1", (4, 1) }, { "1x4", (1, 4) }, { "4x2", (4, 2) },
                { "2x4", (2, 4) }, { "4x3", (4, 3) }, { "3x4", (3, 4) }, { "4x4", (4, 4) }
            };

            var cmb = tabLayoutComboBoxes[tabName];
            if (cmb.SelectedItem != null && layouts.TryGetValue(cmb.SelectedItem.ToString(), out var layout))
            {
                GenerateLinkCells(tabName, layout.rows, layout.cols);
                UpdateLayoutForms(tabName, keepStreams: false);
                OpenOrUpdateLayoutForm(tabName);
            }
        }

        private void PnlLinks_Click(string tabName, object sender, EventArgs e)
        {
            var panel = sender as StreamPanel;
            if (panel == null) return;

            if (tabLinkTextBoxes.ContainsKey(tabName))
                tabLinkTextBoxes[tabName].Text = panel.StreamUrl ?? "";

            SelectPanel(tabName, panel);
        }

        private void SwapStreamUrls(string tabName, int id1, int id2)
        {
            if (!tabStreamUrls.ContainsKey(tabName))
            {
                Console.WriteLine($"FEHLER: tabStreamUrls enthält keinen Eintrag für {tabName}");
                return;
            }

            var streamUrls = tabStreamUrls[tabName];

            if (id1 < 0 || id2 < 0 || id1 >= streamUrls.Count || id2 >= streamUrls.Count)
            {
                Console.WriteLine($"FEHLER: Ungültige Indizes: {id1}, {id2} (Anzahl: {streamUrls.Count})");
                return;
            }

            // URLs tauschen - auch leere URLs werden korrekt behandelt
            var temp = streamUrls[id1];
            streamUrls[id1] = streamUrls[id2];
            streamUrls[id2] = temp;

            Console.WriteLine($"URLs getauscht: [{id1}] '{temp.Url}' <-> [{id2}] '{streamUrls[id1].Url}'");
        }

        // LayoutForm Management
        private void UpdateLayoutForms(string tabName, bool keepStreams = true, bool refreshUi = true, bool updateUrlsOnly = false)
        {
            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return;

            int rows = tlpLinks.RowCount;
            int cols = tlpLinks.ColumnCount;

            // AKTUELLE Daten aus der tabStreamUrls Struktur holen
            List<StreamCell> cells = new List<StreamCell>();

            if (tabStreamUrls.ContainsKey(tabName))
            {
                cells = tabStreamUrls[tabName]
                    .Select(streamUrl => new StreamCell
                    {
                        Url = StreamHelper.ConvertToEmbedUrl(streamUrl.Url ?? ""),
                        IsValid = !string.IsNullOrEmpty(streamUrl.Url)
                    }).ToList();
            }

            foreach (var layoutForm in Application.OpenForms.OfType<LayoutForm>())
            {
                if (layoutForm.Tag?.ToString() == tabName)
                {
                    // Immer die aktuellen Zellen übergeben
                    layoutForm.UpdateCurrentCells(cells);

                    if (updateUrlsOnly)
                    {
                        // NUR URLs aktualisieren, keine Positionsänderung
                        layoutForm.UpdatePanelUrls(cells);
                    }
                    else if (!keepStreams)
                    {
                        layoutForm.UpdateLayout(rows, cols, cells);
                    }
                    else if (refreshUi)
                    {
                        layoutForm.RefreshPanels(cells);
                    }
                    else
                    {
                        layoutForm.UpdatePanelUrls(cells);
                    }
                }
            }
        }
        private void OpenOrUpdateLayoutForm(string tabName)
        {
            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return;

            int rows = tlpLinks.RowCount;
            int cols = tlpLinks.ColumnCount;

            // AKTUELLE Daten aus der Datenstruktur verwenden
            List<StreamCell> cells = new List<StreamCell>();

            if (tabStreamUrls.ContainsKey(tabName))
            {
                cells = tabStreamUrls[tabName]
                    .Select(streamUrl => new StreamCell
                    {
                        Url = StreamHelper.ConvertToEmbedUrl(streamUrl.Url ?? ""),
                        IsValid = !string.IsNullOrEmpty(streamUrl.Url)
                    }).ToList();
            }

            // Prüfen ob überhaupt Streams vorhanden sind
            if (!cells.Any(c => !string.IsNullOrEmpty(c.Url)))
            {
                // Keine Links vorhanden - LayoutForm schließen falls offen
                var existingForm = Application.OpenForms.OfType<LayoutForm>().FirstOrDefault(f => f.Tag?.ToString() == tabName);
                existingForm?.Close();
                this.BringToFront();
                return;
            }

            var layoutForm = Application.OpenForms.OfType<LayoutForm>().FirstOrDefault(f => f.Tag?.ToString() == tabName);

            if (layoutForm == null)
            {
                layoutForm = new LayoutForm(tabName, rows, cols, cells) { Tag = tabName };
                layoutForm.FormClosed += (s, e) => UpdateBtnOpenStreamStatus(tabName);
                layoutForm.Show();
            }
            else
            {
                layoutForm.RefreshPanels(cells);
            }
            UpdateBtnOpenStreamStatus(tabName);
            this.BringToFront();
        }
        private void UpdateBtnOpenStreamStatus(string tabName)
        {
            if (!tabOpenStreamButtons.ContainsKey(tabName)) return;

            bool layoutFormOpen = Application.OpenForms.OfType<LayoutForm>()
                                      .Any(f => f.Tag?.ToString() == tabName);

            tabOpenStreamButtons[tabName].Enabled = !layoutFormOpen;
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