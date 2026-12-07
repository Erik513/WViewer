using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Forms;
using WViewer.UI.Notifications;
using TextBox = System.Windows.Forms.TextBox;
using Button = System.Windows.Forms.Button;
using ErikwnkWFUI.Styles;
using WViewer.Localization;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;
using WViewer.Logic.Services;

namespace WViewer.UI.Controls
{
    internal enum LibraryPage
    {
        Presets,
        QuickLinks
    }

    /// <summary>
    /// Covers the views while presets or quick links are edited, each on a page of its own and all in place. It only
    /// changes what is stored; the window takes it over when the page is closed. A field is saved with Enter or when the focus leaves its row.
    /// </summary>
    internal sealed class LibraryView : ErikwnkWFUI.Controls.Panel
    {
        private const int MaximumWidth = 760;
        private const int Edge = 24;
        private const int ButtonSize = 32;

        private readonly IPresetService presetService;
        private readonly IStreamSiteService siteService;
        private readonly TableLayoutPanel content;
        private readonly TableLayoutPanel presets, sites;
        private readonly Dictionary<string, Control> siteRows = new Dictionary<string, Control>(StringComparer.OrdinalIgnoreCase);
        // What the shown fields still have to save when the page goes away without them losing the focus.
        private readonly List<Action> pending = new List<Action>();
        private readonly IReadOnlyList<StreamLayoutOption> layouts;

        private TextBox newSiteName;
        private string selectedPreset;
        private string currentLayout;
        private IReadOnlyList<string> currentAddresses = Array.Empty<string>();
        private bool windowIsEmpty = true;
        private bool editingPreset;

        internal event EventHandler CloseRequested;
        /// <summary>Load the preset; true: in a window of its own.</summary>
        internal event Action<string, bool> LoadRequested;
        /// <summary>Layout or addresses of the preset changed, or it was deleted.</summary>
        internal event Action<string> PresetChanged;
        internal event Action<string, string> PresetRenamed;

        internal LibraryView(IPresetService presetService, IStreamSiteService siteService, IEnumerable<StreamLayoutOption> layouts)
        {
            this.presetService = presetService;
            this.siteService = siteService;
            this.layouts = layouts.ToList();
            AutoScroll = true;
            Dock = DockStyle.Fill;
            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundDark);

            content = CreateTable(100f);
            content.Dock = DockStyle.None;
            content.Location = new Point(Edge, Edge);

            presets = AddSection("Presets", CreateCloseButton());
            sites = AddSection("Quick links", CreateCloseButton());
            ShowPage(LibraryPage.Presets);

            Controls.Add(content);
        }

        internal LibraryPage Page { get; private set; }

        internal void ShowPage(LibraryPage page)
        {
            Page = page;
            editingPreset = false;
            presets.Parent.Visible = page == LibraryPage.Presets;
            sites.Parent.Visible = page == LibraryPage.QuickLinks && siteService != null;
            AutoScrollPosition = Point.Empty;
        }

        /// <summary>
        /// Builds the shown page. The loaded preset <paramref name="active"/> is selected; a new preset starts with
        /// what the window shows.
        /// </summary>
        internal void Reload(string active, string layout, IReadOnlyList<string> addresses)
        {
            selectedPreset = active;
            currentLayout = layout;
            currentAddresses = addresses.ToList();
            windowIsEmpty = addresses.All(string.IsNullOrWhiteSpace);
            if (Page == LibraryPage.Presets)
            {
                Clear(sites);
                siteRows.Clear();
                newSiteName = null;
                ReloadPresets();
            }
            else
            {
                pending.Clear();
                Clear(presets);
                ReloadSites();
            }
        }

        /// <summary>Saves what was typed and not confirmed yet.</summary>
        internal void Commit()
        {
            foreach (var action in pending.ToList())
                action();
        }

