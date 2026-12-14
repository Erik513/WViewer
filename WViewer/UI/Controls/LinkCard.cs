using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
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
        private const int MaximumHeightOnStartPage = 360;
        private const int MaximumHeightWithPresets = 460;
        private const int Inset = 12;
        private const int ActionSize = 32;

        private static event EventHandler SitesChanged;

        private readonly IUrlValidator urlValidator;
        private readonly IStreamSiteService siteService;
        private readonly SiteIconProvider icons = new SiteIconProvider();
        private readonly TextBox address;
        private readonly Button open, close;
        private readonly FlowLayoutPanel tiles;

        private bool tilesStale = true;
        private IReadOnlyList<string> presets = Array.Empty<string>();
        internal event Action<string> PresetChosen;
        private string closedPage;
        internal event Action<StreamLayoutOption> LayoutChosen;
        // The layouts offered on the start page; none elsewhere.
        private IReadOnlyList<StreamLayoutOption> layouts = Array.Empty<StreamLayoutOption>();
        private bool addressShown = true;
        private int topInset;

        internal event Action<string> AddressChosen;
        internal event EventHandler CloseRequested;
        /// <summary>Quick links are edited in the settings; null asks for a new one, true to delete the given one.</summary>
        internal event Action<StreamSite, bool> ManageSiteRequested;

        internal static void NotifySitesChanged() => SitesChanged?.Invoke(null, EventArgs.Empty);

        internal LinkCard(IUrlValidator urlValidator, IStreamSiteService siteService)
        {
            this.urlValidator = urlValidator;
            this.siteService = siteService;
            Visible = false;
            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundDark);

            address = UIStyles.TextBoxes.CreateStandard("", Loc.S("Paste or enter a link"));
            UIStyles.Localize(address, a =>
            {
                a.AccessibleName = Loc.S("Website address");
                ((ErikwnkWFUI.Controls.TextField)a).Placeholder = Loc.S("Paste or enter a link");
            });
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
            LinkDrag.EnableSource(address);
            LinkValidation.Watch(address);
            PlaceholderRefit.Apply(address);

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

        /// <summary>Keeps the card below the panel of the cell; with its address field up there, the card needs none.</summary>
        internal void FitBelow(int panelHeight, bool panelHasAddress)
        {
            topInset = panelHeight;
            addressShown = !panelHasAddress || close.Visible;
            address.Visible = open.Visible = addressShown;
            Arrange();
        }

        /// <summary>The page that was closed in this view; null offers nothing.</summary>
        internal void SetClosedPage(string url)
        {
            if (closedPage == url)
                return;

            closedPage = url;
            tilesStale = true;
            if (Visible)
                ReloadTiles();
        }

        /// <summary>
        /// What the card offers as the start page of the window: an explanation, the saved presets and a few layouts.
        /// Without layouts it is the card of an ordinary view.
        /// </summary>
        internal void SetStartPage(IReadOnlyList<string> names, IReadOnlyList<StreamLayoutOption> offered)
        {
            if (presets.SequenceEqual(names) && layouts.SequenceEqual(offered))
                return;

            presets = names.ToList();
            layouts = offered.ToList();
            // Also while hidden: the card of a window that is not shown yet counts as hidden.
            ReloadTiles();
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
            int height = Math.Max(0, Math.Min(presets.Count > 0 ? MaximumHeightWithPresets : layouts.Count > 0 ? MaximumHeightOnStartPage : MaximumHeight, Parent.ClientSize.Height - topInset - 16));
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
                return siteService == null ? StreamSiteService.DefaultSites
                    : SiteOrder.Apply(siteService.LoadSites(), new WViewer.Data.Repositories.ViewSettingsStore().LoadSiteSort());
            }
            catch (Exception ex)
            {
                WViewer.Diagnostics.UiLog.LogError("Could not load stream sites", ex);
                return StreamSiteService.DefaultSites;
            }
        }

        // Tiles stay as long as what they stand for does; only new ones are made and vanished ones removed.
        private void ReloadTiles()
        {
            tilesStale = false;
            var sites = LoadSites();
            ApplyTiles(WantedTiles(sites));
            icons.BeginLoad(tiles, sites);
        }

        // What the card shows, in order: the key that identifies a tile, how to make it, and whether a line ends after it.
        private List<(string Key, Func<Control> Create, bool Break)> WantedTiles(IReadOnlyList<StreamSite> sites)
        {
            var wanted = new List<(string Key, Func<Control> Create, bool Break)>();

            if (!string.IsNullOrWhiteSpace(closedPage))
            {
                string url = closedPage;
                wanted.Add((Loc.S("Undo close: {0}", url), () => CreateReopen(url), true));
            }

            if (layouts.Count > 0)
                wanted.Add(Heading("Paste a link into the address bar or choose a site."));

            if (presets.Count > 0)
            {
                wanted.Add(Heading("Presets"));
                for (int index = 0; index < presets.Count; index++)
                {
                    string name = presets[index];
                    wanted.Add(("preset " + name, () => CreatePresetTile(name), index == presets.Count - 1));
                }

                wanted.Add(Heading("Quick links"));
            }

            foreach (var site in sites)
            {
                var item = site;
                // With the language: the menu of the tile is in it.
                wanted.Add(("site " + item.Url + " " + item.Name + " " + Loc.S("Edit selected site"), () => CreateTile(item), false));
            }

            if (siteService != null)
                wanted.Add(("add", CreateAddTile, false));

            if (layouts.Count > 0)
            {
                if (wanted.Count > 0)
                {
                    var last = wanted[wanted.Count - 1];
                    wanted[wanted.Count - 1] = (last.Key, last.Create, true);
                }

                wanted.Add(Heading("Or show several websites side by side:"));
                var offered = layouts;
                wanted.Add(("layouts " + string.Join(" ", offered.Select(layout => layout.DisplayName)), () => CreateLayouts(offered), false));
            }

            return wanted;
        }

        private void ApplyTiles(IReadOnlyList<(string Key, Func<Control> Create, bool Break)> wanted)
        {
            QuietChange.Run(tiles, () =>
            {
                var old = tiles.Controls.Cast<Control>().ToList();
                for (int index = 0; index < wanted.Count; index++)
                {
                    var tile = old.FirstOrDefault(control => control.Name == wanted[index].Key);
                    if (tile != null)
                        old.Remove(tile);
                    else
                    {
                        tile = wanted[index].Create();
                        tile.Name = wanted[index].Key;
                        tiles.Controls.Add(tile);
                    }

                    tiles.Controls.SetChildIndex(tile, index);
                    tiles.SetFlowBreak(tile, wanted[index].Break);
                }

                foreach (var control in old)
                {
                    tiles.Controls.Remove(control);
                    control.ContextMenuStrip?.Dispose();
                    control.Dispose();
                }
            });
        }

        private (string, Func<Control>, bool) Heading(string english) => ("heading " + english, () => CreateHeading(english), true);

        private Control CreatePresetTile(string name)
        {
            var tile = UIStyles.Buttons.CreatePrimary(name);
            tile.Size = new Size(132, ActionSize);
            tile.Margin = new Padding(0, 0, 6, 6);
            tile.AutoEllipsis = true;
            // Loading changes these tiles: finish the click first.
            tile.Click += (sender, args) => BeginInvoke(new Action(() => PresetChosen?.Invoke(name)));
            return tile;
        }

        private Control CreateAddTile()
        {
            var add = Create(UIStyles.Buttons.Presets.Settings.WithSymbol(UIStyles.Symbols.Add), "Add site", () => RequestManage(null, false));
            add.Margin = new Padding(0, 0, 6, 6);
            return add;
        }

        private Control CreateReopen(string url)
        {
            var reopen = UIStyles.Buttons.CreateStandard(Loc.S("Undo close: {0}", url), url, new Size(400, ActionSize));
            reopen.AutoEllipsis = true;
            reopen.Margin = new Padding(0, 0, 0, 8);
            reopen.Click += (sender, args) => BeginInvoke(new Action(() => Submit(url)));
            return reopen;
        }

        private Control CreateLayouts(IReadOnlyList<StreamLayoutOption> offered)
        {
            var picker = new LayoutPicker(offered, offered.Count) { Selected = string.Empty, Margin = Padding.Empty };
            // Choosing builds the cells anew: finish the click first.
            picker.LayoutChosen += layout => BeginInvoke(new Action(() => LayoutChosen?.Invoke(layout)));
            return picker;
        }

        private Control CreateHeading(string english)
        {
            var heading = UIStyles.Labels.CreateStandard(Loc.S(english));
            UIStyles.Localize(heading, l => l.Text = Loc.S(english));
            heading.AutoSize = true;
            heading.Margin = new Padding(0, 4, 0, 4);
            return heading;
        }

        private Button CreateTile(StreamSite site)
        {
            var tile = UIStyles.Buttons.CreateStandard(site.Name, site.Url, new Size(132, ActionSize));
            tile.Margin = new Padding(0, 0, 6, 6);
            tile.TextAlign = ContentAlignment.MiddleLeft;
            tile.Padding = new Padding(30, 0, 4, 0);
            tile.AutoEllipsis = true;
            tile.Paint += (sender, args) => icons.Draw(args.Graphics, new Rectangle(8, (tile.Height - 18) / 2, 18, 18), site);
            tile.Click += (sender, args) =>
            {
                Submit(site.Url);
                siteService?.MarkUsed(site.Url);
            };

            if (siteService != null)
            {
                var menu = UIStyles.ContextMenuStrips.CreateStandard();
                menu.ShowImageMargin = false;
                menu.Items.Add(Loc.S("Edit selected site"), null, (sender, args) => RequestManage(site, false));
                menu.Items.Add(Loc.S("Delete selected site"), null, (sender, args) => RequestManage(site, true));
                tile.ContextMenuStrip = menu;
            }

            return tile;
        }

        // Opening the settings reloads these tiles: finish the click first.
        private void RequestManage(StreamSite site, bool delete) =>
            BeginInvoke(new Action(() => ManageSiteRequested?.Invoke(site, delete)));

        private void OnSitesChanged(object sender, EventArgs e)
        {
            if (IsDisposed)
                return;

            tilesStale = true;
            // A card of another thread builds its tiles anew when it is shown next.
            if (!InvokeRequired && Visible)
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
