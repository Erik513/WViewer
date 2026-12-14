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
using Label = System.Windows.Forms.Label;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// A preset made or changed in the place of the list: its name, its layout and one wide field per view with the
    /// place of the view shown. Links are swapped by dragging a view onto another. Nothing is stored before Save.
    /// </summary>
    internal sealed class PresetEditor : TableLayoutPanel
    {
        private readonly StreamPreset preset;
        private readonly IReadOnlyList<StreamLayoutOption> layouts;
        private readonly IStreamSiteService sites;
        private readonly List<string> addresses;
        private readonly List<TextBox> fields = new List<TextBox>();
        private readonly TableLayoutPanel views;
        private readonly TextBox nameBox;
        private readonly LayoutPicker picker;
        private readonly ErikwnkWFUI.Controls.ToggleSwitch askToSave;
        private readonly Label problem;
        private readonly bool isNew;
        private readonly string startState;
        private Button saveButton;
        private string layoutName;

        internal PresetEditor(StreamPreset preset, IReadOnlyList<StreamLayoutOption> layouts, IStreamSiteService sites,
            Func<string, bool> nameTaken, Action<StreamPreset> save, Action cancel, bool isNew = false)
        {
            this.isNew = isNew;
            this.preset = preset;
            this.layouts = layouts;
            this.sites = sites;
            LibraryControls.Setup(this, 100f);

            addresses = Enumerable.Range(0, layouts.Max(layout => layout.CellCount))
                .Select(slot => slot < preset.StreamUrls.Count ? preset.StreamUrls[slot] ?? string.Empty : string.Empty).ToList();
            layoutName = layouts.Any(layout => layout.DisplayName == preset.LayoutName) ? preset.LayoutName : layouts[0].DisplayName;

            nameBox = LibraryControls.CreateField(preset.Name, "Preset name");
            nameBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            nameBox.Margin = new Padding(0, 0, 0, 16);
            picker = new LayoutPicker(layouts) { Selected = layoutName, Margin = new Padding(0, 0, 0, 16), Anchor = AnchorStyles.Left };
            picker.LayoutChosen += chosen =>
            {
                layoutName = chosen.DisplayName;
                RebuildViews();
            };

            views = LibraryControls.CreateTable(100f);
            views.Margin = new Padding(0, 0, 0, 8);

            askToSave = UIStyles.ToggleSwitches.CreateStandard(preset.AskToSave,
                Loc.S("Closing asks whether the changes are saved"), Loc.S("Closing drops the changes without asking"));
            askToSave.Size = new Size(44, 24);
            askToSave.Margin = new Padding(0, 0, 8, 0);
            var askLabel = LibraryControls.CreateText(Loc.S("Ask to save when closing"));
            var askRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 12) };
            askRow.Controls.Add(askToSave);
            askRow.Controls.Add(askLabel);

            problem = LibraryControls.CreateText(string.Empty);
            problem.Margin = new Padding(0, 0, 0, 8);
            UIStyles.Colors.Follow(problem, () => problem.ForeColor = UIStyles.Colors.RedLight);

            Action commit = () =>
            {
                var result = TryBuild(nameTaken);
                if (result != null)
                    save(result);
            };
            LibraryControls.OnEnter(nameBox, () =>
            {
                if (saveButton.Enabled)
                    commit();
            });
            var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = Padding.Empty };
            saveButton = LibraryControls.TextButton(Loc.S("Save"), commit, primary: true);
            buttons.Controls.Add(saveButton);
            buttons.Controls.Add(LibraryControls.TextButton(Loc.S("Cancel"), cancel));

            Controls.Add(LibraryControls.CreateHeading("Name"));
            Controls.Add(nameBox);
            Controls.Add(LibraryControls.CreateHeading("Layout"));
            Controls.Add(picker);
            Controls.Add(LibraryControls.CreateHeading("Websites"));
            Controls.Add(views);
            Controls.Add(askRow);
            Controls.Add(problem);
            Controls.Add(buttons);
            RebuildViews();
            startState = State();
            nameBox.TextChanged += (sender, args) => UpdateSaveState();
            askToSave.CheckedChanged += (sender, args) => UpdateSaveState();
            UpdateSaveState();
        }

        // What the user can change, as one text: the editor has something to save when it differs from the start.
        private string State() => string.Join("\n", new[] { nameBox.Text.Trim(), layoutName, askToSave.Checked.ToString() }
            .Concat(fields.Select(field => field.Text.Trim())));

        // A new preset is saved as it is; a changed one only when something differs from what was stored.
        private void UpdateSaveState()
        {
            if (saveButton != null && startState != null)
                saveButton.Enabled = isNew || State() != startState;
        }

        private void RebuildViews()
        {
            for (int slot = 0; slot < fields.Count; slot++)
                addresses[slot] = fields[slot].Text;
            fields.Clear();
            views.SuspendLayout();
            LibraryControls.Clear(views);

            var layout = layouts.First(option => option.DisplayName == layoutName);
            for (int slot = 0; slot < layout.CellCount; slot++)
            {
                var field = UIStyles.TextBoxes.CreateStandard(addresses[slot], "https://example.com/");
                field.AccessibleName = Loc.S("View {0}", slot + 1);
                LinkValidation.Watch(field, LinkValidation.IsWebsite);
                PlaceholderRefit.Apply(field);
                LinkDrag.EnableSource(field, selectOnClick: true);
                LinkDrag.EnableTarget(field, text => field.Text = text, other =>
                {
                    string kept = field.Text;
                    field.Text = other.Text;
                    other.Text = kept;
                });
                fields.Add(field);
                field.TextChanged += (sender, args) => UpdateSaveState();

                var icon = new ViewSlotIcon(field, layout, slot);
                var picks = sites != null ? new Control[] { LibraryControls.SitePicker(sites, url => field.Text = url) } : new Control[0];
                var row = new TableLayoutPanel();
                LibraryControls.Setup(row);
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
                row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                foreach (var _ in picks)
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                row.ColumnCount = 2 + picks.Length;
                row.Controls.Add(icon, 0, 0);
                field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                field.Margin = new Padding(0, 0, 8, 0);
                row.Controls.Add(field, 1, 0);
                for (int i = 0; i < picks.Length; i++)
                {
                    picks[i].Anchor = AnchorStyles.None;
                    picks[i].Margin = new Padding(0, 0, 4, 0);
                    row.Controls.Add(picks[i], 2 + i, 0);
                }

                icon.Anchor = AnchorStyles.Left;
                row.Margin = new Padding(0, 0, 0, 8);
                views.Controls.Add(row);
            }

            views.ResumeLayout(true);
            UpdateSaveState();
        }

        private StreamPreset TryBuild(Func<string, bool> nameTaken)
        {
            string name = nameBox.Text.Trim();
            if (name.Length == 0)
            {
                problem.Text = Loc.S("Preset name cannot be empty.");
                nameBox.Focus();
                return null;
            }

            if (!string.Equals(name, preset.Name, StringComparison.OrdinalIgnoreCase) && nameTaken(name))
            {
                problem.Text = Loc.S("A preset with this name already exists.");
                nameBox.Focus();
                return null;
            }

            var urls = new List<string>();
            foreach (var field in fields)
            {
                string typed = field.Text.Trim();
                Uri uri = null;
                if (typed.Length > 0 && !WebsiteAddress.TryParse(typed, out uri))
                {
                    problem.Text = Loc.S("Enter a valid HTTP or HTTPS address.");
                    field.Focus();
                    return null;
                }

                urls.Add(typed.Length == 0 ? string.Empty : uri.AbsoluteUri);
            }

            return new StreamPreset
            {
                Name = name,
                LayoutName = layoutName,
                StreamUrls = urls,
                Window = preset.Window,
                AskToSave = askToSave.Checked,
                LastUsedTicks = preset.LastUsedTicks
            };
        }
    }
}
