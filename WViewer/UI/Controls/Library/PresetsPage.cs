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
using Label = System.Windows.Forms.Label;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// The presets as cards: a click loads one, the menu of a card opens it in a new window, edits, copies or deletes it.
    /// They are searched, sorted by name or by use, or put in an order of the user's own by dragging.
    /// </summary>
    internal sealed class PresetsPage : LibraryPageControl
    {
        private readonly IPresetService presetService;
        private readonly IStreamSiteService siteService;
        private readonly IReadOnlyList<StreamLayoutOption> layouts;
        private readonly ViewSettingsStore settings;
        private PresetSortMode sortMode = PresetSortMode.Manual;

        private string activePreset;
        private string currentLayout;
        private IReadOnlyList<string> currentAddresses = Array.Empty<string>();

        // Built once, then filled.
        private FlowLayoutPanel tiles;
        private TextBox search;
        private ComboBox sortBox;
        private Control introduction;
        private ConfirmBar confirm;
        private bool isFilling;
        private readonly ToolTip toolTip = UIStyles.ToolTips.CreateToolTip();

        internal event Action<string, bool> LoadRequested;
        internal event Action<string> PresetChanged;
        internal event Action<string, string> PresetRenamed;

        internal PresetsPage(IPresetService presetService, IStreamSiteService siteService, IReadOnlyList<StreamLayoutOption> layouts,
            ViewSettingsStore settings = null)
        {
            this.presetService = presetService;
            this.siteService = siteService;
            this.layouts = layouts;
            this.settings = settings;
            if (settings != null)
                sortMode = settings.LoadPresetSort();
        }

        /// <summary>The cards in the order shown.</summary>
        internal IReadOnlyList<PresetTile> Tiles => tiles?.Controls.OfType<PresetTile>().ToList() ?? new List<PresetTile>();

        internal PresetSortMode SortMode => sortMode;

        /// <summary>What the window shows; taken over by the next build.</summary>
        internal void Show(string active, string layout, IReadOnlyList<string> addresses)
        {
            activePreset = active;
            currentLayout = layout;
            currentAddresses = addresses.ToList();
        }

        internal void Follow(string oldName, string newName)
        {
            if (activePreset != null && SameName(activePreset, oldName))
                activePreset = newName;
        }

        private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private StreamLayoutOption LayoutOf(string name) =>
            layouts.FirstOrDefault(layout => layout.DisplayName == name) ?? layouts[0];

        private List<StreamPreset> Stored() => (presetService?.LoadPresets() ?? Array.Empty<StreamPreset>())
            .Where(item => !string.IsNullOrWhiteSpace(item.Name)).ToList();

        protected override void Empty()
        {
            base.Empty();
            tiles = null;
            search = null;
            sortBox = null;
            confirm = null;
        }

        protected override void Build()
        {
            search = LibraryControls.CreateField("", "Search presets");
            sortBox = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            sortBox.Items.AddRange(new object[] { Loc.S("Own order"), Loc.S("Name (A–Z)"), Loc.S("Last used") });
            sortBox.AccessibleName = Loc.S("Sort presets");
            toolTip.SetToolTip(sortBox, Loc.S("Sort presets"));
            sortBox.SelectionChangeCommitted += (sender, args) =>
            {
                var mode = (PresetSortMode)sortBox.SelectedIndex;
                Later(() => SetSortMode(mode));
            };
            search.TextChanged += (sender, args) => Quietly(ApplyFilter);

            var add = LibraryControls.TextButton("+  " + Loc.S("New preset"), () => Later(CreateNewPreset), primary: true);
            var toolbar = LibraryControls.CreateRow(new Control[] { search, sortBox }, new[] { 100f, 0f }, add);
            toolbar.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, 170);
            toolbar.MinimumSize = new Size(0, LibraryControls.ButtonSize);
            toolbar.Margin = new Padding(0, 0, 0, 16);
            Controls.Add(toolbar);
            confirm = new ConfirmBar();
            Controls.Add(confirm);

            tiles = new FlowLayoutPanel
            {
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Dock = DockStyle.Top,
                BackColor = Color.Transparent,
                Margin = Padding.Empty
            };
            tiles.SizeChanged += (sender, args) => FitTiles();
            Controls.Add(tiles);

            introduction = LibraryControls.CreateText(Loc.S("A preset keeps a layout together with its websites. Create one with \"New preset\"."));
            introduction.MaximumSize = new Size(480, 0);
            Controls.Add(introduction);
        }

        protected override void Fill()
        {
            if (tiles == null)
                return;

            var all = PresetOrder.Apply(Stored(), sortMode);
            foreach (var gone in Tiles.Where(tile => !all.Any(preset => SameName(preset.Name, tile.PresetName))).ToList())
                LibraryControls.Remove(gone);

            for (int index = 0; index < all.Count; index++)
            {
                var tile = Tiles.FirstOrDefault(item => SameName(item.PresetName, all[index].Name));
                if (tile == null)
                    tiles.Controls.Add(tile = CreateTile());
                tile.Set(all[index], LayoutOf(all[index].LayoutName), activePreset != null && SameName(activePreset, all[index].Name));
                tiles.Controls.SetChildIndex(tile, index);
            }

            isFilling = true;
            sortBox.SelectedIndex = (int)sortMode;
            isFilling = false;
            introduction.Visible = all.Count == 0;
            ApplyFilter();
        }

        // The height that the wrapped cards need at the width of the page (a flow panel that sizes itself would count one column).
        private void FitTiles()
        {
            if (tiles == null)
                return;

            int shown = Tiles.Count(tile => tile.Visible);
            int cell = PresetTile.TileWidth + 12;
            int perRow = Math.Max(1, (tiles.ClientSize.Width + 12) / cell);
            int rows = (shown + perRow - 1) / perRow;
            int height = rows * (PresetTile.TileHeight + 12);
            if (tiles.Height != height)
                tiles.Height = height;
        }

        private void ApplyFilter()
        {
            string wanted = search?.Text.Trim() ?? string.Empty;
            foreach (var tile in Tiles)
                tile.Visible = wanted.Length == 0 || tile.PresetName.IndexOf(wanted, StringComparison.CurrentCultureIgnoreCase) >= 0;
            FitTiles();
        }

        private PresetTile CreateTile()
        {
            var tile = new PresetTile();
            tile.Activated += item => Later(() => LoadRequested?.Invoke(item.PresetName, false));
            tile.MenuRequested += (item, screen) => ShowMenu(item, screen);
            tile.DeleteRequested += item => Later(() => Delete(item.PresetName));
            tile.MoveRequested += (item, offset) => MoveTile(item, tiles.Controls.GetChildIndex(item) + offset);
            tile.Dragged += OnDragged;
            tile.Dropped += item => Store(item);
            return tile;
        }

        private void SetSortMode(PresetSortMode mode)
        {
            if (isFilling || mode == sortMode)
                return;

            sortMode = mode;
            settings?.SavePresetSort(mode);
            Quietly(Fill);
        }

        // While dragging, the card takes the place under the pointer; the order is stored when it is dropped.
        private void OnDragged(PresetTile tile, Point screen)
        {
            if (search.Text.Trim().Length > 0)
                return;

            var point = tiles.PointToClient(screen);
            int target = Tiles.Count(other => other != tile && (other.Bottom < point.Y ||
                (point.Y >= other.Top && other.Left + other.Width / 2 < point.X)));
            if (target != tiles.Controls.GetChildIndex(tile))
                tiles.Controls.SetChildIndex(tile, target);
        }

        /// <summary>Moves the card to the given place and stores that as the order of the user.</summary>
        internal void MoveTile(PresetTile tile, int target)
        {
            target = Math.Max(0, Math.Min(target, Tiles.Count - 1));
            tiles.Controls.SetChildIndex(tile, target);
            Store(tile);
            tile.Focus();
        }

        private void Store(PresetTile moved)
        {
            // What is shown is the order from now on, whichever way it was sorted.
            var names = Tiles.Select(tile => tile.PresetName).ToList();
            if (!presetService.ReorderPresets(names))
            {
                Fail(Loc.S("The preset could not be saved."));
                Later(() => Quietly(Fill));
                return;
            }

            if (sortMode != PresetSortMode.Manual)
            {
                sortMode = PresetSortMode.Manual;
                settings?.SavePresetSort(sortMode);
                isFilling = true;
                sortBox.SelectedIndex = (int)sortMode;
                isFilling = false;
            }
        }

        private void ShowMenu(PresetTile tile, Point screen)
        {
            string name = tile.PresetName;
            var menu = UIStyles.ContextMenuStrips.CreateStandard();
            menu.ShowImageMargin = false;
            menu.Items.Add(Loc.S("Load"), null, (sender, args) => Later(() => LoadRequested?.Invoke(name, false)));
            menu.Items.Add(Loc.S("Load in a new window"), null, (sender, args) => Later(() => LoadRequested?.Invoke(name, true)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Loc.S("Edit…"), null, (sender, args) => Later(() => Edit(name)));
            menu.Items.Add(Loc.S("Duplicate"), null, (sender, args) => Later(() => Duplicate(name)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Loc.S("Delete preset"), null, (sender, args) => Later(() => Delete(name)));
            menu.Closed += (sender, args) => BeginInvoke(new Action(menu.Dispose));
            menu.Show(screen);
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

        private bool NameTaken(string name) => Stored().Any(item => SameName(item.Name, name));

        private void CreateNewPreset()
        {
            var layout = LayoutOf(currentLayout);
            var draft = new StreamPreset
            {
                Name = FreeName(presetService),
                LayoutName = layout.DisplayName,
                StreamUrls = Enumerable.Range(0, layout.CellCount)
                    .Select(slot => slot < currentAddresses.Count ? currentAddresses[slot] ?? "" : "")
                    .ToList()
            };

            OpenEditor(new PresetEditor(draft, layouts, siteService, NameTaken, edited =>
            {
                if (!presetService.SavePreset(edited, out string problem))
                {
                    Fail(problem);
                    return;
                }

                CloseEditor();
                Done(Loc.S("Preset created: {0}", edited.Name));
            }, CloseEditor), "New preset");
        }

        private void Edit(string name)
        {
            var preset = Stored().FirstOrDefault(item => SameName(item.Name, name));
            if (preset == null)
            {
                Fail(Loc.S("The selected preset no longer exists."));
                Quietly(Fill);
                return;
            }

            OpenEditor(new PresetEditor(preset, layouts, siteService, NameTaken, edited => Later(() => Apply(preset, edited)), CloseEditor),
                "Edit preset");
        }

        private void Apply(StreamPreset preset, StreamPreset edited)
        {
            string current = preset.Name;
            if (!string.Equals(edited.Name, current, StringComparison.Ordinal))
            {
                if (!presetService.RenamePreset(current, edited.Name, out string renameProblem))
                {
                    Fail(renameProblem);
                    return;
                }

                PresetRenamed?.Invoke(current, edited.Name);
                Follow(current, edited.Name);
            }

            bool viewsChanged = edited.LayoutName != preset.LayoutName ||
                !edited.StreamUrls.SequenceEqual(preset.StreamUrls ?? new List<string>());
            if (!presetService.SavePreset(edited, out string problem))
            {
                Fail(problem);
                return;
            }

            if (viewsChanged)
                PresetChanged?.Invoke(edited.Name);
            CloseEditor();
            Done(Loc.S("Preset saved: {0}", edited.Name));
        }

        private void Duplicate(string name)
        {
            var preset = Stored().FirstOrDefault(item => SameName(item.Name, name));
            if (preset == null)
                return;

            string copyName = Loc.S("{0} (copy)", preset.Name);
            for (int number = 2; NameTaken(copyName); number++)
                copyName = Loc.S("{0} (copy {1})", preset.Name, number);

            var copy = new StreamPreset
            {
                Name = copyName,
                LayoutName = preset.LayoutName,
                StreamUrls = preset.StreamUrls.ToList(),
                Window = preset.Window,
                AskToSave = preset.AskToSave
            };
            if (!presetService.SavePreset(copy, out string problem))
            {
                Fail(problem);
                return;
            }

            Done(Loc.S("Preset created: {0}", copyName));
            Quietly(Fill);
        }

        private void Delete(string name) =>
            confirm.Ask(Loc.S("Delete preset \"{0}\"?", name), () =>
            {
                if (!presetService.DeletePreset(name))
                {
                    Fail(Loc.S("The preset could not be deleted."));
                    return;
                }

                PresetChanged?.Invoke(name);
                Done(Loc.S("Preset deleted: {0}", name));
                if (activePreset != null && SameName(activePreset, name))
                    activePreset = null;
                Quietly(Fill);
            });

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                toolTip.Dispose();
            base.Dispose(disposing);
        }
    }
}
