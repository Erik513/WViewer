using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Helpers.UI;
using static WViewer.MainForm;
using Button = System.Windows.Forms.Button;

namespace WViewer
{
    public partial class LayoutForm : BorderlessResizableForm
    {
        private FormDragHandle formDragHandle;
        private Timer hideTimer;
        private int inactivitySeconds = 3; // Time in seconds before top bar hides
        private int topBarHeight = 30; // Original height of the top bar
        private int animationStep = 2; // Pixels per timer tick for animation
        private bool topBarVisible = true; // current state of top bar
        private Timer animationTimer;
        private DateTime lastMoveTime = DateTime.Now;
        private TableLayoutPanel table;
        private FullscreenPanel fullscreenPanel;
        private StreamControl fullscreenStreamControl;
        private Panel originalStreamParent;
        private string tabName;
        private List<StreamCell> currentCells;
        private Panel contentPanel;
        private Label lblTitle;
        private Label lblSettings;
        private CheckBox cbTopMost;
        private Button btnClose;
        private Button btnMaximize;
        private Button btnMinimize;

        // Constructor ----------------------------------------------------------------------------------------------------------------
        public LayoutForm()
        {
            InitializeComponent();
            this.BringToFront();

            CreateTopBar();
            if (lblTitle != null)
            {
                lblTitle.Height = topBarHeight;
                lblTitle.BringToFront();
                topBarVisible = true;
            }

            // Tooltip for TopMost checkbox
            System.Windows.Forms.ToolTip toolTip = new System.Windows.Forms.ToolTip
            {
                AutoPopDelay = 5000,
                InitialDelay = 500,
                ReshowDelay = 100,
                ShowAlways = true
            };
            toolTip.SetToolTip(cbTopMost, "Keep window always on top");
            toolTip.SetToolTip(lblSettings, "Settings");
            toolTip.SetToolTip(btnMinimize, "Minimize window");
            toolTip.SetToolTip(btnMaximize, "Maximize window");
            toolTip.SetToolTip(btnClose, "Close window");
            this.Size = new Size(960, 540);
            this.MinimumSize = new Size(320, 180);
            this.BackColor = Color.Black;
            this.CenterToScreen();

            SetupAutoHideTopBar();


        }

