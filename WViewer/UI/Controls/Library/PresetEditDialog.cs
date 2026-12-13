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
using WViewer.UI.Forms;
using Button = System.Windows.Forms.Button;
using Label = System.Windows.Forms.Label;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// The window in which a preset is made or changed: its name, its layout and one wide field per view. Nothing is
    /// stored before Save; the result is a new preset that the caller stores.
    /// </summary>
    internal static class PresetEditDialog
    {
        /// <summary>The edited preset, or null when the window was closed without saving.</summary>
        internal static StreamPreset Show(Control owner, StreamPreset preset, bool isNew, IReadOnlyList<StreamLayoutOption> layouts,
            IStreamSiteService sites, Func<string, bool> nameTaken)
        {
            StreamPreset result = null;
            using (var dialog = UIStyles.Forms.CreateDialogStandard(Loc.S(isNew ? "New preset" : "Edit preset"), icon: SettingsSidebar.AppLogo))
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(640, 700);
                dialog.ContentPanel.Padding = new Padding(16);

                var addresses = Enumerable.Range(0, layouts.Max(layout => layout.CellCount))
                    .Select(slot => slot < preset.StreamUrls.Count ? preset.StreamUrls[slot] ?? string.Empty : string.Empty).ToList();
                var fields = new List<TextBox>();
                string layoutName = layouts.Any(layout => layout.DisplayName == preset.LayoutName) ? preset.LayoutName : layouts[0].DisplayName;

                var nameBox = LibraryControls.CreateField(preset.Name, "Preset name");
                nameBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                nameBox.Margin = new Padding(0, 0, 0, 14);

                var picker = new LayoutPicker(layouts) { Selected = layoutName, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 14) };

                var views = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    AutoScroll = true,
                    BackColor = Color.Transparent,
                    Margin = new Padding(0, 0, 0, 10)
                };
                views.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

                Action rebuild = () =>
                {
                    for (int slot = 0; slot < fields.Count; slot++)
                        addresses[slot] = fields[slot].Text;
                    fields.Clear();
                    views.SuspendLayout();
                    foreach (var old in views.Controls.Cast<Control>().ToList())
                        LibraryControls.Remove(old);
                    views.RowStyles.Clear();
                    views.RowCount = 0;

                    int count = layouts.First(layout => layout.DisplayName == layoutName).CellCount;
                    for (int slot = 0; slot < count; slot++)
                    {
                        int index = slot;
                        var field = UIStyles.TextBoxes.CreateStandard(addresses[slot], "https://example.com/");
                        field.AccessibleName = Loc.S("View {0}", slot + 1);
                        LinkValidation.Watch(field, LinkValidation.IsWebsite);
                        PlaceholderRefit.Apply(field);
                        DroppedTextReader.EnableLinkDrop(field, dropped => field.Text = dropped);
                        fields.Add(field);

                        var label = LibraryControls.CreateText(Loc.S("View {0}", slot + 1));
                        label.UseMnemonic = false;
                        label.Margin = new Padding(0, 0, 0, 3);
                        var buttons = sites != null ? new Control[] { CreateSitePicker(sites, field) } : new Control[0];
                        var row = LibraryControls.CreateRow(new Control[] { field }, new[] { 100f }, buttons);
                        row.Margin = new Padding(0, 0, 0, 10);
                        var item = LibraryControls.CreateTable(100f);
                        item.Dock = DockStyle.Top;
                        item.Controls.Add(label);
                        item.Controls.Add(row);
                        views.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        views.Controls.Add(item, 0, slot);
                    }

                    views.ResumeLayout(true);
                };
                picker.LayoutChosen += chosen =>
                {
                    layoutName = chosen.DisplayName;
                    rebuild();
                };
                rebuild();

                var askToSave = UIStyles.ToggleSwitches.CreateStandard(preset.AskToSave,
                    Loc.S("Closing asks whether the changes are saved"), Loc.S("Closing drops the changes without asking"));
                askToSave.Size = new Size(44, 24);
                askToSave.Margin = new Padding(0, 0, 8, 0);
                var askLabel = LibraryControls.CreateText(Loc.S("Ask to save when closing"));
                var askRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 10) };
                askRow.Controls.Add(askToSave);
                askRow.Controls.Add(askLabel);

                var problem = LibraryControls.CreateText(string.Empty);
                problem.MaximumSize = new Size(600, 0);
                problem.Margin = new Padding(0, 0, 0, 8);
                UIStyles.Colors.Follow(problem, () => problem.ForeColor = UIStyles.Colors.RedLight);

                Action save = () =>
                {
                    string name = nameBox.Text.Trim();
                    if (name.Length == 0)
                    {
                        problem.Text = Loc.S("Preset name cannot be empty.");
                        nameBox.Focus();
                        return;
                    }

                    if (!string.Equals(name, preset.Name, StringComparison.OrdinalIgnoreCase) && nameTaken(name))
                    {
                        problem.Text = Loc.S("A preset with this name already exists.");
                        nameBox.Focus();
                        return;
                    }

                    var urls = new List<string>();
                    foreach (var field in fields)
                    {
                        string typed = field.Text.Trim();
                        if (typed.Length > 0 && !WebsiteAddress.TryParse(typed, out Uri uri))
                        {
                            problem.Text = Loc.S("Enter a valid HTTP or HTTPS address.");
                            field.Focus();
                            return;
                        }

                        urls.Add(typed.Length == 0 ? string.Empty : WebsiteAddress.TryParse(typed, out Uri parsed) ? parsed.AbsoluteUri : typed);
                    }

                    result = new StreamPreset
                    {
                        Name = name,
                        LayoutName = layoutName,
                        StreamUrls = urls,
                        Window = preset.Window,
                        AskToSave = askToSave.Checked,
                        LastUsedTicks = preset.LastUsedTicks
                    };
                    dialog.DialogResult = DialogResult.OK;
                    dialog.Close();
                };

                var saveButton = LibraryControls.TextButton(Loc.S("Save"), save, primary: true);
                var cancelButton = LibraryControls.TextButton(Loc.S("Cancel"), () => dialog.Close());
                var buttons2 = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = Padding.Empty, Anchor = AnchorStyles.Right };
                buttons2.Controls.Add(saveButton);
                cancelButton.Margin = Padding.Empty;
                buttons2.Controls.Add(cancelButton);

                var layout2 = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Color.Transparent };
                layout2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                void Add(Control control, bool fill = false)
                {
                    layout2.RowStyles.Add(fill ? new RowStyle(SizeType.Percent, 100f) : new RowStyle(SizeType.AutoSize));
                    layout2.Controls.Add(control, 0, layout2.RowCount++);
                }

                Control Heading(string english)
                {
                    var text = LibraryControls.CreateText(Loc.S(english));
                    text.Margin = new Padding(0, 0, 0, 4);
                    UIStyles.Colors.Follow(text, () => text.ForeColor = UIStyles.Colors.TextSecondary);
                    return text;
                }

                Add(Heading("Name"));
                Add(nameBox);
                Add(Heading("Layout"));
                Add(picker);
                Add(Heading("Websites"));
                Add(views, fill: true);
                Add(askRow);
                Add(problem);
                Add(buttons2);
                dialog.ContentPanel.Controls.Add(layout2);
                dialog.AcceptButton = null;
                nameBox.KeyDown += (sender, args) =>
                {
                    if (args.KeyCode == Keys.Enter)
                    {
                        args.SuppressKeyPress = true;
                        save();
                    }
                };
                dialog.Shown += (sender, args) =>
                {
                    nameBox.Focus();
                    nameBox.SelectAll();
                };

                if (owner != null && !owner.IsDisposed)
                    dialog.ShowDialog(owner.FindForm());
                else
                    dialog.ShowDialog();
            }

            return result;
        }

        // The menu is filled when it is opened: the quick links may have changed since.
        private static Button CreateSitePicker(IStreamSiteService sites, TextBox field)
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
                foreach (var site in sites.LoadSites())
                {
                    string url = site.Url;
                    menu.Items.Add(site.Name.Replace("&", "&&"), null, (sender, args) => field.Text = url);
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
