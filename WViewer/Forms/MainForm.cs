using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WViewer.Helpers.UI;
using WViewer.Helpers;

namespace WViewer
{
    public partial class MainForm : BorderlessResizableForm
    {
        // ========== FIELDS ==========
        // UI Elements
        private Label lblTitle;
        private Button btnMinimize, btnMaximize, btnClose;
        private ComboBox cmbLayout;
        private CheckBox cbTopMost;
        private TableLayoutPanel streamLayoutPanel;
        private FormDragHandle formDragHandle;

        // Auto-Hide
        private Timer inactivityTimer;
        private bool isExpanded = true;
        private bool hasActiveStreams = false;

        // Fullscreen
        private bool isFullscreenMode = false;
        private StreamPanel streamPanel = null;
        private Control fullscreenPanelOriginalParent;
        private int fullscreenPanelOriginalRow;
        private int fullscreenPanelOriginalColumn;
        private TableLayoutPanelLayout fullscreenOriginalLayout;

        // Drag & Drop
        private StreamPanel _lastActivePanel;
        private bool _isDragActive = false;
        private bool _isDragging = false;                          // Ob gerade ein Drag-Vorgang aktiv ist
        private StreamPanel _currentDragTargetPanel = null;        // Die aktuell anvisierte Zelle
        private bool _settingsOpenedForCurrentDrag = false;        // Ob für diese Zelle schon Settings 
        private bool _ignoreChildControls = false;                  // NEU: Controls ignorieren während Drag

        // Layout Management
        private int rows = 1;
        private int columns = 1;
        private List<string> streamUrls = new List<string>();
        private const string presetName = "1";

        // Constants
        private const int TOP_BAR_EXPANDED_HEIGHT = 30;
        private const int TOP_BAR_COLLAPSED_HEIGHT = 0;
        private const int OUTER_MARGIN = 2;
        private const int TOP_MARGIN = 2;
        private const int CELL_PADDING = 2;

        // Hilfsklasse für Layout-Speicherung
        private class TableLayoutPanelLayout
        {
            public int RowCount { get; set; }
            public int ColumnCount { get; set; }
            public List<RowStyle> RowStyles { get; set; } = new List<RowStyle>();
            public List<ColumnStyle> ColumnStyles { get; set; } = new List<ColumnStyle>();
            public Dictionary<Control, (int row, int col)> ControlPositions { get; set; } = new Dictionary<Control, (int, int)>();

        }

