using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// A row for a new quick link on top, below the links as a list that is sorted by dragging. One link at a time
    /// is edited in its place.
    /// </summary>
    internal sealed class QuickLinksPage : LibraryPageControl
    {
        private readonly IStreamSiteService siteService;
        private TableLayoutPanel list;
        private TextBox newSiteName;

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
            newSiteName = null;
        }

        internal void FocusSite(ScrollableControl scroller, StreamSite site, bool delete)
        {
            var row = Rows.FirstOrDefault(item => string.Equals(item.Site.Url, site?.Url, StringComparison.OrdinalIgnoreCase));
            if (row != null)
            {
                scroller.ScrollControlIntoView(row);
                if (delete)
                    ConfirmDeleteSite(row);
                else
                    Edit(row);
            }
            else if (newSiteName != null)
            {
                scroller.ScrollControlIntoView(newSiteName);
                newSiteName.Focus();
            }
        }

        protected override void Build()
        {
            if (siteService == null)
                return;

            Controls.Add(CreateNewRow());
            list = LibraryControls.CreateTable(100f);
            Controls.Add(list);

            var hint = LibraryControls.CreateText(Loc.S("Drag a link to sort the list."));
            UIStyles.Colors.Follow(hint, () => hint.ForeColor = UIStyles.Colors.TextMuted);
            hint.Margin = new Padding(0, 8, 0, 0);
            Controls.Add(hint);
        }

        // Rows of links that are still there stay; an open editor or question is closed.
        protected override void Fill()
        {
            if (list == null)
                return;

            Pending.Clear();
            var kept = Rows.ToList();
            foreach (var other in list.Controls.Cast<Control>().Where(item => !(item is QuickLinkRow)).ToList())
                LibraryControls.Remove(other);

            var sites = siteService.LoadSites();
            for (int index = 0; index < sites.Count; index++)
            {
                var row = kept.FirstOrDefault(item => item.Site.Url == sites[index].Url && item.Site.Name == sites[index].Name);
                if (row != null)
                    kept.Remove(row);
                else
                    list.Controls.Add(row = CreateRow(sites[index]));
                row.Visible = true;
                list.Controls.SetChildIndex(row, index);
            }

            foreach (var gone in kept)
                LibraryControls.Remove(gone);
        }

        private Control CreateNewRow()
        {
            var name = LibraryControls.CreateField("", "Site name");
            var url = CreateUrlField("", name);
            Action add = () =>
            {
                if (string.IsNullOrWhiteSpace(url.Text))
                {
                    url.Focus();
                    return;
                }

                string wanted = name.Text.Trim(), address = url.Text.Trim();
                if (!siteService.SaveSite(new StreamSite(wanted, address), string.Empty, out string problem))
                {
                    Fail(problem);
                    return;
                }

                LinkCard.NotifySitesChanged();
                Done(Loc.S("Site added: {0}", wanted.Length == 0 ? address : wanted));
                // The new link is the one the list did not have yet.
                var shown = Rows.Select(item => item.Site.Url).ToList();
                foreach (var site in siteService.LoadSites().Where(item => !shown.Contains(item.Url)))
                    list.Controls.Add(CreateRow(site));
                name.Text = url.Text = string.Empty;
                newSiteName.Focus();
            };
            LibraryControls.OnEnter(name, () => Later(add));
            LibraryControls.OnEnter(url, () => Later(add));
            newSiteName = name;

            var row = LibraryControls.CreateRow(new Control[] { name, url }, new[] { 35f, 65f },
                LibraryControls.TextButton(Loc.S("Add"), () => Later(add), primary: true));
            row.Margin = new Padding(0, 0, 0, 16);
            return row;
        }

        private QuickLinkRow CreateRow(StreamSite site)
        {
            var row = new QuickLinkRow(site);
            row.EditRequested += () => Edit(row);
            row.DeleteRequested += () => ConfirmDeleteSite(row);
            row.MoveRequested += offset => Move(row, list.Controls.GetChildIndex(row) + offset);
            row.Dragged += OnDragged;
            row.Dropped += dropped => Store(dropped, list.Controls.GetChildIndex(dropped));
            return row;
        }

        private void Edit(QuickLinkRow row)
        {
            var site = row.Site;
            var name = LibraryControls.CreateField(site.Name, "Site name");
            var url = CreateUrlField(site.Url, name);
            bool finished = false;
            StreamSite saved = null;

            Func<bool> save = () =>
            {
                if (finished || (name.Text.Trim() == site.Name && url.Text.Trim() == site.Url))
                    return true;

                var changed = new StreamSite(name.Text.Trim(), url.Text.Trim());
                if (!siteService.SaveSite(changed, site.Url, out string problem))
                {
                    Fail(problem);
                    return false;
                }

                finished = true;
                // Read back: the service completes the address and a missing name. It keeps the place in the list.
                saved = siteService.LoadSites().ElementAtOrDefault(Rows.TakeWhile(other => other != row).Count()) ?? changed;
                LinkCard.NotifySitesChanged();
                Done(Loc.S("Site saved: {0}", changed.Name));
                return true;
            };
            TableLayoutPanel editor = null;
            // The row comes back, as it is or as it was saved.
            Action close = () =>
            {
                if (editor.IsDisposed)
                    return;

                if (saved != null)
                {
                    var replacement = CreateRow(saved);
                    int index = list.Controls.GetChildIndex(row);
                    list.Controls.Add(replacement);
                    list.Controls.SetChildIndex(replacement, index);
                    LibraryControls.Remove(row);
                }
                else
                    row.Visible = true;
                LibraryControls.Remove(editor);
            };
            Action confirm = () => Later(() =>
            {
                if (save())
                    close();
            });
            LibraryControls.OnEnter(name, confirm);
            LibraryControls.OnEnter(url, confirm);
            Pending.Add(() => save());

            editor = LibraryControls.CreateRow(new Control[] { name, url }, new[] { 35f, 65f },
                LibraryControls.TextButton(Loc.S("Save"), confirm, primary: true),
                LibraryControls.TextButton(Loc.S("Cancel"), () => Later(() =>
                {
                    finished = true;
                    close();
                })));
            LibraryControls.Replace(row, editor);
            name.Focus();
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
            LibraryControls.ConfirmDelete(row, Loc.S("Delete site \"{0}\"?", site.Name),
                confirm => Later(() =>
                {
                    if (!siteService.DeleteSite(site.Url))
                    {
                        Fail(Loc.S("The selected site could not be deleted."));
                        return;
                    }

                    LinkCard.NotifySitesChanged();
                    Done(Loc.S("Site deleted: {0}", site.Name));
                    LibraryControls.Remove(confirm);
                    LibraryControls.Remove(row);
                }),
                Later);
        }

        private static TextBox CreateUrlField(string text, TextBox name)
        {
            var url = UIStyles.TextBoxes.CreateStandard(text, "https://example.com/");
            DroppedTextReader.EnableLinkDrop(url, dropped =>
            {
                url.Text = dropped;
                if (string.IsNullOrWhiteSpace(name.Text))
                    name.Focus();
            }, allowFiles: true);
            LinkValidation.Watch(url);
            PlaceholderRefit.Apply(url);
            return url;
        }
    }
}