        /// <summary>Brings a quick link into view, or the row for a new one when <paramref name="site"/> is null.</summary>
        internal void FocusSite(StreamSite site, bool delete)
        {
            if (site != null && siteRows.TryGetValue(site.Url, out Control row))
            {
                ScrollControlIntoView(row);
                if (delete)
                    ConfirmDeleteSite((TableLayoutPanel)row, site);
                else
                    row.Controls.OfType<TextBox>().FirstOrDefault()?.Focus();
            }
            else if (newSiteName != null)
            {
                ScrollControlIntoView(newSiteName);
                newSiteName.Focus();
            }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            if (content != null)
            {
                int width = Math.Max(0, Math.Min(MaximumWidth, ClientSize.Width - 2 * Edge));
                if (content.MaximumSize.Width != width)
                {
                    content.MinimumSize = Size.Empty;
                    content.MaximumSize = new Size(width, 0);
                    content.MinimumSize = new Size(width, 0);
                }
            }

            base.OnLayout(levent);
        }

        private static TableLayoutPanel CreateTable(params float[] percentColumns)
        {
            var table = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Margin = Padding.Empty,
                BackColor = Color.Transparent
            };
            foreach (float percent in percentColumns)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percent));
            table.ColumnCount = percentColumns.Length;
            return table;
        }

        private TableLayoutPanel AddSection(string english, Control action = null)
        {
            var heading = UIStyles.Labels.CreateStandard(Loc.S(english));
            UIStyles.Localize(heading, l => l.Text = Loc.S(english));
            heading.Font = UIStyles.Fonts.Title;
            heading.AutoSize = true;
            heading.Margin = new Padding(0, 0, 0, 8);

            var rows = CreateTable(100f);
            var section = CreateTable(100f);
            section.Margin = new Padding(0, 0, 0, Edge);
            if (action == null)
                section.Controls.Add(heading);
            else
            {
                heading.Anchor = AnchorStyles.Left;
                heading.Margin = Padding.Empty;
                var line = CreateTable(100f);
                line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                line.ColumnCount = 2;
                line.Margin = new Padding(0, 0, 0, 8);
                line.Controls.Add(heading, 0, 0);
                line.Controls.Add(action, 1, 0);
                section.Controls.Add(line);
            }

            section.Controls.Add(rows);
            content.Controls.Add(section);
            return rows;
        }

        private static TextBox CreateField(string text, string english)
        {
            var field = UIStyles.TextBoxes.CreateStandard(text, Loc.S(english));
            UIStyles.Localize(field, f => ((ErikwnkWFUI.Controls.TextField)f).Placeholder = Loc.S(english));
            PlaceholderRefit.Apply(field);
            return field;
        }

        private void Fail(string problem)
        {
            if (problem != null)
                ToastNotification.Show(problem, FindForm(), ToastIcon.Warning);
        }

        private void Done(string message) => ToastNotification.Show(message, FindForm());

        // A row: its fields share the width, the buttons behind them take what they need.
        private static TableLayoutPanel CreateRow(Control[] fields, float[] shares, params Control[] buttons)
        {
            var row = CreateTable(shares);
            foreach (var _ in buttons)
                row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnCount = shares.Length + buttons.Length;
            row.RowCount = 1;
            row.Margin = new Padding(0, 0, 0, 6);

            for (int i = 0; i < fields.Length; i++)
            {
                fields[i].Anchor = AnchorStyles.Left | AnchorStyles.Right;
                fields[i].Margin = new Padding(0, 0, 8, 0);
                row.Controls.Add(fields[i], i, 0);
            }

            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Anchor = AnchorStyles.None;
                buttons[i].Margin = new Padding(0, 0, 4, 0);
                row.Controls.Add(buttons[i], shares.Length + i, 0);
            }

            return row;
        }

        private static Button Symbol(UIButtonPreset preset, string english, Action action)
        {
            var button = UIStyles.Buttons.CreateSymbol(preset, Loc.S(english), new Size(ButtonSize, ButtonSize));
            Loc.BindButtonToolTip(button, english);
            button.AccessibleName = Loc.S(english);
            button.Click += (sender, args) => action();
            return button;
        }

        private static void OnEnter(TextBox field, Action action)
        {
            field.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter)
                    return;

                args.SuppressKeyPress = true;
                action();
            };
        }

        // Rebuilding disposes the control whose event is running: finish the event first.
        private void Later(Action action)
        {
            if (IsHandleCreated)
                BeginInvoke(action);
            else
                action();
        }

        private static void Clear(TableLayoutPanel table)
        {
            var old = table.Controls.Cast<Control>().ToList();
            table.Controls.Clear();
            foreach (var control in old)
                SafeDispose.Run(control);
        }

        private static void ConfirmDelete(TableLayoutPanel row, string question, Action delete, Action cancel)
        {
            var label = UIStyles.Labels.CreateStandard(question);
            label.AutoSize = false;
            label.Height = ButtonSize;
            label.TextAlign = ContentAlignment.MiddleLeft;
            var yes = UIStyles.Buttons.CreatePrimary(Loc.S("Delete"));
            yes.Size = new Size(100, ButtonSize);
            yes.Click += (sender, args) => delete();
            var no = UIStyles.Buttons.CreateStandard(Loc.S("Cancel"));
            no.Size = new Size(100, ButtonSize);
            no.Click += (sender, args) => cancel();

            var confirm = CreateRow(new Control[] { label }, new[] { 100f }, yes, no);
            confirm.Margin = row.Margin;
            var parent = (TableLayoutPanel)row.Parent;
            int index = parent.Controls.GetChildIndex(row);
            row.Visible = false;
            parent.Controls.Add(confirm);
            parent.Controls.SetChildIndex(confirm, index);
            no.Focus();
        }

        private Button CreateCloseButton() =>
            Symbol(UIStyles.Buttons.Presets.Close, "Close", () => CloseRequested?.Invoke(this, EventArgs.Empty));

        private List<StreamPreset> LoadPresets() => (presetService?.LoadPresets() ?? Array.Empty<StreamPreset>())
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .OrderBy(item => item.Name)
            .ToList();

        private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private StreamLayoutOption LayoutOf(string name) =>
            layouts.FirstOrDefault(layout => layout.DisplayName == name) ?? layouts[0];

        private void ReloadPresets()
        {
            pending.Clear();
            presets.SuspendLayout();
            Clear(presets);

            var all = LoadPresets();
            var selected = all.FirstOrDefault(item => SameName(item.Name, selectedPreset)) ?? all.FirstOrDefault();
            selectedPreset = selected?.Name;
            editingPreset = editingPreset && selected != null;

            if (editingPreset)
                ShowEditor(selected);
            else
                ShowChooser(all, selected);

            presets.ResumeLayout(true);
        }

        // The names as buttons, below what the chosen one holds and what can be done with it.
        private void ShowChooser(IReadOnlyList<StreamPreset> all, StreamPreset selected)
        {
            var tiles = new TileFlow { Anchor = AnchorStyles.Left | AnchorStyles.Right };
            tiles.Margin = Padding.Empty;
            foreach (var preset in all)
            {
                string name = preset.Name;
                bool chosen = preset == selected;
                var tile = chosen ? UIStyles.Buttons.CreatePrimary(name) : UIStyles.Buttons.CreateStandard(name);
                tile.Size = new Size(180, 40);
                tile.AutoEllipsis = true;
                tile.Margin = new Padding(0, 0, 8, 8);
                tile.Click += (sender, args) => Later(() =>
                {
                    selectedPreset = name;
                    ReloadPresets();
                });
                tiles.Controls.Add(tile);
            }

            var add = Symbol(UIStyles.Buttons.Presets.Add, "Save new preset", () => Later(CreateNewPreset));
            add.Size = new Size(40, 40);
            add.Margin = new Padding(0, 0, 8, 8);
            tiles.Controls.Add(add);
            presets.Controls.Add(tiles);

            if (selected == null)
                return;

            var layout = LayoutOf(selected.LayoutName);
            presets.Controls.Add(CreateText(selected.Name + "  ·  " + layout.DisplayName, new Padding(0, 16, 0, 8)));
            for (int slot = 0; slot < layout.CellCount; slot++)
            {
                string address = slot < selected.StreamUrls.Count ? selected.StreamUrls[slot] : "";
                presets.Controls.Add(CreateText(
                    (slot + 1) + ".  " + (string.IsNullOrWhiteSpace(address) ? "–" : address), new Padding(0, 0, 0, 4)));
            }

            string current = selected.Name;
            var actions = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, Margin = new Padding(0, 16, 0, 0) };
            actions.Controls.Add(Symbol(UIStyles.Buttons.Presets.Edit, "Edit preset", () => Later(() =>
            {
                editingPreset = true;
                ReloadPresets();
            })));
            actions.Controls.Add(Symbol(UIStyles.Buttons.Presets.Play, "Load preset",
                () => Later(() => LoadRequested?.Invoke(current, false))));
            // An empty window can just take the preset.
            if (!windowIsEmpty)
                actions.Controls.Add(Symbol(UIStyles.Buttons.Presets.Settings.WithSymbol(UIStyles.Symbols.Restore),
                    "Load in a new window", () => Later(() => LoadRequested?.Invoke(current, true))));
            foreach (Control button in actions.Controls)
                button.Margin = new Padding(0, 0, 8, 0);
            presets.Controls.Add(actions);
        }

        private static Label CreateText(string text, Padding margin)
        {
            var label = UIStyles.Labels.CreateStandard(text);
            label.AutoSize = false;
            label.AutoEllipsis = true;
            label.Height = 20;
            label.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            label.Margin = margin;
            return label;
        }

        private void CreateNewPreset()
        {
            var names = LoadPresets().Select(item => item.Name).ToList();
            int number = 1;
            while (names.Any(name => SameName(name, Loc.S("Preset {0}", number))))
                number++;

            var layout = LayoutOf(currentLayout);
            var preset = new StreamPreset
            {
                Name = Loc.S("Preset {0}", number),
                LayoutName = layout.DisplayName,
                StreamUrls = Enumerable.Range(0, layout.CellCount)
                    .Select(slot => slot < currentAddresses.Count ? currentAddresses[slot] ?? "" : "")
                    .ToList()
            };

            if (!presetService.SavePreset(preset, out string problem))
            {
                Fail(problem);
                return;
            }

            Done(Loc.S("Preset created: {0}", preset.Name));
            selectedPreset = preset.Name;
            editingPreset = true;
            ReloadPresets();
        }

        private void ShowEditor(StreamPreset preset)
        {
            string current = preset.Name;
            var name = CreateField(current, "Preset name");
            var layoutBox = CreateLayoutBox(preset.LayoutName);

            Action rename = () =>
            {
                string wanted = name.Text.Trim();
                if (wanted == current)
                    return;

                if (!presetService.RenamePreset(current, wanted, out string problem))
                {
                    Fail(problem);
                    name.Text = current;
                    return;
                }

                PresetRenamed?.Invoke(current, wanted);
                current = selectedPreset = wanted;
                Done(Loc.S("Preset renamed: {0}", wanted));
            };
            OnEnter(name, rename);
            name.Leave += (sender, args) => rename();
            pending.Add(rename);

            layoutBox.SelectionChangeCommitted += (sender, args) =>
            {
                string chosen = layoutBox.SelectedItem as string;
                Later(() =>
                {
                    Commit();
                    Change(current, stored =>
                    {
                        stored.LayoutName = chosen;
                        while (stored.StreamUrls.Count < LayoutOf(chosen).CellCount)
                            stored.StreamUrls.Add("");
                    });
                    ReloadPresets();
                });
            };

            TableLayoutPanel head = null;
            var done = Symbol(UIStyles.Buttons.Presets.Check, "Done", () => Later(() =>
            {
                Commit();
                editingPreset = false;
                ReloadPresets();
            }));
            var delete = Symbol(UIStyles.Buttons.Presets.Delete, "Delete preset",
                () => ConfirmDelete(head, Loc.S("Delete preset \"{0}\"?", current),
                    () => Later(() => Delete(current)),
                    () => Later(ReloadPresets)));
            head = CreateRow(new Control[] { name, layoutBox }, new[] { 100f, 0f }, done, delete);
            head.ColumnStyles[1] = new ColumnStyle(SizeType.AutoSize);
            layoutBox.Anchor = AnchorStyles.Left;
            head.Margin = new Padding(0, 0, 0, 16);
            presets.Controls.Add(head);

            for (int slot = 0; slot < LayoutOf(preset.LayoutName).CellCount; slot++)
                presets.Controls.Add(CreateAddressRow(preset, slot, () => current));
        }

        private Control CreateAddressRow(StreamPreset preset, int slot, Func<string> presetName)
        {
            string saved = slot < preset.StreamUrls.Count ? preset.StreamUrls[slot] : "";
            var field = UIStyles.TextBoxes.CreateStandard(saved, "https://example.com/");
            field.AccessibleName = Loc.S("Website {0}", slot + 1);
            LinkValidation.Watch(field, LinkValidation.IsWebsite);
            PlaceholderRefit.Apply(field);

            Action store = () =>
            {
                string typed = field.Text.Trim();
                if (typed == saved)
                    return;

                string address = "";
                if (typed.Length > 0)
                {
                    if (!WebsiteAddress.TryParse(typed, out Uri uri))
                    {
                        Fail(Loc.S("Enter a valid HTTP or HTTPS address."));
                        return;
                    }

                    address = uri.AbsoluteUri;
                }

                Change(presetName(), stored =>
                {
                    while (stored.StreamUrls.Count <= slot)
                        stored.StreamUrls.Add("");
                    stored.StreamUrls[slot] = address;
                });
                saved = address;
                field.Text = address;
            };
            OnEnter(field, store);
            field.Leave += (sender, args) => store();
            pending.Add(store);
            DroppedTextReader.EnableLinkDrop(field, dropped =>
            {
                field.Text = dropped;
                store();
            });

            var label = UIStyles.Labels.CreateStandard(Loc.S("Website {0}", slot + 1));
            label.AutoSize = false;
            label.Size = new Size(100, 20);
            label.TextAlign = ContentAlignment.MiddleLeft;
            var row = CreateRow(new Control[] { label, field }, new[] { 0f, 100f });
            row.ColumnStyles[0] = new ColumnStyle(SizeType.AutoSize);
            label.Anchor = AnchorStyles.Left;
            return row;
        }

        private void Change(string name, Action<StreamPreset> change)
        {
            var preset = LoadPresets().FirstOrDefault(item => SameName(item.Name, name));
            if (preset == null)
            {
                Fail(Loc.S("The selected preset no longer exists."));
                return;
            }

            change(preset);
            if (!presetService.SavePreset(preset, out string problem))
            {
                Fail(problem);
                return;
            }

            PresetChanged?.Invoke(preset.Name);
            Done(Loc.S("Preset saved: {0}", preset.Name));
        }

        private void Delete(string name)
        {
            pending.Clear();
            if (!presetService.DeletePreset(name))
            {
                Fail(Loc.S("The preset could not be deleted."));
                return;
            }

            PresetChanged?.Invoke(name);
            Done(Loc.S("Preset deleted: {0}", name));
            selectedPreset = null;
            editingPreset = false;
            ReloadPresets();
        }

        private System.Windows.Forms.ComboBox CreateLayoutBox(string selected)
        {
            var box = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            box.Items.AddRange(layouts.Select(layout => (object)layout.DisplayName).ToArray());
            box.SelectedItem = selected;
            box.Width = 90;
            UIStyles.Localize(box, c => c.AccessibleName = Loc.S("Multiview layout"));
            return box;
        }

        private void ReloadSites()
        {
            if (siteService == null)
                return;

            sites.SuspendLayout();
            Clear(sites);
            siteRows.Clear();

            foreach (var site in siteService.LoadSites())
            {
                var row = CreateSiteRow(site);
                siteRows[site.Url] = row;
                sites.Controls.Add(row);
            }

            var name = CreateNameField("");
            var url = CreateUrlField("", name);
            Action add = () =>
            {
                if (string.IsNullOrWhiteSpace(url.Text))
                {
                    url.Focus();
                    return;
                }

                if (!siteService.SaveSite(new StreamSite(name.Text.Trim(), url.Text.Trim()), string.Empty, out string problem))
                {
                    Fail(problem);
                    return;
                }

                LinkCard.NotifySitesChanged();
                Done(Loc.S("Site added: {0}", string.IsNullOrWhiteSpace(name.Text) ? url.Text.Trim() : name.Text.Trim()));
                ReloadSites();
                newSiteName.Focus();
            };
            OnEnter(name, () => Later(add));
            OnEnter(url, () => Later(add));
            var button = Symbol(UIStyles.Buttons.Presets.Add, "Add site", () => Later(add));
            var last = CreateRow(new Control[] { name, url }, new[] { 35f, 65f }, button);
            button.Margin = new Padding(2 * (ButtonSize + 4), 0, 4, 0);
            sites.Controls.Add(last);
            newSiteName = name;
            UpdateMoveButtons();
            sites.ResumeLayout(true);
        }

        private TableLayoutPanel CreateSiteRow(StreamSite site)
        {
            StreamSite current = site;
            var name = CreateNameField(site.Name);
            var url = CreateUrlField(site.Url, name);

            Action save = () =>
            {
                if (name.Text.Trim() == current.Name && url.Text.Trim() == current.Url)
                    return;

                var changed = new StreamSite(name.Text.Trim(), url.Text.Trim());
                if (!siteService.SaveSite(changed, current.Url, out string problem))
                {
                    Fail(problem);
                    return;
                }

                    // The service completes name and address: show what was saved.
                current = siteService.LoadSites().FirstOrDefault(item => item.Name == changed.Name) ?? changed;
                name.Text = current.Name;
                url.Text = current.Url;
                LinkCard.NotifySitesChanged();
                Done(Loc.S("Site saved: {0}", current.Name));
            };
            OnEnter(name, save);
            OnEnter(url, save);

            TableLayoutPanel row = null;
            var delete = Symbol(UIStyles.Buttons.Presets.Delete, "Delete site", () => ConfirmDeleteSite(row, current));
            var up = Symbol(UIStyles.Buttons.Presets.Up, "Move up", () => Move(row, current, -1));
            var down = Symbol(UIStyles.Buttons.Presets.Down, "Move down", () => Move(row, current, 1));
            row = CreateRow(new Control[] { name, url }, new[] { 35f, 65f }, up, down, delete);
            row.Tag = new[] { up, down };
            row.Leave += (sender, args) => save();
            return row;
        }

        // Only the two rows change places; nothing is built anew.
        private void Move(Control row, StreamSite site, int offset)
        {
            if (!siteService.MoveSite(site.Url, offset))
            {
                Fail(Loc.S("The site could not be saved."));
                return;
            }

            sites.Controls.SetChildIndex(row, sites.Controls.GetChildIndex(row) + offset);
            UpdateMoveButtons();
            LinkCard.NotifySitesChanged();
        }

        // The first link cannot go up, the last one not down; the row for a new link is not one of them.
        private void UpdateMoveButtons()
        {
            var rows = sites.Controls.Cast<Control>().Where(row => row.Tag is Button[]).ToList();
            for (int index = 0; index < rows.Count; index++)
            {
                var buttons = (Button[])rows[index].Tag;
                buttons[0].Enabled = index > 0;
                buttons[1].Enabled = index < rows.Count - 1;
            }
        }

        private void ConfirmDeleteSite(TableLayoutPanel row, StreamSite site)
        {
            ConfirmDelete(row, Loc.S("Delete site \"{0}\"?", site.Name),
                () => Later(() =>
                {
                    if (!siteService.DeleteSite(site.Url))
                    {
                        Fail(Loc.S("The selected site could not be deleted."));
                        return;
                    }

                    LinkCard.NotifySitesChanged();
                    Done(Loc.S("Site deleted: {0}", site.Name));
                    ReloadSites();
                }),
                () => Later(ReloadSites));
        }

        private static TextBox CreateNameField(string text) => CreateField(text, "Site name");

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

        // As high as its tiles. The automatic size of a wrapping panel inside a table counts rows it does not have.
        private sealed class TileFlow : FlowLayoutPanel
        {
            internal TileFlow()
            {
                WrapContents = true;
                BackColor = Color.Transparent;
            }

            protected override void OnLayout(LayoutEventArgs levent)
            {
                base.OnLayout(levent);
                int height = Controls.Cast<Control>().Select(tile => tile.Bottom + tile.Margin.Bottom).DefaultIfEmpty(0).Max();
                if (MinimumSize.Height == height)
                    return;

                MaximumSize = Size.Empty;
                MinimumSize = new Size(0, height);
                MaximumSize = new Size(int.MaxValue, height);
            }
        }
    }
}
