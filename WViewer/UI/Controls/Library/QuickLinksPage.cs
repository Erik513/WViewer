using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Data.Repositories;
using WViewer.Localization;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using ComboBox = System.Windows.Forms.ComboBox;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// The quick links as a list, found by a search and sorted as the presets are: in an order of the user's own made by
    /// dragging, by name or by use. A link is added and edited in the place of the list.
    /// </summary>
    internal sealed class QuickLinksPage : LibraryPageControl
    {
        private readonly IStreamSiteService siteService;
        private readonly ViewSettingsStore settings;
        private PresetSortMode sortMode = PresetSortMode.Manual;
        private TableLayoutPanel list;
        private TextBox search;
        private ComboBox sortBox;
        private ConfirmBar confirm;
        private bool isFilling;

        internal QuickLinksPage(IStreamSiteService siteService, ViewSettingsStore settings = null)
        {
            this.siteService = siteService;
            this.settings = settings;
            if (settings != null)
                sortMode = settings.LoadSiteSort();
        }

        /// <summary>The links in the order shown.</summary>
        internal IReadOnlyList<QuickLinkRow> Rows =>
            list?.Controls.OfType<QuickLinkRow>().ToList() ?? new List<QuickLinkRow>();

        internal PresetSortMode SortMode => sortMode;

        protected override void Empty()
        {
            base.Empty();
            list = null;
            search = null;
            sortBox = null;
            confirm = null;
        }

        internal void FocusSite(ScrollableControl scroller, StreamSite site, bool delete)
        {
            var row = Rows.FirstOrDefault(item => string.Equals(item.Link.Url, site?.Url, StringComparison.OrdinalIgnoreCase));
            if (row == null)
            {
                Later(Add);
                return;
            }

            scroller.ScrollControlIntoView(row);
            row.Focus();
            Later(() =>
            {
                if (delete)
                    ConfirmDeleteSite(row);
                else
                    Edit(row);
            });
        }

        protected override void Build()
        {
            if (siteService == null)
                return;

            search = LibraryControls.CreateField("", "Search quick links");
            search.TextChanged += (sender, args) => Quietly(ApplyFilter);
            sortBox = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            sortBox.Items.AddRange(new object[] { Loc.S("Own order"), Loc.S("Name (A–Z)"), Loc.S("Last used") });
            sortBox.AccessibleName = Loc.S("Sort quick links");
            sortBox.SelectionChangeCommitted += (sender, args) =>
            {
                var mode = (PresetSortMode)sortBox.SelectedIndex;
                Later(() => SetSortMode(mode));
            };

            var add = LibraryControls.TextButton("+  " + Loc.S("Add quick link"), () => Later(Add), primary: true);
            var toolbar = LibraryControls.CreateRow(new Control[] { search, sortBox }, new[] { 100f, 0f }, add);
            toolbar.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, 170);
            toolbar.MinimumSize = new Size(0, LibraryControls.ButtonSize);
            toolbar.Margin = new Padding(0, 0, 0, 16);
            Controls.Add(toolbar);

            confirm = new ConfirmBar();
            Controls.Add(confirm);
            list = LibraryControls.CreateTable(100f);
            Controls.Add(list);
        }

        private List<StreamSite> Ordered() => SiteOrder.Apply(siteService.LoadSites(), sortMode);

        // Rows of links that are still there stay.
        protected override void Fill()
        {
            if (list == null)
                return;

            var kept = Rows.ToList();
            var sites = Ordered();
            for (int index = 0; index < sites.Count; index++)
            {
                var row = kept.FirstOrDefault(item => item.Link.Url == sites[index].Url && item.Link.Name == sites[index].Name);
                if (row != null)
                    kept.Remove(row);
                else
                    list.Controls.Add(row = CreateRow(sites[index]));
                list.Controls.SetChildIndex(row, index);
            }

            foreach (var gone in kept)
                LibraryControls.Remove(gone);

            isFilling = true;
            sortBox.SelectedIndex = (int)sortMode;
            isFilling = false;
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string wanted = search?.Text.Trim() ?? string.Empty;
            foreach (var row in Rows)
                row.Visible = wanted.Length == 0 ||
                    row.Link.Name.IndexOf(wanted, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                    row.Link.Url.IndexOf(wanted, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private void SetSortMode(PresetSortMode mode)
        {
            if (isFilling || mode == sortMode)
                return;

            sortMode = mode;
            settings?.SaveSiteSort(mode);
            LinkCard.NotifySitesChanged();
            Quietly(Fill);
        }

        private QuickLinkRow CreateRow(StreamSite site)
        {
            var row = new QuickLinkRow(site);
            row.EditRequested += () => Later(() => Edit(row));
            row.DeleteRequested += () => Later(() => ConfirmDeleteSite(row));
            row.MoveRequested += offset => MoveRow(row, list.Controls.GetChildIndex(row) + offset);
            row.Dragged += OnDragged;
            row.Dropped += dropped => Store();
            return row;
        }

        private void Add()
        {
            string wanted = null;
            OpenEditor(new QuickLinkEditor(null, true, site =>
            {
                if (!siteService.SaveSite(site, string.Empty, out string problem))
                    return problem ?? Loc.S("The site could not be saved.");
                wanted = site.Name.Length == 0 ? site.Url : site.Name;
                return null;
            }, () =>
            {
                LinkCard.NotifySitesChanged();
                CloseEditor();
                Done(Loc.S("Site added: {0}", wanted));
            }, CloseEditor), "New quick link");
        }

        private void Edit(QuickLinkRow row)
        {
            var site = row.Link;
            StreamSite changed = null;
            OpenEditor(new QuickLinkEditor(site, false, edited =>
            {
                if (edited.Name == site.Name && edited.Url == site.Url)
                    return null;
                if (!siteService.SaveSite(edited, site.Url, out string problem))
                    return problem ?? Loc.S("The site could not be saved.");
                changed = edited;
                return null;
            }, () =>
            {
                CloseEditor();
                if (changed == null)
                    return;

                LinkCard.NotifySitesChanged();
                Done(Loc.S("Site saved: {0}", changed.Name));
            }, CloseEditor), "Edit quick link");
        }

        // While dragging, the row takes the place under the pointer; the order is stored when it is dropped.
        private void OnDragged(QuickLinkRow row, Point screen)
        {
            if (search.Text.Trim().Length > 0)
                return;

            int y = list.PointToClient(screen).Y;
            int target = Rows.Count(other => other != row && other.Top + other.Height / 2 < y);
            if (target != list.Controls.GetChildIndex(row))
                list.Controls.SetChildIndex(row, target);
        }

        /// <summary>Moves the link to the given place of the list and stores that.</summary>
        internal void MoveRow(QuickLinkRow row, int target)
        {
            target = Math.Max(0, Math.Min(target, Rows.Count - 1));
            list.Controls.SetChildIndex(row, target);
            Store();
            row.Focus();
        }

        // What is shown is the order from now on, whichever way it was sorted.
        private void Store()
        {
            var wanted = Rows.Select(row => row.Link.Url).ToList();
            for (int target = 0; target < wanted.Count; target++)
            {
                int current = siteService.LoadSites().Select(site => site.Url).ToList()
                    .FindIndex(url => string.Equals(url, wanted[target], StringComparison.OrdinalIgnoreCase));
                if (current >= 0 && current != target && !siteService.MoveSite(wanted[target], target - current))
                {
                    Fail(Loc.S("The site could not be saved."));
                    Later(Reload);
                    return;
                }
            }

            if (sortMode != PresetSortMode.Manual)
            {
                sortMode = PresetSortMode.Manual;
                settings?.SaveSiteSort(sortMode);
                isFilling = true;
                sortBox.SelectedIndex = (int)sortMode;
                isFilling = false;
            }

            LinkCard.NotifySitesChanged();
        }

        private void ConfirmDeleteSite(QuickLinkRow row)
        {
            var site = row.Link;
            confirm.Ask(Loc.S("Delete site \"{0}\"?", site.Name), () =>
            {
                if (!siteService.DeleteSite(site.Url))
                {
                    Fail(Loc.S("The selected site could not be deleted."));
                    return;
                }

                LinkCard.NotifySitesChanged();
                Done(Loc.S("Site deleted: {0}", site.Name));
                LibraryControls.Remove(row);
            });
        }
    }
}
