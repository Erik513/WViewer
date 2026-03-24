using System;
using System.Drawing;
using System.Security.Policy;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Helpers;
using WViewer.Helpers.UI;

namespace WViewer
{
    public class StreamOverlay : Panel
    {
        // ========== ENUMS & PROPERTIES ==========
        public enum BarState { Collapsed, Expanded, Settings }
        public BarState CurrentState { get; private set; } = BarState.Collapsed;

        public int CollapsedHeight { get; set; } = 30;
        public int CollapsedWidth { get; set; } = 6;
        public int ExpandedWidth { get; set; } = 120;
        public int ExpandedHeight { get; set; } = 30;
        public int HoverDelayMs { get; set; } = 500;
        public int TimeUntilCollapseMs { get; set; } = 3000;

        // ========== EVENTS ==========
        public event EventHandler<BarState> StateChanged;
        public event EventHandler FullscreenRequested;
        public event EventHandler EditRequested;
        public event EventHandler RefreshRequested;
        public event EventHandler<string> SettingsSaved;

        // ========== FIELDS ==========
        // Timers
        private Timer hoverTimer;
        private Timer collapseTimer;
        private bool isMouseOver = false;
        private DateTime mouseEnterTime;
        private DateTime mouseLeaveTime;

        // Expanded UI
        private TableLayoutPanel tlpExpanded;
        private Button btnFullscreen, btnEdit, btnRefresh;

        // Settings UI
        private Panel settingsPanel;
        private TableLayoutPanel tlpSettings, tlpSettingsButtons;
        private Button btnClose, btnSave;
        private TextBox textBox;
        private string textBoxPlaceholder = "";
        private string originalUrl = "";
        private bool isUrlValid = false;

        private int baseExpandedWidth = 40; // Grundbreite für einen Button
        private int buttonWidth = 28; // Breite eines Buttons
        private int buttonHeight = 28; // Höhe eines Buttons
        private int paddingTotal = 10; // Gesamt-Padding (links+rechts)

        private const float SETTINGS_SIZE_PERCENT = 0.8f; // 80% der Parent-Größe

        // ========== CONSTRUCTOR ==========
        public StreamOverlay()
        {
            InitializeComponent();
            InitializeTimers();
            InitializeMouseTracking();
            SetState(BarState.Collapsed, false);
        }
        // ========== 1. INITIALIZATION ==========
        private void InitializeComponent()
        {
            this.Size = new Size(CollapsedWidth, CollapsedHeight);
            this.BackColor = Color.FromArgb(180, 50, 50, 50);
            this.Cursor = Cursors.Hand;
            this.Visible = true;
            this.DoubleBuffered = true;

            this.Paint += FloatingBar_Paint;

            this.MouseEnter += (s, e) =>
            {
                isMouseOver = true;

                if (CurrentState == BarState.Collapsed)
                {
                    mouseEnterTime = DateTime.Now;
                    hoverTimer.Start();
                    this.BackColor = Color.FromArgb(220, 70, 70, 70);
                    this.Invalidate();
                }
                else if (CurrentState == BarState.Expanded)
                {
                    // Wenn Maus zurückkommt, Timer stoppen
                    collapseTimer.Stop();
                }
            };

            this.MouseLeave += (s, e) =>
            {
                isMouseOver = false;
                mouseLeaveTime = DateTime.Now; // <-- Zeitpunkt speichern

                if (CurrentState == BarState.Collapsed)
                {
                    hoverTimer.Stop();
                    this.BackColor = Color.FromArgb(180, 50, 50, 50);
                    this.Invalidate();
                }
                else if (CurrentState == BarState.Expanded)
                {
                    // Starte Auto-Collapse Timer nur wenn wirklich nichts mehr berührt wird
                    CheckIfMouseReallyLeft();
                }
            };

            // Parent-Änderungen überwachen
            this.ParentChanged += (s, e) =>
            {
                if (this.Parent != null)
                {
                    this.Parent.SizeChanged += Parent_SizeChanged;
                }
            };
            this.Click += (s, e) =>
            {
                if (CurrentState == BarState.Collapsed)
                {
                    Console.WriteLine("FloatingBar clicked in collapsed state!");
                    EditRequested?.Invoke(this, EventArgs.Empty);
                    SetState(BarState.Settings, false);
                }
            };
        }
        private void InitializeTimers()
        {
            hoverTimer = new Timer { Interval = 100 };
            hoverTimer.Tick += (s, e) =>
            {
                if (isMouseOver && CurrentState == BarState.Collapsed)
                {
                    if ((DateTime.Now - mouseEnterTime).TotalMilliseconds >= HoverDelayMs)
                    {
                        SetState(BarState.Expanded, true);
                        hoverTimer.Stop();
                    }
                }
            };

            collapseTimer = new Timer { Interval = 100 }; // Check alle 100ms
            collapseTimer.Tick += (s, e) =>
            {
                if (CurrentState == BarState.Expanded && !isMouseOver)
                {
                    // Prüfe, wie lange die Maus schon weg ist
                    if ((DateTime.Now - mouseLeaveTime).TotalMilliseconds >= TimeUntilCollapseMs) // 5 Sekunden
                    {
                        Console.WriteLine("Auto-collapsing after 5 seconds of inactivity");
                        SetState(BarState.Collapsed, true);
                        collapseTimer.Stop();
                    }
                }
            };
        }
        private void InitializeMouseTracking()
        {
            // Timer für regelmäßige Mouse-Checks
            var mouseCheckTimer = new Timer { Interval = 200 };
            mouseCheckTimer.Tick += (s, e) =>
            {
                if (CurrentState == BarState.Expanded)
                {
                    Point mousePos = this.PointToClient(Cursor.Position);
                    bool mouseInside = this.ClientRectangle.Contains(mousePos);

                    if (mouseInside && !isMouseOver)
                    {
                        // Maus ist neu eingetreten
                        isMouseOver = true;
                        collapseTimer.Stop();
                        Console.WriteLine("Mouse entered (timer check)");
                    }
                    else if (!mouseInside && isMouseOver)
                    {
                        // Maus ist neu verlassen
                        isMouseOver = false;
                        mouseLeaveTime = DateTime.Now;
                        collapseTimer.Start();
                        Console.WriteLine("Mouse left (timer check), starting collapse timer");
                    }
                }
            };

            // Timer starten
            mouseCheckTimer.Start();

            // Den Timer in der Dispose-Methode auch aufräumen
            this.Disposed += (s, e) => mouseCheckTimer.Dispose();
        }

