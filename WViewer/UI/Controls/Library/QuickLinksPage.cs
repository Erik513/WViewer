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
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// The quick links as a list that is sorted by dragging or by name. A link is added and edited in a window of its own.
    /// </summary>
    internal sealed class QuickLinksPage : LibraryPageControl
    {
        private readonly IStreamSiteService siteService;
        private TableLayoutPanel list;

        internal QuickLinksPage(IStreamSiteService siteService)
        {
            this.siteService = siteService;
        }

        /// <summary>The links in the order shown.</summary>
        internal IReadOnlyList<QuickLinkRow> Rows =>
            list?.Controls.OfType<QuickLinkRow>().ToList() ?? new List<QuickLinkRow>();

        protected override void Empty()
        {
            base.Empty();
            list = null;
        }

        internal void FocusSite(ScrollableControl scroller, StreamSite site, bool delete)
        {
            var row = Rows.FirstOrDefault(item => string.Equals(item.Site.Url, site?.Url, StringComparison.OrdinalIgnoreCase));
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

            var hint = LibraryControls.CreateText(Loc.S("Drag a link to sort the list."));
            UIStyles.Colors.Follow(hint, () => hint.ForeColor = UIStyles.Colors.TextMuted);
            var toolbar = LibraryControls.CreateRow(new Control[] { hint }, new[] { 100f },
                LibraryControls.TextButton(Loc.S("Sort A–Z"), () => Later(SortByName)),
                LibraryControls.TextButton("+  " + Loc.S("Add quick link"), () => Later(Add), primary: true));
            hint.Margin = Padding.Empty;
            hint.Anchor = AnchorStyles.Left;
            toolbar.MinimumSize = new Size(0, LibraryControls.ButtonSize);
            toolbar.Margin = new Padding(0, 0, 0, 16);
            Controls.Add(toolbar);

            list = LibraryControls.CreateTable(100f);
            Controls.Add(list);
        }

        // Rows of links that are still there stay.
        protected override void Fill()
        {
            if (list == null)
                return;

            var kept = Rows.ToList();
            var sites = siteService.LoadSites();
            for (int index = 0; index < sites.Count; index++)
            {
                var row = kept.FirstOrDefault(item => item.Site.Url == sites[index].Url && item.Site.Name == sites[index].Name);
                if (row != null)
                    kept.Remove(row);
                else
                    list.Controls.Add(row = CreateRow(sites[index]));
                list.Controls.SetChildIndex(row, index);
            }

            foreach (var gone in kept)
                LibraryControls.Remove(gone);
        }

        private QuickLinkRow CreateRow(StreamSite site)
        {
            var row = new QuickLinkRow(site);
            row.EditRequested += () => Later(() => Edit(row));
            row.DeleteRequested += () => Later(() => ConfirmDeleteSite(row));
            row.MoveRequested += offset => Move(row, list.Controls.GetChildIndex(row) + offset);
            row.Dragged += OnDragged;
            row.Dropped += dropped => Store(dropped, list.Controls.GetChildIndex(dropped));
            return row;
        }

        private void Add()
        {
            string wanted = null;
            bool saved = QuickLinkEditDialog.Show(this, null, true, site =>
            {
                if (!siteService.SaveSite(site, string.Empty, out string problem))
                    return problem ?? Loc.S("The site could not be saved.");
                wanted = site.Name.Length == 0 ? site.Url : site.Name;
                return null;
            });
            if (!saved)
                return;

            LinkCard.NotifySitesChanged();
            Done(Loc.S("Site added: {0}", wanted));
            Quietly(Fill);
        }

        private void Edit(QuickLinkRow row)
        {
            var site = row.Site;
            StreamSite changed = null;
            bool saved = QuickLinkEditDialog.Show(this, site, false, edited =>
            {
                if (edited.Name == site.Name && edited.Url == site.Url)
                    return null;
                if (!siteService.SaveSite(edited, site.Url, out string problem))
                    return problem ?? Loc.S("The site could not be saved.");
                changed = edited;
                return null;
            });
            if (!saved || changed == null)
                return;

            LinkCard.NotifySitesChanged();
            Done(Loc.S("Site saved: {0}", changed.Name));
            Quietly(Fill);
        }

        // The links by name; the order of the list stays the one that is stored.
        private void SortByName()
        {
            var wanted = siteService.LoadSites().OrderBy(site => site.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(site => site.Url).ToList();
            for (int target = 0; target < wanted.Count; target++)
            {
                int current = siteService.LoadSites().Select(site => site.Url).ToList()
                    .FindIndex(url => string.Equals(url, wanted[target], StringComparison.OrdinalIgnoreCase));
                if (current != target && !siteService.MoveSite(wanted[target], target - current))
                {
                    Fail(Loc.S("The site could not be saved."));
                    break;
                }
            }

            LinkCard.NotifySitesChanged();
            Quietly(Fill);
        }

        // While dragging, the row takes the place under the pointer; the order is stored when it is dropped.
        private void OnDragged(QuickLinkRow row, Point screen)
        {
            int y = list.PointToClient(screen).Y;
            int target = Rows.Count(other => other != row && other.Top + other.Height / 2 < y);
            if (target != list.Controls.GetChildIndex(row))
                list.Controls.SetChildIndex(row, target);
        }

        /// <summary>Moves the link to the given place of the list and stores that.</summary>
        internal void Move(QuickLinkRow row, int target)
        {
            target = Math.Max(0, Math.Min(target, Rows.Count - 1));
            list.Controls.SetChildIndex(row, target);
            Store(row, target);
            row.Focus();
        }

        private void Store(QuickLinkRow row, int target)
        {
            var stored = siteService.LoadSites().Select(site => site.Url).ToList();
            int offset = target - stored.FindIndex(url => string.Equals(url, row.Site.Url, StringComparison.OrdinalIgnoreCase));
            if (offset == 0)
                return;

            if (!siteService.MoveSite(row.Site.Url, offset))
            {
                Fail(Loc.S("The site could not be saved."));
                Later(Reload);
                return;
            }

            LinkCard.NotifySitesChanged();
        }

        private void ConfirmDeleteSite(QuickLinkRow row)
        {
            var site = row.Site;
            if (!ErrorNotification.ShowConfirmation(Loc.S("Delete site \"{0}\"?", site.Name), Loc.S("Delete site"), this))
                return;

            if (!siteService.DeleteSite(site.Url))
            {
                Fail(Loc.S("The selected site could not be deleted."));
                return;
            }

            LinkCard.NotifySitesChanged();
            Done(Loc.S("Site deleted: {0}", site.Name));
            LibraryControls.Remove(row);
        }
    }
}
