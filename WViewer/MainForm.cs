using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Helpers;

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

        // Datastructure --------------------------------------------------------------------------------------------------------
        private Dictionary<string, TabInfo> tabData = new Dictionary<string, TabInfo>();

        private Dictionary<string, StreamPanel> selectedPanels = new Dictionary<string, StreamPanel>();
        private Dictionary<string, Panel> selectedContainers = new Dictionary<string, Panel>();

        private Dictionary<string, TableLayoutPanel> tabLayoutPanels = new Dictionary<string, TableLayoutPanel>();
        private Dictionary<string, TextBox> tabLinkTextBoxes = new Dictionary<string, TextBox>();
        private Dictionary<string, ComboBox> tabLayoutComboBoxes = new Dictionary<string, ComboBox>();
        private Dictionary<string, Button> tabAddLinkButtons = new Dictionary<string, Button>();
        private Dictionary<string, Button> tabOpenStreamButtons = new Dictionary<string, Button>();

        // Data Classes ---------------------------------------------------------------------------------------------------------

        // Represents tab information (URLs, layout configuration)
        public class TabInfo
        {
            public List<string> StreamUrls { get; set; } = new List<string>();
            public int Rows { get; set; } = 1;
            public int Columns { get; set; } = 1;
            public string Layout { get; set; } = "1x1";
        }
        // Represents a single stream cell with URL and validation
        public class StreamCell
        {
            public string Url { get; set; } = "";
            public bool IsEmpty => string.IsNullOrWhiteSpace(Url);
            public bool IsValid { get; set; } = true;
        }

        // Constructor ----------------------------------------------------------------------------------------------------------------
        public MainForm()
        {
            InitializeComponent();
            this.MinimumSize = new Size(600, 500);
            this.Size = new Size(600, 500);
            this.TopMost = true;
            this.CenterToScreen();

            CreateDynamicUI();
        }
        // UI Creation Methods ---------------------------------------------------------------------------------------------------------
        
        // Creates the main dynamic UI of the form
        private void CreateDynamicUI()
        {
            this.Controls.Clear();

            CreateLblTitle();
            CreateTabControlLinks();
            AddNewTabPage("1");
            CreateToolTips();
        }
        // Creates tooltips for UI elements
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
        // Creates the title label with drag functionality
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
        // Creates buttons in the title bar (add, remove, minimize, maximize, close)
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
        // Creates the tab control for managing multiple tabs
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
        // Creates context menu for tab control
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
        // Creates UI elements for a single tab page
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

            // VEREINFACHT: Direktes MouseDown Event für bessere Reaktionszeit
            tlpLinks.MouseDown += (s, e) =>
            {
                var control = tlpLinks.GetChildAtPoint(e.Location);
                if (control is Panel container)
                {
                    var streamPanel = container.Controls.OfType<StreamPanel>().FirstOrDefault();
                    if (streamPanel != null)
                    {
                        PnlLinks_Click(tabName, streamPanel, e);
                    }
                }
            };

            tabLayoutPanels[tabName] = tlpLinks;

            // Auswahl-Dictionaries für diesen Tab initialisieren
            selectedPanels[tabName] = null;
            selectedContainers[tabName] = null;
        }
        // Creates top panel controls for a tab (textbox, buttons, combobox)
        private void CreateTabTopPanelControls(string tabName, Panel tabTopPanel)
        {
            int xPos = 10;

            // Link TextBox
            var txtLink = new TextBox
            {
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
                Text = "Open Stream",
                Size = new Size(100, 25),
                Location = new Point(xPos, 7),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.LightGray
            };
            btnOpenStream.Click += (s, e) =>
            {
                SaveAndSyncTabData(tabName);
                OpenOrUpdateLayoutForm(tabName);
            }; tabTopPanel.Controls.Add(btnOpenStream);
            tabOpenStreamButtons[tabName] = btnOpenStream;
        }

        // Tab Management Methods -----------------------------------------------------------------------------------------------------

        // Adds a new tab page with initial configuration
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

            // Tab-Daten initialisieren
            tabData[tabName] = new TabInfo
            {
                StreamUrls = new List<string>(),
                Rows = 1,
                Columns = 1,
                Layout = "1x1"
            };

            // ComboBox auf Standard-Layout setzen
            if (tabLayoutComboBoxes.ContainsKey(tabName))
            {
                tabLayoutComboBoxes[tabName].SelectedItem = "1x1";
            }

            GenerateLinkCells(tabName, 1, 1);
            tabControlLinks.SelectedTab = tabPage;

            UpdateBtnOpenStreamStatus(tabName);
        }
        // Removes the currently selected tab
        private void RemoveCurrentTab()
        {
            if (tabControlLinks.SelectedTab != null && tabControlLinks.TabCount > 1)
            {
                var tabToRemove = tabControlLinks.SelectedTab;
                string tabName = tabToRemove.Text;
                int selectedIndex = tabControlLinks.SelectedIndex;

                Console.WriteLine($"=== Removing tab: {tabName} ===");

                // Clean up resources (schließt LayoutForm und entfernt Daten)
                CleanupTabPageResources(tabName);

                // Remove Tab - dies löst TabControlLinks_ControlRemoved aus
                tabControlLinks.TabPages.Remove(tabToRemove);
                RenumberTabs();

                if (tabControlLinks.TabCount > 0)
                {
                    int newSelectedIndex = (selectedIndex == 0) ? 0 : selectedIndex - 1;
                    tabControlLinks.SelectedIndex = newSelectedIndex;
                }

                Console.WriteLine($"=== Tab {tabName} removed successfully ===\n");
            }
            else if (tabControlLinks.TabCount == 1)
            {
                MessageBox.Show("At least one tab must be present.", "Information",
                               MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        // Renumbers all tabs sequentially starting from 1
        private void RenumberTabs()
        {
            // Rename All Tabs beginning from 1
            for (int i = 0; i < tabControlLinks.TabCount; i++)
            {
                string newName = (i + 1).ToString();
                string oldName = tabControlLinks.TabPages[i].Text;

                if (oldName != newName)
                {
                    // Rename Data - KORREKTUR: tabData verwenden statt tabStreamUrls
                    if (tabData.ContainsKey(oldName))
                    {
                        var data = tabData[oldName];
                        tabData.Remove(oldName);
                        tabData[newName] = data;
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
        // Cleans up resources when a tab is removed
        private void CleanupTabPageResources(string tabName)
        {
            Console.WriteLine($"Cleaning up resources for tab: {tabName}");

            // Close associated LayoutForm
            var layoutForms = Application.OpenForms.OfType<LayoutForm>()
                .Where(f => f.Tag?.ToString() == tabName)
                .ToList();

            foreach (var layoutForm in layoutForms)
            {
                Console.WriteLine($"  Closing LayoutForm for tab: {tabName}");
                layoutForm.Close();
            }

            // Remove data structures
            tabData.Remove(tabName);
            tabLayoutPanels.Remove(tabName);
            tabLinkTextBoxes.Remove(tabName);
            tabLayoutComboBoxes.Remove(tabName);
            tabAddLinkButtons.Remove(tabName);
            tabOpenStreamButtons.Remove(tabName);
            selectedPanels.Remove(tabName);
            selectedContainers.Remove(tabName);

            Console.WriteLine($"  Cleaned up data structures for tab: {tabName}");
        }

        // Grid/Layout Methods ----------------------------------------------------------------------------------------------------------

        // Generates the grid of stream panels based on rows and columns
        private void GenerateLinkCells(string tabName, int rows, int cols)
        {
            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return;

            tlpLinks.Controls.Clear();
            DeselectPanel(tabName);

            // TableLayout konfigurieren
            tlpLinks.RowStyles.Clear();
            tlpLinks.ColumnStyles.Clear();
            tlpLinks.RowCount = rows;
            tlpLinks.ColumnCount = cols;

            for (int r = 0; r < rows; r++)
                tlpLinks.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                tlpLinks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            // Sicherstellen, dass Datenstruktur existiert
            if (!tabData.ContainsKey(tabName))
                tabData[tabName] = new TabInfo();

            var tabInfo = tabData[tabName];

            // Daten auf Grid-Größe anpassen
            int totalCells = rows * cols;
            while (tabInfo.StreamUrls.Count < totalCells)
                tabInfo.StreamUrls.Add("");
            while (tabInfo.StreamUrls.Count > totalCells)
                tabInfo.StreamUrls.RemoveAt(tabInfo.StreamUrls.Count - 1);

            Console.WriteLine($"GenerateLinkCells: Tab '{tabName}', Layout {rows}x{cols}, {totalCells} Zellen");

            // UI erstellen - WICHTIG: Reihenfolge muss mit TableLayoutPanel übereinstimmen
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int index = r * cols + c; // Korrekte Index-Berechnung
                    string url = tabInfo.StreamUrls[index];

                    Console.WriteLine($"  Erstelle Container - Zeile {r}, Spalte {c} -> Index {index}, URL: '{url}'");

                    var container = CreateStreamContainer(tabName, url, index);
                    tlpLinks.Controls.Add(container, c, r); // WICHTIG: c, r Reihenfolge
                }
            }

            // Daten speichern und synchronisieren
            SaveAndSyncTabData(tabName);
        }
        // Creates a container panel with a StreamPanel for a single cell
        private Panel CreateStreamContainer(string tabName, string url, int index)
        {
            var container = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(2),
                Padding = new Padding(3),
                BackColor = Color.Black
            };

            var streamPanel = new StreamPanel
            {
                StreamUrl = url,
                Tag = tabName
            };

            // Event-Handler - KORREKTUR: Richtige Parameter übergeben
            streamPanel.LinkClicked += (s, panelUrl) => StreamPanel_LinkClicked(tabName, s, panelUrl);
            streamPanel.Deselected += (s, e) => StreamPanel_Deselected(tabName, s, e);
            streamPanel.UrlChanged += (s, newUrl) =>
            {
                try
                {
                    Console.WriteLine($"=== UrlChanged Event (Drag & Drop) ===");
                    Console.WriteLine($"  Tab: {tabName}");
                    Console.WriteLine($"  Neue URL: '{newUrl}'");

                    // IMMER den aktuellen Index berechnen
                    var currentPanel = s as StreamPanel;
                    int currentIndex = GetPanelIndex(tabName, currentPanel);

                    Console.WriteLine($"  Aktueller Index: {currentIndex}");

                    if (currentIndex >= 0 && tabData.ContainsKey(tabName))
                    {
                        // Sicherstellen, dass tabData die richtige Größe hat
                        var tabInfo = tabData[tabName];
                        int totalCells = tabLayoutPanels[tabName].RowCount * tabLayoutPanels[tabName].ColumnCount;

                        // Falls nötig, tabData anpassen
                        while (tabInfo.StreamUrls.Count < totalCells)
                            tabInfo.StreamUrls.Add("");

                        if (currentIndex < tabInfo.StreamUrls.Count)
                        {
                            string oldUrl = tabInfo.StreamUrls[currentIndex];
                            tabInfo.StreamUrls[currentIndex] = newUrl;

                            Console.WriteLine($"  URL in tabData aktualisiert: [{currentIndex}] '{oldUrl}' -> '{newUrl}'");

                            // SOFORT synchronisieren
                            SaveAndSyncTabData(tabName);

                            // LayoutForm SOFORT aktualisieren
                            OpenOrUpdateLayoutForm(tabName);

                            Console.WriteLine($"  Synchronisation abgeschlossen");
                        }
                        else
                        {
                            Console.WriteLine($"  FEHLER: Index {currentIndex} außerhalb des Bereichs (0-{tabInfo.StreamUrls.Count - 1})");
                        }
                    }
                    else
                    {
                        Console.WriteLine($"  FEHLER: Ungültiger Index {currentIndex} oder Tab nicht gefunden");
                    }

                    Console.WriteLine($"=== UrlChanged Ende ===\n");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"FEHLER in UrlChanged: {ex.Message}");
                }
            };

            container.Controls.Add(streamPanel);
            return container;
        }
        // Handles layout combobox selection changes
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
                // Tab-Daten aktualisieren
                if (tabData.ContainsKey(tabName))
                {
                    tabData[tabName].Rows = layout.rows;
                    tabData[tabName].Columns = layout.cols;
                    tabData[tabName].Layout = cmb.SelectedItem.ToString();
                }

                GenerateLinkCells(tabName, layout.rows, layout.cols);

                // LayoutForm komplett neu erstellen mit neuem Layout
                UpdateLayoutFormWithNewLayout(tabName, layout.rows, layout.cols);
            }
        }
        // Updates layout form with new grid dimensions
        private void UpdateLayoutFormWithNewLayout(string tabName, int rows, int cols)
        {
            var existingForm = Application.OpenForms.OfType<LayoutForm>()
                .FirstOrDefault(f => f.Tag?.ToString() == tabName);

            if (existingForm != null)
            {
                // Bestehende LayoutForm mit neuem Layout aktualisieren
                var cells = GetStreamCellsForTab(tabName);
                existingForm.UpdateLayout(rows, cols, cells);
            }
            else
            {
                // Neue LayoutForm könnte geöffnet werden, falls Streams vorhanden
                OpenOrUpdateLayoutForm(tabName);
            }
        }

        // Selection Management Methods -----------------------------------------------------------------------------------------------

        // Selects a stream panel and highlights it
        private void SelectPanel(string tabName, StreamPanel panel)
        {
            // Alte Auswahl entfernen
            if (selectedContainers.ContainsKey(tabName) && selectedContainers[tabName] != null)
            {
                selectedContainers[tabName].BackColor = Color.Black;
                selectedContainers[tabName].Padding = new Padding(3);
            }

            // Neue Auswahl setzen
            selectedPanels[tabName] = panel;
            selectedContainers[tabName] = GetContainerFromStreamPanel(tabName, panel);

            if (selectedContainers[tabName] != null)
            {
                selectedContainers[tabName].BackColor = Color.Green;
                selectedContainers[tabName].Padding = new Padding(1); // Dünnerer Rand für bessere Sichtbarkeit
            }

            if (tabLinkTextBoxes.ContainsKey(tabName))
            {
                tabLinkTextBoxes[tabName].Text = panel.StreamUrl ?? "";
                tabLinkTextBoxes[tabName].SelectAll();
                tabLinkTextBoxes[tabName].Focus();
            }
            int panelIndex = GetPanelIndex(tabName, panel);
            Console.WriteLine($"SelectPanel: Tab '{tabName}', Panel Index: {panelIndex}, URL: '{panel.StreamUrl}'");

            // Alle URLs im TLP ausgeben für Debugging
            if (tabData.ContainsKey(tabName))
            {
                var tabInfo = tabData[tabName];
                Console.WriteLine($"  Alle URLs im TLP ({tabInfo.StreamUrls.Count}):");
                for (int i = 0; i < tabInfo.StreamUrls.Count; i++)
                {
                    Console.WriteLine($"    [{i}] '{tabInfo.StreamUrls[i]}'");
                }
            }
        }
        // Deselects the currently selected panel
        private void DeselectPanel(string tabName)
        {
            if (selectedContainers.ContainsKey(tabName) && selectedContainers[tabName] != null)
            {
                selectedContainers[tabName].BackColor = Color.Black;
                selectedContainers[tabName].Padding = new Padding(3);
            }

            if (selectedPanels.ContainsKey(tabName))
                selectedPanels[tabName] = null;
            if (selectedContainers.ContainsKey(tabName))
                selectedContainers[tabName] = null;

            if (tabLinkTextBoxes.ContainsKey(tabName))
                tabLinkTextBoxes[tabName].Text = "";
        }

        // Gets the StreamPanel from its container panel
        private StreamPanel GetStreamPanelFromContainer(Panel container)
        {
            return container?.Controls.OfType<StreamPanel>().FirstOrDefault();
        }

        // Gets the container panel for a StreamPanel
        private Panel GetContainerFromStreamPanel(string tabName, StreamPanel panel)
        {
            if (panel == null) return null;

            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return null;

            return tlpLinks.Controls
                .OfType<Panel>()
                .FirstOrDefault(p => p.Controls.OfType<StreamPanel>().Contains(panel));
        }
        // Calculates the index of a panel in the grid
        private int GetPanelIndex(string tabName, StreamPanel panel)
        {
            if (panel == null)
            {
                Console.WriteLine("GetPanelIndex: Panel ist null");
                return -1;
            }

            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null)
            {
                Console.WriteLine($"GetPanelIndex: TLP für Tab '{tabName}' nicht gefunden");
                return -1;
            }

            var container = panel.Parent as Panel;
            if (container == null)
            {
                Console.WriteLine("GetPanelIndex: Container des Panels nicht gefunden");
                return -1;
            }

            try
            {
                var position = tlpLinks.GetPositionFromControl(container);
                int calculatedIndex = position.Row * tlpLinks.ColumnCount + position.Column;

                Console.WriteLine($"GetPanelIndex: Position ({position.Column},{position.Row}) -> Index {calculatedIndex}");

                // Validierung
                int totalCells = tlpLinks.RowCount * tlpLinks.ColumnCount;
                if (calculatedIndex < 0 || calculatedIndex >= totalCells)
                {
                    Console.WriteLine($"GetPanelIndex: WARUNG - Index {calculatedIndex} außerhalb des gültigen Bereichs (0-{totalCells - 1})");
                    return -1;
                }

                return calculatedIndex;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"GetPanelIndex: Fehler - {ex.Message}");
                return -1;
            }
        }

        // Stream URL Management Methods -------------------------------------------------------------------------------------------

        // Adds or renames a link in the selected or first empty panel
        private void AddOrRenameLink(string tabName)
        {
            if (!tabLinkTextBoxes.ContainsKey(tabName)) return;

            string link = tabLinkTextBoxes[tabName].Text.Trim();
            if (string.IsNullOrEmpty(link)) return;

            if (selectedPanels.ContainsKey(tabName) && selectedPanels[tabName] != null)
            {
                // Ausgewähltes Panel aktualisieren
                selectedPanels[tabName].StreamUrl = link;
                DeselectPanel(tabName);
            }
            else
            {
                // Erstes leeres Panel finden und aktualisieren
                var emptyPanel = FindFirstEmptyStreamPanel(tabName);
                if (emptyPanel != null)
                {
                    emptyPanel.StreamUrl = link;
                    tabLinkTextBoxes[tabName].Text = "";
                }
            }

            // Daten speichern und SYNCHRONISIEREN ERZWINGEN
            SaveAndSyncTabData(tabName);

            // LayoutForm SOFORT aktualisieren
            OpenOrUpdateLayoutForm(tabName);
        }
        // Finds the first empty stream panel in the grid
        private StreamPanel FindFirstEmptyStreamPanel(string tabName)
        {
            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return null;

            return tlpLinks.Controls
                .OfType<Panel>()
                .Select(p => p.Controls.OfType<StreamPanel>().FirstOrDefault())
                .FirstOrDefault(sp => string.IsNullOrEmpty(sp?.StreamUrl));
        }

        // Swaps URLs between two panels in tabData
        private void SwapStreamUrls(string tabName, int id1, int id2)
        {
            if (!tabData.ContainsKey(tabName))
            {
                Console.WriteLine($"FEHLER: tabData enthält keinen Eintrag für {tabName}");
                return;
            }

            var tabInfo = tabData[tabName];
            var streamUrls = tabInfo.StreamUrls;

            if (id1 < 0 || id2 < 0 || id1 >= streamUrls.Count || id2 >= streamUrls.Count)
            {
                Console.WriteLine($"FEHLER: Ungültige Indizes: {id1}, {id2} (Anzahl: {streamUrls.Count})");
                return;
            }

            // URLs tauschen
            var temp = streamUrls[id1];
            streamUrls[id1] = streamUrls[id2];
            streamUrls[id2] = temp;

            Console.WriteLine($"URLs getauscht: [{id1}] '{temp}' <-> [{id2}] '{streamUrls[id1]}'");
        }

        // Event Handlers -----------------------------------------------------------------------------------------------------------

        // Handles stream panel click events (selection or swap)
        private void StreamPanel_LinkClicked(string tabName, object sender, string url)
        {
            var clickedPanel = sender as StreamPanel;
            if (clickedPanel == null) return;

            // Wenn keine Auswahl vorhanden ist, diese Zelle auswählen
            if (!selectedPanels.ContainsKey(tabName) || selectedPanels[tabName] == null)
            {
                SelectPanel(tabName, clickedPanel);
                return;
            }

            var selectedPanel = selectedPanels[tabName];

            // Wenn dieselbe Zelle geklickt wurde, Auswahl aufheben
            if (selectedPanel == clickedPanel)
            {
                DeselectPanel(tabName);
                return;
            }

            // Zwei verschiedene Zellen wurden geklickt -> Tauschen
            SwapPanelsDirect(tabName, selectedPanel, clickedPanel);
            DeselectPanel(tabName);
        }
        // Handles stream panel deselection events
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
        // Handles table layout panel click events
        private void PnlLinks_Click(string tabName, object sender, EventArgs e)
        {
            var panel = sender as StreamPanel;
            if (panel == null) return;

            if (tabLinkTextBoxes.ContainsKey(tabName))
                tabLinkTextBoxes[tabName].Text = panel.StreamUrl ?? "";

            SelectPanel(tabName, panel);
        }
        // Handles tab control selection changes
        private void TabControlLinks_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (tabControlLinks.SelectedTab != null)
            {
                string tabName = tabControlLinks.SelectedTab.Text;
                UpdateBtnOpenStreamStatus(tabName);
            }
        }
        // Handles tab control add events
        private void TabControlLinks_ControlAdded(object sender, ControlEventArgs e)
        {
            // Neue TabPage wurde hinzugefügt - kann für spätere Erweiterungen genutzt werden
            Console.WriteLine($"TabPage added: {e.Control.Text}");
        }
        // Handles tab control remove events
        private void TabControlLinks_ControlRemoved(object sender, ControlEventArgs e)
        {
            var tabPage = e.Control as TabPage;
            if (tabPage != null)
            {
                string tabName = tabPage.Text;
                Console.WriteLine($"TabControlLinks_ControlRemoved: Tab '{tabName}' was removed");
            }
        }

        // Data Synchronization Methods --------------------------------------------------------------------------------------------

        // Saves tab data and synchronizes with layout form
        private void SaveAndSyncTabData(string tabName)
        {
            if (string.IsNullOrEmpty(tabName) || !tabLayoutPanels.ContainsKey(tabName))
            {
                Console.WriteLine($"SaveAndSyncTabData: Ungültiger TabName: {tabName}");
                return;
            }

            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return;

            // Sicherstellen, dass Tab-Daten existieren
            if (!tabData.ContainsKey(tabName))
            {
                tabData[tabName] = new TabInfo();
                Console.WriteLine($"SaveAndSyncTabData: Neue TabInfo erstellt für: {tabName}");
            }

            var tabInfo = tabData[tabName];

            // Alte URLs löschen
            tabInfo.StreamUrls.Clear();

            int totalCells = tlpLinks.RowCount * tlpLinks.ColumnCount;
            Console.WriteLine($"SaveAndSyncTabData: Tab '{tabName}', {tlpLinks.RowCount}x{tlpLinks.ColumnCount} = {totalCells} Zellen");

            // URLs aus der UI sammeln - MIT AKTUELLEN POSITIONEN
            for (int r = 0; r < tlpLinks.RowCount; r++)
            {
                for (int c = 0; c < tlpLinks.ColumnCount; c++)
                {
                    int index = r * tlpLinks.ColumnCount + c;
                    var container = tlpLinks.GetControlFromPosition(c, r) as Panel;
                    string url = "";

                    if (container != null)
                    {
                        var streamPanel = container.Controls.OfType<StreamPanel>().FirstOrDefault();
                        url = streamPanel?.StreamUrl ?? "";
                    }

                    tabInfo.StreamUrls.Add(url);
                    Console.WriteLine($"  [{index}] -> '{url}'");
                }
            }

            // Layout-Informationen aktualisieren
            tabInfo.Rows = tlpLinks.RowCount;
            tabInfo.Columns = tlpLinks.ColumnCount;

            // LayoutForm synchronisieren
            SyncWithLayoutForm(tabName);
        }
        // Saves tab data without synchronizing with layout form
        private void SaveTabDataWithoutSync(string tabName)
        {
            if (string.IsNullOrEmpty(tabName) || !tabLayoutPanels.ContainsKey(tabName)) return;

            var tlpLinks = tabLayoutPanels[tabName];
            if (tlpLinks == null) return;

            if (!tabData.ContainsKey(tabName))
                tabData[tabName] = new TabInfo();

            var tabInfo = tabData[tabName];
            tabInfo.StreamUrls.Clear();

            foreach (Control control in tlpLinks.Controls)
            {
                if (control is Panel container)
                {
                    var streamPanel = container.Controls.OfType<StreamPanel>().FirstOrDefault();
                    tabInfo.StreamUrls.Add(streamPanel?.StreamUrl ?? "");
                }
            }

            tabInfo.Rows = tlpLinks.RowCount;
            tabInfo.Columns = tlpLinks.ColumnCount;
        }
        // Synchronizes data with the layout form
        private void SyncWithLayoutForm(string tabName)
        {
            if (!tabData.ContainsKey(tabName)) return;

            var tabInfo = tabData[tabName];
            var cells = tabInfo.StreamUrls.Select(url => new StreamCell
            {
                Url = StreamHelper.ConvertToEmbedUrl(url ?? ""),
                IsValid = !string.IsNullOrEmpty(url)
            }).ToList();

            // LayoutForm aktualisieren
            UpdateLayoutForms(tabName, cells);
        }
        // Updates all layout forms with new cell data
        private void UpdateLayoutForms(string tabName, List<StreamCell> cells)
        {
            foreach (var layoutForm in Application.OpenForms.OfType<LayoutForm>())
            {
                if (layoutForm.Tag?.ToString() == tabName)
                {
                    layoutForm.UpdateCurrentCells(cells);

                    // Thread-sichere Aktualisierung
                    layoutForm.SafeUpdateLayout(
                        tabData[tabName].Rows,
                        tabData[tabName].Columns,
                        cells
                    );
                }
            }
        }
        // Gets stream cells for a specific tab
        private List<StreamCell> GetStreamCellsForTab(string tabName)
        {
            if (tabData.ContainsKey(tabName))
            {
                return tabData[tabName].StreamUrls.Select(url => new StreamCell
                {
                    Url = StreamHelper.ConvertToEmbedUrl(url ?? ""),
                    IsValid = !string.IsNullOrEmpty(url)
                }).ToList();
            }

            return new List<StreamCell>();
        }

        // Layout Form Management Methods ---------------------------------------------------------------------------------------

        // Opens or updates the layout form for a tab
        private void OpenOrUpdateLayoutForm(string tabName)
        {
            if (!tabData.ContainsKey(tabName)) return;

            // IMMER aktuelle Daten aus tabData holen
            var tabInfo = tabData[tabName];
            var cells = GetStreamCellsForTab(tabName);

            // Prüfen ob überhaupt Streams vorhanden sind
            bool hasValidStreams = cells.Any(c => !string.IsNullOrEmpty(c.Url));

            var existingForm = Application.OpenForms.OfType<LayoutForm>()
                .FirstOrDefault(f => f.Tag?.ToString() == tabName);

            if (!hasValidStreams)
            {
                // Keine Links vorhanden - LayoutForm schließen
                existingForm?.Close();
                this.BringToFront();
                UpdateBtnOpenStreamStatus(tabName);
                return;
            }

            if (existingForm == null)
            {
                // LayoutForm mit gespeichertem Layout öffnen
                existingForm = new LayoutForm(tabName, tabInfo.Rows, tabInfo.Columns, cells)
                {
                    Tag = tabName
                };
                existingForm.FormClosed += (s, e) => UpdateBtnOpenStreamStatus(tabName);
                existingForm.Show();
            }
            else
            {
                // Bestehende LayoutForm aktualisieren - IMMER mit aktuellen Daten
                existingForm.UpdateLayout(tabInfo.Rows, tabInfo.Columns, cells);
            }

            UpdateBtnOpenStreamStatus(tabName);
        }
        // Updates the open stream button status
        private void UpdateBtnOpenStreamStatus(string tabName)
        {
            if (!tabOpenStreamButtons.ContainsKey(tabName)) return;

            bool layoutFormOpen = Application.OpenForms.OfType<LayoutForm>()
                                      .Any(f => f.Tag?.ToString() == tabName);

            tabOpenStreamButtons[tabName].Enabled = !layoutFormOpen;
        }
        // Directly swaps panels between two positions
        private void SwapPanelsDirect(string tabName, StreamPanel panel1, StreamPanel panel2)
        {
            try
            {
                // Indizes der Panels ermitteln
                int index1 = GetPanelIndex(tabName, panel1);
                int index2 = GetPanelIndex(tabName, panel2);

                if (index1 < 0 || index2 < 0 || index1 == index2) return;

                Console.WriteLine($"MainForm: Tausche {index1} <-> {index2}");

                // 1. URLs in tabData tauschen
                if (tabData.ContainsKey(tabName))
                {
                    var tabInfo = tabData[tabName];
                    if (index1 < tabInfo.StreamUrls.Count && index2 < tabInfo.StreamUrls.Count)
                    {
                        var tempUrl = tabInfo.StreamUrls[index1];
                        tabInfo.StreamUrls[index1] = tabInfo.StreamUrls[index2];
                        tabInfo.StreamUrls[index2] = tempUrl;
                        Console.WriteLine($"MainForm: URLs getauscht - [{index1}] '{tempUrl}' <-> [{index2}] '{tabInfo.StreamUrls[index1]}'");
                    }
                }

                // 2. UI-Positionen in MainForm tauschen
                var tlp = tabLayoutPanels[tabName];
                if (tlp != null)
                {
                    var container1 = GetContainerFromStreamPanel(tabName, panel1);
                    var container2 = GetContainerFromStreamPanel(tabName, panel2);

                    if (container1 != null && container2 != null)
                    {
                        var pos1 = tlp.GetPositionFromControl(container1);
                        var pos2 = tlp.GetPositionFromControl(container2);

                        tlp.SetCellPosition(container1, new TableLayoutPanelCellPosition(pos2.Column, pos2.Row));
                        tlp.SetCellPosition(container2, new TableLayoutPanelCellPosition(pos1.Column, pos1.Row));
                        Console.WriteLine($"MainForm: UI-Positionen getauscht");
                    }
                }

                // 3. LayoutForm über Tausch informieren - IMMER senden!
                var layoutForms = Application.OpenForms.OfType<LayoutForm>()
                    .Where(f => f.Tag?.ToString() == tabName);

                foreach (var layoutForm in layoutForms)
                {
                    Console.WriteLine($"MainForm: Sende Tausch an LayoutForm");
                    layoutForm.SwapPanelsDirect(index1, index2);
                }

                // 4. Daten speichern
                SaveTabDataWithoutSync(tabName);

            }
            catch (Exception ex)
            {
                Console.WriteLine($"Fehler beim Tauschen: {ex.Message}");
            }
        }
    }
}