        // ========== CONSTRUCTOR ==========
        public MainForm()
        {
            SleepPreventer.PreventSleep();
            InitializeComponent();

            this.AllowDrop = true;

            this.BackColor = UIStyles.Colors.Black;
            this.MinimumSize = new Size(640, 360);
            this.Size = new Size(1024, 768);
            this.CenterToScreen();

            CreateIntegratedUI();
            InitializeInactivityTimer();
            SetupTitleBarEvents();

            this.Resize += MainForm_Resize;

            this.Shown += (s, e) =>
            {
                this.BeginInvoke(new Action(() =>
                {
                    OpenAllStreamOverlaysInSettings();
                }));
            };
        }
        protected override void OnDragLeave(EventArgs e)
        {
            base.OnDragLeave(e);
            Console.WriteLine("Form Drag Leave");
            ResetDragState();
        }
        protected override void OnDragOver(DragEventArgs e)
        {
            base.OnDragOver(e);

            if (!e.Data.GetDataPresent(DataFormats.Text) &&
                !e.Data.GetDataPresent("UniformResourceLocator"))
                return;

            e.Effect = DragDropEffects.Copy;

            HandleDragPosition(new Point(e.X, e.Y));
        }
        private void HandleDragPosition(Point screenPos)
        {
            // WICHTIG: Prüfe zuerst, ob die Maus über einem Settings-Panel ist
            Control controlAtCursor = this.GetChildAtPoint(this.PointToClient(screenPos));

            // Wenn wir über einem Settings-Panel oder einer TextBox sind, ignoriere das Drag-Handling
            if (IsOverSettingsPanel(controlAtCursor))
            {
                CloseLastPanel();
                _isDragActive = false;
                return;
            }

            if (_lastActivePanel != null &&
                _lastActivePanel.StreamOverlay?.CurrentState == StreamOverlay.BarState.Settings)
            {
                return;
            }

            if (!_isDragActive)
                return;

            Point tlpClient = streamLayoutPanel.PointToClient(screenPos);

            if (!streamLayoutPanel.ClientRectangle.Contains(tlpClient))
            {
                CloseLastPanel();
                return;
            }

            // NEU: Diese Methode verwendet jetzt automatisch den richtigen Modus
            var panel = GetPanelFromPosition(tlpClient);

            if (panel == null)
                return;

            // Nur reagieren wenn Zelle gewechselt wurde
            if (_lastActivePanel == panel)
                return;

            CloseLastPanel();

            panel.StreamOverlay?
                .SetState(StreamOverlay.BarState.Settings, false);

            _lastActivePanel = panel;
        }
        private StreamPanel GetPanelFromPosition(Point clientPos)
        {
            // NEU: Wenn wir Controls ignorieren sollen, berechne direkt die Zelle
            if (_ignoreChildControls)
            {
                int column = -1;
                int row = -1;

                int currentX = 0;
                for (int c = 0; c < streamLayoutPanel.ColumnCount; c++)
                {
                    currentX += streamLayoutPanel.GetColumnWidths()[c];
                    if (clientPos.X < currentX)
                    {
                        column = c;
                        break;
                    }
                }

                int currentY = 0;
                for (int r = 0; r < streamLayoutPanel.RowCount; r++)
                {
                    currentY += streamLayoutPanel.GetRowHeights()[r];
                    if (clientPos.Y < currentY)
                    {
                        row = r;
                        break;
                    }
                }

                if (row == -1 || column == -1)
                    return null;

                // Panel direkt an Position holen - ignoriert alle verschachtelten Controls!
                return streamLayoutPanel.GetControlFromPosition(column, row) as StreamPanel;
            }

            // Alte Logik für normalen Betrieb
            int columnOld = -1;
            int rowOld = -1;

            int currentXOld = 0;
            for (int c = 0; c < streamLayoutPanel.ColumnCount; c++)
            {
                currentXOld += streamLayoutPanel.GetColumnWidths()[c];
                if (clientPos.X < currentXOld)
                {
                    columnOld = c;
                    break;
                }
            }

            int currentYOld = 0;
            for (int r = 0; r < streamLayoutPanel.RowCount; r++)
            {
                currentYOld += streamLayoutPanel.GetRowHeights()[r];
                if (clientPos.Y < currentYOld)
                {
                    rowOld = r;
                    break;
                }
            }

            if (rowOld == -1 || columnOld == -1)
                return null;

            return streamLayoutPanel.GetControlFromPosition(columnOld, rowOld) as StreamPanel;
        }
        private void CloseLastPanel()
        {
            _lastActivePanel?.StreamOverlay?
                .SetState(StreamOverlay.BarState.Collapsed, false);

            _lastActivePanel = null;
        }

        // ========== 1. UI CREATION METHODS ==========
        private void CreateIntegratedUI()
        {
            this.Controls.Clear();
            CreateLblTitle();
            CreateStreamLayoutArea();
            CreateToolTips();

            lblTitle.Height = TOP_BAR_EXPANDED_HEIGHT;
            UpdateStreamLayout();
        }

