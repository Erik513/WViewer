using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CustomWFUI;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;
using WViewer.UI.Forms;
using WViewer.UI.Notifications;

namespace WViewer.UI.Controls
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
        public event EventHandler PlayerModeToggleRequested;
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
        private Button btnFullscreen, btnEdit, btnRefresh, btnPlayerMode;

        // Settings UI
        private Panel settingsPanel;
        private Button btnClose, btnSave, btnAddSite, btnEditSite, btnDeleteSite;
        private ComboBox cmbQuickLinks;
        private TextBox textBox;
        private string textBoxPlaceholder = "";
        private bool isTextBoxPlaceholderVisible = false;
        private bool suppressTextBoxTextChanged = false;
        private string originalUrl = "";
        private bool isUrlValid = false;
        private bool suppressQuickLinkSelectionChanged = false;

        private int buttonWidth = 28; // Breite eines Buttons
        private int paddingTotal = 10; // Gesamt-Padding (links+rechts)
        private readonly IUrlValidator urlValidator;
        private readonly IStreamSiteService streamSiteService;
        private readonly Dictionary<string, Image> siteIconCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private List<StreamSite> streamSites = new List<StreamSite>();

        private static event EventHandler GlobalStreamSitesChanged;

        private const int SettingsPanelMaxWidth = 560;
        private const int SettingsPanelHeight = 200;
        private const int SettingsPanelMargin = 12;
        private const string AddIcon = "\uE710";
        private const string EditIcon = "\uE70F";
        private const string DeleteIcon = "\uE74D";
        private const string IconFontName = "Segoe MDL2 Assets";

        private static readonly IReadOnlyList<StreamSite> FallbackSites =
            new List<StreamSite>
            {
                new StreamSite("Twitch", "https://www.twitch.tv/"),
                new StreamSite("YouTube", "https://www.youtube.com/")
            }.AsReadOnly();

        // ========== CONSTRUCTOR ==========
        public StreamOverlay(IUrlValidator urlValidator, IStreamSiteService streamSiteService = null)
        {
            this.urlValidator = urlValidator;
            this.streamSiteService = streamSiteService;
            GlobalStreamSitesChanged += StreamOverlay_GlobalStreamSitesChanged;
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
                    WViewer.UI.Diagnostics.UiLog.WriteLine("FloatingBar clicked in collapsed state!");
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
                        WViewer.UI.Diagnostics.UiLog.WriteLine("Auto-collapsing after 5 seconds of inactivity");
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
                        WViewer.UI.Diagnostics.UiLog.WriteLine("Mouse entered (timer check)");
                    }
                    else if (!mouseInside && isMouseOver)
                    {
                        // Maus ist neu verlassen
                        isMouseOver = false;
                        mouseLeaveTime = DateTime.Now;
                        collapseTimer.Start();
                        WViewer.UI.Diagnostics.UiLog.WriteLine("Mouse left (timer check), starting collapse timer");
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
            if (CurrentState == newState)
            {
                if (newState == BarState.Settings)
                {
                    SyncSettingsWithStreamUrl();
                }
                else
                {
                    RemoveSettingsOverlay();
                }

                return;
            }

            // Settings-Overlay entfernen, wenn wir Settings verlassen oder hart schließen.
            if (newState != BarState.Settings)
            {
                RemoveSettingsOverlay();
            }

            var oldState = CurrentState;

            CurrentState = newState;

            // Timer-Management
            hoverTimer.Stop();
            collapseTimer.Stop();

            // Mouse-Status zurücksetzen
            if (newState != BarState.Expanded)
            {
                isMouseOver = false;
            }

            WViewer.UI.Diagnostics.UiLog.WriteLine($"State change: {oldState} -> {newState}, animate: {animate}");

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

        private void ShowCollapsed(bool animate) => ShowState(CollapsedWidth, CollapsedHeight, animate);
        private void ShowExpanded(bool animate) => ShowState(ExpandedWidth, ExpandedHeight, animate);
        private void ShowState(int width, int height, bool animate)
        {
            WViewer.UI.Diagnostics.UiLog.WriteLine($"ShowState called: {width}x{height}, animate: {animate}");

            Size targetSize;

            if (CurrentState == BarState.Expanded)
            {
                height = CollapsedHeight; // Immer 30px Höhe

                // Beim Expanded: Berechne die tatsächliche Zielgröße basierend auf sichtbaren Buttons
                bool hasStream = !string.IsNullOrEmpty(GetCurrentStreamUrl());
                bool hasPlayerMode = HasPlayerMode();

                int visibleButtons = 1; // Edit ist immer sichtbar
                if (hasStream) visibleButtons++; // Refresh ist sichtbar wenn Stream vorhanden
                if (hasPlayerMode) visibleButtons++; // Player/Original Toggle
                if (hasStream) visibleButtons++; // Fullscreen zusätzlich

                // Zielbreite basierend auf Anzahl der sichtbaren Buttons
                int targetWidth = (visibleButtons * buttonWidth) + paddingTotal + 4;

                WViewer.UI.Diagnostics.UiLog.WriteLine($"Expanded: {visibleButtons} buttons visible -> target width: {targetWidth}px");

                targetSize = new Size(targetWidth, height);
            }
            else // Collapsed
            {
                targetSize = new Size(CollapsedWidth, CollapsedHeight);
            }

            Point targetLocation = CalculatePositionForSize(targetSize);

            WViewer.UI.Diagnostics.UiLog.WriteLine($"Target: Size={targetSize}, Location={targetLocation}");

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
            WViewer.UI.Diagnostics.UiLog.WriteLine($"AnimateToState: from {this.Size} to {targetSize}, from {this.Location} to {targetLocation}");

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
            WViewer.UI.Diagnostics.UiLog.WriteLine($"UpdatePosition - State: {CurrentState}, Parent: {this.Parent?.GetType().Name ?? "null"}");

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

                int availableWidth = Math.Max(0, parentWidth - (2 * SettingsPanelMargin));
                int availableHeight = Math.Max(0, parentHeight - (2 * SettingsPanelMargin));

                int newWidth = Math.Min(SettingsPanelMaxWidth, availableWidth);
                int newHeight = Math.Min(SettingsPanelHeight, availableHeight);

                // NUR aktualisieren wenn sich die Größe wirklich geändert hat
                if (settingsPanel.Size.Width != newWidth || settingsPanel.Size.Height != newHeight)
                {
                    settingsPanel.Size = new Size(newWidth, newHeight);
                    WViewer.UI.Diagnostics.UiLog.WriteLine($"Settings panel resized to: {newWidth}x{newHeight}");
                }

                // Position berechnen
                int x = (parentWidth - newWidth) / 2;
                int y = (parentHeight - newHeight) / 2;

                // NUR aktualisieren wenn sich die Position wirklich geändert hat
                if (settingsPanel.Location.X != x || settingsPanel.Location.Y != y)
                {
                    settingsPanel.Location = new Point(x, y);
                    WViewer.UI.Diagnostics.UiLog.WriteLine($"Settings panel positioned to: ({x},{y})");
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
            WViewer.UI.Diagnostics.UiLog.WriteLine($"OnParentChanged: {this.Parent?.GetType().Name ?? "null"}");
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
            WViewer.UI.Diagnostics.UiLog.WriteLine($"CreateControlsForState: {state}");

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
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Expanded controls created, panel size: {this.Size}");
            }
        }
        private void CreateExpandedControls()
        {
            WViewer.UI.Diagnostics.UiLog.WriteLine("CreateExpandedControls");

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

            // BUTTON 3: Player mode
            btnPlayerMode = UIStyles.Buttons.CreateStandard("P", "Toggle Player Mode", new Size(buttonSize, buttonSize));
            btnPlayerMode.Dock = DockStyle.Fill;
            btnPlayerMode.Margin = new Padding(1);
            btnPlayerMode.Click += (s, e) =>
            {
                PlayerModeToggleRequested?.Invoke(this, EventArgs.Empty);
                SetState(BarState.Collapsed, true);
            };

            // BUTTON 4: Fullscreen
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
            bool hasPlayerMode = HasPlayerMode();

            btnRefresh.Visible = hasStream;
            btnPlayerMode.Visible = hasPlayerMode;
            btnFullscreen.Visible = hasStream;
            UpdatePlayerModeButtonText();

            // Anzahl der sichtbaren Buttons ermitteln
            int visibleButtons = 1; // Edit ist immer sichtbar
            if (btnRefresh.Visible) visibleButtons++;
            if (btnPlayerMode.Visible) visibleButtons++;
            if (btnFullscreen.Visible) visibleButtons++;

            // ExpandedWidth dynamisch berechnen
            int newExpandedWidth = (visibleButtons * buttonWidth) + paddingTotal;

            // HORIZONTALES LAYOUT: 1x4 TableLayoutPanel (unsichtbare Spalten werden ausgeblendet)
            tlpExpanded = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(2),
                Margin = new Padding(0),
                BackColor = Color.Transparent
            };

            // Spalten für sichtbare Buttons konfigurieren
            ConfigureColumnStyles(visibleButtons);

            // Buttons zum Layout hinzufügen (unsichtbare werden später ausgeblendet)
            tlpExpanded.Controls.Add(btnEdit, 0, 0);
            tlpExpanded.Controls.Add(btnRefresh, 1, 0);
            tlpExpanded.Controls.Add(btnPlayerMode, 2, 0);
            tlpExpanded.Controls.Add(btnFullscreen, 3, 0);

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

            int normalizedVisibleButtons = Math.Max(1, Math.Min(4, visibleButtons));
            for (int i = 0; i < 4; i++)
            {
                tlpExpanded.ColumnStyles.Add(i < normalizedVisibleButtons
                    ? new ColumnStyle(SizeType.Percent, 100f / normalizedVisibleButtons)
                    : new ColumnStyle(SizeType.Absolute, 0));
            }
        }
        public void UpdateButtonVisibility()
        {
            bool hasStream = !string.IsNullOrEmpty(GetCurrentStreamUrl());
            bool hasPlayerMode = HasPlayerMode();

            WViewer.UI.Diagnostics.UiLog.WriteLine($"Updating button visibility - HasStream: {hasStream}");

            bool oldRefreshVisible = btnRefresh?.Visible ?? false;
            bool oldPlayerModeVisible = btnPlayerMode?.Visible ?? false;
            bool oldFullscreenVisible = btnFullscreen?.Visible ?? false;

            // Neue Sichtbarkeit setzen
            if (btnRefresh != null)
                btnRefresh.Visible = hasStream;

            if (btnPlayerMode != null)
                btnPlayerMode.Visible = hasPlayerMode;

            if (btnFullscreen != null)
                btnFullscreen.Visible = hasStream;

            UpdatePlayerModeButtonText();

            // Prüfen ob sich etwas geändert hat
            bool refreshChanged = (btnRefresh?.Visible ?? false) != oldRefreshVisible;
            bool playerModeChanged = (btnPlayerMode?.Visible ?? false) != oldPlayerModeVisible;
            bool fullscreenChanged = (btnFullscreen?.Visible ?? false) != oldFullscreenVisible;

            if (refreshChanged || playerModeChanged || fullscreenChanged)
            {
                // Anzahl der sichtbaren Buttons neu berechnen
                int visibleButtons = 1; // Edit
                if (btnRefresh.Visible) visibleButtons++;
                if (btnPlayerMode.Visible) visibleButtons++;
                if (btnFullscreen.Visible) visibleButtons++;

                WViewer.UI.Diagnostics.UiLog.WriteLine($"Visible buttons changed to: {visibleButtons}");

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

                        WViewer.UI.Diagnostics.UiLog.WriteLine($"Resized Expanded bar to: {newExpandedWidth}px");
                    }
                }
            }
        }      

        private bool HasPlayerMode()
            => (this.Parent as StreamPanel)?.HasPlayerMode ?? false;

        private bool IsPlayerModeActive()
            => (this.Parent as StreamPanel)?.IsPlayerModeActive ?? false;

        private void UpdatePlayerModeButtonText()
        {
            if (btnPlayerMode == null)
                return;

            if (IsPlayerModeActive())
            {
                btnPlayerMode.Text = "O";
                btnPlayerMode.AccessibleName = "Show original page";
            }
            else
            {
                btnPlayerMode.Text = "P";
                btnPlayerMode.AccessibleName = "Show player";
            }
        }

        public void SyncSettingsWithStreamUrl()
        {
            string currentUrl = GetCurrentStreamUrl();
            originalUrl = currentUrl;

            if (textBox == null || textBox.IsDisposed)
                return;

            SetTextBoxValueOrPlaceholder(currentUrl);
            SyncQuickLinkSelection(currentUrl);
        }
        public void RefreshButtonVisibility()
        {
            UpdateButtonVisibility();
            // Wenn wir im Expanded-Zustand sind, direkt die Größe anpassen
            if (CurrentState == BarState.Expanded && tlpExpanded != null)
            {
                int visibleButtons = 1;
                if (btnRefresh.Visible) visibleButtons++;
                if (btnPlayerMode?.Visible == true) visibleButtons++;
                if (btnFullscreen.Visible) visibleButtons++;

                int newExpandedWidth = (visibleButtons * buttonWidth) + paddingTotal + 4;

                if (this.Width != newExpandedWidth)
                {
                    this.Size = new Size(newExpandedWidth, CollapsedHeight);
                    UpdatePosition();
                }
            }
        }
        private void RemoveCurrentContent()
        {
            // Einfach alle Controls entfernen - Dispose passiert automatisch
            this.Controls.Clear();

            // Variablen zurücksetzen
            tlpExpanded = null;
            btnFullscreen = btnEdit = btnRefresh = btnPlayerMode = null;
        }

        // ========== 6. SETTINGS STATE UI ==========
        private void ShowSettings()
        {
            WViewer.UI.Diagnostics.UiLog.WriteLine("ShowSettings called");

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
            WViewer.UI.Diagnostics.UiLog.WriteLine("CreateSettingsOverlay called");

            if (this.Parent == null)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine("ERROR: Parent is null!");
                return;
            }

            // WICHTIG: Prüfe ob bereits ein Settings-Panel existiert
            if (settingsPanel != null && !settingsPanel.IsDisposed)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine("Settings panel already exists, updating position");
                SyncSettingsWithStreamUrl();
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
            settingsPanel.Size = new Size(SettingsPanelMaxWidth, SettingsPanelHeight);
            settingsPanel.AutoSize = false;

            // Position wird in UpdatePosition berechnet
            settingsPanel.Location = CalculateSettingsPosition(settingsPanel.Size);

            // Inhalt erstellen
            CreateSettingsContent(settingsPanel);

            this.Parent.Controls.Add(settingsPanel);
            settingsPanel.BringToFront();

            // Direkt UpdatePosition aufrufen
            UpdatePosition();

            WViewer.UI.Diagnostics.UiLog.WriteLine($"Overlay added to parent. Parent controls: {this.Parent.Controls.Count}");
        }
        private void CreateSettingsContent(Panel container)
        {
            WViewer.UI.Diagnostics.UiLog.WriteLine($"CreateSettingsContent - Container: {container.Size}");

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(10),
                Margin = new Padding(0),
                BackColor = UIStyles.Colors.BackgroundDark
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));

            var header = new Label
            {
                Text = "Stream settings",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.White,
                BackColor = UIStyles.Colors.BackgroundDark,
                Font = new Font(Font.FontFamily, 9f, FontStyle.Bold),
                Margin = new Padding(0)
            };

            textBoxPlaceholder = "Paste or enter the stream link here.\r\nLeave empty to disable this view.";
            textBox = UIStyles.TextBoxes.CreateStandard(string.Empty, textBoxPlaceholder);
            textBox.MinimumSize = Size.Empty;
            textBox.Multiline = true;
            textBox.WordWrap = false;
            textBox.ScrollBars = ScrollBars.None;
            textBox.Dock = DockStyle.Fill;
            textBox.Margin = new Padding(0, 6, 0, 6);
            textBox.KeyDown += TextBox_EnterKeyDown;

            string currentUrl = GetCurrentStreamUrl();
            cmbQuickLinks = CreateQuickLinkComboBox(currentUrl);
            var quickLinkPanel = CreateQuickLinkSelectionPanel(cmbQuickLinks);
            textBox.ContextMenuStrip = CreateTextBoxContextMenu();
            textBox.TextChanged += TextBox_TextChanged;
            textBox.KeyDown += TextBox_KeyDown;
            textBox.KeyPress += TextBox_KeyPress;
            textBox.GotFocus += TextBox_GotFocus;
            textBox.LostFocus += TextBox_LostFocus;
            ConfigureTextBoxDragDrop(textBox);
            SetTextBoxValueOrPlaceholder(currentUrl);

            ToolTip toolTip = UIStyles.ToolTips.CreateToolTip();
            toolTip.SetToolTip(cmbQuickLinks, "Select a predefined site");
            toolTip.SetToolTip(btnAddSite, "Add site");
            toolTip.SetToolTip(btnEditSite, "Edit selected site");
            toolTip.SetToolTip(btnDeleteSite, "Delete selected site");
            toolTip.SetToolTip(textBox, "Right-click for more options");

            btnSave = UIStyles.Buttons.CreatePrimary("\uD83D\uDCBE", "Save settings", new Size(38, 30));
            btnSave.Click += async (s, e) =>
            {
                await SaveSettingsAsync(GetEnteredUrl());
            };

            btnClose = UIStyles.Buttons.CreateStandard("X", "Cancel", new Size(38, 30));
            btnClose.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(originalUrl) && GetEnteredUrl() != originalUrl)
                    SetTextBoxValueOrPlaceholder(originalUrl);

                SetState(BarState.Collapsed, false);
            };

            ValidateUrlForSaveButton(currentUrl);

            var buttonPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Margin = new Padding(0),
                Padding = new Padding(0),
                BackColor = UIStyles.Colors.BackgroundDark
            };

            btnClose.Margin = new Padding(6, 3, 0, 3);
            btnSave.Margin = new Padding(0, 3, 0, 3);

            buttonPanel.Controls.Add(btnClose);
            buttonPanel.Controls.Add(btnSave);

            layout.Controls.Add(header, 0, 0);
            layout.Controls.Add(quickLinkPanel, 0, 1);
            layout.Controls.Add(textBox, 0, 2);
            layout.Controls.Add(buttonPanel, 0, 3);

            container.Controls.Add(layout);

            FocusSettingsTextBoxWhenReady();
        }

        private TableLayoutPanel CreateQuickLinkSelectionPanel(ComboBox comboBox)
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = UIStyles.Colors.BackgroundDark,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34f));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34f));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34f));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            comboBox.Margin = new Padding(0, 3, 6, 3);

            btnAddSite = UIStyles.Buttons.CreatePrimary(AddIcon, "Add site", new Size(30, 28));
            btnEditSite = UIStyles.Buttons.CreateStandard(EditIcon, "Edit selected site", new Size(30, 28));
            btnDeleteSite = UIStyles.Buttons.CreateDanger(DeleteIcon, "Delete selected site", new Size(30, 28));
            StyleActionIconButton(btnAddSite);
            StyleActionIconButton(btnEditSite);
            StyleActionIconButton(btnDeleteSite);

            btnAddSite.Margin = new Padding(2, 3, 2, 3);
            btnEditSite.Margin = new Padding(2, 3, 2, 3);
            btnDeleteSite.Margin = new Padding(2, 3, 0, 3);

            btnAddSite.Click += (s, e) => AddSite();
            btnEditSite.Click += (s, e) => EditSelectedSite();
            btnDeleteSite.Click += (s, e) => DeleteSelectedSite();

            panel.Controls.Add(comboBox, 0, 0);
            panel.Controls.Add(btnAddSite, 1, 0);
            panel.Controls.Add(btnEditSite, 2, 0);
            panel.Controls.Add(btnDeleteSite, 3, 0);

            UpdateSiteActionButtonState();
            return panel;
        }

        private static void StyleActionIconButton(Button button)
        {
            button.Font = new Font(IconFontName, 10f, FontStyle.Regular);
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.Padding = new Padding(0);
        }

        private ComboBox CreateQuickLinkComboBox(string currentUrl)
        {
            var comboBox = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            comboBox.Dock = DockStyle.Fill;
            comboBox.Margin = new Padding(0, 4, 0, 4);
            comboBox.DrawMode = DrawMode.OwnerDrawFixed;
            comboBox.ItemHeight = 28;
            comboBox.DropDownHeight = 168;
            comboBox.DrawItem += QuickLinks_DrawItem;
            comboBox.SelectedIndexChanged += QuickLinks_SelectedIndexChanged;

            streamSites = LoadStreamSites().ToList();
            foreach (var site in streamSites)
                comboBox.Items.Add(site);

            int selectedIndex = GetQuickLinkIndex(currentUrl);
            if (selectedIndex >= 0)
            {
                suppressQuickLinkSelectionChanged = true;
                comboBox.SelectedIndex = selectedIndex;
                suppressQuickLinkSelectionChanged = false;
            }

            BeginLoadSiteIcons(comboBox);
            return comboBox;
        }

        private void QuickLinks_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateSiteActionButtonState();

            if (suppressQuickLinkSelectionChanged)
                return;

            if (!(cmbQuickLinks?.SelectedItem is StreamSite item))
                return;

            SetTextBoxValueOrPlaceholder(item.Url);

            if (textBox != null && !textBox.IsDisposed && !isTextBoxPlaceholderVisible)
            {
                textBox.Focus();
                textBox.SelectionStart = textBox.TextLength;
                textBox.SelectionLength = 0;
            }
        }

        private void QuickLinks_DrawItem(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();

            var comboBox = sender as ComboBox;
            if (comboBox == null || e.Index < 0 || e.Index >= comboBox.Items.Count)
                return;

            var site = comboBox.Items[e.Index] as StreamSite;
            if (site == null)
                return;

            int logoSize = Math.Min(22, e.Bounds.Height - 6);
            Rectangle logoBounds = new Rectangle(
                e.Bounds.Left + 6,
                e.Bounds.Top + ((e.Bounds.Height - logoSize) / 2),
                logoSize,
                logoSize);
            Rectangle textBounds = new Rectangle(
                logoBounds.Right + 10,
                e.Bounds.Top,
                Math.Max(0, e.Bounds.Right - logoBounds.Right - 12),
                e.Bounds.Height);

            DrawSiteIcon(e.Graphics, logoBounds, site);

            Color textColor = (e.State & DrawItemState.Selected) == DrawItemState.Selected
                ? SystemColors.HighlightText
                : Color.White;

            TextRenderer.DrawText(
                e.Graphics,
                site.Name,
                Font,
                textBounds,
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            e.DrawFocusRectangle();
        }

        private IReadOnlyList<StreamSite> LoadStreamSites()
        {
            try
            {
                return streamSiteService?.LoadSites() ?? FallbackSites;
            }
            catch (Exception ex)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Could not load stream sites: {ex.Message}");
                return FallbackSites;
            }
        }

        private void ReloadQuickLinks(string selectedUrl)
        {
            if (cmbQuickLinks == null || cmbQuickLinks.IsDisposed)
                return;

            suppressQuickLinkSelectionChanged = true;
            cmbQuickLinks.BeginUpdate();

            try
            {
                cmbQuickLinks.Items.Clear();
                streamSites = LoadStreamSites().ToList();

                foreach (var site in streamSites)
                    cmbQuickLinks.Items.Add(site);

                int selectedIndex = GetQuickLinkIndex(selectedUrl);
                cmbQuickLinks.SelectedIndex = selectedIndex;
            }
            finally
            {
                cmbQuickLinks.EndUpdate();
                suppressQuickLinkSelectionChanged = false;
            }

            BeginLoadSiteIcons(cmbQuickLinks);
            UpdateSiteActionButtonState();
            cmbQuickLinks.Invalidate();
        }

        public void RefreshStreamSites()
        {
            string selectedUrl = (cmbQuickLinks?.SelectedItem as StreamSite)?.Url;
            if (string.IsNullOrWhiteSpace(selectedUrl))
                selectedUrl = GetEnteredUrl();

            if (string.IsNullOrWhiteSpace(selectedUrl))
                selectedUrl = GetCurrentStreamUrl();

            ReloadQuickLinks(selectedUrl);
        }

        private void NotifyStreamSitesChanged()
        {
            GlobalStreamSitesChanged?.Invoke(this, EventArgs.Empty);
        }

        private void StreamOverlay_GlobalStreamSitesChanged(object sender, EventArgs e)
        {
            if (ReferenceEquals(sender, this) || IsDisposed)
                return;

            RefreshStreamSites();
        }

        private int GetQuickLinkIndex(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return -1;

            for (int i = 0; i < streamSites.Count; i++)
            {
                if (url.StartsWith(streamSites[i].Url, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private void AddSite()
        {
            if (streamSiteService == null)
            {
                ErrorNotification.ShowWarning("Site management is not available.", "Sites", this);
                return;
            }

            var site = PromptForSite(null);
            if (site == null)
                return;

            if (!streamSiteService.SaveSite(site, string.Empty, out string errorMessage))
            {
                ErrorNotification.ShowWarning(errorMessage, "Site not saved", this);
                return;
            }

            string savedUrl = FindSavedSiteUrl(site);
            ReloadQuickLinks(savedUrl);
            SetTextBoxValueOrPlaceholder(savedUrl);
            NotifyStreamSitesChanged();
        }

        private void EditSelectedSite()
        {
            if (streamSiteService == null || !(cmbQuickLinks?.SelectedItem is StreamSite selectedSite))
                return;

            var editedSite = PromptForSite(selectedSite);
            if (editedSite == null)
                return;

            string oldIconKey = GetSiteIconKey(selectedSite);
            if (!streamSiteService.SaveSite(editedSite, selectedSite.Url, out string errorMessage))
            {
                ErrorNotification.ShowWarning(errorMessage, "Site not saved", this);
                return;
            }

            RemoveCachedSiteIcon(oldIconKey);
            string savedUrl = FindSavedSiteUrl(editedSite);
            ReloadQuickLinks(savedUrl);
            SetTextBoxValueOrPlaceholder(savedUrl);
            NotifyStreamSitesChanged();
        }

        private void DeleteSelectedSite()
        {
            if (streamSiteService == null || !(cmbQuickLinks?.SelectedItem is StreamSite selectedSite))
                return;

            bool confirmed = ErrorNotification.ShowConfirmation(
                $"Delete site \"{selectedSite.Name}\"?",
                "Delete site",
                this);

            if (!confirmed)
                return;

            string iconKey = GetSiteIconKey(selectedSite);
            if (!streamSiteService.DeleteSite(selectedSite.Url))
            {
                ErrorNotification.ShowWarning("The selected site could not be deleted.", "Delete site", this);
                return;
            }

            RemoveCachedSiteIcon(iconKey);

            string currentUrl = GetEnteredUrl();
            if (string.Equals(currentUrl, selectedSite.Url, StringComparison.OrdinalIgnoreCase))
                SetTextBoxValueOrPlaceholder(string.Empty);

            ReloadQuickLinks(GetEnteredUrl());
            NotifyStreamSitesChanged();
        }

        private StreamSite PromptForSite(StreamSite existingSite)
        {
            bool isEdit = existingSite != null;
            string title = isEdit ? "Edit site" : "Add site";
            string acceptText = isEdit ? "Save" : "Add";
            string initialName = existingSite?.Name ?? string.Empty;
            string initialUrl = isEdit ? existingSite.Url : string.Empty;

            using (var dialog = new CustomWFUI.Forms.StyledForm(CreateSiteDialogOptions(title)))
            using (var nameBox = UIStyles.TextBoxes.CreateStandard(initialName, "Site name"))
            using (var urlBox = UIStyles.TextBoxes.CreateStandard(initialUrl, "https://example.com/"))
            using (var btnAccept = UIStyles.Buttons.CreatePrimary(acceptText, acceptText, new Size(88, 30)))
            using (var btnCancel = UIStyles.Buttons.CreateStandard("Cancel", "Cancel", new Size(88, 30)))
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(430, 220);
                dialog.ContentPanel.BackColor = UIStyles.Colors.BackgroundDark;
                dialog.ContentPanel.Padding = new Padding(12);

                var layout = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 5,
                    BackColor = UIStyles.Colors.BackgroundDark
                };

                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24f));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38f));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

                var nameLabel = CreateDialogLabel("Name");
                var urlLabel = CreateDialogLabel("URL");

                nameBox.Dock = DockStyle.Fill;
                nameBox.Margin = new Padding(0, 0, 0, 8);
                nameBox.Text = initialName;

                urlBox.Dock = DockStyle.Fill;
                urlBox.Margin = new Padding(0, 0, 0, 8);
                urlBox.Text = initialUrl;
                ConfigureSiteUrlDragDrop(urlBox, nameBox);

                var buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.RightToLeft,
                    WrapContents = false,
                    BackColor = UIStyles.Colors.BackgroundDark,
                    Margin = new Padding(0, 8, 0, 0)
                };

                btnAccept.DialogResult = DialogResult.OK;
                btnCancel.DialogResult = DialogResult.Cancel;
                btnAccept.Margin = new Padding(6, 0, 0, 0);
                btnCancel.Margin = new Padding(6, 0, 0, 0);
                buttons.Controls.Add(btnCancel);
                buttons.Controls.Add(btnAccept);

                layout.Controls.Add(nameLabel, 0, 0);
                layout.Controls.Add(nameBox, 0, 1);
                layout.Controls.Add(urlLabel, 0, 2);
                layout.Controls.Add(urlBox, 0, 3);
                layout.Controls.Add(buttons, 0, 4);

                dialog.ContentPanel.Controls.Add(layout);
                dialog.AcceptButton = btnAccept;
                dialog.CancelButton = btnCancel;
                dialog.Shown += (s, e) =>
                {
                    nameBox.Focus();
                    nameBox.SelectAll();
                };

                return dialog.ShowDialog(GetDialogOwnerForm()) == DialogResult.OK
                    ? new StreamSite(nameBox.Text.Trim(), urlBox.Text.Trim())
                    : null;
            }
        }

        private string FindSavedSiteUrl(StreamSite requestedSite)
        {
            if (requestedSite == null)
                return string.Empty;

            var sites = LoadStreamSites();
            var matchingSite = sites.FirstOrDefault(site => UrlsReferToSameSite(site.Url, requestedSite.Url));
            if (matchingSite != null)
                return matchingSite.Url;

            matchingSite = sites.FirstOrDefault(site =>
                string.Equals(site.Name, requestedSite.Name?.Trim(), StringComparison.OrdinalIgnoreCase));

            return matchingSite?.Url ?? requestedSite.Url;
        }

        private void ConfigureSiteUrlDragDrop(TextBox urlBox, TextBox nameBox)
        {
            urlBox.AllowDrop = true;
            urlBox.DragEnter += (s, e) =>
            {
                e.Effect = CanAcceptDroppedText(e.Data)
                    ? DragDropEffects.Copy
                    : DragDropEffects.None;
            };

            urlBox.DragDrop += (s, e) =>
            {
                string droppedText = GetDroppedText(e.Data);
                if (string.IsNullOrWhiteSpace(droppedText))
                    return;

                var validation = urlValidator.ValidateAndRepairUrl(droppedText, true);
                string url = validation.IsValid
                    ? validation.RepairedUrl
                    : droppedText.Trim();

                urlBox.Text = url;
                urlBox.Focus();
                urlBox.SelectAll();

                if (string.IsNullOrWhiteSpace(nameBox.Text))
                {
                    nameBox.Text = url;
                    nameBox.Focus();
                    nameBox.SelectAll();
                }
            };
        }

        private static bool CanAcceptDroppedText(IDataObject data)
        {
            return data != null &&
                   (data.GetDataPresent(DataFormats.Text) ||
                    data.GetDataPresent("UniformResourceLocator") ||
                    data.GetDataPresent("UniformResourceLocatorW") ||
                    data.GetDataPresent(DataFormats.FileDrop));
        }

        private bool UrlsReferToSameSite(string left, string right)
        {
            return string.Equals(
                NormalizeUrlForSelection(left),
                NormalizeUrlForSelection(right),
                StringComparison.OrdinalIgnoreCase);
        }

        private string NormalizeUrlForSelection(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return string.Empty;

            string repairedUrl = urlValidator?.TryRepairUrl(url) ?? url.Trim();
            if (!Uri.TryCreate(repairedUrl, UriKind.Absolute, out Uri uri))
                return repairedUrl.Trim();

            var builder = new UriBuilder(uri)
            {
                Fragment = string.Empty
            };

            string normalized = builder.Uri.AbsoluteUri;
            if (string.IsNullOrEmpty(builder.Path) || builder.Path == "/")
                normalized = normalized.TrimEnd('/') + "/";

            return normalized;
        }

        private static Label CreateDialogLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.White,
                BackColor = UIStyles.Colors.BackgroundDark,
                Margin = new Padding(0)
            };
        }

        private Form GetDialogOwnerForm()
        {
            return FindForm();
        }

        private static CustomWFUI.Forms.StyledFormOptions CreateSiteDialogOptions(string title)
        {
            return new CustomWFUI.Forms.StyledFormOptions
            {
                Type = CustomWFUI.Forms.StyledFormType.Dialog,
                Borderless = true,
                BorderSize = 2,
                Resizable = false,
                Title = title,
                TitleTextAlign = ContentAlignment.MiddleCenter,
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true,
                AllowWindowSnapAndMaximize = false,
                TitleBarBackColor = UIStyles.Colors.BackgroundDark
            };
        }

        private void UpdateSiteActionButtonState()
        {
            bool canManageSites = streamSiteService != null;
            bool hasSelection = canManageSites && cmbQuickLinks?.SelectedItem is StreamSite;

            if (btnAddSite != null && !btnAddSite.IsDisposed)
                btnAddSite.Enabled = canManageSites;

            if (btnEditSite != null && !btnEditSite.IsDisposed)
                btnEditSite.Enabled = hasSelection;

            if (btnDeleteSite != null && !btnDeleteSite.IsDisposed)
                btnDeleteSite.Enabled = hasSelection;
        }

        private void BeginLoadSiteIcons(ComboBox comboBox)
        {
            foreach (StreamSite site in comboBox.Items.OfType<StreamSite>())
            {
                string key = GetSiteIconKey(site);
                if (siteIconCache.ContainsKey(key))
                    continue;

                siteIconCache[key] = null;
                _ = LoadSiteIconAsync(site, comboBox);
            }
        }

        private async Task LoadSiteIconAsync(StreamSite site, ComboBox comboBox)
        {
            string key = GetSiteIconKey(site);
            Image icon = null;

            try
            {
                icon = await Task.Run(() => TryLoadFavicon(site.Url));
            }
            catch (Exception ex)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Could not load favicon for {site.Url}: {ex.Message}");
            }

            if (comboBox.IsDisposed)
            {
                icon?.Dispose();
                return;
            }

            if (siteIconCache.TryGetValue(key, out Image oldIcon) && oldIcon != null && !ReferenceEquals(oldIcon, icon))
                oldIcon.Dispose();

            siteIconCache[key] = icon;
            comboBox.Invalidate();
        }

        private static Image TryLoadFavicon(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                return null;

            var candidates = new[]
            {
                new Uri(uri.GetLeftPart(UriPartial.Authority) + "/favicon.ico"),
                new Uri(uri.GetLeftPart(UriPartial.Authority) + "/favicon.png"),
                new Uri(uri.GetLeftPart(UriPartial.Authority) + "/apple-touch-icon.png")
            };

            foreach (var candidate in candidates)
            {
                Image icon = TryDownloadIcon(candidate);
                if (icon != null)
                    return icon;
            }

            foreach (var candidate in DiscoverIconUris(uri))
            {
                Image icon = TryDownloadIcon(candidate);
                if (icon != null)
                    return icon;
            }

            return null;
        }

        private static IEnumerable<Uri> DiscoverIconUris(Uri pageUri)
        {
            var icons = new List<Uri>();
            var rootUri = new Uri(pageUri.GetLeftPart(UriPartial.Authority) + "/");
            string html = TryDownloadText(rootUri);
            if (string.IsNullOrWhiteSpace(html))
                return icons;

            try
            {
                var document = new HtmlAgilityPack.HtmlDocument();
                document.LoadHtml(html);

                var nodes = document.DocumentNode.SelectNodes("//link[@href]");
                if (nodes == null)
                    return icons;

                foreach (var node in nodes)
                {
                    string rel = node.GetAttributeValue("rel", string.Empty);
                    if (rel.IndexOf("icon", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    string href = WebUtility.HtmlDecode(node.GetAttributeValue("href", string.Empty));
                    if (string.IsNullOrWhiteSpace(href))
                        continue;

                    try
                    {
                        icons.Add(new Uri(rootUri, href));
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return icons;
        }

        private static string TryDownloadText(Uri uri)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.Method = "GET";
                request.Timeout = 1800;
                request.ReadWriteTimeout = 1800;
                request.UserAgent = "WViewer";

                using (var response = (HttpWebResponse)request.GetResponse())
                using (var responseStream = response.GetResponseStream())
                using (var reader = new StreamReader(responseStream ?? Stream.Null))
                {
                    return response.StatusCode == HttpStatusCode.OK
                        ? reader.ReadToEnd()
                        : string.Empty;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        private static Image TryDownloadIcon(Uri uri)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.Method = "GET";
                request.Timeout = 1800;
                request.ReadWriteTimeout = 1800;
                request.UserAgent = "WViewer";

                using (var response = (HttpWebResponse)request.GetResponse())
                using (var responseStream = response.GetResponseStream())
                using (var memory = new MemoryStream())
                {
                    if (response.StatusCode != HttpStatusCode.OK || responseStream == null)
                        return null;

                    responseStream.CopyTo(memory);
                    if (memory.Length == 0)
                        return null;

                    memory.Position = 0;
                    try
                    {
                        using (var icon = new Icon(memory, new Size(32, 32)))
                            return icon.ToBitmap();
                    }
                    catch
                    {
                        memory.Position = 0;
                        using (var image = Image.FromStream(memory))
                            return new Bitmap(image);
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private void DrawSiteIcon(Graphics graphics, Rectangle bounds, StreamSite site)
        {
            string key = GetSiteIconKey(site);
            siteIconCache.TryGetValue(key, out Image icon);

            if (icon != null)
            {
                InterpolationMode previousInterpolation = graphics.InterpolationMode;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(icon, bounds);
                graphics.InterpolationMode = previousInterpolation;
                return;
            }

            DrawFallbackSiteIcon(graphics, bounds, site);
        }

        private static void DrawFallbackSiteIcon(Graphics graphics, Rectangle bounds, StreamSite site)
        {
            SmoothingMode previousSmoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (var path = CreateRoundedRectanglePath(bounds, 4f))
            using (var brush = new SolidBrush(GetFallbackIconColor(site)))
            {
                graphics.FillPath(brush, path);
            }

            string initial = GetSiteInitial(site);
            using (var font = new Font(FontFamily.GenericSansSerif, Math.Max(8f, bounds.Height * 0.52f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var textBrush = new SolidBrush(Color.White))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                graphics.DrawString(initial, font, textBrush, bounds, format);
            }

            graphics.SmoothingMode = previousSmoothing;
        }

        private static Color GetFallbackIconColor(StreamSite site)
        {
            Color[] colors =
            {
                Color.FromArgb(79, 70, 229),
                Color.FromArgb(14, 165, 233),
                Color.FromArgb(16, 185, 129),
                Color.FromArgb(245, 158, 11),
                Color.FromArgb(239, 68, 68),
                Color.FromArgb(168, 85, 247)
            };

            string key = site?.Url ?? site?.Name ?? string.Empty;
            int index = (key.GetHashCode() & 0x7fffffff) % colors.Length;
            return colors[index];
        }

        private static string GetSiteInitial(StreamSite site)
        {
            string source = site?.Name;
            if (string.IsNullOrWhiteSpace(source) && Uri.TryCreate(site?.Url, UriKind.Absolute, out Uri uri))
                source = uri.Host;

            source = string.IsNullOrWhiteSpace(source) ? "?" : source.Trim();
            return source.Substring(0, 1).ToUpperInvariant();
        }

        private static string GetSiteIconKey(StreamSite site)
        {
            if (site != null && Uri.TryCreate(site.Url, UriKind.Absolute, out Uri uri))
                return uri.GetLeftPart(UriPartial.Authority);

            return site?.Url ?? site?.Name ?? string.Empty;
        }

        private void RemoveCachedSiteIcon(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return;

            if (siteIconCache.TryGetValue(key, out Image icon))
            {
                icon?.Dispose();
                siteIconCache.Remove(key);
            }
        }

        private void DisposeSiteIcons()
        {
            foreach (var icon in siteIconCache.Values)
                icon?.Dispose();

            siteIconCache.Clear();
        }

        private static GraphicsPath CreateRoundedRectanglePath(Rectangle bounds, float radius)
        {
            float diameter = radius * 2f;
            var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void FocusSettingsTextBoxWhenReady()
        {
            Action focusAction = () =>
            {
                if (textBox != null && !textBox.IsDisposed)
                {
                    if (isTextBoxPlaceholderVisible)
                        return;

                    textBox.Focus();
                    textBox.SelectAll();
                }
            };

            if (IsDisposed)
                return;

            if (IsHandleCreated)
            {
                BeginInvoke(focusAction);
                return;
            }

            EventHandler handleCreated = null;
            handleCreated = (s, e) =>
            {
                HandleCreated -= handleCreated;

                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(focusAction);
            };

            HandleCreated += handleCreated;
        }

        private string GetEnteredUrl()
        {
            if (textBox == null || isTextBoxPlaceholderVisible)
                return string.Empty;

            return textBox.Text ?? string.Empty;
        }

        private void SetTextBoxValueOrPlaceholder(string value)
        {
            if (textBox == null || textBox.IsDisposed)
                return;

            if (string.IsNullOrWhiteSpace(value))
            {
                ShowTextBoxPlaceholder();
                return;
            }

            suppressTextBoxTextChanged = true;
            isTextBoxPlaceholderVisible = false;
            textBox.Text = value;
            textBox.ForeColor = Color.White;
            textBox.BackColor = Color.FromArgb(255, 40, 40, 40);
            suppressTextBoxTextChanged = false;

            ValidateUrlForSaveButton(value);
        }

        private void ShowTextBoxPlaceholder()
        {
            if (textBox == null || textBox.IsDisposed)
                return;

            suppressTextBoxTextChanged = true;
            isTextBoxPlaceholderVisible = true;
            textBox.Text = textBoxPlaceholder;
            textBox.ForeColor = Color.Gray;
            textBox.BackColor = Color.FromArgb(255, 40, 40, 40);
            suppressTextBoxTextChanged = false;

            ValidateUrlForSaveButton(string.Empty);
        }

        private void ClearTextBoxPlaceholder()
        {
            if (!isTextBoxPlaceholderVisible || textBox == null || textBox.IsDisposed)
                return;

            suppressTextBoxTextChanged = true;
            isTextBoxPlaceholderVisible = false;
            textBox.Text = string.Empty;
            textBox.ForeColor = Color.White;
            textBox.BackColor = Color.FromArgb(255, 40, 40, 40);
            suppressTextBoxTextChanged = false;

            ValidateUrlForSaveButton(string.Empty);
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
                cmbQuickLinks = null;
                btnAddSite = null;
                btnEditSite = null;
                btnDeleteSite = null;
                WViewer.UI.Diagnostics.UiLog.WriteLine("Settings overlay removed");
            }
        }

        private void SyncQuickLinkSelection(string url)
        {
            if (cmbQuickLinks == null || cmbQuickLinks.IsDisposed)
                return;

            int selectedIndex = GetQuickLinkIndex(url);
            if (cmbQuickLinks.SelectedIndex != selectedIndex)
            {
                suppressQuickLinkSelectionChanged = true;
                cmbQuickLinks.SelectedIndex = selectedIndex;
                suppressQuickLinkSelectionChanged = false;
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
            WViewer.UI.Diagnostics.UiLog.WriteLine($"ValidateUrlForSaveButton called with: '{url}'");
            // Prüfen ob es der Platzhaltertext ist
            if (isTextBoxPlaceholderVisible || url == textBoxPlaceholder)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine("Placeholder text detected - treating as empty");
                isUrlValid = true;
            }
            // Leere URL ist IMMER erlaubt
            if (string.IsNullOrWhiteSpace(url))
            {
                isUrlValid = true;
                WViewer.UI.Diagnostics.UiLog.WriteLine("Empty URL -> isUrlValid = true");
            }
            else if (url == "Enter stream URL here..." ||
                     url == "Enter stream URL here... (leave empty to disable)" ||
                     url == textBoxPlaceholder)
            {
                isUrlValid = true;
                WViewer.UI.Diagnostics.UiLog.WriteLine("Placeholder text -> isUrlValid = true");
            }
            else
            {
                var (isValid, _, _) = urlValidator.ValidateAndRepairUrl(url, true);
                isUrlValid = isValid;
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Non-empty URL '{url}' -> isValid = {isValid}");
            }

            // Save-Button aktivieren/deaktivieren
            if (btnSave != null && !btnSave.IsDisposed)
            {
                btnSave.Enabled = isUrlValid;
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Save button enabled: {btnSave.Enabled}");
            }
        }
        
        
        
        
        // ========== 8. SETTINGS - SAVE ==========
        private async Task SaveSettingsAsync(string newUrl)
        {
            // Prüfen ob es der Platzhaltertext ist
            if (isTextBoxPlaceholderVisible || newUrl == textBoxPlaceholder)
            {
                newUrl = ""; // Als leeren String behandeln
            }
            WViewer.UI.Diagnostics.UiLog.WriteLine("========== STREAMOVERLAY SAVE START ==========");
            WViewer.UI.Diagnostics.UiLog.WriteLine($"newUrl: '{newUrl}'");
            WViewer.UI.Diagnostics.UiLog.WriteLine($"isUrlValid: {isUrlValid}");
            WViewer.UI.Diagnostics.UiLog.WriteLine($"CurrentState before save: {CurrentState}");
            WViewer.UI.Diagnostics.UiLog.WriteLine($"btnSave.Enabled: {btnSave?.Enabled}");

            if (!isUrlValid)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine("ERROR: isUrlValid is false, cannot save");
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

                WViewer.UI.Diagnostics.UiLog.WriteLine($"Invoking SettingsSaved with: '{newUrl}'");
                WViewer.UI.Diagnostics.UiLog.WriteLine($"SettingsSaved event has handlers: {SettingsSaved?.GetInvocationList()?.Length ?? 0}");

                // Event auslösen
                SettingsSaved?.Invoke(this, newUrl);
                WViewer.UI.Diagnostics.UiLog.WriteLine("SettingsSaved event invoked successfully");

                // Settings-Panel schließen
                WViewer.UI.Diagnostics.UiLog.WriteLine("Calling SetState to Collapsed...");
                SetState(BarState.Collapsed, false);
                WViewer.UI.Diagnostics.UiLog.WriteLine($"SetState completed. CurrentState now: {CurrentState}");
            }
            catch (Exception ex)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"ERROR in SaveSettingsAsync: {ex.Message}");
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Stack trace: {ex.StackTrace}");

                ErrorNotification.ShowError(
                    $"Error saving settings: {ex.Message}",
                    "Save Error",
                    this);

                btnSave.Enabled = true;
            }

            WViewer.UI.Diagnostics.UiLog.WriteLine("========== STREAMOVERLAY SAVE END ==========");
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
            clearItem.Click += (s, e) =>
            {
                ClearTextBoxPlaceholder();
                textBox.Clear();
            };

            // Event-Handler für das Öffnen des Menüs
            contextMenu.Opening += (s, e) =>
            {
                string enteredUrl = GetEnteredUrl();
                copyItem.Enabled = !string.IsNullOrEmpty(enteredUrl);
                copySelectionItem.Enabled = !isTextBoxPlaceholderVisible && !string.IsNullOrEmpty(textBox.SelectedText);
                var (isValid, _, _) = urlValidator.ValidateAndRepairUrl(enteredUrl, true);
                openInBrowserItem.Enabled = isValid;
                pasteItem.Enabled = Clipboard.ContainsText();
                selectAllItem.Enabled = !string.IsNullOrEmpty(enteredUrl);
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
                    var (isValid, repairedUrl, errorMessage) = urlValidator.ValidateAndRepairUrl(clipboardText, true);

                    if (isValid)
                    {
                        // Setze die reparierte URL
                        SetTextBoxValueOrPlaceholder(repairedUrl);
                        textBox.SelectAll();

                        // Optional: Erfolgsmeldung
                        WViewer.UI.Diagnostics.UiLog.WriteLine($"Pasted and repaired URL: {repairedUrl}");
                    }
                    else
                    {
                        // Zeige Fehler und setze trotzdem den Text (Benutzer kann korrigieren)
                        SetTextBoxValueOrPlaceholder(clipboardText);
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
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Error pasting from clipboard: {ex.Message}");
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
                string enteredUrl = GetEnteredUrl();
                if (!string.IsNullOrEmpty(enteredUrl))
                {
                    Clipboard.SetText(enteredUrl);
                    WViewer.UI.Diagnostics.UiLog.WriteLine($"Copied ALL text to clipboard: {enteredUrl}");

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
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Error copying to clipboard: {ex.Message}");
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
                if (!isTextBoxPlaceholderVisible && !string.IsNullOrEmpty(textBox.SelectedText))
                {
                    Clipboard.SetText(textBox.SelectedText);
                    WViewer.UI.Diagnostics.UiLog.WriteLine($"Copied selection to clipboard: {textBox.SelectedText}");

                    // Optional: Kurzes Feedback
                    ShowCopyNotification("Selection copied to clipboard");
                }
            }
            catch (Exception ex)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Error copying selection: {ex.Message}");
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
                string url = GetEnteredUrl().Trim();

                // Validierung
                var (isValid, repairedUrl, errorMessage) = urlValidator.ValidateAndRepairUrl(url, true);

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

                WViewer.UI.Diagnostics.UiLog.WriteLine($"Opened in browser: {urlToOpen}");
            }
            catch (Exception ex)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Error opening in browser: {ex.Message}");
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
                    WViewer.UI.Diagnostics.UiLog.WriteLine("Undo performed");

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
                    WViewer.UI.Diagnostics.UiLog.WriteLine("Nothing to undo");
                }
            }
            catch (Exception ex)
            {
                WViewer.UI.Diagnostics.UiLog.WriteLine($"Undo error: {ex.Message}");
            }
        }
        private void ShowCopyNotification(string message)
        {
            // Einfache Implementierung (kann verbessert werden)
            WViewer.UI.Diagnostics.UiLog.WriteLine($"NOTIFICATION: {message}");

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
            if (isTextBoxPlaceholderVisible && (e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete))
            {
                ClearTextBoxPlaceholder();
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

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
                    WViewer.UI.Diagnostics.UiLog.WriteLine("Enter pressed - saving settings");
                    btnSave.PerformClick();
                }
            }
        }
        private void TextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (isTextBoxPlaceholderVisible && !char.IsControl(e.KeyChar))
                ClearTextBoxPlaceholder();
        }
        private void TextBox_GotFocus(object sender, EventArgs e)
        {
            if (isTextBoxPlaceholderVisible)
                textBox.SelectAll();
        }
        private void TextBox_LostFocus(object sender, EventArgs e)
        {
            if (!isTextBoxPlaceholderVisible && string.IsNullOrWhiteSpace(textBox.Text))
                ShowTextBoxPlaceholder();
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
                    WViewer.UI.Diagnostics.UiLog.WriteLine("Enter pressed - saving settings");
                    btnSave.PerformClick();
                }
                else if (btnSave != null && !btnSave.Enabled)
                {
                    WViewer.UI.Diagnostics.UiLog.WriteLine("Enter pressed but save button is disabled");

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
            if (suppressTextBoxTextChanged) return;

            if (isTextBoxPlaceholderVisible)
            {
                textBox.BackColor = Color.FromArgb(255, 40, 40, 40);
                textBox.ForeColor = Color.Gray;
                ValidateUrlForSaveButton(string.Empty);
                return;
            }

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
            //    WViewer.UI.Diagnostics.UiLog.WriteLine("Save button disabled - URL unchanged");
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
                var (isValid, repairedUrl, _) = urlValidator.ValidateAndRepairUrl(currentText, true);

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
            string browserUrl = GetDroppedBrowserUrl(data);
            if (!string.IsNullOrWhiteSpace(browserUrl))
                return browserUrl;

            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])data.GetData(DataFormats.FileDrop);
                return files.Length > 0 ? $"file:///{files[0].Replace("\\", "/")}" : "";
            }
            return data.GetDataPresent(DataFormats.Text) ? (string)data.GetData(DataFormats.Text) : "";
        }

        private static string GetDroppedBrowserUrl(IDataObject data)
        {
            if (data == null)
                return string.Empty;

            string url = GetDataObjectString(data, "UniformResourceLocatorW", Encoding.Unicode);
            if (!string.IsNullOrWhiteSpace(url))
                return url;

            return GetDataObjectString(data, "UniformResourceLocator", Encoding.Default);
        }

        private static string GetDataObjectString(IDataObject data, string format, Encoding encoding)
        {
            if (!data.GetDataPresent(format))
                return string.Empty;

            object value = data.GetData(format);
            if (value is string text)
                return text.TrimEnd('\0', '\r', '\n').Trim();

            if (value is MemoryStream stream)
            {
                using (var reader = new StreamReader(stream, encoding, true, 1024, true))
                {
                    stream.Position = 0;
                    return reader.ReadToEnd().TrimEnd('\0', '\r', '\n').Trim();
                }
            }

            return value?.ToString()?.Trim() ?? string.Empty;
        }

        private void ProcessDroppedText(string droppedText)
        {
            var (isValid, repairedUrl, errorMessage) = urlValidator.ValidateAndRepairUrl(droppedText, true);

            if (isValid)
            {
                SetTextBoxValueOrPlaceholder(repairedUrl);
                textBox.SelectAll();

                // Save-Button Status aktualisieren
                ValidateUrlForSaveButton(repairedUrl);

                // Automatisch speichern wenn gültig
                if (isUrlValid && btnSave != null && btnSave.Enabled)
                {
                    // Direkt speichern OHNE zusätzliche Validierung
                    _ = SaveSettingsAsync(repairedUrl);
                    WViewer.UI.Diagnostics.UiLog.WriteLine($"Dropped and saved URL: {repairedUrl}");
                }
                else
                {
                    // Nur setzen, nicht speichern
                    WViewer.UI.Diagnostics.UiLog.WriteLine($"Dropped URL: {repairedUrl} (not auto-saved)");
                }
            }
            else
            {
                SetTextBoxValueOrPlaceholder(droppedText);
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
                GlobalStreamSitesChanged -= StreamOverlay_GlobalStreamSitesChanged;
                hoverTimer?.Dispose();
                collapseTimer?.Dispose();
                RemoveCurrentContent();
                RemoveSettingsOverlay();
                DisposeSiteIcons();
            }
            base.Dispose(disposing);
        }
    }
}
