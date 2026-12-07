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
        private Button selectedEntry;
        private TableLayoutPanel split, list;
        private Control detailPane;
        private string currentLayout;
        private IReadOnlyList<string> currentAddresses = Array.Empty<string>();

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

        private List<StreamPreset> LoadPresets() => (presetService?.LoadPresets() ?? Array.Empty<StreamPreset>())
            .Where(item => !string.IsNullOrWhiteSpace(item.Name))
            .OrderBy(item => item.Name)
            .ToList();

        private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private StreamLayoutOption LayoutOf(string name) =>
            layouts.FirstOrDefault(layout => layout.DisplayName == name) ?? layouts[0];

        protected override void Build()
        {
            var all = LoadPresets();
            var selected = all.FirstOrDefault(item => SameName(item.Name, selectedPreset)) ?? all.FirstOrDefault();
            selectedPreset = selected?.Name;
            selectedEntry = null;
            detailPane = null;

            split = LibraryControls.CreateTable();
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ListWidth));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            split.ColumnCount = 2;

            list = LibraryControls.CreateTable(100f);
            list.Margin = new Padding(0, 0, 16, 0);
            foreach (var preset in all)
            {
                var entry = CreatePresetEntry(preset.Name, preset == selected);
                if (preset == selected)
                    selectedEntry = entry;
                list.Controls.Add(entry);
            }

            var add = CreateEntry("+  " + Loc.S("New preset"), false, CreateNewPreset);
            add.Margin = new Padding(0, 8, 0, 0);
            list.Controls.Add(add);

            split.Controls.Add(list, 0, 0);
            ShowDetail(selected);
            Controls.Add(split);
        }

        // Its text is the name, also after a rename.
        private Button CreatePresetEntry(string name, bool chosen)
        {
            Button entry = null;
            entry = CreateEntry(name, chosen, () =>
            {
                string wanted = entry.Text;
                Commit();
                Select(wanted);
            });
            return entry;
        }

        // Only the two entries and the right side change; the page stays.
        private void Select(string name)
        {
            var preset = LoadPresets().FirstOrDefault(item => SameName(item.Name, name));
            split.SuspendLayout();
            if (selectedEntry != null)
                Highlight(selectedEntry, false);
            var entry = list.Controls.OfType<Button>().FirstOrDefault(item => preset != null && SameName(item.Text, preset.Name));
            selectedEntry = entry == null ? null : Highlight(entry, true);
            selectedPreset = preset?.Name;
            ShowDetail(preset);
            split.ResumeLayout(true);
        }

        private Button Highlight(Button entry, bool chosen)
        {
            var replacement = CreatePresetEntry(entry.Text, chosen);
            int index = list.Controls.GetChildIndex(entry);
            list.Controls.Add(replacement);
            list.Controls.SetChildIndex(replacement, index);
            LibraryControls.Remove(entry);
            return replacement;
        }

        private void ShowDetail(StreamPreset preset)
        {
            // What the fields of the old side still had to save is saved by now.
            Pending.Clear();
            if (detailPane != null)
                LibraryControls.Remove(detailPane);
            detailPane = preset == null ? CreateIntroduction() : CreateDetail(preset);
            split.Controls.Add(detailPane, 1, 0);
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
            var entry = CreatePresetEntry(preset.Name, false);
            int place = list.Controls.OfType<Button>().Count(item => string.Compare(item.Text, preset.Name, StringComparison.CurrentCulture) < 0);
            list.Controls.Add(entry);
            list.Controls.SetChildIndex(entry, Math.Min(place, list.Controls.Count - 2));
            Select(preset.Name);
        }

        private Control CreateDetail(StreamPreset preset)
        {
            string current = preset.Name;
            var detail = LibraryControls.CreateTable(100f);

            var name = LibraryControls.CreateField(current, "Preset name");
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
                // Only its entry of the list: building the page anew would take away what was just clicked.
                if (selectedEntry != null)
                    selectedEntry.Text = wanted;
            };
            LibraryControls.OnEnter(name, rename);
            name.Leave += (sender, args) => rename();
            Pending.Add(rename);

            var layoutBox = CreateLayoutBox(preset.LayoutName);
            Control views = null;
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
                    // Only the views follow the layout.
                    var stored = LoadPresets().FirstOrDefault(item => SameName(item.Name, current));
                    if (stored == null)
                        return;

                    detail.SuspendLayout();
                    Pending.RemoveRange(1, Pending.Count - 1);
                    int index = detail.Controls.GetChildIndex(views);
                    LibraryControls.Remove(views);
                    views = CreateViewGrid(stored, () => current);
                    detail.Controls.Add(views);
                    detail.Controls.SetChildIndex(views, index);
                    detail.ResumeLayout(true);
                });
            };

            var head = LibraryControls.CreateRow(new Control[] { name, layoutBox }, new[] { 100f, 0f });
            head.ColumnStyles[1] = new ColumnStyle(SizeType.AutoSize);
            layoutBox.Anchor = AnchorStyles.Left;
            // The box reports less height than it takes; a row sized by that cuts it off.
            head.MinimumSize = new Size(0, LibraryControls.ButtonSize);
            head.Margin = new Padding(0, 0, 0, 8);
            detail.Controls.Add(head);
            views = CreateViewGrid(preset, () => current);
            detail.Controls.Add(views);

            var hint = LibraryControls.CreateText(Loc.S("Changes are saved automatically."));
            UIStyles.Colors.Follow(hint, () => hint.ForeColor = UIStyles.Colors.TextMuted);
            hint.Margin = new Padding(0, 4, 0, 12);
            detail.Controls.Add(hint);
            detail.Controls.Add(CreateActions(() => current));
            return detail;
        }

        private Control CreateViewGrid(StreamPreset preset, Func<string> presetName)
        {
            var layout = LayoutOf(preset.LayoutName);
            var grid = LibraryControls.CreateTable(Enumerable.Repeat(100f / layout.Columns, layout.Columns).ToArray());
            var sites = siteService?.LoadSites() ?? Array.Empty<StreamSite>();
            for (int slot = 0; slot < layout.CellCount; slot++)
                grid.Controls.Add(CreateViewCell(preset, slot, presetName, sites), slot % layout.Columns, slot / layout.Columns);
            return grid;
        }

        private Control CreateViewCell(StreamPreset preset, int slot, Func<string> presetName, IReadOnlyList<StreamSite> sites)
        {
            string saved = slot < preset.StreamUrls.Count ? preset.StreamUrls[slot] : "";
            var field = UIStyles.TextBoxes.CreateStandard(saved, "https://example.com/");
            field.AccessibleName = Loc.S("View {0}", slot + 1);
            LinkValidation.Watch(field, LinkValidation.IsWebsite);
            PlaceholderRefit.Apply(field);

            Action name = null;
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
                name?.Invoke();
            };
            LibraryControls.OnEnter(field, store);
            field.Leave += (sender, args) => store();
            Pending.Add(store);
            Action<string> take = address =>
            {
                field.Text = address;
                store();
            };
            DroppedTextReader.EnableLinkDrop(field, take);

            var cell = LibraryControls.CreateTable(100f);
            cell.Dock = DockStyle.Fill;
            cell.Margin = new Padding(0, 0, 6, 6);
            cell.Padding = new Padding(8);
            UIStyles.Colors.Follow(cell, () => cell.BackColor = UIStyles.Colors.BackgroundDarkElevated);

            var label = LibraryControls.CreateText("");
            label.Margin = new Padding(0, 0, 0, 4);
            label.UseMnemonic = false;
            // The channel next to the number: long links all look alike.
            name = () => label.Text = saved.Length == 0 ? Loc.S("View {0}", slot + 1)
                : Loc.S("View {0}", slot + 1) + "  –  " + PageName.From(saved);
            name();
            cell.Controls.Add(label);

            var buttons = sites.Count > 0 ? new Control[] { CreateSitePicker(sites, take) } : new Control[0];
            var row = LibraryControls.CreateRow(new Control[] { field }, new[] { 100f }, buttons);
            row.Margin = Padding.Empty;
            cell.Controls.Add(row);
            return cell;
        }

        private static Button CreateSitePicker(IReadOnlyList<StreamSite> sites, Action<string> take)
        {
            var menu = UIStyles.ContextMenuStrips.CreateStandard();
            menu.ShowImageMargin = false;
            foreach (var site in sites)
                menu.Items.Add(site.Name, null, (sender, args) => take(site.Url));

            Button picker = null;
            var toggle = new MenuToggle();
            picker = LibraryControls.Symbol(UIStyles.Buttons.Presets.Down, "Insert quick link",
                () =>
                {
                    if (toggle.ShouldOpen())
                        menu.Show(picker, new Point(0, picker.Height));
                });
            toggle.Watch(menu, picker);
            picker.Disposed += (sender, args) => menu.Dispose();
            return picker;
        }

        private Control CreateActions(Func<string> presetName)
        {
            var buttons = new FlowLayoutPanel { AutoSize = true, BackColor = Color.Transparent, Margin = Padding.Empty };
            buttons.Controls.Add(LibraryControls.TextButton(Loc.S("Load"),
                () => Later(() => LoadRequested?.Invoke(presetName(), false)), primary: true));
            // An empty window can just take the preset.
            if (currentAddresses.Any(address => !string.IsNullOrWhiteSpace(address)))
                buttons.Controls.Add(LibraryControls.TextButton(Loc.S("Load in a new window"),
                    () => Later(() => LoadRequested?.Invoke(presetName(), true))));

            TableLayoutPanel row = null;
            var delete = LibraryControls.TextButton(Loc.S("Delete preset"), () =>
                LibraryControls.ConfirmDelete(row, Loc.S("Delete preset \"{0}\"?", presetName()),
                    _ => Later(() => Delete(presetName())), Later));

            row = LibraryControls.CreateRow(new Control[] { buttons }, new[] { 100f }, delete);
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
            if (selectedEntry != null)
                LibraryControls.Remove(selectedEntry);
            selectedEntry = null;
            Select(list.Controls.OfType<Button>().Take(list.Controls.Count - 1).FirstOrDefault()?.Text);
        }

        private ComboBox CreateLayoutBox(string selected)
        {
            var box = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            box.Items.AddRange(layouts.Select(layout => (object)layout.DisplayName).ToArray());
            box.SelectedItem = selected;
            box.Width = 90;
            UIStyles.Localize(box, c => c.AccessibleName = Loc.S("Multiview layout"));
            return box;
        }
    }
}
