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
        private const int Inset = 12;
        private const int ActionSize = 32;

        private static event EventHandler SitesChanged;

        private readonly IUrlValidator urlValidator;
        private readonly IStreamSiteService siteService;
        private readonly TextBox address;
        private readonly Button open, close;
        private readonly FlowLayoutPanel tiles;

        private bool tilesStale = true;
        private IReadOnlyList<string> presets = Array.Empty<string>();
        internal event Action<string> PresetChosen;
        /// <summary>The list of presets leads to the page of the presets.</summary>
        internal event Action ManagePresetsRequested;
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

            open = Create(UIStyles.Buttons.Presets.Settings.WithColors(null).WithSymbol(UIStyles.Symbols.Forward), "Open", () => Submit(address.Text));
            close = Create(UIStyles.Buttons.Presets.Settings.WithColors(null).WithSymbol(UIStyles.Symbols.Close), "Close",
                () => CloseRequested?.Invoke(this, EventArgs.Empty));

            tiles = UIStyles.FlowLayoutPanels.CreateTransparent();
            tiles.AutoSize = false;
            tiles.AutoScroll = true;
            tiles.FlowDirection = FlowDirection.TopDown;
            tiles.WrapContents = false;

            Controls.Add(address);
            Controls.Add(open);
            Controls.Add(close);
            Controls.Add(tiles);
            // As in CellToolbar: the window exists before the cell can be removed.
            _ = address.Handle;

            SitesChanged += OnSitesChanged;
            UIStyles.LanguageChanged += OnLanguageChanged;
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
            int topOfTiles = addressShown ? Inset + ActionSize + 8 : Inset;
            int wanted = topOfTiles + ContentHeight() + 8;
            int height = Math.Max(0, Math.Min(wanted, Parent.ClientSize.Height - topInset - 16));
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

            tiles.SetBounds(Inset, topOfTiles, Math.Max(0, width - 2 * Inset), Math.Max(0, height - topOfTiles - 8));
            FitContent();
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

        // The card is built anew: it is small, and the lists are filled when it is shown.
        private void ReloadTiles()
        {
            tilesStale = false;
            var sites = LoadSites();
            var old = tiles.Controls.Cast<Control>().ToList();
            tiles.SuspendLayout();
            foreach (var control in old)
            {
                tiles.Controls.Remove(control);
                control.Dispose();
            }

            if (!string.IsNullOrWhiteSpace(closedPage))
                tiles.Controls.Add(CreateReopen(closedPage));

            if (layouts.Count > 0)
                tiles.Controls.Add(CreateHeading("Paste a link into the address bar or choose a site."));

            // The start page offers the presets, also when there is none yet: the list still leads to their page.
            if (presets.Count > 0 || layouts.Count > 0)
            {
                var entries = presets.Select(name => (name, (Action)(() => PresetChosen?.Invoke(name)))).ToList();
                entries.Add((Loc.S("Manage presets..."), () => BeginInvoke(new Action(() => ManagePresetsRequested?.Invoke()))));
                tiles.Controls.Add(CreateChooser("Choose a preset...", entries));
            }

            var siteEntries = sites.Select(site => (site.Name, (Action)(() =>
            {
                Submit(site.Url);
                siteService?.MarkUsed(site.Url);
            }))).ToList();
            if (siteService != null)
                siteEntries.Add((Loc.S("Manage quick links..."), () => RequestManage(null, false)));
            if (siteEntries.Count > 0)
                tiles.Controls.Add(CreateChooser("Choose a quick link...", siteEntries));

            if (layouts.Count > 0)
            {
                tiles.Controls.Add(CreateHeading("Or show several websites side by side:"));
                var offered = layouts;
                tiles.Controls.Add(CreateLayouts(offered));
            }

            tiles.ResumeLayout(true);
            Arrange();
        }

        // A list that shows what it is for until something is chosen; the choice is carried out at once and the list is reset.
        private Control CreateChooser(string prompt, IReadOnlyList<(string Text, Action Choose)> entries)
        {
            var box = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            box.Margin = new Padding(0, 0, 0, 8);
            box.AccessibleName = Loc.S(prompt);
            box.Items.Add(Loc.S(prompt));
            foreach (var entry in entries)
                box.Items.Add(entry.Text);
            box.SelectedIndex = 0;
            box.SelectionChangeCommitted += (sender, args) =>
            {
                int chosen = box.SelectedIndex - 1;
                box.SelectedIndex = 0;
                // Choosing changes the cells and the card: finish the click first.
                if (chosen >= 0 && chosen < entries.Count)
                    BeginInvoke(entries[chosen].Choose);
            };
            return box;
        }

        // The controls are as wide as the card; a scrollbar only comes when the cell is too small for them.
        private void FitContent()
        {
            int needed = tiles.Controls.Cast<Control>().Sum(control => control.Height + control.Margin.Vertical);
            int width = tiles.Width - (needed > tiles.Height ? SystemInformation.VerticalScrollBarWidth : 0);
            foreach (Control control in tiles.Controls)
            {
                if (control is System.Windows.Forms.ComboBox || control is Button)
                    control.Width = Math.Max(60, Math.Min(width, MaximumWidth));
            }
        }

        private int ContentHeight() => tiles.Controls.Cast<Control>().Sum(control => control.Height + control.Margin.Vertical);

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

        // Opening the settings reloads these tiles: finish the click first.
        private void RequestManage(StreamSite site, bool delete) =>
            BeginInvoke(new Action(() => ManageSiteRequested?.Invoke(site, delete)));

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            tilesStale = true;
            if (Visible && !IsDisposed)
            {
                ReloadTiles();
                Arrange();
            }
        }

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
                UIStyles.LanguageChanged -= OnLanguageChanged;
            }

            base.Dispose(disposing);
        }
    }
}
