using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Controls;
using WViewer.Helpers;
using WViewer.Helpers.UI;

namespace WViewer
{
    public partial class StreamPanel2 : Panel
    {
        // ========== FIELDS ==========
        private FloatingBar floatingBar;
        private StreamControl streamControl;
        private Label lblLink;

        public FloatingBar FloatingBar => floatingBar;
        public event EventHandler FullscreenRequested;

        // ========== EVENTS ==========
        public event EventHandler<string> LinkClicked;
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
                    UpdateLinkLabel();
                    OnUrlChanged(streamUrl);
                    StreamAdded?.Invoke(this, streamUrl);
                    UpdateFloatingBarButtons();
                }
            }
        }

        // ========== CONSTRUCTOR ==========
        public StreamPanel2()
        {
            this.DoubleBuffered = true;
            this.Dock = DockStyle.Fill;
            this.BackColor = UIStyles.Colors.BackgroundLight;

            InitializeLinkLabel();
            InitializeFloatingBar();

            UpdateDisplay();
        }
        public void SetFullscreenButtonVisibility(bool isOneByOneLayout)
        {
            if (floatingBar != null)
            {
                floatingBar.SetFullscreenButtonVisible(!isOneByOneLayout);
            }
        }

        public void UpdateFloatingBarButtons()
        {
            if (floatingBar != null)
            {
                floatingBar.RefreshButtonVisibility();
            }
        }

        // ========== INITIALIZATION ==========
        private void InitializeLinkLabel()
        {
            lblLink = UIStyles.Labels.CreateMuted("");
            lblLink.TextAlign = ContentAlignment.MiddleCenter;
            lblLink.Dock = DockStyle.Fill;
            lblLink.AllowDrop = true;

            // Drag & Drop
            DragDropHelper.EnableTextDragDrop(lblLink, text =>
            {
                if (!string.IsNullOrWhiteSpace(text))
                    LoadUrl(text);
            });

            this.Controls.Add(lblLink);
            lblLink.BringToFront();
        }
        private void InitializeFloatingBar()
        {
            floatingBar = new FloatingBar
            {
                Parent = this
            };
            floatingBar.SetPosition(this.Height);

            // Events verbinden
            floatingBar.FullscreenRequested += OnStreamFullscreenRequested;
            floatingBar.EditRequested += OnStreamEditRequested;
            floatingBar.RefreshRequested += OnStreamRefreshRequested;
            floatingBar.SettingsSaved += FloatingBar_SettingsSaved;

            this.Controls.Add(floatingBar);
            floatingBar.BringToFront();
        }

        // ========== FLOATINGBAR EVENTS ==========
        private void FloatingBar_SettingsSaved(object sender, string newUrl)
        {
            Console.WriteLine($"FloatingBar: New URL received: {newUrl}");

            var validationResult = UrlValidator.ValidateAndRepairUrl(newUrl);

            if (!validationResult.IsValid)
            {
                ErrorNotification.ShowError(validationResult.ErrorMessage, "Invalid URL", this);
                return;
            }

            string finalUrl = validationResult.RepairedUrl;

            if (finalUrl != streamUrl)
            {
                Console.WriteLine($"URL changed: '{streamUrl}' -> '{finalUrl}'");
                StreamUrl = finalUrl;
                streamControl?.UpdateUrl(finalUrl, true);
            }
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
            lblLink.Visible = false;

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

            floatingBar.Visible = true;
            UpdateControlLayers();
            this.BackColor = UIStyles.Colors.BackgroundDark;
        }

        private void ShowPanel()
        {
            lblLink.Visible = true;
            lblLink.BringToFront();

            if (streamControl != null)
                streamControl.Visible = false;

            floatingBar.Visible = true;
            UpdateControlLayers();
            this.BackColor = UIStyles.Colors.BackgroundLight;
        }

        private void UpdateControlLayers()
        {
            streamControl?.SendToBack();

            if (floatingBar?.Visible == true)
                floatingBar.BringToFront();

            if (lblLink?.Visible == true)
                lblLink.BringToFront();
        }

        // ========== URL HANDLING ==========
        private void LoadUrl(string url)
        {
            var validationResult = UrlValidator.ValidateAndRepairUrl(url);

            if (!validationResult.IsValid)
            {
                ErrorNotification.ShowError(validationResult.ErrorMessage, "Invalid URL", this);
                return;
            }

            try
            {
                StreamUrl = validationResult.RepairedUrl;
                Console.WriteLine($"URL loaded: {StreamUrl}");
            }
            catch (Exception ex)
            {
                ErrorNotification.ShowError($"Could not load stream:\n{ex.Message}", "Load Error", this);
            }
        }

        private void OnUrlChanged(string newUrl)
            => UrlChanged?.Invoke(this, newUrl);

        public void Deselect()
            => Deselected?.Invoke(this, EventArgs.Empty);

        // ========== LINK LABEL ==========
        private void UpdateLinkLabel()
        {
            if (lblLink == null) return;

            if (string.IsNullOrWhiteSpace(streamUrl))
            {
                lblLink.Text = "Drag & Drop\nStream URL here";
                lblLink.ForeColor = UIStyles.Colors.TextSecondary;
            }
            else
            {
                string displayUrl = streamUrl.Length > 50
                    ? streamUrl.Substring(0, 25) + "..." + streamUrl.Substring(streamUrl.Length - 25)
                    : streamUrl;

                lblLink.Text = $"Current Stream:\n{displayUrl}\n\n" +
                              $"Drag & Drop new URL here\nto change stream";
                lblLink.ForeColor = UIStyles.Colors.TextPrimary;
            }
        }

        // ========== LAYOUT ==========
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            floatingBar?.UpdatePosition();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Optional: Rahmen zeichnen
        }

        // ========== DISPOSE ==========
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                streamControl?.Dispose();
                floatingBar?.Dispose();
                lblLink?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}