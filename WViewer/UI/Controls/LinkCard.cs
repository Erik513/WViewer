using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;
using WViewer.UI.Notifications;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// The card in the middle of a cell for choosing its page: an address field and the quick links as tiles.
    /// It is the start page of an empty cell. A right click on a tile edits or deletes the quick link.
    /// </summary>
    internal sealed class LinkCard : System.Windows.Forms.Panel
    {
        private const int MaximumWidth = 480;
        private const int MaximumHeight = 260;
        private const int Inset = 12;
        private const int ActionSize = 32;

        private static readonly IReadOnlyList<StreamSite> FallbackSites = new[]
        {
            new StreamSite("Twitch", "https://www.twitch.tv/"),
            new StreamSite("YouTube", "https://www.youtube.com/")
        };

        private static event EventHandler SitesChanged;

        private readonly IUrlValidator urlValidator;
        private readonly IStreamSiteService siteService;
        private readonly SiteIconProvider icons = new SiteIconProvider();
        private readonly TextBox address;
        private readonly Button open, close;
        private readonly FlowLayoutPanel tiles;

        private bool tilesStale = true;
        private bool addressShown = true;
        private int topInset;

        internal event Action<string> AddressChosen;
        internal event EventHandler CloseRequested;

        internal LinkCard(IUrlValidator urlValidator, IStreamSiteService siteService)
        {
            this.urlValidator = urlValidator;
            this.siteService = siteService;
            Visible = false;
            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundDark);

            address = UIStyles.TextBoxes.CreateStandard("", Loc.S("Paste or enter a link"));
            UIStyles.Localize(address, a => a.AccessibleName = Loc.S("Website address"));
            address.KeyDown += (sender, args) =>
            {
                if (args.KeyCode == Keys.Enter)
                {
                    args.SuppressKeyPress = true;
                    Submit(address.Text);
                }
                else if (args.KeyCode == Keys.Escape)
                {
                    args.SuppressKeyPress = true;
                    CloseRequested?.Invoke(this, EventArgs.Empty);
                }
            };
            DroppedTextReader.EnableLinkDrop(address, Submit, allowFiles: true);

            open = Create(UIStyles.Buttons.Presets.Settings.WithSymbol(UIStyles.Symbols.Forward), "Open", () => Submit(address.Text));
            close = Create(UIStyles.Buttons.Presets.Settings.WithSymbol(UIStyles.Symbols.Close), "Close",
                () => CloseRequested?.Invoke(this, EventArgs.Empty));

            tiles = UIStyles.FlowLayoutPanels.CreateTransparent();
            tiles.AutoSize = false;
            tiles.AutoScroll = true;
            tiles.WrapContents = true;

            Controls.Add(address);
            Controls.Add(open);
            Controls.Add(close);
            Controls.Add(tiles);
            // As in CellToolbar: the window exists before the cell can be removed.
            _ = address.Handle;

            SitesChanged += OnSitesChanged;
        }

        internal bool ContainsAddressFocus => address.ContainsFocus;

        /// <summary>Keeps the card below the panel of the cell; with its address field up there, the card needs none.</summary>
        internal void FitBelow(int panelHeight, bool panelHasAddress)
        {
            topInset = panelHeight;
            addressShown = !panelHasAddress || close.Visible;
            address.Visible = open.Visible = addressShown;
            Arrange();
        }

        internal void ShowFor(string currentAddress, bool closable)
        {
            address.Text = currentAddress ?? string.Empty;
            close.Visible = closable;
            if (tilesStale)
                ReloadTiles();
            Visible = true;
            BringToFront();
            Arrange();
        }

        internal void FocusAddress()
        {
            address.Focus();
            address.SelectAll();
        }

        /// <summary>Centers the card in its cell; small cells get a small card whose tiles scroll.</summary>
        internal void Arrange()
        {
            if (Parent == null)
                return;

            int width = Math.Max(0, Math.Min(MaximumWidth, Parent.ClientSize.Width - 16));
            int height = Math.Max(0, Math.Min(MaximumHeight, Parent.ClientSize.Height - topInset - 16));
            SetBounds((Parent.ClientSize.Width - width) / 2, topInset + (Parent.ClientSize.Height - topInset - height) / 2, width, height);

            int right = width - Inset;
            if (close.Visible)
            {
                close.Location = new Point(right - ActionSize, Inset);
                right -= ActionSize + 4;
            }

            open.Location = new Point(right - ActionSize, Inset);
            right -= ActionSize + 4;
            address.SetBounds(Inset, Inset + (ActionSize - address.Height) / 2, Math.Max(0, right - Inset), address.Height);

            int top = addressShown ? Inset + ActionSize + 8 : Inset;
            tiles.SetBounds(Inset, top, Math.Max(0, width - 2 * Inset), Math.Max(0, height - top - 8));
        }

        private void Submit(string input)
        {
            var result = urlValidator.ValidateAndRepairUrl(input, false);
            if (!result.IsValid)
            {
                ErrorNotification.ShowWarning(result.ErrorMessage, Loc.S("Invalid URL"), this);
                return;
            }

            AddressChosen?.Invoke(result.RepairedUrl);
        }

        private Button Create(ErikwnkWFUI.Styles.UIButtonPreset preset, string english, Action action)
        {
            var button = UIStyles.Buttons.CreateSymbol(preset, Loc.S(english), new Size(ActionSize, ActionSize));
            Loc.BindButtonToolTip(button, english);
            UIStyles.Localize(button, b => b.AccessibleName = Loc.S(english));
            button.Click += (sender, args) => action();
            return button;
        }

        private IReadOnlyList<StreamSite> LoadSites()
        {
            try
            {
                return siteService?.LoadSites() ?? FallbackSites;
            }
            catch (Exception ex)
            {
                WViewer.Diagnostics.UiLog.LogError("Could not load stream sites", ex);
                return FallbackSites;
            }
        }

        private void ReloadTiles()
        {
            tilesStale = false;
            var old = tiles.Controls.Cast<Control>().ToList();
            tiles.Controls.Clear();
            foreach (var control in old)
            {
                control.ContextMenuStrip?.Dispose();
                control.Dispose();
            }

            var sites = LoadSites();
            foreach (var site in sites)
                tiles.Controls.Add(CreateTile(site));

            if (siteService != null)
            {
                var add = Create(UIStyles.Buttons.Presets.Settings.WithSymbol(UIStyles.Symbols.Add), "Add site", () => EditSite(null));
                add.Margin = new Padding(0, 0, 6, 6);
                tiles.Controls.Add(add);
            }

            icons.BeginLoad(tiles, sites);
        }

        private Button CreateTile(StreamSite site)
        {
            var tile = UIStyles.Buttons.CreateStandard(site.Name, site.Url, new Size(132, ActionSize));
            tile.Margin = new Padding(0, 0, 6, 6);
            tile.TextAlign = ContentAlignment.MiddleLeft;
            tile.Padding = new Padding(30, 0, 4, 0);
            tile.AutoEllipsis = true;
            tile.Paint += (sender, args) => icons.Draw(args.Graphics, new Rectangle(8, (tile.Height - 18) / 2, 18, 18), site);
            tile.Click += (sender, args) => Submit(site.Url);

            if (siteService != null)
            {
                var menu = UIStyles.ContextMenuStrips.CreateStandard();
                menu.ShowImageMargin = false;
                menu.Items.Add(Loc.S("Edit selected site"), null, (sender, args) => EditSite(site));
                menu.Items.Add(Loc.S("Delete selected site"), null, (sender, args) => DeleteSite(site));
                tile.ContextMenuStrip = menu;
            }

            return tile;
        }

        private void EditSite(StreamSite existing)
        {
            // The click comes from a control that reloading disposes: finish the event first.
            BeginInvoke(new Action(() =>
            {
                var site = PromptForSite(existing);
                if (site == null)
                    return;

                if (!siteService.SaveSite(site, existing?.Url ?? string.Empty, out string errorMessage))
                {
                    ErrorNotification.ShowWarning(errorMessage, Loc.S("Site not saved"), this);
                    return;
                }

                if (existing != null)
                    icons.Remove(existing);
                SitesChanged?.Invoke(this, EventArgs.Empty);
            }));
        }

        private void DeleteSite(StreamSite site)
        {
            BeginInvoke(new Action(() =>
            {
                if (!ErrorNotification.ShowConfirmation(Loc.S("Delete site \"{0}\"?", site.Name), Loc.S("Delete site"), this))
                    return;

                if (!siteService.DeleteSite(site.Url))
                {
                    ErrorNotification.ShowWarning(Loc.S("The selected site could not be deleted."), Loc.S("Delete site"), this);
                    return;
                }

                icons.Remove(site);
                SitesChanged?.Invoke(this, EventArgs.Empty);
            }));
        }

        private StreamSite PromptForSite(StreamSite existing)
        {
            using (var dialog = UIStyles.Forms.CreateOptionsStandard(Loc.S(existing != null ? "Edit site" : "Add site")))
            using (var nameBox = UIStyles.TextBoxes.CreateStandard(existing?.Name ?? string.Empty, Loc.S("Site name")))
            using (var urlBox = UIStyles.TextBoxes.CreateStandard(existing?.Url ?? string.Empty, "https://example.com/"))
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.SaveButtonText = Loc.S(existing != null ? "Save" : "Add");

                DroppedTextReader.EnableLinkDrop(urlBox, dropped =>
                {
                    var validation = urlValidator.ValidateAndRepairUrl(dropped, true);
                    urlBox.Text = validation.IsValid ? validation.RepairedUrl : dropped;
                    if (string.IsNullOrWhiteSpace(nameBox.Text))
                        nameBox.Text = urlBox.Text;
                }, allowFiles: true);

                dialog.PropertyTable.AddRow(Loc.S("Name"), nameBox);
                dialog.PropertyTable.AddRow(Loc.S("URL"), urlBox);
                dialog.FitToContent();
                dialog.Shown += (sender, args) =>
                {
                    nameBox.Focus();
                    nameBox.SelectAll();
                };

                return dialog.ShowDialog(FindForm()) == DialogResult.OK
                    ? new StreamSite(nameBox.Text.Trim(), urlBox.Text.Trim())
                    : null;
            }
        }

        private void OnSitesChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
                return;

            tilesStale = true;
            if (Visible)
                ReloadTiles();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SitesChanged -= OnSitesChanged;
                foreach (Control tile in tiles.Controls)
                    tile.ContextMenuStrip?.Dispose();
                icons.DisposeAll();
            }

            base.Dispose(disposing);
        }
    }
}