        public LayoutForm(string tabName, int rows, int cols, List<StreamCell> cells) : this()
        {
            try
            {
                this.tabName = tabName;
                this.currentCells = cells;

                UpdateTitle(tabName);

                // Validate input
                if (rows <= 0 || cols <= 0)
                {
                    rows = 1; cols = 1;
                }

                SetupTableLayout(rows, cols, cells);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error creating layout: {ex.Message}", "Error",
                               MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // UI Creation Methods ---------------------------------------------------------------------------------------------------------

        // Creates the top bar with title and control buttons
        private void CreateTopBar()
        {
            // TopBar Label (Hauptbereich)
            lblTitle = new Label
            {
                Location = new Point(0, 0),
                Size = new Size(this.ClientSize.Width, topBarHeight),
                BackColor = Color.Black,
                ForeColor = Color.White,
                Text = "WViewer",
                TextAlign = ContentAlignment.MiddleCenter,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10, FontStyle.Bold)
            };

            // DraggableControl für die TopBar
            formDragHandle = new FormDragHandle(lblTitle);
            this.Controls.Add(lblTitle);

            lblSettings = new Label
            {
                Text = "⚙",
                ForeColor = Color.White,
                Font = new Font("Segoe UI Symbol", 12),
                Size = new Size(30, 28),
                Location = new Point(5, (topBarHeight - 20) / 2),
                TextAlign = ContentAlignment.TopCenter,
                Cursor = Cursors.Hand,
                BackColor = Color.Transparent
            };
            lblSettings.Click += LblSettings_Click;
            lblTitle.Controls.Add(lblSettings);

            // TopMost CheckBox (links neben Settings)
            cbTopMost = new CheckBox
            {
                Size = new Size(80, 20),
                Location = new Point(40, (topBarHeight - 20) / 2),
                Text = "Always on top",
                ForeColor = Color.White,
                BackColor = Color.Black,
                Font = new Font("Segoe UI", 7),
                FlatStyle = FlatStyle.Flat
            };
            cbTopMost.CheckedChanged += (s, e) => this.TopMost = cbTopMost.Checked;
            this.TopMost = false;
            cbTopMost.Checked = false;
            lblTitle.Controls.Add(cbTopMost);

            // Window Buttons (rechts)
            CreateWindowButtons();
            lblTitle.BringToFront();
        }
        // Creates window control buttons (minimize, maximize, close)
        private void CreateWindowButtons()
        {
            int buttonWidth = 30;
            int buttonHeight = 28;
            int spacing = 0;
            int topOffset = 0;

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
        // Setup auto-hide behavior for the top bar
        private void SetupAutoHideTopBar()
        {
            lastMoveTime = DateTime.Now;

            // Timer for checking mouse position
            hideTimer = new Timer { Interval = 500 };
            hideTimer.Tick += HideTimer_Tick;
            hideTimer.Start();

            // Timer for animation
            animationTimer = new Timer { Interval = 20 };
            animationTimer.Tick += AnimationTimer_Tick;
            animationTimer.Start();
        }
        // Initializes the table layout panel with specified rows and columns
        private void SetupTableLayout(int rows, int cols, List<StreamCell> cells)
        {
            // DockPadding setzen - das wird von DockStyle.Fill respektiert
            this.DockPadding.Top = topBarHeight;

            table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = Math.Max(1, rows),
                ColumnCount = Math.Max(1, cols),
                Margin = new Padding(2)
            };

            // Setup styles
            for (int r = 0; r < table.RowCount; r++)
                table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / table.RowCount));
            for (int c = 0; c < table.ColumnCount; c++)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / table.ColumnCount));

            PopulateCells(cells);
            this.Controls.Add(table);

            // TopBar nach vorne bringen
            lblTitle.BringToFront();
        }
        // Creates a single cell panel with stream control or placeholder
        private Panel CreateCellPanel(StreamCell cell)
        {
            var cellPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(2),
                BackColor = Color.Black
            };

            // StreamControl nur hinzufügen, wenn URL existiert
            if (cell != null && !string.IsNullOrEmpty(cell.Url))
            {
                var streamCtrl = new StreamControl(cell.Url) { Dock = DockStyle.Fill };
                cellPanel.Controls.Add(streamCtrl);
            }
            else
            {
                var lbl = new Label
                {
                    Text = "",
                    ForeColor = Color.White,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                cellPanel.Controls.Add(lbl);
            }

            // Overlay + Tracker hinzufügen
            AddOverlayWithTracker(cellPanel);

            return cellPanel;
        }
        // Adds overlay with refresh and fullscreen controls to a cell panel
        private void AddOverlayWithTracker(Panel cellPanel)
        {
            var overlayTracker = new OverlayTracker(cellPanel);

            // Events verbinden
            overlayTracker.RefreshClicked += (s, e) => RefreshStream(cellPanel);
            overlayTracker.FullscreenClicked += (s, e) => ToggleFullscreen(cellPanel);
        }
        // Populates the table layout with cell panels
        private void PopulateCells(List<StreamCell> cells)
        {
            int cellIndex = 0;

            for (int r = 0; r < table.RowCount; r++)
            {
                for (int c = 0; c < table.ColumnCount; c++)
                {
                    var cellPanel = CreateCellPanel(cellIndex < cells.Count ? cells[cellIndex] : null);
                    table.Controls.Add(cellPanel, c, r);
                    cellIndex++;
                }
            }
        }

        // Event Handlers --------------------------------------------------------------------------------------------------------------
        
        // Handles timer tick for auto-hide functionality
        private void HideTimer_Tick(object sender, EventArgs e)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;

            try
            {
                var screenRect = this.RectangleToScreen(this.ClientRectangle);
                Point mousePos = Cursor.Position;

                int topAreaHeight = (int)(this.Height * 0.15); // Area
                bool mouseInTopArea = mousePos.Y >= screenRect.Top &&
                                     mousePos.Y <= screenRect.Top + topAreaHeight &&
                                     mousePos.X >= screenRect.Left &&
                                     mousePos.X <= screenRect.Right;

                // Einfache Logik: Wenn Maus im oberen Bereich, zeige Top Bar
                if (mouseInTopArea)
                {
                    topBarVisible = true;
                    lastMoveTime = DateTime.Now;
                }
                else
                {
                    // Nach Inaktivität ausblenden
                    if ((DateTime.Now - lastMoveTime).TotalSeconds >= inactivitySeconds)
                    {
                        topBarVisible = false;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"HideTimer error: {ex.Message}");
            }
        }
        // Handles animation timer for smooth UI transitions
        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                // TopBar Animation
                if (lblTitle != null && !lblTitle.IsDisposed)
                {
                    // Nur animieren wenn sich der Zustand geändert hat
                    int currentHeight = lblTitle.Height;
                    if ((topBarVisible && currentHeight < topBarHeight) ||
                        (!topBarVisible && currentHeight > 0))
                    {
                        AnimateControl(lblTitle, topBarVisible, topBarHeight);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Animation error: {ex.Message}");
            }
        }
        // Handles settings label click to open main form
        private void LblSettings_Click(object sender, EventArgs e)
        {
            try
            {
                var mainForm = Application.OpenForms.OfType<MainForm>().FirstOrDefault();

                // MainForm auf dem gleichen Monitor wie LayoutForm öffnen und zentrieren
                var currentScreen = Screen.FromControl(this);
                var screenWorkingArea = currentScreen.WorkingArea;

                // Position ZUERST berechnen
                Point targetLocation = new Point(
                    screenWorkingArea.Left + (screenWorkingArea.Width - mainForm?.Width ?? 600) / 2,
                    screenWorkingArea.Top + (screenWorkingArea.Height - mainForm?.Height ?? 500) / 2
                );

                // Falls MainForm nicht existiert oder geschlossen wurde, neu erstellen
                if (mainForm == null || mainForm.IsDisposed)
                {
                    mainForm = new MainForm();
                    // Position setzen BEVOR das Fenster gezeigt wird
                    mainForm.StartPosition = FormStartPosition.Manual;
                    mainForm.Location = targetLocation;
                    mainForm.Show();
                }
                else
                {
                    // MainForm existiert bereits - Position setzen BEVOR sie sichtbar gemacht wird
                    mainForm.StartPosition = FormStartPosition.Manual;
                    mainForm.Location = targetLocation;

                    // MainForm sicher sichtbar und aktiv machen
                    mainForm.WindowState = FormWindowState.Normal;
                    mainForm.Show();
                }

                // Den entsprechenden Tab auswählen
                if (!string.IsNullOrEmpty(this.tabName))
                {
                    foreach (TabPage tabPage in mainForm.tabControlLinks.TabPages)
                    {
                        if (tabPage.Text == this.tabName)
                        {
                            mainForm.tabControlLinks.SelectedTab = tabPage;
                            Console.WriteLine($"Tab '{this.tabName}' selected in MainForm");
                            break;
                        }
                    }
                }

                mainForm.BringToFront();
                mainForm.Focus();
                mainForm.Activate();

                Console.WriteLine($"MainForm activated at position: {mainForm.Location}");

            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception: {ex.Message}");
                MessageBox.Show($"Error accessing main form: {ex.Message}", "Error",
                               MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        // Cleans up resources when form is closing
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            fullscreenPanel?.Cleanup();
            fullscreenPanel?.Dispose();

            hideTimer?.Stop();
            hideTimer?.Dispose();
            animationTimer?.Stop();
            animationTimer?.Dispose();
            base.OnFormClosing(e);
        }
        // Handles form resize to adjust UI elements
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            // TopBar-Breite anpassen
            if (lblTitle != null && !lblTitle.IsDisposed)
            {
                lblTitle.Width = this.ClientSize.Width;
            }
        }

        // Animation & UI Methods ------------------------------------------------------------------------------------------------------

        // Animates control height for show/hide effects
        private void AnimateControl(Control control, bool visible, int targetHeight)
        {
            int currentHeight = control.Height;
            int newHeight = currentHeight;

            if (visible && currentHeight < targetHeight)
            {
                newHeight = Math.Min(targetHeight, currentHeight + animationStep);
            }
            else if (!visible && currentHeight > 0)
            {
                newHeight = Math.Max(0, currentHeight - animationStep);
            }

            if (newHeight != currentHeight)
            {
                control.Height = newHeight;
                control.Invalidate();

                // DockPadding aktualisieren
                this.DockPadding.Top = newHeight;
            }
        }
        // Updates the window title with tab information
        public void UpdateTitle(string tabName)
        {
            if (lblTitle != null && !lblTitle.IsDisposed)
            {
                lblTitle.Text = $"WViewer - ({tabName})";
                this.Text = $"WViewer - ({tabName})";
            }
        }

        // Fullscreen Management -------------------------------------------------------------------------------------------------------

        // Toggles fullscreen mode for a stream
        private void ToggleFullscreen(Panel cellPanel)
        {
            if (fullscreenPanel != null) // fullscreenTable zu fullscreenPanel ändern
            {
                ExitFullscreen();
            }
            else
            {
                EnterFullscreen(cellPanel);
            }
        }
        // Enters fullscreen mode with specified stream
        private void EnterFullscreen(Panel cellPanel)
        {
            if (fullscreenPanel != null) return;

            try
            {
                // Prüfen ob das Layout 1x1 ist (nur ein Stream)
                if (table.RowCount == 1 && table.ColumnCount == 1)
                {
                    return;
                }
                // StreamControl aus der Zelle holen
                var streamCtrl = cellPanel.Controls.OfType<StreamControl>().FirstOrDefault();
                if (streamCtrl == null) return;

                // Original Parent und Position speichern
                originalStreamParent = streamCtrl.Parent as Panel;

                // StreamControl aus originalem Parent entfernen (OHNE es zu disposen!)
                originalStreamParent?.Controls.Remove(streamCtrl);

                // Fullscreen Panel erstellen
                fullscreenPanel = new FullscreenPanel(
                    streamCtrl,
                    (s, e) => RefreshStream(streamCtrl), // Refresh Handler
                    (s, e) => ExitFullscreen()           // Exit Handler
                );

                // Fullscreen Panel zum Form hinzufügen - VOR dem normalen TableLayout
                this.Controls.Add(fullscreenPanel);
                fullscreenPanel.BringToFront(); // Ganz nach vorne bringen

                // Top Bar ausblenden
                topBarVisible = false;

                // Fullscreen StreamControl speichern
                fullscreenStreamControl = streamCtrl;

                // Sicherstellen dass das Panel sichtbar ist
                fullscreenPanel.Visible = true;

            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error entering fullscreen: {ex.Message}", "Error",
                               MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        // Exits fullscreen mode and restores normal layout
        private void ExitFullscreen()
        {
            if (fullscreenPanel == null || fullscreenStreamControl == null) return;

            try
            {
                // StreamControl aus Fullscreen Panel entfernen
                fullscreenPanel.Controls.Remove(fullscreenStreamControl);

                // StreamControl zurück zum originalen Parent
                if (originalStreamParent != null && !originalStreamParent.IsDisposed)
                {
                    // Sicherstellen dass das StreamControl richtig positioniert wird
                    fullscreenStreamControl.Dock = DockStyle.Fill;
                    originalStreamParent.Controls.Add(fullscreenStreamControl);
                }

                // Fullscreen Panel entfernen und aufräumen
                this.Controls.Remove(fullscreenPanel);
                fullscreenPanel.Cleanup();
                fullscreenPanel.Dispose();
                fullscreenPanel = null;

                // Top Bar wieder einblenden
                topBarVisible = true;

                fullscreenStreamControl = null;
                originalStreamParent = null;

            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error exiting fullscreen: {ex.Message}", "Error",
                               MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Stream Control Methods ----------------------------------------------------------------------------------------------------

        // Refreshes the stream in a specific cell panel
        private void RefreshStream(Panel cellPanel)
        {
            if (cellPanel == null) return;

            var streamCtrl = cellPanel.Controls.OfType<StreamControl>().FirstOrDefault();
            if (streamCtrl != null)
            {
                streamCtrl.RefreshStream();
            }
        }
        // Refreshes a specific stream control
        private void RefreshStream(StreamControl streamCtrl)
        {
            if (streamCtrl != null)
            {
                streamCtrl.RefreshStream();
            }
        }
        // Updates the stream URL in a cell panel
        private void UpdatePanelStream(Panel cellPanel, string url)
        {
            var streamCtrl = cellPanel.Controls.OfType<StreamControl>().FirstOrDefault();

            if (string.IsNullOrEmpty(url))
            {
                // URL ist leer - StreamControl entfernen falls vorhanden
                if (streamCtrl != null)
                {
                    cellPanel.Controls.Remove(streamCtrl);
                    streamCtrl.Dispose();

                    // Leeres Label hinzufügen
                    var lbl = new Label
                    {
                        Text = "",
                        ForeColor = Color.White,
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleCenter
                    };
                    cellPanel.Controls.Add(lbl);
                }
            }
            else
            {
                // URL ist nicht leer
                if (streamCtrl == null)
                {
                    // Neues StreamControl erstellen
                    streamCtrl = new StreamControl(url) { Dock = DockStyle.Fill };
                    cellPanel.Controls.Add(streamCtrl);

                    // Eventuelles Label entfernen
                    var lbl = cellPanel.Controls.OfType<Label>().FirstOrDefault();
                    if (lbl != null)
                    {
                        cellPanel.Controls.Remove(lbl);
                        lbl.Dispose();
                    }
                }
                else
                {
                    // Bestehendes StreamControl aktualisieren
                    streamCtrl.UpdateUrl(url);
                }
            }
        }

        // Layout Update Methods -----------------------------------------------------------------------------------------------------

        // Safely updates layout with thread invocation check
        public void SafeUpdateLayout(int rows, int cols, List<MainForm.StreamCell> cells)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;

            if (this.InvokeRequired)
            {
                this.Invoke(new Action<int, int, List<MainForm.StreamCell>>(SafeUpdateLayout), rows, cols, cells);
                return;
            }

            // Wenn im Vollbild-Modus, nur URLs aktualisieren, nicht das Layout
            if (fullscreenPanel != null)
            {
                UpdatePanelUrls(cells);
            }
            else
            {
                UpdateLayout(rows, cols, cells);
            }
        }
        // Refreshes all panels with new cell data
        public void RefreshPanels(List<MainForm.StreamCell> cells)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;

            if (this.InvokeRequired)
            {
                this.Invoke(new Action<List<MainForm.StreamCell>>(RefreshPanels), cells);
                return;
            }

            if (fullscreenPanel != null) return;  // Im Fullscreen-Modus kein kompletter Refresh

            try
            {
                for (int i = 0; i < table.Controls.Count && i < cells.Count; i++)
                {
                    var cellPanel = table.Controls[i] as Panel;
                    if (cellPanel != null)
                    {
                        UpdatePanelStream(cellPanel, cells[i].Url);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error refreshing panels: {ex.Message}");
            }
        }
        // Directly swaps two panels by their indices
        public void SwapPanelsDirect(int index1, int index2)
        {
            if (table == null || index1 == index2 || fullscreenPanel != null) return;

            try
            {
                if (this.InvokeRequired)
                {
                    this.Invoke(new Action<int, int>(SwapPanelsDirect), index1, index2);
                    return;
                }

                int cols = table.ColumnCount;
                int rows = table.RowCount;

                // Positionen berechnen
                int row1 = index1 / cols;
                int col1 = index1 % cols;
                int row2 = index2 / cols;
                int col2 = index2 % cols;

                // Sicherstellen, dass Positionen gültig sind
                if (row1 >= rows || col1 >= cols || row2 >= rows || col2 >= cols) return;

                // Controls an den Positionen finden
                var control1 = table.GetControlFromPosition(col1, row1);
                var control2 = table.GetControlFromPosition(col2, row2);

                if (control1 == null || control2 == null) return;

                // Einfacher Tausch der Positionen
                table.SetCellPosition(control1, new TableLayoutPanelCellPosition(col2, row2));
                table.SetCellPosition(control2, new TableLayoutPanelCellPosition(col1, row1));

                // Sofortige Aktualisierung
                table.Invalidate();
                table.Update();

            }
            catch (Exception ex)
            {
                Console.WriteLine($"Fehler in SwapPanelsDirect: {ex.Message}");
            }
        }        
        // Updates URLs for all panels without changing layout
        public void UpdatePanelUrls(List<MainForm.StreamCell> cells)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;

            if (this.InvokeRequired)
            {
                this.Invoke(new Action<List<MainForm.StreamCell>>(UpdatePanelUrls), cells);
                return;
            }

            try
            {
                for (int i = 0; i < table.Controls.Count && i < cells.Count; i++)
                {
                    var cellPanel = table.Controls[i] as Panel;
                    if (cellPanel == null) continue;

                    var streamCtrl = cellPanel.Controls.OfType<StreamControl>().FirstOrDefault();
                    if (streamCtrl != null)
                    {
                        // NUR URL aktualisieren wenn sie sich geändert hat
                        if (streamCtrl.Url != cells[i].Url)
                        {
                            streamCtrl.UpdateUrl(cells[i].Url);
                        }
                    }
                    else if (!string.IsNullOrEmpty(cells[i].Url))
                    {
                        // Falls kein StreamControl existiert, aber URL vorhanden ist -> neu erstellen
                        UpdatePanelStream(cellPanel, cells[i].Url);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating panel URLs: {ex.Message}");
            }
        }
        // Updates the entire layout with new dimensions and cells
        public void UpdateLayout(int rows, int cols, List<MainForm.StreamCell> cells, bool forceUpdate = false)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;

            if (this.InvokeRequired)
            {
                this.Invoke(new Action<int, int, List<MainForm.StreamCell>, bool>(UpdateLayout), rows, cols, cells, forceUpdate);
                return;
            }

            if (fullscreenPanel != null && !forceUpdate) return;

            try
            {
                table.SuspendLayout();

                // Alte Controls sammeln für Wiederverwendung
                var existingPanels = new List<Panel>();
                foreach (Control control in table.Controls)
                {
                    if (control is Panel panel)
                        existingPanels.Add(panel);
                }

                // TableLayout zurücksetzen
                table.Controls.Clear();
                table.RowStyles.Clear();
                table.ColumnStyles.Clear();

                table.RowCount = rows;
                table.ColumnCount = cols;

                // Styles neu erstellen
                for (int r = 0; r < rows; r++)
                    table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));

                for (int c = 0; c < cols; c++)
                    table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

                // Panels erstellen oder wiederverwenden
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int index = r * cols + c;
                        Panel cellPanel;

                        if (index < existingPanels.Count)
                        {
                            // Vorhandenes Panel wiederverwenden
                            cellPanel = existingPanels[index];
                        }
                        else
                        {
                            // Neues Panel erstellen
                            cellPanel = new Panel
                            {
                                Dock = DockStyle.Fill,
                                Margin = new Padding(2),
                                BackColor = Color.Black
                            };
                        }

                        // Stream basierend auf den aktuellen Zellendaten setzen
                        if (index < cells.Count)
                        {
                            UpdatePanelStream(cellPanel, cells[index].Url);
                        }
                        else
                        {
                            UpdatePanelStream(cellPanel, "");
                        }

                        // Overlay nur hinzufügen wenn nicht vorhanden
                        if (!cellPanel.Controls.OfType<Panel>().Any(p => p.BackColor == Color.FromArgb(60, 0, 0, 0)))
                        {
                            AddOverlayWithTracker(cellPanel);
                        }

                        table.Controls.Add(cellPanel, c, r);
                    }
                }

                // Überzählige Panels disposen
                for (int i = rows * cols; i < existingPanels.Count; i++)
                {
                    existingPanels[i].Dispose();
                }

                table.ResumeLayout(true);
                table.Invalidate();

            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating layout: {ex.Message}");
            }
        }
        // Updates the current cells data structure
        public void UpdateCurrentCells(List<StreamCell> cells)
        {
            this.currentCells = cells;
        }

    }
}