        // ========== 2. STATE MANAGEMENT ==========
        public void SetState(BarState newState, bool animate = true)
        {
            if (CurrentState == newState) return;

            // Settings-Overlay entfernen, wenn wir Settings verlassen
            if (CurrentState == BarState.Settings && newState != BarState.Settings)
            {
                RemoveSettingsOverlay();
            }

            var oldState = CurrentState;

            // VOR dem Zustandswechsel die Zielgröße berechnen
            if (newState == BarState.Expanded)
            {
                // Bereits hier die Button-Sichtbarkeit für die Größenberechnung ermitteln
                bool hasStream = !string.IsNullOrEmpty(GetCurrentStreamUrl());
                bool isOneByOneLayout = IsParentLayoutOneByOne();

                // Wir speichern diese Werte temporär für ShowState
                _tempHasStream = hasStream;
                _tempIsOneByOne = isOneByOneLayout;
            }

            CurrentState = newState;

            // Timer-Management
            hoverTimer.Stop();
            collapseTimer.Stop();

            // Mouse-Status zurücksetzen
            if (newState != BarState.Expanded)
            {
                isMouseOver = false;
            }

            Console.WriteLine($"State change: {oldState} -> {newState}, animate: {animate}");

            switch (newState)
            {
                case BarState.Collapsed:
                    ShowCollapsed(animate);
                    break;

                case BarState.Expanded:
                    ShowExpanded(animate);
                    // Starte den Collapse-Timer nur wenn Maus nicht schon da ist
                    if (!isMouseOver)
                    {
                        mouseLeaveTime = DateTime.Now;
                        collapseTimer.Start();
                    }
                    break;

                case BarState.Settings:
                    ShowSettings();
                    break;
            }

            StateChanged?.Invoke(this, newState);
        }

        // Temporäre Variablen für die Größenberechnung
        private bool _tempHasStream = false;
        private bool _tempIsOneByOne = false;
        private void ShowCollapsed(bool animate) => ShowState(CollapsedWidth, CollapsedHeight, animate);
        private void ShowExpanded(bool animate) => ShowState(ExpandedWidth, ExpandedHeight, animate);
        private void ShowState(int width, int height, bool animate)
        {
            Console.WriteLine($"ShowState called: {width}x{height}, animate: {animate}");

            Size targetSize;

            if (CurrentState == BarState.Expanded)
            {
                height = CollapsedHeight; // Immer 30px Höhe

                // Beim Expanded: Berechne die tatsächliche Zielgröße basierend auf sichtbaren Buttons
                bool hasStream = !string.IsNullOrEmpty(GetCurrentStreamUrl());
                bool isOneByOneLayout = IsParentLayoutOneByOne();

                int visibleButtons = 1; // Edit ist immer sichtbar
                if (hasStream) visibleButtons++; // Refresh ist sichtbar wenn Stream vorhanden
                if (hasStream && !isOneByOneLayout) visibleButtons++; // Fullscreen zusätzlich

                // Zielbreite basierend auf Anzahl der sichtbaren Buttons
                int targetWidth = (visibleButtons * buttonWidth) + paddingTotal + 4;

                Console.WriteLine($"Expanded: {visibleButtons} buttons visible -> target width: {targetWidth}px");

                targetSize = new Size(targetWidth, height);
            }
            else // Collapsed
            {
                targetSize = new Size(CollapsedWidth, CollapsedHeight);
            }

            Point targetLocation = CalculatePositionForSize(targetSize);

            Console.WriteLine($"Target: Size={targetSize}, Location={targetLocation}");

            if (animate && this.Size != targetSize)
            {
                AnimateToState(targetSize, targetLocation, () =>
                {
                    // Nach der Animation: Buttons erstellen
                    CreateControlsForState(CurrentState);
                    UpdateVisualState();
                });
            }
            else
            {
                this.Size = targetSize;
                this.Location = targetLocation;
                CreateControlsForState(CurrentState);
                UpdateVisualState();
            }
        }
        private void UpdateVisualState()
        {
            switch (CurrentState)
            {
                case BarState.Collapsed:
                    this.BackColor = Color.FromArgb(180, 50, 50, 50);
                    break;
                case BarState.Expanded:
                    this.BackColor = Color.FromArgb(200, 60, 60, 60);
                    break;
            }
            this.Invalidate();
        }
        private void AnimateToState(Size targetSize, Point targetLocation, Action onComplete)
        {
            Console.WriteLine($"AnimateToState: from {this.Size} to {targetSize}, from {this.Location} to {targetLocation}");

            // Rahmen während Animation ausblenden
            this.Paint -= FloatingBar_Paint;

            // Bei Expanded: Höhe bleibt gleich, nur Breite animieren
            bool isExpanding = targetSize.Width > this.Width;
            int steps = 8; // Weniger Schritte für flüssigere Animation
            int duration = 120; // Kürzere Dauer
            int stepTime = Math.Max(1, duration / steps);

            // Nur Breite animieren (Höhe bleibt bei Expanded gleich)
            int startWidth = this.Width;
            int targetWidth = targetSize.Width;
            int stepWidth = (targetWidth - startWidth) / steps;

            // Position nur X animieren
            int startX = this.Left;
            int targetX = targetLocation.X;
            int stepX = (targetX - startX) / steps;

            var animationTimer = new Timer { Interval = stepTime };
            int currentStep = 0;

            animationTimer.Tick += (s, e) =>
            {
                if (currentStep >= steps)
                {
                    animationTimer.Stop();
                    animationTimer.Dispose();

                    // Finale Größe und Position
                    this.Size = targetSize;
                    this.Location = targetLocation;

                    // Rahmen wieder aktivieren
                    this.Paint += FloatingBar_Paint;
                    this.Invalidate();

                    onComplete?.Invoke();
                    return;
                }

                // Sanfte Interpolation für flüssigere Animation
                float progress = (float)currentStep / steps;

                if (isExpanding)
                {
                    // Beim Expandieren: Lineare Animation
                    this.Width = startWidth + (stepWidth * currentStep);
                    this.Left = startX + (stepX * currentStep);
                }
                else
                {
                    // Beim Kollabieren: Etwas schnellere Animation
                    this.Width = targetWidth + (int)((startWidth - targetWidth) * (1 - progress));
                    this.Left = targetX + (int)((startX - targetX) * (1 - progress));
                }

                // Neu zeichnen
                this.Invalidate();

                currentStep++;
            };

            animationTimer.Start();
        }

