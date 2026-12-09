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
using Button = System.Windows.Forms.Button;
using ComboBox = System.Windows.Forms.ComboBox;
using Label = System.Windows.Forms.Label;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// The presets on the left, the chosen one on the right: its name, its layout and one field per view, placed as
    /// the views are in the window. A field is saved with Enter or when it loses the focus.
    /// </summary>
    internal sealed class PresetsPage : LibraryPageControl
    {
        private const int ListWidth = 180;

        private readonly IPresetService presetService;
        private readonly IStreamSiteService siteService;
        private readonly IReadOnlyList<StreamLayoutOption> layouts;

        private string selectedPreset;
        private string currentLayout;
        private IReadOnlyList<string> currentAddresses = Array.Empty<string>();

        // Built once, then filled with the chosen preset.
        private TableLayoutPanel list, detail, grid, actions;
        private Control introduction, newEntry, confirmation;
        private TextBox nameField;
        private ComboBox layoutBox;
        private Button loadInNewWindow;
        private ErikwnkWFUI.Controls.ToggleSwitch askToSave;
        private bool isFilling;
        private readonly List<PresetEntry> entries = new List<PresetEntry>();
        private readonly List<ViewCell> cells = new List<ViewCell>();

        internal event Action<string, bool> LoadRequested;
        internal event Action<string> PresetChanged;
        internal event Action<string, string> PresetRenamed;

        internal PresetsPage(IPresetService presetService, IStreamSiteService siteService, IReadOnlyList<StreamLayoutOption> layouts)
        {
            this.presetService = presetService;
            this.siteService = siteService;
            this.layouts = layouts;
        }

        /// <summary>What the window shows; taken over by the next build.</summary>
        internal void Show(string active, string layout, IReadOnlyList<string> addresses)
        {
            selectedPreset = active;
            currentLayout = layout;
            currentAddresses = addresses.ToList();
        }

        internal void Follow(string oldName, string newName)
        {
            if (selectedPreset != null && SameName(selectedPreset, oldName))
                selectedPreset = newName;
        }

        private List<StreamPreset> LoadPresets() => (presetService?.LoadPresets() ?? Array.Empty<StreamPreset>())
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .OrderBy(item => item.Name)
            .ToList();

        private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private StreamLayoutOption LayoutOf(string name) =>
            layouts.FirstOrDefault(layout => layout.DisplayName == name) ?? layouts[0];

        protected override void Empty()
        {
            // Fields that the layout does not show are in no container that would take them along.
            foreach (var cell in cells.Where(item => item.Panel.Parent == null))
                SafeDispose.Run(cell.Panel);
            base.Empty();
            entries.Clear();
            cells.Clear();
            confirmation = null;
        }

        protected override void Build()
        {
            var split = LibraryControls.CreateTable();
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ListWidth));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            split.ColumnCount = 2;

            list = LibraryControls.CreateTable(100f);
            list.Margin = new Padding(0, 0, 16, 0);
            var add = CreateEntry("+  " + Loc.S("New preset"), false, CreateNewPreset);
            add.Margin = new Padding(0, 8, 0, 0);
            newEntry = add;
            list.Controls.Add(add);

            var side = LibraryControls.CreateTable(100f);
            introduction = CreateIntroduction();
            detail = CreateDetail();
            side.Controls.Add(introduction);
            side.Controls.Add(detail);

            split.Controls.Add(list, 0, 0);
            split.Controls.Add(side, 1, 0);
            Controls.Add(split);
        }

        protected override void Fill()
        {
            var all = LoadPresets();
            SyncList(all);
            var selected = all.FirstOrDefault(item => SameName(item.Name, selectedPreset)) ?? all.FirstOrDefault();
            Select(selected?.Name);
        }

        // Entries stay; only those of new or vanished presets come and go.
        private void SyncList(IReadOnlyList<StreamPreset> all)
        {
            foreach (var gone in entries.Where(entry => !all.Any(preset => preset.Name == entry.Name)).ToList())
            {
                entries.Remove(gone);
                LibraryControls.Remove(gone);
            }

            for (int index = 0; index < all.Count; index++)
            {
                var entry = entries.FirstOrDefault(item => item.Name == all[index].Name);
                if (entry == null)
                {
                    entry = new PresetEntry(this, all[index].Name);
                    entries.Add(entry);
                    list.Controls.Add(entry);
                }

                list.Controls.SetChildIndex(entry, index);
            }

            list.Controls.SetChildIndex(newEntry, list.Controls.Count - 1);
        }

        private void Choose(string name)
        {
            Commit();
            Quietly(() => Select(name));
        }

        private void Select(string name)
        {
            var preset = LoadPresets().FirstOrDefault(item => SameName(item.Name, name));
            selectedPreset = preset?.Name;
            foreach (var entry in entries)
                entry.Chosen = preset != null && SameName(entry.Name, preset.Name);

            CloseConfirmation();
            Pending.Clear();
            introduction.Visible = preset == null;
            detail.Visible = preset != null;
            if (preset == null)
                return;

            nameField.Text = preset.Name;
            layoutBox.SelectedItem = preset.LayoutName;
            // An empty window can just take the preset.
            isFilling = true;
            askToSave.Checked = preset.AskToSave;
            isFilling = false;
            loadInNewWindow.Visible = currentAddresses.Any(address => !string.IsNullOrWhiteSpace(address));
            Pending.Add(Rename);
            ShowViews(preset);
        }

        // As many view fields as the layout has, placed like the views; fields there are already are filled anew.
        private void ShowViews(StreamPreset preset)
        {
            var layout = LayoutOf(preset.LayoutName);
            while (cells.Count < layout.CellCount)
                cells.Add(new ViewCell(this, cells.Count));

            grid.SuspendLayout();
            bool sameShape = grid.ColumnCount == layout.Columns && grid.Controls.Count == layout.CellCount;
            if (!sameShape)
            {
                grid.Controls.Clear();
                grid.ColumnStyles.Clear();
                grid.ColumnCount = layout.Columns;
                for (int column = 0; column < layout.Columns; column++)
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / layout.Columns));
                for (int slot = 0; slot < layout.CellCount; slot++)
                    grid.Controls.Add(cells[slot].Panel, slot % layout.Columns, slot / layout.Columns);
            }

            // The name stays the first thing to save; then the views that are shown.
            if (Pending.Count > 1)
                Pending.RemoveRange(1, Pending.Count - 1);
            for (int slot = 0; slot < layout.CellCount; slot++)
            {
                cells[slot].Show(slot < preset.StreamUrls.Count ? preset.StreamUrls[slot] ?? "" : "");
                Pending.Add(cells[slot].Store);
            }

            grid.ResumeLayout(true);
        }

        private Button CreateEntry(string text, bool chosen, Action action)
        {
            var entry = chosen ? UIStyles.Buttons.CreatePrimary(text) : UIStyles.Buttons.CreateStandard(text);
            entry.Height = LibraryControls.ButtonSize;
            entry.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            entry.TextAlign = ContentAlignment.MiddleLeft;
            entry.AutoEllipsis = true;
            entry.Margin = new Padding(0, 0, 0, 4);
            entry.Click += (sender, args) => Later(action);
            return entry;
        }

        private static Control CreateIntroduction()
        {
            var text = LibraryControls.CreateText(Loc.S("A preset keeps a layout together with its websites. Create one with \"New preset\"."));
            text.MaximumSize = new Size(420, 0);
            return text;
        }

        /// <summary>The first "Preset n" that is not taken.</summary>
        internal static string FreeName(IPresetService presets)
        {
            var names = presets.LoadPresets().Select(item => item.Name).ToList();
            int number = 1;
            while (names.Any(name => SameName(name, Loc.S("Preset {0}", number))))
                number++;
            return Loc.S("Preset {0}", number);
        }

        private void CreateNewPreset()
        {
            Commit();
            var layout = LayoutOf(currentLayout);
            var preset = new StreamPreset
            {
                Name = FreeName(presetService),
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
            Quietly(() =>
            {
                SyncList(LoadPresets());
                Select(preset.Name);
            });
        }

        private TableLayoutPanel CreateDetail()
        {
            var table = LibraryControls.CreateTable(100f);

            nameField = LibraryControls.CreateField("", "Preset name");
            LibraryControls.OnEnter(nameField, Rename);
            nameField.Leave += (sender, args) => Rename();

            layoutBox = CreateLayoutBox();
            layoutBox.SelectionChangeCommitted += (sender, args) =>
            {
                string chosen = layoutBox.SelectedItem as string;
                Later(() =>
                {
                    Commit();
                    Change(selectedPreset, stored =>
                    {
                        stored.LayoutName = chosen;
                        while (stored.StreamUrls.Count < LayoutOf(chosen).CellCount)
                            stored.StreamUrls.Add("");
                    });
                    var preset = LoadPresets().FirstOrDefault(item => SameName(item.Name, selectedPreset));
                    if (preset != null)
                        Quietly(() => ShowViews(preset));
                });
            };

            var head = LibraryControls.CreateRow(new Control[] { nameField, layoutBox }, new[] { 100f, 0f });
            head.ColumnStyles[1] = new ColumnStyle(SizeType.AutoSize);
            layoutBox.Anchor = AnchorStyles.Left;
            // The box reports less height than it takes; a row sized by that cuts it off.
            head.MinimumSize = new Size(0, LibraryControls.ButtonSize);
            head.Margin = new Padding(0, 0, 0, 8);
            table.Controls.Add(head);

            grid = LibraryControls.CreateTable(100f);
            table.Controls.Add(grid);

            table.Controls.Add(CreateAskToSave());

            var hint = LibraryControls.CreateText(Loc.S("Changes are saved automatically."));
            UIStyles.Colors.Follow(hint, () => hint.ForeColor = UIStyles.Colors.TextMuted);
            hint.Margin = new Padding(0, 4, 0, 12);
            table.Controls.Add(hint);
            table.Controls.Add(CreateActions());
            return table;
        }

        private void Rename()
        {
            string current = selectedPreset, wanted = nameField.Text.Trim();
            if (current == null || wanted == current)
                return;

            if (!presetService.RenamePreset(current, wanted, out string problem))
            {
                Fail(problem);
                nameField.Text = current;
                return;
            }

            PresetRenamed?.Invoke(current, wanted);
            selectedPreset = wanted;
            Done(Loc.S("Preset renamed: {0}", wanted));
            // Only its entry of the list.
            var entry = entries.FirstOrDefault(item => item.Name == current);
            if (entry != null)
                entry.Name = wanted;
        }

        private Control CreateAskToSave()
        {
            askToSave = UIStyles.ToggleSwitches.CreateStandard(
                true,
                Loc.S("Closing asks whether the changes are saved"),
                Loc.S("Closing drops the changes without asking"));
            UIStyles.Localize(askToSave, t =>
            {
                t.ToolTipTextChecked = Loc.S("Closing asks whether the changes are saved");
                t.ToolTipTextUnchecked = Loc.S("Closing drops the changes without asking");
                t.AccessibleName = Loc.S("Ask to save when closing");
            });
            askToSave.Size = new Size(44, 24);
            askToSave.Anchor = AnchorStyles.Left;
            askToSave.CheckedChanged += (sender, args) =>
            {
                if (isFilling)
                    return;

                bool ask = askToSave.Checked;
                // The window keeps what it shows: this is no change of the views.
                Later(() => Change(selectedPreset, stored => stored.AskToSave = ask, notify: false));
            };

            var label = LibraryControls.CreateText(Loc.S("Ask to save when closing"));
            UIStyles.Localize(label, l => l.Text = Loc.S("Ask to save when closing"));
            label.Margin = new Padding(8, 0, 0, 0);
            var row = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, Margin = new Padding(0, 4, 0, 0), WrapContents = false };
            askToSave.Margin = Padding.Empty;
            row.Controls.Add(askToSave);
            row.Controls.Add(label);
            return row;
        }

        private Control CreateActions()
        {
            var buttons = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, Margin = Padding.Empty };
            buttons.Controls.Add(LibraryControls.TextButton(Loc.S("Load"),
                () => Later(() => LoadRequested?.Invoke(selectedPreset, false)), primary: true));
            loadInNewWindow = LibraryControls.TextButton(Loc.S("Load in a new window"),
                () => Later(() => LoadRequested?.Invoke(selectedPreset, true)));
            buttons.Controls.Add(loadInNewWindow);

            var delete = LibraryControls.TextButton(Loc.S("Delete preset"), () =>
                confirmation = LibraryControls.ConfirmDelete(actions, Loc.S("Delete preset \"{0}\"?", selectedPreset),
                    _ => Later(() => Delete(selectedPreset)), later => Later(() =>
                    {
                        later();
                        confirmation = null;
                    })));

            actions = LibraryControls.CreateRow(new Control[] { buttons }, new[] { 100f }, delete);
            return actions;
        }

        private void CloseConfirmation()
        {
            if (confirmation == null)
                return;

            LibraryControls.Remove(confirmation);
            confirmation = null;
            actions.Visible = true;
        }

        private void Change(string name, Action<StreamPreset> change, bool notify = true)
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

            if (notify)
                PresetChanged?.Invoke(preset.Name);
        }

        private void Delete(string name)
        {
            Pending.Clear();
            if (!presetService.DeletePreset(name))
            {
                Fail(Loc.S("The preset could not be deleted."));
                return;
            }

            PresetChanged?.Invoke(name);
            Done(Loc.S("Preset deleted: {0}", name));
            selectedPreset = null;
            Quietly(Fill);
        }

        private ComboBox CreateLayoutBox()
        {
            var box = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            box.Items.AddRange(layouts.Select(layout => (object)layout.DisplayName).ToArray());
            box.Width = 90;
            UIStyles.Localize(box, c => c.AccessibleName = Loc.S("Multiview layout"));
            return box;
        }
        // An entry of the list in its two looks, of which one is shown.
        private sealed class PresetEntry : System.Windows.Forms.Panel
        {
            private readonly Button plain, chosen;

            internal PresetEntry(PresetsPage page, string name)
            {
                Height = LibraryControls.ButtonSize;
                Anchor = AnchorStyles.Left | AnchorStyles.Right;
                Margin = new Padding(0, 0, 0, 4);
                BackColor = Color.Transparent;
                plain = page.CreateEntry(name, false, () => page.Choose(Name));
                chosen = page.CreateEntry(name, true, () => page.Choose(Name));
                foreach (var button in new[] { plain, chosen })
                {
                    button.Dock = DockStyle.Fill;
                    button.Margin = Padding.Empty;
                    Controls.Add(button);
                }

                chosen.Visible = false;
                Name = name;
            }

            private string presetName;

            internal new string Name
            {
                get => presetName;
                set => presetName = plain.Text = chosen.Text = value;
            }

            internal bool Chosen
            {
                set
                {
                    chosen.Visible = value;
                    plain.Visible = !value;
                }
            }
        }

        // The field of one view of the preset, with its name and the quick links.
        private sealed class ViewCell
        {
            private readonly PresetsPage page;
            private readonly int slot;
            private readonly Label label;
            private readonly TextBox field;
            private string saved = "";

            internal ViewCell(PresetsPage page, int slot)
            {
                this.page = page;
                this.slot = slot;
                field = UIStyles.TextBoxes.CreateStandard("", "https://example.com/");
                LinkValidation.Watch(field, LinkValidation.IsWebsite);
                PlaceholderRefit.Apply(field);
                LibraryControls.OnEnter(field, Store);
                field.Leave += (sender, args) => Store();
                DroppedTextReader.EnableLinkDrop(field, Take);

                var table = LibraryControls.CreateTable(100f);
                table.Dock = DockStyle.Fill;
                table.Margin = new Padding(0, 0, 6, 6);
                table.Padding = new Padding(8);
                UIStyles.Colors.Follow(table, () => table.BackColor = UIStyles.Colors.BackgroundDarkElevated);

                label = LibraryControls.CreateText("");
                label.Margin = new Padding(0, 0, 0, 4);
                label.UseMnemonic = false;
                table.Controls.Add(label);

                var buttons = page.siteService != null ? new Control[] { CreateSitePicker() } : new Control[0];
                var row = LibraryControls.CreateRow(new Control[] { field }, new[] { 100f }, buttons);
                row.Margin = Padding.Empty;
                table.Controls.Add(row);
                Panel = table;
            }

            internal Control Panel { get; }

            internal void Show(string address)
            {
                saved = address;
                field.Text = address;
                field.AccessibleName = Loc.S("View {0}", slot + 1);
                Describe();
            }

            // The channel next to the number: long links all look alike.
            private void Describe() => label.Text = saved.Length == 0 ? Loc.S("View {0}", slot + 1)
                : Loc.S("View {0}", slot + 1) + "  –  " + PageName.From(saved);

            internal void Store()
            {
                string typed = field.Text.Trim();
                if (typed == saved)
                    return;

                string address = "";
                if (typed.Length > 0)
                {
                    if (!WebsiteAddress.TryParse(typed, out Uri uri))
                    {
                        page.Fail(Loc.S("Enter a valid HTTP or HTTPS address."));
                        return;
                    }

                    address = uri.AbsoluteUri;
                }

                page.Change(page.selectedPreset, stored =>
                {
                    while (stored.StreamUrls.Count <= slot)
                        stored.StreamUrls.Add("");
                    stored.StreamUrls[slot] = address;
                });
                Show(address);
            }

            private void Take(string address)
            {
                field.Text = address;
                Store();
            }

            // The menu is filled when it is opened: the quick links may have changed since.
            private Button CreateSitePicker()
            {
                var menu = UIStyles.ContextMenuStrips.CreateStandard();
                menu.ShowImageMargin = false;
                var toggle = new MenuToggle();
                Button picker = null;
                picker = LibraryControls.Symbol(UIStyles.Buttons.Presets.Down, "Insert quick link", () =>
                {
                    if (!toggle.ShouldOpen())
                        return;

                    menu.Items.Clear();
                    foreach (var site in page.siteService.LoadSites())
                    {
                        string url = site.Url;
                        menu.Items.Add(site.Name.Replace("&", "&&"), null, (sender, args) => Take(url));
                    }

                    if (menu.Items.Count > 0)
                        menu.Show(picker, new Point(0, picker.Height));
                });
                toggle.Watch(menu, picker);
                picker.Disposed += (sender, args) => menu.Dispose();
                return picker;
            }
        }
    }
}