        private void CreateLblTitle()
        {
            lblTitle = UIStyles.Labels.CreateTitle($"WViewer - {presetName}");
            lblTitle.Location = new Point(0, 0);
            lblTitle.Size = new Size(this.ClientSize.Width, TOP_BAR_EXPANDED_HEIGHT);
            lblTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            lblTitle.Padding = new Padding(10, 0, 0, 0);

            formDragHandle = new FormDragHandle(lblTitle);
            this.Controls.Add(lblTitle);
            CreateLblTitleControls();
        }
        private void CreateLblTitleControls()
        {
            Size btnSize = new Size(30, 30);
            int topOffset = (TOP_BAR_EXPANDED_HEIGHT - 30) / 2;

            // Layout ComboBox
            cmbLayout = UIStyles.ComboBoxes.CreateStandard();
            cmbLayout.Size = new Size(80, 25);
            cmbLayout.Location = new Point(10, topOffset + 2);

            var layouts = new List<(string display, int rows, int cols)>
            {
                ("1x1", 1, 1), ("1x2", 1, 2), ("2x1", 2, 1), ("2x2", 2, 2),
                ("2x3", 2, 3), ("3x2", 3, 2), ("3x3", 3, 3), ("1x3", 1, 3),
                ("3x1", 3, 1), ("4x1", 4, 1), ("1x4", 1, 4), ("4x2", 4, 2),
                ("2x4", 2, 4), ("4x3", 4, 3), ("3x4", 3, 4), ("4x4", 4, 4)
            };

            foreach (var layout in layouts)
                cmbLayout.Items.Add(layout.display);

            cmbLayout.SelectedIndex = 0;
            cmbLayout.SelectedIndexChanged += (s, e) => CmbLayout_SelectedIndexChanged();
            lblTitle.Controls.Add(cmbLayout);

            // Always on top CheckBox
            cbTopMost = UIStyles.CheckBoxes.CreateStandard("Always on top");
            cbTopMost.Size = new Size(100, 25);
            cbTopMost.Location = new Point(100, topOffset + 2);
            cbTopMost.CheckedChanged += (s, e) => this.TopMost = cbTopMost.Checked;
            lblTitle.Controls.Add(cbTopMost);

            // Window buttons
            btnClose = CreateWindowButton("✕", "Close window", lblTitle.Width - 30);
            btnMaximize = CreateWindowButton("🗖", "Maximize window", lblTitle.Width - 60);
            btnMinimize = CreateWindowButton("🗕", "Minimize window", lblTitle.Width - 90);

            btnClose.Click += (s, e) => this.Close();
            btnMaximize.Click += (s, e) => this.WindowState =
                this.WindowState == FormWindowState.Maximized ?
                FormWindowState.Normal : FormWindowState.Maximized;
            btnMinimize.Click += (s, e) => this.WindowState = FormWindowState.Minimized;
        }
        private Button CreateWindowButton(string text, string tooltip, int x)
        {
            var button = UIStyles.Buttons.CreateStandard(text, tooltip, new Size(30, 30));
            button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            button.Location = new Point(x, 0);
            lblTitle.Controls.Add(button);
            return button;
        }
        private void CreateStreamLayoutArea()
        {
            streamLayoutPanel = new TableLayoutPanel
            {
                BackColor = UIStyles.Colors.Black,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.None,
                Margin = new Padding(0),
                Padding = new Padding(0),
                AllowDrop = true
            };
            streamLayoutPanel.DragOver += StreamLayoutPanel_DragOver;
            streamLayoutPanel.DragLeave += StreamLayoutPanel_DragLeave;
            streamLayoutPanel.DragEnter += StreamLayoutPanel_DragEnter;
            streamLayoutPanel.DragDrop += StreamLayoutPanel_DragDrop;

            // MouseMove für Trigger-Zone (20px)
            streamLayoutPanel.MouseMove += (s, e) =>
            {
                if (e.Y <= 20)
                {
                    this.BeginInvoke(new Action(() =>
                    {
                        if (!isExpanded && hasActiveStreams)
                        {
                            Console.WriteLine("Trigger via TableLayoutPanel - EXPAND");
                            AnimateTitleBarHeight(TOP_BAR_EXPANDED_HEIGHT);
                            isExpanded = true;
                        }
                    }));
                }
            };

            // MouseLeave für Timer-Start
            streamLayoutPanel.MouseLeave += (s, e) =>
            {
                Point mousePos = this.PointToClient(Cursor.Position);
                if (mousePos.Y > 20 && mousePos.Y > lblTitle.Height)
                {
                    inactivityTimer.Start();
                }
            };

            this.Controls.Add(streamLayoutPanel);
            UpdateStreamLayoutPosition();
        }
        private void StreamLayoutPanel_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.Text) &&
                !e.Data.GetDataPresent("UniformResourceLocator"))
                return;

            e.Effect = DragDropEffects.Copy;

            // WICHTIG: Prüfe ob wir über einem Settings-Panel sind
            Point clientPoint = this.PointToClient(new Point(e.X, e.Y));
            Control controlAtCursor = this.GetChildAtPoint(clientPoint, GetChildAtPointSkip.Invisible);

            if (IsOverSettingsPanel(controlAtCursor))
            {
                // Wenn über Settings-Panel, ignoriere alles
                return;
            }

            Point tlpClient = streamLayoutPanel.PointToClient(new Point(e.X, e.Y));

            if (!streamLayoutPanel.ClientRectangle.Contains(tlpClient))
            {
                // Außerhalb des Layout-Panels -> zurücksetzen
                ResetDragState();
                return;
            }

            var panel = GetPanelFromPosition(tlpClient);

            if (panel == null)
                return;

            // NEU: Nur wenn wir die Zelle gewechselt haben ODER der Drag gerade beginnt
            if (_currentDragTargetPanel != panel)
            {
                Console.WriteLine($"Neue Zelle betreten: {panel.Tag}");

                // Alte Zelle zurücksetzen
                if (_currentDragTargetPanel != null && _currentDragTargetPanel != panel)
                {
                    _currentDragTargetPanel.StreamOverlay?.SetState(StreamOverlay.BarState.Collapsed, false);
                }

                // NEUE Zelle: Settings öffnen
                _currentDragTargetPanel = panel;
                _settingsOpenedForCurrentDrag = true;
                panel.StreamOverlay?.SetState(StreamOverlay.BarState.Settings, false);
            }
        }

        // StreamLayoutPanel_DragLeave aktualisieren:
        private void StreamLayoutPanel_DragLeave(object sender, EventArgs e)
        {
            // Prüfe ob die Maus wirklich das gesamte Fenster verlassen hat
            Point screenPos = Cursor.Position;
            Point clientPos = this.PointToClient(screenPos);

            // Wenn Maus außerhalb des Forms, dann zurücksetzen
            if (!this.ClientRectangle.Contains(clientPos))
            {
                Console.WriteLine("Drag leave - Maus hat Form verlassen");
                ResetDragState();
            }
        }

        // StreamLayoutPanel_DragDrop aktualisieren:
        private void StreamLayoutPanel_DragDrop(object sender, DragEventArgs e)
        {
            Console.WriteLine("Drag Drop - Vorgang beendet");

            // Hier den Drop verarbeiten...
            string url = GetUrlFromDragData(e.Data);
            if (!string.IsNullOrEmpty(url) && _currentDragTargetPanel != null)
            {
                // URL setzen
                _currentDragTargetPanel.StreamUrl = url;

                // Settings schließen
                _currentDragTargetPanel.StreamOverlay?.SetState(StreamOverlay.BarState.Collapsed, false);
            }

            ResetDragState();
        }

        private void StreamLayoutPanel_DragEnter(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.Text) &&
                !e.Data.GetDataPresent("UniformResourceLocator"))
                return;

            Console.WriteLine("Drag Enter - Drag beginnt");
            _isDragging = true;
            _settingsOpenedForCurrentDrag = false;
            _currentDragTargetPanel = null;

            // NEU: Controls ignorieren während Drag
            _ignoreChildControls = true;
        }

        // ResetDragState aktualisieren:
        private void ResetDragState()
        {
            Console.WriteLine("Reset drag state");

            if (_currentDragTargetPanel != null)
            {
                _currentDragTargetPanel.StreamOverlay?.SetState(StreamOverlay.BarState.Collapsed, false);
                _currentDragTargetPanel = null;
            }

            _settingsOpenedForCurrentDrag = false;
            _isDragging = false;
            _lastActivePanel = null;

            // NEU: Controls wieder normal behandeln
            _ignoreChildControls = false;
        }
        private string GetUrlFromDragData(IDataObject data)
        {
            if (data.GetDataPresent(DataFormats.Text))
            {
                return (string)data.GetData(DataFormats.Text);
            }

            if (data.GetDataPresent("UniformResourceLocator"))
            {
                return (string)data.GetData("UniformResourceLocator");
            }

            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])data.GetData(DataFormats.FileDrop);
                if (files.Length > 0)
                    return $"file:///{files[0].Replace("\\", "/")}";
            }

            return null;
        }

        // IsOverSettingsPanel verbessern:
        private bool IsOverSettingsPanel(Control control)
        {
            while (control != null)
            {
                // Prüfe auf Settings-Panel
                if (control is Panel panel && panel.Name == "SettingsOverlayPanel")
                {
                    return true;
                }

                // Prüfe auf TextBox im Settings-Panel
                if (control is TextBox textBox)
                {
                    // Gehe die Parent-Kette hoch
                    Control parent = textBox.Parent;
                    while (parent != null)
                    {
                        if (parent is Panel p && p.Name == "SettingsOverlayPanel")
                            return true;
                        parent = parent.Parent;
                    }
                }

                control = control.Parent;
            }

            return false;
        }







        private void CreateToolTips()
        {
            var toolTip = UIStyles.ToolTips.CreateToolTip();
            toolTip.SetToolTip(cmbLayout, "Select grid layout");
            toolTip.SetToolTip(cbTopMost, "Keep window always on top");
            toolTip.SetToolTip(btnMinimize, "Minimize window");
            toolTip.SetToolTip(btnMaximize, "Maximize window");
            toolTip.SetToolTip(btnClose, "Close window");
        }

        // ========== 2. AUTO-HIDE METHODS ==========
        private void InitializeInactivityTimer()
        {
            inactivityTimer = new Timer();
            inactivityTimer.Interval = 5000;
            inactivityTimer.Tick += (s, e) =>
            {
                inactivityTimer.Stop();

                Point mousePos = this.PointToClient(Cursor.Position);
                bool overTitleBar = mousePos.Y <= lblTitle.Height;
                bool overTriggerZone = mousePos.Y <= 20;

                if (!overTitleBar && !overTriggerZone && hasActiveStreams && isExpanded)
                {
                    Console.WriteLine("Inactivity - COLLAPSE");
                    AnimateTitleBarHeight(TOP_BAR_COLLAPSED_HEIGHT);
                    isExpanded = false;
                }
            };
        }
        private void SetupTitleBarEvents()
        {
            // Titelleiste selbst
            lblTitle.MouseEnter += (s, e) =>
            {
                Console.WriteLine("Title bar: Mouse Enter");
                inactivityTimer.Stop();

                if (!isExpanded && hasActiveStreams)
                {
                    AnimateTitleBarHeight(TOP_BAR_EXPANDED_HEIGHT);
                    isExpanded = true;
                }
            };

            lblTitle.MouseLeave += (s, e) =>
            {
                var delayTimer = new Timer { Interval = 100 };
                delayTimer.Tick += (timerSender, timerE) =>
                {
                    delayTimer.Stop();
                    delayTimer.Dispose();

                    Point mousePos = this.PointToClient(Cursor.Position);
                    if (mousePos.Y > lblTitle.Height && mousePos.Y > 20)
                    {
                        Console.WriteLine("Title bar: Mouse Leave - start timer");
                        inactivityTimer.Start();
                    }
                };
                delayTimer.Start();
            };

            // Controls auf der Titelleiste
            foreach (Control ctrl in lblTitle.Controls)
            {
                ctrl.MouseEnter += (s, e) => inactivityTimer.Stop();
                ctrl.MouseLeave += (s, e) =>
                {
                    Point mousePos = this.PointToClient(Cursor.Position);
                    if (mousePos.Y > lblTitle.Height && mousePos.Y > 20)
                    {
                        inactivityTimer.Start();
                    }
                };
            }
        }
        private void AnimateTitleBarHeight(int targetHeight)
        {
            if (lblTitle.Height == targetHeight) return;

            Timer animTimer = new Timer { Interval = 15 };
            int steps = 10;
            int currentStep = 0;
            int startHeight = lblTitle.Height;
            int stepHeight = (targetHeight - startHeight) / steps;

            animTimer.Tick += (s, e) =>
            {
                if (currentStep >= steps)
                {
                    animTimer.Stop();
                    animTimer.Dispose();
                    lblTitle.Height = targetHeight;
                    UpdateStreamLayoutPosition();
                    return;
                }

                lblTitle.Height += stepHeight;
                currentStep++;
            };

            animTimer.Start();
        }
        private void StartInactivityTimerIfNeeded()
        {
            Point mousePos = this.PointToClient(Cursor.Position);
            bool overTitleBar = mousePos.Y <= lblTitle.Height;
            bool overTriggerZone = mousePos.Y <= 20;

            if (!overTitleBar && !overTriggerZone)
            {
                inactivityTimer.Stop();
                inactivityTimer.Interval = 5000;
                inactivityTimer.Start();
                Console.WriteLine("Timer gestartet (keine Maus über TitleBar/Trigger)");
            }
        }

        // ========== 3. STREAM MANAGEMENT ==========
        private StreamPanel CreateStreamPanel(string url, int index)
        {
            var streamPanel = new StreamPanel
            {
                StreamUrl = url,
                Dock = DockStyle.Fill,
                Tag = index,
                Margin = new Padding(CELL_PADDING),
                Padding = new Padding(0)
            };

            streamPanel.StreamAdded += OnStreamAdded;
            streamPanel.UrlChanged += OnStreamUrlChanged;
            streamPanel.Deselected += OnStreamRemoved;

            streamPanel.FullscreenRequested += (s, e) =>
            {
                if (s is StreamPanel panel)
                {
                    ToggleStreamFullscreen(panel);
                }
            };

            return streamPanel;
        }
        private void UpdateStreamLayout()
        {
            if (streamLayoutPanel == null) return;

            var panelsToPreserve = streamLayoutPanel.Controls.OfType<StreamPanel>().ToList();

            streamLayoutPanel.SuspendLayout();
            streamLayoutPanel.Controls.Clear();
            streamLayoutPanel.RowStyles.Clear();
            streamLayoutPanel.ColumnStyles.Clear();

            streamLayoutPanel.RowCount = rows;
            streamLayoutPanel.ColumnCount = columns;

            for (int r = 0; r < rows; r++)
                streamLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));

            for (int c = 0; c < columns; c++)
                streamLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));

            int totalCells = rows * columns;
            while (streamUrls.Count < totalCells)
                streamUrls.Add("");

            int panelIndex = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    string url = panelIndex < streamUrls.Count ? streamUrls[panelIndex] : "";

                    StreamPanel streamPanel;

                    if (panelIndex < panelsToPreserve.Count)
                    {
                        streamPanel = panelsToPreserve[panelIndex];
                        streamPanel.StreamUrl = url;
                    }
                    else
                    {
                        streamPanel = CreateStreamPanel(url, panelIndex);
                    }

                    streamPanel.Tag = panelIndex;
                    streamLayoutPanel.Controls.Add(streamPanel, c, r);
                    panelIndex++;
                }
            }

            streamLayoutPanel.ResumeLayout(true);
            OpenAllStreamOverlaysInSettings();
        }
        private void OpenAllStreamOverlaysInSettings()
        {
            if (streamLayoutPanel == null || streamLayoutPanel.Controls.Count == 0)
                return;

            // Kleine Verzögerung, damit alles geladen ist
            System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
            timer.Interval = 100;
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                timer.Dispose();

                foreach (Control control in streamLayoutPanel.Controls)
                {
                    if (control is StreamPanel panel && panel.StreamOverlay != null)
                    {
                        // NUR öffnen, wenn die URL leer ist
                        if (string.IsNullOrWhiteSpace(panel.StreamUrl))
                        {
                            Console.WriteLine($"Opening StreamOverlay in Settings mode for empty panel");
                            panel.StreamOverlay.SetState(StreamOverlay.BarState.Settings, false);
                        }
                        else
                        {
                            Console.WriteLine($"Panel has URL '{panel.StreamUrl}' - keeping overlay collapsed");
                        }
                    }
                }
            };
            timer.Start();
        }
        private void UpdateStreamUrlsList()
        {
            streamUrls.Clear();

            foreach (Control control in streamLayoutPanel.Controls)
            {
                if (control is StreamPanel panel)
                {
                    streamUrls.Add(panel.StreamUrl ?? "");
                }
            }

            Console.WriteLine($"Stream URLs updated: {streamUrls.Count} URLs");
        }
        private bool HasActiveStreams()
        {
            return streamLayoutPanel.Controls.OfType<StreamPanel>()
                .Any(p => !string.IsNullOrWhiteSpace(p.StreamUrl));
        }
        private void UpdateStreamLayoutPosition()
        {
            if (streamLayoutPanel == null || lblTitle == null) return;

            int x = OUTER_MARGIN;
            int y = lblTitle.Bottom + TOP_MARGIN;
            int width = this.ClientSize.Width - (2 * OUTER_MARGIN);
            int height = this.ClientSize.Height - y - OUTER_MARGIN;

            streamLayoutPanel.Location = new Point(x, y);
            streamLayoutPanel.Size = new Size(width, height);
        }

        // ========== 4. STREAM EVENTS ==========
        private void OnStreamAdded(object sender, string streamUrl)
        {
            Console.WriteLine($"Stream hinzugefügt: {streamUrl}");
            hasActiveStreams = true;

            if (!isExpanded)
            {
                AnimateTitleBarHeight(TOP_BAR_EXPANDED_HEIGHT);
                isExpanded = true;
            }

            StartInactivityTimerIfNeeded();
            UpdateStreamUrlsList();
        }
        private void OnStreamUrlChanged(object sender, string newUrl)
        {
            Console.WriteLine($"Stream URL geändert: {newUrl}");

            if (string.IsNullOrWhiteSpace(newUrl))
            {
                OnStreamRemoved(sender, EventArgs.Empty);
            }
            else
            {
                if (!isExpanded)
                {
                    AnimateTitleBarHeight(TOP_BAR_EXPANDED_HEIGHT);
                    isExpanded = true;
                }

                StartInactivityTimerIfNeeded();
            }
            UpdateStreamUrlsList();
        }
        private void OnStreamRemoved(object sender, EventArgs e)
        {
            UpdateStreamUrlsList();
            if (!HasActiveStreams())
            {
                hasActiveStreams = false;
                if (!isExpanded)
                {
                    AnimateTitleBarHeight(TOP_BAR_EXPANDED_HEIGHT);
                    isExpanded = true;
                }
                inactivityTimer.Stop();
            }
        }

        // ========== 5. LAYOUT MANAGEMENT ==========
        private void CmbLayout_SelectedIndexChanged()
        {
            if (cmbLayout.SelectedItem == null) return;

            var layout = cmbLayout.SelectedItem.ToString();
            var layoutDict = new Dictionary<string, (int rows, int cols)>
            {
                {"1x1", (1, 1)}, {"1x2", (1, 2)}, {"2x1", (2, 1)}, {"2x2", (2, 2)},
                {"2x3", (2, 3)}, {"3x2", (3, 2)}, {"3x3", (3, 3)}, {"1x3", (1, 3)},
                {"3x1", (3, 1)}, {"4x1", (4, 1)}, {"1x4", (1, 4)}, {"4x2", (4, 2)},
                {"2x4", (2, 4)}, {"4x3", (4, 3)}, {"3x4", (3, 4)}, {"4x4", (4, 4)}
            };

            if (layoutDict.TryGetValue(layout, out var dimensions))
            {
                UpdateStreamUrlsList();
                rows = dimensions.rows;
                columns = dimensions.cols;
                UpdateStreamLayout();
                NotifyAllFloatingBars();

                OpenAllStreamOverlaysInSettings();
            }
        }
        private void NotifyAllFloatingBars()
        {
            foreach (Control control in streamLayoutPanel.Controls)
            {
                if (control is StreamPanel panel)
                {
                    panel.UpdateStreamOverlayButtons();
                }
            }
        }

        // ========== 6. FULLSCREEN METHODS ==========
        public void ToggleStreamFullscreen(StreamPanel panel)
        {
            if (IsLayoutOneByOne())
            {
                Console.WriteLine("Layout is 1x1 - fullscreen not possible");
                return;
            }

            if (!isFullscreenMode)
                EnterStreamFullscreen(panel);
            else if (streamPanel == panel)
                ExitStreamFullscreen();
            else if (isFullscreenMode && streamPanel != panel)
            {
                ExitStreamFullscreen();
                EnterStreamFullscreen(panel);
            }
        }
        public bool IsLayoutOneByOne() => rows == 1 && columns == 1;
        private void EnterStreamFullscreen(StreamPanel panel)
        {
            try
            {
                Console.WriteLine($"Entering fullscreen for panel");

                SaveCurrentLayout();

                streamPanel = panel;
                fullscreenPanelOriginalParent = panel.Parent;

                var position = streamLayoutPanel.GetPositionFromControl(panel);
                fullscreenPanelOriginalRow = position.Row;
                fullscreenPanelOriginalColumn = position.Column;

                streamLayoutPanel.Controls.Remove(panel);

                foreach (Control control in streamLayoutPanel.Controls)
                {
                    control.Visible = false;
                }

                streamLayoutPanel.SuspendLayout();
                streamLayoutPanel.RowCount = 1;
                streamLayoutPanel.ColumnCount = 1;
                streamLayoutPanel.RowStyles.Clear();
                streamLayoutPanel.ColumnStyles.Clear();
                streamLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                streamLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

                streamLayoutPanel.Controls.Add(panel, 0, 0);
                panel.Dock = DockStyle.Fill;
                streamLayoutPanel.ResumeLayout(true);

                if (panel.StreamOverlay != null)
                {
                    panel.StreamOverlay.Visible = true;
                    panel.StreamOverlay.BringToFront();
                    panel.StreamOverlay.UpdatePosition();
                }

                isFullscreenMode = true;
                Console.WriteLine("Entered fullscreen mode");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error entering fullscreen: {ex.Message}");
                ExitStreamFullscreen();
            }
        }
        private void ExitStreamFullscreen()
        {
            try
            {
                if (streamPanel == null) return;

                Console.WriteLine("Exiting fullscreen");

                streamLayoutPanel.Controls.Remove(streamPanel);
                RestoreSavedLayout();

                streamLayoutPanel.Controls.Add(streamPanel,
                    fullscreenPanelOriginalColumn, fullscreenPanelOriginalRow);
                streamPanel.Dock = DockStyle.Fill;

                foreach (Control control in streamLayoutPanel.Controls)
                {
                    control.Visible = true;
                }

                if (streamPanel.StreamOverlay != null)
                {
                    streamPanel.StreamOverlay.Visible = true;
                    streamPanel.StreamOverlay.UpdatePosition();
                }

                streamPanel = null;
                isFullscreenMode = false;
                Console.WriteLine("Exited fullscreen mode");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error exiting fullscreen: {ex.Message}");
            }
        }

        // ========== 7. LAYOUT SAVE/RESTORE ==========
        private void SaveCurrentLayout()
        {
            fullscreenOriginalLayout = new TableLayoutPanelLayout
            {
                RowCount = streamLayoutPanel.RowCount,
                ColumnCount = streamLayoutPanel.ColumnCount
            };

            foreach (RowStyle style in streamLayoutPanel.RowStyles)
            {
                fullscreenOriginalLayout.RowStyles.Add(new RowStyle(style.SizeType, style.Height));
            }

            foreach (ColumnStyle style in streamLayoutPanel.ColumnStyles)
            {
                fullscreenOriginalLayout.ColumnStyles.Add(new ColumnStyle(style.SizeType, style.Width));
            }

            foreach (Control control in streamLayoutPanel.Controls)
            {
                var position = streamLayoutPanel.GetPositionFromControl(control);
                fullscreenOriginalLayout.ControlPositions[control] = (position.Row, position.Column);
            }
        }
        private void RestoreSavedLayout()
        {
            if (fullscreenOriginalLayout == null) return;

            streamLayoutPanel.SuspendLayout();

            streamLayoutPanel.RowCount = fullscreenOriginalLayout.RowCount;
            streamLayoutPanel.ColumnCount = fullscreenOriginalLayout.ColumnCount;

            streamLayoutPanel.RowStyles.Clear();
            foreach (var style in fullscreenOriginalLayout.RowStyles)
            {
                streamLayoutPanel.RowStyles.Add(new RowStyle(style.SizeType, style.Height));
            }

            streamLayoutPanel.ColumnStyles.Clear();
            foreach (var style in fullscreenOriginalLayout.ColumnStyles)
            {
                streamLayoutPanel.ColumnStyles.Add(new ColumnStyle(style.SizeType, style.Width));
            }

            streamLayoutPanel.ResumeLayout(true);
        }

        // ========== 8. EVENT HANDLERS ==========
        private void MainForm_Resize(object sender, EventArgs e)
        {
            UpdateStreamLayoutPosition();

            if (lblTitle != null)
            {
                lblTitle.Width = this.ClientSize.Width;
                lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            }
        }

        // ========== 9. DISPOSE ==========
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SleepPreventer.AllowSleep();
            inactivityTimer?.Dispose();
            base.OnFormClosing(e);
        }
    }
}