        // ========== 3. POSITIONING ==========
        private Point CalculatePositionForSize(Size size)
        {
            if (this.Parent == null)
                return new Point(5, 0);

            int x = 5;
            int y = 5;

            y = Math.Max(5, Math.Min(y, this.Parent.ClientSize.Height - size.Height - 5));
            return new Point(x, y);
        }
        private Point CalculateSettingsPosition(Size size)
        {
            if (this.Parent == null)
                return new Point(0, 0);

            int x = (this.Parent.ClientSize.Width - size.Width) / 2;
            int y = (this.Parent.ClientSize.Height - size.Height) / 2;

            return new Point(x, y);
        }

        public void SetPosition(int parentHeight)
        {
            if (this.Parent == null) return;

            this.Size = new Size(CollapsedWidth, CollapsedHeight);
            this.Top = 5;
            this.Left = 5;
        }
        public void UpdatePosition()
        {
            Console.WriteLine($"UpdatePosition - State: {CurrentState}, Parent: {this.Parent?.GetType().Name ?? "null"}");

            if (this.Parent == null) return;

            if (CurrentState != BarState.Settings)
            {
                Point newLocation = CalculatePositionForSize(this.Size);
                this.Location = newLocation;
            }

            // Settings-Overlay mit prozentualer Größe und mittiger Position
            if (CurrentState == BarState.Settings && settingsPanel != null && !settingsPanel.IsDisposed)
            {
                // Größe basierend auf Parent berechnen (80%)
                int parentWidth = this.Parent.ClientSize.Width;
                int parentHeight = this.Parent.ClientSize.Height;

                int newWidth = (int)(parentWidth * SETTINGS_SIZE_PERCENT);
                int newHeight = (int)(parentHeight * SETTINGS_SIZE_PERCENT);

                newWidth = Math.Min(newWidth, parentWidth);
                newHeight = Math.Min(newHeight, parentHeight);

                // NUR aktualisieren wenn sich die Größe wirklich geändert hat
                if (settingsPanel.Size.Width != newWidth || settingsPanel.Size.Height != newHeight)
                {
                    settingsPanel.Size = new Size(newWidth, newHeight);
                    Console.WriteLine($"Settings panel resized to: {newWidth}x{newHeight}");
                }

                // Position berechnen
                int x = (parentWidth - newWidth) / 2;
                int y = (parentHeight - newHeight) / 2;

                // NUR aktualisieren wenn sich die Position wirklich geändert hat
                if (settingsPanel.Location.X != x || settingsPanel.Location.Y != y)
                {
                    settingsPanel.Location = new Point(x, y);
                    Console.WriteLine($"Settings panel positioned to: ({x},{y})");
                }

                settingsPanel.BringToFront();
            }
        }
        private void Parent_SizeChanged(object sender, EventArgs e)
        {
            UpdatePosition();
        }
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            Console.WriteLine($"OnParentChanged: {this.Parent?.GetType().Name ?? "null"}");
            if (this.Parent != null)
            {
                UpdatePosition();
            }
        }

