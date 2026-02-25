using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using WViewer.Helpers;
using WViewer.Helpers.UI;

namespace WViewer.Controls
{
    public class StreamOverlayPanel : Panel
    {
        // Buttons
        public Button btnEdit;
        public Button btnRefresh;
        public Button btnFullscreen;

        // Button Liste für einfache Erweiterung
        private List<Button> buttons = new List<Button>();

        // Events
        public event EventHandler EditRequested;
        public event EventHandler RefreshRequested;
        public event EventHandler FullscreenRequested;

        // Auto-Hide Manager
        private AutoHideManager autoHideManager;
        private const int COLLAPSED_WIDTH = 0;    // Komplett unsichtbar
        private const int EXPANDED_WIDTH = 40;    // Breite wenn sichtbar
        private const int BUTTON_SIZE = 25;       // Button Größe 25x25px
        private const int BUTTON_PADDING = 5;     // Abstand zwischen Buttons
        private const int PANEL_PADDING = 10;      // Padding um das Panel

        // Dynamische Panelgröße
        private int panelHeight = 0;

        public StreamOverlayPanel()
        {
            // Buttons erstellen (berechnet Panelhöhe)
            CreateButtons();

            // Panel initial komplett unsichtbar (0px breit)
            this.Size = new Size(COLLAPSED_WIDTH, panelHeight);
            this.BackColor = UIStyles.Colors.BackgroundDark;
            this.Visible = true;
            this.BorderStyle = BorderStyle.FixedSingle;
            this.Padding = new Padding(PANEL_PADDING);
            this.DoubleBuffered = true;

            this.Paint += (s, e) =>
            {
                using (var brush = new SolidBrush(this.BackColor))
                {
                    e.Graphics.FillRectangle(brush, 0, 0, this.Width, this.Height);
                }
            };

            InitializeAutoHide();
            AttachButtonHoverEvents();
        }

        private void InitializeAutoHide()
        {
            // AutoHideManager für dieses Panel erstellen
            autoHideManager = new AutoHideManager(
                this,                    // targetControl = das Panel selbst
                EXPANDED_WIDTH,           // expanded width (40px)
                COLLAPSED_WIDTH)          // collapsed width (0px)
            {
                InactivityDelaySeconds = 2,
                CanCollapseCondition = () => true,
                CanExpandCondition = () => true
            };

            // KEINE SetTrackingArea mehr!
            // Das Tracking muss von außen kommen (z.B. von GlobalMouseTracker)
        }

        private void CreateButtons()
        {
            // Buttons mit UIStyles erstellen (25x25px)
            btnFullscreen = UIStyles.Buttons.CreateStandard("⛶", "Toggle fullscreen",
                new Size(BUTTON_SIZE, BUTTON_SIZE));

            btnEdit = UIStyles.Buttons.CreateStandard("✏️", "Edit stream URL",
                new Size(BUTTON_SIZE, BUTTON_SIZE));

            btnRefresh = UIStyles.Buttons.CreateStandard("🔄", "Refresh stream",
                new Size(BUTTON_SIZE, BUTTON_SIZE));

            // Zur Liste hinzufügen
            buttons.AddRange(new[] { btnFullscreen, btnEdit, btnRefresh });

            // Button Events
            btnEdit.Click += (s, e) =>
            {
                EditRequested?.Invoke(this, EventArgs.Empty);
                autoHideManager?.Collapse();
            };

            btnRefresh.Click += (s, e) =>
            {
                RefreshRequested?.Invoke(this, EventArgs.Empty);
                autoHideManager?.Collapse();
            };

            btnFullscreen.Click += (s, e) =>
            {
                FullscreenRequested?.Invoke(this, EventArgs.Empty);
                autoHideManager?.Collapse();
            };

            // Buttons positionieren (werden in SetPosition aktualisiert)
            foreach (var button in buttons)
            {
                button.Visible = false; // Initial unsichtbar
                this.Controls.Add(button);
            }
        }

        private void UpdatePanelHeight()
        {
            // Panelhöhe berechnen: (Anzahl Buttons * Buttonhöhe) + 
            //                      ((Anzahl Buttons - 1) * Padding) + 
            //                      (2 * Panel Padding)
            int buttonCount = buttons.Count;
            panelHeight = (buttonCount * BUTTON_SIZE) +
                         ((buttonCount - 1) * BUTTON_PADDING) +
                         (2 * PANEL_PADDING);
        }

        private void PositionButtons()
        {
            if (buttons.Count == 0) return;

            // Startposition für ersten Button
            int currentY = PANEL_PADDING;

            foreach (var button in buttons)
            {
                // Button horizontal zentrieren
                int buttonX = (EXPANDED_WIDTH - BUTTON_SIZE) / 2;
                button.Location = new Point(buttonX, currentY);
                button.Size = new Size(BUTTON_SIZE, BUTTON_SIZE);

                // Nächste Position berechnen
                currentY += BUTTON_SIZE + BUTTON_PADDING;
            }
        }

        // Methode zum Hinzufügen weiterer Buttons (für spätere Erweiterung)
        public void AddButton(string icon, string tooltip, EventHandler clickHandler)
        {
            var newButton = UIStyles.Buttons.CreateStandard(icon, tooltip,
                new Size(BUTTON_SIZE, BUTTON_SIZE));

            newButton.Click += (s, e) =>
            {
                clickHandler?.Invoke(this, EventArgs.Empty);
                autoHideManager?.Collapse();
            };

            buttons.Add(newButton);
            this.Controls.Add(newButton);
            newButton.Visible = false;

            // Panelgröße und Positionen aktualisieren
            UpdatePanelHeight();
            this.Height = panelHeight;
            PositionButtons();
        }

        private void AttachButtonHoverEvents()
        {
            EventHandler enterHandler = (s, e) =>
            {
                // Timer zurücksetzen wenn Maus über Button
                autoHideManager?.ResetTimer();
            };

            foreach (var button in buttons)
            {
                button.MouseEnter += enterHandler;
            }

            // Auch Panel selbst
            this.MouseEnter += enterHandler;
        }

        public void SetPosition(int parentHeight)
        {
            // Panelhöhe aktualisieren
            UpdatePanelHeight();

            // Buttons positionieren
            PositionButtons();

            // Panelgröße setzen
            this.Height = panelHeight;
            this.Top = Math.Max(0, (parentHeight - panelHeight) / 2);
            this.Left = 0; // Direkt am linken Rand

            // KEINE TrackingArea mehr hier!
        }

        public void UpdateParentSize(int parentWidth, int parentHeight)
        {
            if (parentHeight > 0)
            {
                // Position neu berechnen
                SetPosition(parentHeight);
            }
        }

        public void Enable()
        {
            if (autoHideManager != null)
            {
                autoHideManager.Enable();
            }
            this.Visible = true;
        }

        public void Disable()
        {
            if (autoHideManager != null)
            {
                autoHideManager.Disable();
            }
            this.Visible = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                autoHideManager?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}