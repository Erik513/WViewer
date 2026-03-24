using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Helpers;
using WViewer.Helpers.UI;

namespace WViewer
{
    public partial class StreamPanel : Panel
    {
        // ========== FIELDS ==========
        private StreamOverlay streamOverlay;
        private StreamControl streamControl;

        public StreamControl StreamControl { get; private set; }
        public StreamOverlay StreamOverlay => streamOverlay;
        public event EventHandler FullscreenRequested;

        // ========== EVENTS ==========
        public event EventHandler Deselected;
        public event EventHandler<string> UrlChanged;
        public event EventHandler<string> StreamAdded;

        // ========== PROPERTIES ==========
        private string streamUrl;
        public string StreamUrl
        {
            get => streamUrl;
            set
            {
                if (streamUrl != value)
                {
                    streamUrl = value ?? "";
                    UpdateDisplay();
                    OnUrlChanged(streamUrl);
                    StreamAdded?.Invoke(this, streamUrl);
                    UpdateStreamOverlayButtons();
                }
            }
        }

        // ========== CONSTRUCTOR ==========
        public StreamPanel()
        {
            this.DoubleBuffered = true;
            this.Dock = DockStyle.Fill;
            this.BackColor = UIStyles.Colors.Transparent;

            InitializeFloatingBar();

            UpdateDisplay();
        }

        public void UpdateStreamOverlayButtons()
        {
            if (streamOverlay != null)
            {
                streamOverlay.RefreshButtonVisibility();
            }
        }

        // ========== INITIALIZATION ==========
        private void InitializeFloatingBar()
        {
            streamOverlay = new StreamOverlay
            {
                Parent = this
            };
            streamOverlay.SetPosition(this.Height);

            // Events verbinden
            streamOverlay.FullscreenRequested += OnStreamFullscreenRequested;
            streamOverlay.EditRequested += OnStreamEditRequested;
            streamOverlay.RefreshRequested += OnStreamRefreshRequested;
            streamOverlay.SettingsSaved += FloatingBar_SettingsSaved;

            this.Controls.Add(streamOverlay);
            streamOverlay.BringToFront();
        }

        // ========== FLOATINGBAR EVENTS ==========
        private void FloatingBar_SettingsSaved(object sender, string newUrl)
        {
            Console.WriteLine("========== STREAMPANEL SETTINGSSAVED START ==========");
            Console.WriteLine($"newUrl: '{newUrl}'");
            Console.WriteLine($"current streamUrl: '{streamUrl}'");

            // Leere URL - Stream deaktivieren (WebView ausblenden)
            if (string.IsNullOrWhiteSpace(newUrl))
            {
                Console.WriteLine("Empty URL received - disabling stream");

                if (!string.IsNullOrEmpty(streamUrl))
                {
                    StreamUrl = ""; // Leere URL setzen
                                    // WebView ausblenden - das macht ShowPanel() automatisch
                }
                return;
            }

            // Nur für nicht-leere URLs validieren und verarbeiten
            Console.WriteLine($"Validating non-empty URL: '{newUrl}'");
            var validationResult = UrlValidator.ValidateAndRepairUrl(newUrl, false);
            Console.WriteLine($"Validation result - IsValid: {validationResult.IsValid}, RepairedUrl: '{validationResult.RepairedUrl}'");

            if (!validationResult.IsValid)
            {
                Console.WriteLine($"Validation failed: {validationResult.ErrorMessage}");
                ErrorNotification.ShowError(validationResult.ErrorMessage, "Invalid URL", this);
                return;
            }

            string finalUrl = validationResult.RepairedUrl;
            Console.WriteLine($"Final URL to use: '{finalUrl}'");

            if (finalUrl != streamUrl)
            {
                Console.WriteLine($"URL changed: '{streamUrl}' -> '{finalUrl}'");
                StreamUrl = finalUrl;
                Console.WriteLine($"StreamUrl set to: '{StreamUrl}'");
                streamControl?.UpdateUrl(finalUrl, true);
                Console.WriteLine("streamControl.UpdateUrl called");
            }
            else
            {
                Console.WriteLine("URL unchanged, no action needed");
            }

            Console.WriteLine("========== STREAMPANEL SETTINGSSAVED END ==========");
        }
        private void OnStreamFullscreenRequested(object sender, EventArgs e)
        {
            Console.WriteLine("Fullscreen requested from FloatingBar");
            FullscreenRequested?.Invoke(this, EventArgs.Empty);
        }


        private void OnStreamEditRequested(object sender, EventArgs e)
            => Console.WriteLine("Edit requested");

        private void OnStreamRefreshRequested(object sender, EventArgs e)
            => streamControl?.RefreshStream();

        // ========== DISPLAY MANAGEMENT ==========
        private void UpdateDisplay()
        {
            if (string.IsNullOrWhiteSpace(streamUrl))
                ShowPanel();
            else
                ShowStream();
        }

        private void ShowStream()
        {
            if (streamControl == null)
            {
                streamControl = new StreamControl(streamUrl) { Dock = DockStyle.Fill };
                this.Controls.Add(streamControl);
                streamControl.SendToBack();
            }
            else
            {
                streamControl.Visible = true;
                streamControl.UpdateUrl(streamUrl, true);
            }

            streamOverlay.Visible = true;
            UpdateControlLayers();
            this.BackColor = UIStyles.Colors.BackgroundDark;
        }

        private void ShowPanel()
        {
            if (streamControl != null)
                streamControl.Visible = false;

            streamOverlay.Visible = true;
            UpdateControlLayers();
            this.BackColor = UIStyles.Colors.BackgroundBlack;
        }

        private void UpdateControlLayers()
        {
            streamControl?.SendToBack();
            if (streamOverlay?.Visible == true)
                streamOverlay.BringToFront();
        }

        private void OnUrlChanged(string newUrl)
            => UrlChanged?.Invoke(this, newUrl);

        public void Deselect()
            => Deselected?.Invoke(this, EventArgs.Empty);

        // ========== LAYOUT ==========
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            streamOverlay?.UpdatePosition();
        }

        // ========== DISPOSE ==========
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                streamControl?.Dispose();
                streamOverlay?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}