        // ========== 4. MOUSE HANDLING ==========
        private void CheckIfMouseReallyLeft()
        {
            // Warte kurz, da MouseLeave manchmal zu früh kommt
            var timer = new Timer { Interval = 100 };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                timer.Dispose();

                // Hole die aktuelle Mausposition relativ zu diesem Control
                Point mousePos = this.PointToClient(Cursor.Position);

                // Prüfe ob Maus innerhalb dieses Controls oder seiner Children ist
                bool mouseOverControl = this.ClientRectangle.Contains(mousePos);

                if (!mouseOverControl)
                {
                    // Maus ist wirklich weg
                    isMouseOver = false;
                    mouseLeaveTime = DateTime.Now;

                    if (CurrentState == BarState.Expanded)
                    {
                        collapseTimer.Start();
                    }
                }
                else
                {
                    // Maus ist immer noch über dem Control
                    isMouseOver = true;
                    collapseTimer.Stop();
                }
            };
            timer.Start();
        }

        // ========== 5. EXPANDED STATE UI ==========
        private void CreateControlsForState(BarState state)
        {
            Console.WriteLine($"CreateControlsForState: {state}");

            // ALLE bestehenden Controls entfernen
            this.Controls.Clear();

            if (state == BarState.Collapsed)
            {
                // Keine Controls für Collapsed
                return;
            }

            if (state == BarState.Expanded)
            {
                // DIREKT auf this (dem Haupt-Panel) die Controls hinzufügen
                CreateExpandedControls();
                Console.WriteLine($"Expanded controls created, panel size: {this.Size}");
            }
        }
        private void CreateExpandedControls()
        {
            Console.WriteLine("CreateExpandedControls");

            // Zuerst die Buttons erstellen (für Größenberechnung)
            int buttonSize = 25;

            // BUTTON 1: Edit (immer sichtbar)
            btnEdit = UIStyles.Buttons.CreateStandard("✏️", "Edit Stream", new Size(buttonSize, buttonSize));
            btnEdit.Dock = DockStyle.Fill;
            btnEdit.Margin = new Padding(1);
            btnEdit.Click += (s, e) =>
            {
                EditRequested?.Invoke(this, EventArgs.Empty);
                SetState(BarState.Settings, false);
            };

            // BUTTON 2: Refresh (nur sichtbar wenn Stream vorhanden)
            btnRefresh = UIStyles.Buttons.CreateStandard("🔄", "Refresh Stream", new Size(buttonSize, buttonSize));
            btnRefresh.Dock = DockStyle.Fill;
            btnRefresh.Margin = new Padding(1);
            btnRefresh.Click += (s, e) =>
            {
                RefreshRequested?.Invoke(this, EventArgs.Empty);
                SetState(BarState.Collapsed, true);
            };

            // BUTTON 3: Fullscreen
            btnFullscreen = UIStyles.Buttons.CreateStandard("⛶", "Fullscreen", new Size(buttonSize, buttonSize));
            btnFullscreen.Dock = DockStyle.Fill;
            btnFullscreen.Margin = new Padding(1);
            btnFullscreen.Click += (s, e) =>
            {
                FullscreenRequested?.Invoke(this, EventArgs.Empty);
                SetState(BarState.Collapsed, true);
            };

            // Sichtbarkeit basierend auf aktuellem Zustand setzen
            bool hasStream = !string.IsNullOrEmpty(GetCurrentStreamUrl());
            bool isOneByOneLayout = IsParentLayoutOneByOne();

            btnRefresh.Visible = hasStream;
            btnFullscreen.Visible = hasStream && !isOneByOneLayout;

            // Anzahl der sichtbaren Buttons ermitteln
            int visibleButtons = 1; // Edit ist immer sichtbar
            if (btnRefresh.Visible) visibleButtons++;
            if (btnFullscreen.Visible) visibleButtons++;

            // ExpandedWidth dynamisch berechnen
            int newExpandedWidth = (visibleButtons * buttonWidth) + paddingTotal;

            // HORIZONTALES LAYOUT: 1x3 TableLayoutPanel (alle 3 Spalten, aber unsichtbare werden ausgeblendet)
            tlpExpanded = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(2),
                Margin = new Padding(0),
                BackColor = Color.Transparent
            };

            // Spalten für sichtbare Buttons konfigurieren
            ConfigureColumnStyles(visibleButtons);

            // Buttons zum Layout hinzufügen (alle 3, aber unsichtbare werden später ausgeblendet)
            tlpExpanded.Controls.Add(btnEdit, 0, 0);
            tlpExpanded.Controls.Add(btnRefresh, 1, 0);
            tlpExpanded.Controls.Add(btnFullscreen, 2, 0);

            // DIREKT zum Haupt-Panel hinzufügen
            this.Controls.Add(tlpExpanded);

            // FloatingBar-Größe setzen (etwas größer als tlpExpanded)
            this.Size = new Size(newExpandedWidth + 4, CollapsedHeight + 2); // +4 für etwas Spielraum

            // Position aktualisieren
            UpdatePosition();
        }
        private void ConfigureColumnStyles(int visibleButtons)
        {
            tlpExpanded.ColumnStyles.Clear();

            switch (visibleButtons)
            {
                case 1: // btnEdit (Immer min sichtbar)
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
                    break;
                case 2: // btnEdit + btnRefresh (Wenn Link existiert)
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
                    break;
                case 3: // btnEdit + btnRefresh + btnfullScreen (Wenn Link existiert & Layout nicht 1x1 ist)
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
                    tlpExpanded.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
                    break;
            }
        }
        public void UpdateButtonVisibility()
        {
            bool hasStream = !string.IsNullOrEmpty(GetCurrentStreamUrl());
            bool isOneByOneLayout = IsParentLayoutOneByOne();

            Console.WriteLine($"Updating button visibility - HasStream: {hasStream}, IsOneByOne: {isOneByOneLayout}");

            bool oldRefreshVisible = btnRefresh?.Visible ?? false;
            bool oldFullscreenVisible = btnFullscreen?.Visible ?? false;

            // Neue Sichtbarkeit setzen
            if (btnRefresh != null)
                btnRefresh.Visible = hasStream;

            if (btnFullscreen != null)
                btnFullscreen.Visible = hasStream && !isOneByOneLayout;

            // Prüfen ob sich etwas geändert hat
            bool refreshChanged = (btnRefresh?.Visible ?? false) != oldRefreshVisible;
            bool fullscreenChanged = (btnFullscreen?.Visible ?? false) != oldFullscreenVisible;

            if (refreshChanged || fullscreenChanged)
            {
                // Anzahl der sichtbaren Buttons neu berechnen
                int visibleButtons = 1; // Edit
                if (btnRefresh.Visible) visibleButtons++;
                if (btnFullscreen.Visible) visibleButtons++;

                Console.WriteLine($"Visible buttons changed to: {visibleButtons}");

                // Layout und Größe anpassen
                if (tlpExpanded != null)
                {
                    ConfigureColumnStyles(visibleButtons);

                    // NUR wenn wir im Expanded-Zustand sind, Größe direkt anpassen
                    if (CurrentState == BarState.Expanded)
                    {
                        int newExpandedWidth = (visibleButtons * buttonWidth) + paddingTotal + 4;

                        // Sanfte Größenänderung ohne Animation
                        this.Size = new Size(newExpandedWidth, CollapsedHeight);
                        UpdatePosition();

                        Console.WriteLine($"Resized Expanded bar to: {newExpandedWidth}px");
                    }
                }
            }
        }      
        private bool IsParentLayoutOneByOne()
        {
            if (this.Parent == null) return false;

            // Suche nach der MainForm
            var mainForm = this.FindForm() as MainForm;
            if (mainForm != null)
            {
                // Hier müsstest du eine Methode in IntegratedMainForm hinzufügen,
                // die abfragt, ob das aktuelle Layout 1x1 ist
                return mainForm.IsLayoutOneByOne();
            }

            return false;
        }
        public void RefreshButtonVisibility()
        {
            UpdateButtonVisibility();
            // Wenn wir im Expanded-Zustand sind, direkt die Größe anpassen
            if (CurrentState == BarState.Expanded && tlpExpanded != null)
            {
                int visibleButtons = 1;
                if (btnRefresh.Visible) visibleButtons++;
                if (btnFullscreen.Visible) visibleButtons++;

                int newExpandedWidth = (visibleButtons * buttonWidth) + paddingTotal + 4;

                if (this.Width != newExpandedWidth)
                {
                    this.Size = new Size(newExpandedWidth, CollapsedHeight);
                    UpdatePosition();
                }
            }
        }
        public void SetFullscreenButtonVisible(bool visible)
        {
            if (btnFullscreen != null)
            {
                btnFullscreen.Visible = visible;

                // Optional: Layout anpassen wenn Button unsichtbar
                if (!visible && tlpExpanded != null)
                {
                    // Wenn Fullscreen-Button unsichtbar, verteile den Platz auf andere Buttons
                    tlpExpanded.RowStyles.Clear();
                    tlpExpanded.RowStyles.Add(new RowStyle(SizeType.Percent, 50f)); // Edit
                    tlpExpanded.RowStyles.Add(new RowStyle(SizeType.Percent, 50f)); // Refresh
                                                                                    // Fullscreen-Button Zeile bleibt, ist aber unsichtbar
                }
                else if (visible && tlpExpanded != null)
                {
                    // Normales Layout wiederherstellen
                    tlpExpanded.RowStyles.Clear();
                    tlpExpanded.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));
                    tlpExpanded.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));
                    tlpExpanded.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33f));
                }
            }
        }
        private void RemoveCurrentContent()
        {
            // Einfach alle Controls entfernen - Dispose passiert automatisch
            this.Controls.Clear();

            // Variablen zurücksetzen
            tlpExpanded = null;
            btnFullscreen = btnEdit = btnRefresh = null;
        }

        // ========== 6. SETTINGS STATE UI ==========
        private void ShowSettings()
        {
            Console.WriteLine("ShowSettings called");

            // Original-URL speichern bevor Settings geöffnet werden
            originalUrl = GetCurrentStreamUrl();

            // FloatingBar selbst auf Collapsed setzen (aber ohne Animation)
            Size collapsedSize = new Size(CollapsedWidth, CollapsedHeight);
            Point collapsedLocation = CalculatePositionForSize(collapsedSize);

            this.Size = collapsedSize;
            this.Location = collapsedLocation;
            this.BackColor = Color.FromArgb(180, 50, 50, 50);

            RemoveCurrentContent();
            this.Invalidate();

            // Settings-Overlay erstellen
            CreateSettingsOverlay();
        }
        private void CreateSettingsOverlay()
        {
            Console.WriteLine("CreateSettingsOverlay called");

            if (this.Parent == null)
            {
                Console.WriteLine("ERROR: Parent is null!");
                return;
            }

            // WICHTIG: Prüfe ob bereits ein Settings-Panel existiert
            if (settingsPanel != null && !settingsPanel.IsDisposed)
            {
                Console.WriteLine("Settings panel already exists, updating position");
                UpdatePosition();
                return;
            }

            RemoveSettingsOverlay();

            settingsPanel = UIStyles.Panels.CreateDark();
            settingsPanel.BorderStyle = BorderStyle.FixedSingle;
            settingsPanel.Name = "SettingsOverlayPanel"; // WICHTIG: Name für Identifikation

            // Verhindere dass das Panel selbst Drag-Events empfängt
            settingsPanel.AllowDrop = false;

            // Größe wird in UpdatePosition berechnet
            settingsPanel.Size = new Size(200, 150);
            settingsPanel.AutoSize = false;

            // Position wird in UpdatePosition berechnet
            settingsPanel.Location = CalculateSettingsPosition(settingsPanel.Size);

            // Inhalt erstellen
            CreateSettingsContent(settingsPanel);

            this.Parent.Controls.Add(settingsPanel);
            settingsPanel.BringToFront();

            // Direkt UpdatePosition aufrufen
            UpdatePosition();

            Console.WriteLine($"Overlay added to parent. Parent controls: {this.Parent.Controls.Count}");
        }
        private void CreateSettingsContent(Panel container)
        {
            Console.WriteLine($"CreateSettingsContent - Container: {container.Size}");

            // Haupt-TLP: 2 Spalten, 1 Zeile
            tlpSettings = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(1), // Weniger Padding
                Margin = new Padding(0),
                BackColor = UIStyles.Colors.BackgroundDark,
                MinimumSize = Size.Empty
            };

            // Spaltenverteilung: 82% TextBox, 18% Buttons
            tlpSettings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 82f));
            tlpSettings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));

            // Linke Zelle: TextBox
            textBoxPlaceholder = "Enter stream URL here... (leave empty to disable)";
            textBox = UIStyles.TextBoxes.CreateStandard(GetCurrentStreamUrl(), textBoxPlaceholder);
            textBox.Dock = DockStyle.Fill;
            textBox.Multiline = true;
            textBox.MinimumSize = Size.Empty; // Keine Mindestgröße

            // ENTER-Taste zum Speichern
            textBox.KeyDown += TextBox_EnterKeyDown;

            // Text setzen
            string currentUrl = GetCurrentStreamUrl();
            textBox.Text = currentUrl;

            // Initiale Validierung für Save-Button
            ValidateUrlForSaveButton(currentUrl);

            // 1. Custom ContextMenu für Rechtsklick
            textBox.ContextMenuStrip = CreateTextBoxContextMenu();

            // 2. Echtzeit-Validierung während der Eingabe
            textBox.TextChanged += TextBox_TextChanged;
            textBox.KeyDown += TextBox_KeyDown;

            // 3. Drag & Drop für Textbox
            ConfigureTextBoxDragDrop(textBox);

            // 4. Tooltip
            ToolTip toolTip = UIStyles.ToolTips.CreateToolTip();
            toolTip.SetToolTip(textBox, "Right-click for more options");

            // Rechte Zelle: Buttons-TLP
            tlpSettingsButtons = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(1),
                Margin = new Padding(0),
                BackColor = Color.FromArgb(255, 60, 60, 60),
                MinimumSize = Size.Empty,
                AutoSize = true, // AutoSize für bessere Anpassung
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };

            // Zeilenverteilung: 70% Close, 30% Save
            tlpSettingsButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 70f));
            tlpSettingsButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 30f));

            // Close Button
            btnClose = UIStyles.Buttons.CreateStandard("✕", "Close Settings", new Size(30, 30));
            btnClose.Font = UIStyles.Fonts.Icon;
            btnClose.MinimumSize = new Size(20, 20); // Kleinere Mindestgröße
            btnClose.Dock = DockStyle.Fill;
            btnClose.Margin = new Padding(1);
            btnClose.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(originalUrl) && textBox.Text != originalUrl)
                {
                    textBox.Text = originalUrl;
                }
                SetState(BarState.Collapsed, false);
            };

            // Save Button
            btnSave = UIStyles.Buttons.CreatePrimary("💾", "Save Settings", new Size(30, 30));
            btnSave.Font = UIStyles.Fonts.Icon;
            btnSave.MinimumSize = new Size(20, 20); // Kleinere Mindestgröße
            btnSave.Dock = DockStyle.Fill;
            btnSave.Margin = new Padding(1);
            btnSave.Enabled = isUrlValid;
            btnSave.Click += async (s, e) =>
            {
                await SaveSettingsAsync(textBox.Text);
            };

            tlpSettingsButtons.Controls.Add(btnClose, 0, 0);
            tlpSettingsButtons.Controls.Add(btnSave, 0, 1);

            tlpSettings.Controls.Add(textBox, 0, 0);
            tlpSettings.Controls.Add(tlpSettingsButtons, 1, 0);

            container.Controls.Add(tlpSettings);

            // Fokus und Text-Selektion
            this.BeginInvoke(new Action(() =>
            {
                if (textBox != null && !textBox.IsDisposed)
                {
                    textBox.Focus();
                    textBox.SelectAll();
                }
            }));
        }
        private void TextBox_MouseHover(object sender, EventArgs e)
        {
            UIStyles.ToolTips.CreateToolTip("Rightclick for more options");
        }
        private void RemoveSettingsOverlay()
        {
            if (settingsPanel != null)
            {
                if (settingsPanel.Parent != null)
                {
                    settingsPanel.Parent.Controls.Remove(settingsPanel);
                }
                settingsPanel.Dispose();
                settingsPanel = null;
                Console.WriteLine("Settings overlay removed");
            }
        }

        // ========== 7. SETTINGS - VALIDATION ==========
        private string GetCurrentStreamUrl()
        {
            if (this.Parent is StreamPanel streamPanel)
                return streamPanel.StreamUrl ?? "";

            return "";
        }
        private void ValidateUrlForSaveButton(string url)
        {
            Console.WriteLine($"ValidateUrlForSaveButton called with: '{url}'");
            // Prüfen ob es der Platzhaltertext ist
            if (url == textBoxPlaceholder)
            {
                Console.WriteLine("Placeholder text detected - treating as empty");
                isUrlValid = true;
            }
            // Leere URL ist IMMER erlaubt
            if (string.IsNullOrWhiteSpace(url))
            {
                isUrlValid = true;
                Console.WriteLine("Empty URL -> isUrlValid = true");
            }
            else if (url == "Enter stream URL here..." || url == "Enter stream URL here... (leave empty to disable)")
            {
                isUrlValid = true;
                Console.WriteLine("Placeholder text -> isUrlValid = true");
            }
            else
            {
                var (isValid, _, _) = UrlValidator.ValidateAndRepairUrl(url, true);
                isUrlValid = isValid;
                Console.WriteLine($"Non-empty URL '{url}' -> isValid = {isValid}");
            }

            // Save-Button aktivieren/deaktivieren
            if (btnSave != null && !btnSave.IsDisposed)
            {
                btnSave.Enabled = isUrlValid;
                Console.WriteLine($"Save button enabled: {btnSave.Enabled}");
            }
        }
        
        
        
        
        // ========== 8. SETTINGS - SAVE ==========
        private async Task SaveSettingsAsync(string newUrl)
        {
            // Prüfen ob es der Platzhaltertext ist
            if (newUrl == textBoxPlaceholder)
            {
                newUrl = ""; // Als leeren String behandeln
            }
            Console.WriteLine("========== STREAMOVERLAY SAVE START ==========");
            Console.WriteLine($"newUrl: '{newUrl}'");
            Console.WriteLine($"isUrlValid: {isUrlValid}");
            Console.WriteLine($"CurrentState before save: {CurrentState}");
            Console.WriteLine($"btnSave.Enabled: {btnSave?.Enabled}");

            if (!isUrlValid)
            {
                Console.WriteLine("ERROR: isUrlValid is false, cannot save");
                ErrorNotification.ShowError(
                    "Cannot save invalid URL. Please enter a valid URL first.",
                    "Invalid URL",
                    this);
                return;
            }

            try
            {
                btnSave.Enabled = false;

                await Task.Delay(100);

                Console.WriteLine($"Invoking SettingsSaved with: '{newUrl}'");
                Console.WriteLine($"SettingsSaved event has handlers: {SettingsSaved?.GetInvocationList()?.Length ?? 0}");

                // Event auslösen
                SettingsSaved?.Invoke(this, newUrl);
                Console.WriteLine("SettingsSaved event invoked successfully");

                // Settings-Panel schließen
                Console.WriteLine("Calling SetState to Collapsed...");
                SetState(BarState.Collapsed, false);
                Console.WriteLine($"SetState completed. CurrentState now: {CurrentState}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ERROR in SaveSettingsAsync: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");

                ErrorNotification.ShowError(
                    $"Error saving settings: {ex.Message}",
                    "Save Error",
                    this);

                btnSave.Enabled = true;
            }

            Console.WriteLine("========== STREAMOVERLAY SAVE END ==========");
        }
        
        
        
        // ========== 9. SETTINGS - TEXTBOX CONTEXT MENU ==========
        private ContextMenuStrip CreateTextBoxContextMenu()
        {
            var contextMenu = new ContextMenuStrip();
            contextMenu.ShowImageMargin = false; // WICHTIG: Image-Spalte ausblenden
            contextMenu.ShowCheckMargin = false; // Auch Check-Spalte ausblenden

            // Paste from Clipboard - OHNE Image
            var pasteItem = new ToolStripMenuItem("Paste from Clipboard");
            pasteItem.Click += (s, e) => PasteFromClipboard();

            // Copy ALL content - OHNE Image
            var copyItem = new ToolStripMenuItem("Copy All");
            copyItem.Click += (s, e) => CopyAllToClipboard();

            // Copy Selection - OHNE Image
            var copySelectionItem = new ToolStripMenuItem("Copy Selection");
            copySelectionItem.Click += (s, e) => CopySelectionToClipboard();

            // Open in Browser - OHNE Image
            var openInBrowserItem = new ToolStripMenuItem("Open in Browser");
            openInBrowserItem.Click += (s, e) => OpenInBrowser();

            // Select All - OHNE Image
            var selectAllItem = new ToolStripMenuItem("Select All");
            selectAllItem.Click += (s, e) => textBox.SelectAll();

            // Clear - OHNE Image
            var clearItem = new ToolStripMenuItem("Clear");
            clearItem.Click += (s, e) => textBox.Clear();

            // Event-Handler für das Öffnen des Menüs
            contextMenu.Opening += (s, e) =>
            {
                copyItem.Enabled = !string.IsNullOrEmpty(textBox.Text);
                copySelectionItem.Enabled = !string.IsNullOrEmpty(textBox.SelectedText);
                var (isValid, _, _) = UrlValidator.ValidateAndRepairUrl(textBox.Text, true);
                openInBrowserItem.Enabled = isValid;
                pasteItem.Enabled = Clipboard.ContainsText();
                selectAllItem.Enabled = !string.IsNullOrEmpty(textBox.Text);
            };

            contextMenu.Items.AddRange(new ToolStripItem[]
            {
                copyItem,
                copySelectionItem,
                new ToolStripSeparator(),
                pasteItem,
                new ToolStripSeparator(),
                openInBrowserItem,
                new ToolStripSeparator(),
                selectAllItem,
                clearItem
            });

            return contextMenu;
        }
        private void PasteFromClipboard()
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string clipboardText = Clipboard.GetText();

                    // Versuche URL zu reparieren/validieren
                    var (isValid, repairedUrl, errorMessage) = UrlValidator.ValidateAndRepairUrl(clipboardText, true);

                    if (isValid)
                    {
                        // Setze die reparierte URL
                        textBox.Text = repairedUrl;
                        textBox.SelectAll();

                        // Optional: Erfolgsmeldung
                        Console.WriteLine($"Pasted and repaired URL: {repairedUrl}");
                    }
                    else
                    {
                        // Zeige Fehler und setze trotzdem den Text (Benutzer kann korrigieren)
                        textBox.Text = clipboardText;
                        textBox.SelectAll();

                        ErrorNotification.ShowWarning(
                            $"The clipboard text may not be a valid URL.\n\n{errorMessage}\n\nYou can manually edit it.",
                            "Invalid URL",
                            this);
                    }
                }
                else
                {
                    ErrorNotification.ShowWarning(
                        ErrorNotification.CLIPBOARD_EMPTY,
                        "Clipboard Empty",
                        this);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error pasting from clipboard: {ex.Message}");
                ErrorNotification.ShowError(
                    $"Could not paste from clipboard: {ex.Message}",
                    "Clipboard Error",
                    this);
            }
        }
        private void CopyAllToClipboard()
        {
            try
            {
                if (!string.IsNullOrEmpty(textBox.Text))
                {
                    Clipboard.SetText(textBox.Text);
                    Console.WriteLine($"Copied ALL text to clipboard: {textBox.Text}");

                    // Optional: Kurzes Feedback
                    ShowCopyNotification("All text copied to clipboard");
                }
                else
                {
                    ErrorNotification.ShowInfo(
                        "Textbox is empty. Nothing to copy.",
                        "Copy",
                        this);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error copying to clipboard: {ex.Message}");
                ErrorNotification.ShowError(
                    $"Could not copy to clipboard: {ex.Message}",
                    "Copy Error",
                    this);
            }
        }
        private void CopySelectionToClipboard()
        {
            try
            {
                if (!string.IsNullOrEmpty(textBox.SelectedText))
                {
                    Clipboard.SetText(textBox.SelectedText);
                    Console.WriteLine($"Copied selection to clipboard: {textBox.SelectedText}");

                    // Optional: Kurzes Feedback
                    ShowCopyNotification("Selection copied to clipboard");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error copying selection: {ex.Message}");
                ErrorNotification.ShowError(
                    $"Could not copy selection: {ex.Message}",
                    "Copy Error",
                    this);
            }
        }
        private void OpenInBrowser()
        {
            try
            {
                string url = textBox.Text.Trim();

                // Validierung
                var (isValid, repairedUrl, errorMessage) = UrlValidator.ValidateAndRepairUrl(url, true);

                if (!isValid)
                {
                    ErrorNotification.ShowWarning(
                        $"Cannot open invalid URL:\n\n{errorMessage}",
                        "Invalid URL",
                        this);
                    return;
                }

                // Verwende die reparierte URL falls nötig
                string urlToOpen = isValid ? repairedUrl : url;

                // Im Browser öffnen
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = urlToOpen,
                    UseShellExecute = true
                });

                Console.WriteLine($"Opened in browser: {urlToOpen}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error opening in browser: {ex.Message}");
                ErrorNotification.ShowError(
                    $"Could not open URL in browser: {ex.Message}",
                    "Browser Error",
                    this);
            }
        }
        private void PerformUndo()
        {
            try
            {
                // 1. TextBox-Fokus behalten
                bool hadFocus = textBox.Focused;

                // 2. Undo ausführen
                if (textBox.CanUndo)
                {
                    textBox.Undo();
                    Console.WriteLine("Undo performed");

                    // 3. Cursor-Position behalten
                    textBox.Select(textBox.SelectionStart, 0);

                    // 4. Falls Fokus verloren ging, zurückgeben
                    if (hadFocus && !textBox.Focused)
                    {
                        textBox.Focus();
                    }
                }
                else
                {
                    Console.WriteLine("Nothing to undo");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Undo error: {ex.Message}");
            }
        }
        private void ShowCopyNotification(string message)
        {
            // Einfache Implementierung (kann verbessert werden)
            Console.WriteLine($"NOTIFICATION: {message}");

            // Optional: Visuelles Feedback direkt in der Textbox
            Color originalColor = textBox.BackColor;
            textBox.BackColor = Color.FromArgb(80, 80, 120); // Blauer Hintergrund

            // Timer zurücksetzen
            var timer = new Timer { Interval = 500 };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                timer.Dispose();
                textBox.BackColor = originalColor;
            };
            timer.Start();
        }

        // ========== 10. SETTINGS - TEXTBOX EVENTS ==========
        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control)
            {
                switch (e.KeyCode)
                {
                    case Keys.V:
                        e.Handled = true;
                        PasteFromClipboard();
                        break;
                    case Keys.C:
                        e.Handled = true;
                        CopySelectionToClipboard();
                        break;
                    case Keys.Enter:
                        e.Handled = true;
                        OpenInBrowser();
                        break;
                    case Keys.Z:
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        PerformUndo();
                        break;
                    case Keys.Y:
                        e.Handled = true;
                        // Redo not implemented yet
                        break;
                }
            }
            else if (e.KeyCode == Keys.Escape)
            {
                SetState(BarState.Collapsed, false);
            }
                else if (e.KeyCode == Keys.Enter && !e.Shift && !e.Control && !e.Alt)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;

                if (btnSave != null && btnSave.Enabled)
                {
                    Console.WriteLine("Enter pressed - saving settings");
                    btnSave.PerformClick();
                }
            }
        }
        private void TextBox_EnterKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift && !e.Control && !e.Alt)
            {
                e.Handled = true;
                e.SuppressKeyPress = true; // Verhindert den "Pling"-Sound

                // Speichern auslösen wenn Save-Button enabled ist
                if (btnSave != null && btnSave.Enabled)
                {
                    Console.WriteLine("Enter pressed - saving settings");
                    btnSave.PerformClick();
                }
                else if (btnSave != null && !btnSave.Enabled)
                {
                    Console.WriteLine("Enter pressed but save button is disabled");

                    // Optional: Visuelles Feedback geben
                    var originalColor = btnSave.BackColor;
                    btnSave.BackColor = Color.Red;

                    var timer = new Timer { Interval = 200 };
                    timer.Tick += (s, te) =>
                    {
                        timer.Stop();
                        timer.Dispose();
                        btnSave.BackColor = originalColor;
                    };
                    timer.Start();
                }
            }
        }
        private void TextBox_TextChanged(object sender, EventArgs e)
        {
            if (textBox == null) return;

            string currentText = textBox.Text;
            string currentStreamUrl = GetCurrentStreamUrl();

            // Save-Button basierend auf Validierung aktivieren/deaktivieren
            ValidateUrlForSaveButton(currentText);

            //// WICHTIG: Bei LEERER URL soll der Button AKTIV bleiben!
            //// Nur deaktivieren wenn:
            //// 1. Der Text ist NICHT leer
            //// 2. UND der Text ist gleich der aktuellen URL
            //if (!string.IsNullOrWhiteSpace(currentText) &&
            //    currentText == currentStreamUrl &&
            //    btnSave != null &&
            //    !btnSave.IsDisposed)
            //{
            //    btnSave.Enabled = false;
            //    Console.WriteLine("Save button disabled - URL unchanged");
            //}

            // Visuelles Feedback
            if (string.IsNullOrWhiteSpace(currentText))
            {
                // Leeres Feld - Standard
                textBox.BackColor = Color.FromArgb(255, 40, 40, 40);
                textBox.ForeColor = Color.White;
            }
            else
            {
                // Echtzeit-Validierung
                var (isValid, repairedUrl, _) = UrlValidator.ValidateAndRepairUrl(currentText, true);

                // Visuelles Feedback
                if (isValid)
                {
                    textBox.BackColor = Color.FromArgb(255, 40, 40, 40);
                    textBox.ForeColor = Color.LightGreen;
                }
                else
                {
                    textBox.BackColor = Color.FromArgb(60, 30, 30);
                    textBox.ForeColor = Color.LightCoral;
                }
            }
        }

        // ========== 11. SETTINGS - DRAG & DROP ==========
        private void ConfigureTextBoxDragDrop(TextBox textBox)
        {
            textBox.AllowDrop = true;
            textBox.DragEnter += TextBox_DragEnter;
            textBox.DragLeave += TextBox_DragLeave;
            textBox.DragDrop += TextBox_DragDrop;
        }
        private void TextBox_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.Text) || e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                textBox.BackColor = Color.FromArgb(60, 60, 80);
            }
        }
        private void TextBox_DragLeave(object sender, EventArgs e)
        {
            textBox.BackColor = Color.FromArgb(255, 40, 40, 40);
        }
        private void TextBox_DragDrop(object sender, DragEventArgs e)
        {
            textBox.BackColor = Color.FromArgb(255, 40, 40, 40);

            string droppedText = GetDroppedText(e.Data);
            if (!string.IsNullOrEmpty(droppedText))
                ProcessDroppedText(droppedText);
        }
        private string GetDroppedText(IDataObject data)
        {
            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])data.GetData(DataFormats.FileDrop);
                return files.Length > 0 ? $"file:///{files[0].Replace("\\", "/")}" : "";
            }
            return data.GetDataPresent(DataFormats.Text) ? (string)data.GetData(DataFormats.Text) : "";
        }
        private void ProcessDroppedText(string droppedText)
        {
            var (isValid, repairedUrl, errorMessage) = UrlValidator.ValidateAndRepairUrl(droppedText, true);

            if (isValid)
            {
                textBox.Text = repairedUrl;
                textBox.SelectAll();

                // Save-Button Status aktualisieren
                ValidateUrlForSaveButton(repairedUrl);

                // Automatisch speichern wenn gültig
                if (isUrlValid && btnSave != null && btnSave.Enabled)
                {
                    // Direkt speichern OHNE zusätzliche Validierung
                    SaveSettingsAsync(repairedUrl);
                    Console.WriteLine($"Dropped and saved URL: {repairedUrl}");
                }
                else
                {
                    // Nur setzen, nicht speichern
                    Console.WriteLine($"Dropped URL: {repairedUrl} (not auto-saved)");
                }
            }
            else
            {
                textBox.Text = droppedText;
                textBox.SelectAll();

                // Save-Button deaktivieren
                ValidateUrlForSaveButton(droppedText);

                ErrorNotification.ShowWarning(
                    $"The dropped content may not be a valid URL.\n\n{errorMessage}\n\nYou can manually edit it.",
                    "Invalid Dropped Content",
                    this);
            }
        }

        // ========== 12. PAINTING ==========
        private void FloatingBar_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            using (var brush = new SolidBrush(this.BackColor))
                e.Graphics.FillRectangle(brush, this.ClientRectangle);

            using (var pen = new Pen(Color.FromArgb(100, Color.White), 1))
                e.Graphics.DrawRectangle(pen, 0, 0, this.Width - 1, this.Height - 1);
        }

        // ========== 13. DISPOSE ==========
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                hoverTimer?.Dispose();
                collapseTimer?.Dispose();
                RemoveCurrentContent();
                RemoveSettingsOverlay();
            }
            base.Dispose(disposing);
        }
    }
}