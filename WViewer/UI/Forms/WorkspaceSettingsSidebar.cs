using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using PropertyRow = ErikwnkWFUI.Controls.PropertyRow;
using ErikwnkWFUI.Styles;
using ToggleSwitch = ErikwnkWFUI.Controls.ToggleSwitch;
using WViewer.Localization;
using WViewer.Logic.Models;
using WViewer.UI.Controls;
using WViewer.Data.Repositories;

namespace WViewer.UI.Forms
{
    internal sealed class WorkspaceSettingsSidebar : SettingsSidebar
    {
        internal const string NonePresetText = "None";
        internal const string CreatePresetText = "New preset...";

        private readonly IReadOnlyList<StreamLayoutOption> supportedLayouts;
        private readonly ComboBox cmbPreset;
        private readonly LayoutPicker layoutPicker;
        private readonly ComboBox cmbFullscreen;
        private readonly ToggleSwitch cbTopMost;
        private readonly Button btnCreatePreset;
        private readonly Button btnRenamePreset;
        private readonly Button btnDeletePreset;
        private readonly ToolTip toolTip;
        private const int MaxAddressRows = 16;
        private readonly List<PropertyRow> addressRows = new List<PropertyRow>();
        private readonly List<TextBox> addressFields = new List<TextBox>();

        private bool isUpdating;
        public event EventHandler NonePresetSelected;
        public event EventHandler CreatePresetRequested;
        public event Action<string> PresetSelected;
        public event Action<string> RenamePresetRequested;
        public event Action<string> DeletePresetRequested;
        public event Action<StreamLayoutOption> LayoutSelected;
        public event Action<bool> TopMostChanged;
        internal event Action<int, string> StreamAddressSubmitted;
        internal event Action<FullscreenTarget> FullscreenTargetChanged;

        internal void SetFullscreenTarget(FullscreenTarget target)
        {
            bool wasUpdating = isUpdating;
            isUpdating = true;
            cmbFullscreen.SelectedIndex = target == FullscreenTarget.Window ? 1 : 0;
            isUpdating = wasUpdating;
        }

        public WorkspaceSettingsSidebar(IEnumerable<StreamLayoutOption> supportedLayouts)
            : base(null)
        {
            this.supportedLayouts = (supportedLayouts ?? Enumerable.Empty<StreamLayoutOption>()).ToList();

            cmbPreset = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            UIStyles.Localize(cmbPreset, c => c.AccessibleName = Loc.S("Preset"));
            cmbPreset.SelectedIndexChanged += CmbPreset_SelectedIndexChanged;

            layoutPicker = new LayoutPicker(supportedLayouts) { Anchor = AnchorStyles.Left };
            UIStyles.Localize(layoutPicker, c => c.AccessibleName = Loc.S("Multiview layout"));
            layoutPicker.LayoutChosen += layout => LayoutSelected?.Invoke(layout);

            cbTopMost = UIStyles.ToggleSwitches.CreateStandard(
                false,
                Loc.S("Window stays above other windows"),
                Loc.S("Window can be covered by other windows"));
            UIStyles.Localize(cbTopMost, t =>
            {
                t.ToolTipTextChecked = Loc.S("Window stays above other windows");
                t.ToolTipTextUnchecked = Loc.S("Window can be covered by other windows");
            });
            cbTopMost.Size = new Size(44, 24);
            cbTopMost.CheckedChanged += CbTopMost_CheckedChanged;

            btnCreatePreset = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Add, Loc.S("Save new preset"), new Size(ControlHeight, ControlHeight));
            Loc.BindButtonToolTip(btnCreatePreset, "Save new preset");
            btnCreatePreset.Click += (s, e) => CreatePresetRequested?.Invoke(this, EventArgs.Empty);

            btnRenamePreset = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Edit, Loc.S("Rename preset"), new Size(ControlHeight, ControlHeight));
            Loc.BindButtonToolTip(btnRenamePreset, "Rename preset");
            btnRenamePreset.Click += (s, e) => RenameSelectedPreset();

            btnDeletePreset = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Delete, Loc.S("Delete preset"), new Size(ControlHeight, ControlHeight));
            Loc.BindButtonToolTip(btnDeletePreset, "Delete preset");
            btnDeletePreset.Click += (s, e) => DeleteSelectedPreset();

            toolTip = UIStyles.ToolTips.CreateToolTip();
            Loc.BindToolTip(toolTip, cmbPreset, "Choose None to return to the start page");
            Loc.BindToolTip(toolTip, cbTopMost, "Keep this window above other windows");
            Loc.BindToolTip(toolTip, btnCreatePreset, "Create a new preset");
            Loc.BindToolTip(toolTip, btnRenamePreset, "Rename the selected preset");
            Loc.BindToolTip(toolTip, btnDeletePreset, "Delete the selected preset");

            // Still part of the appearance chapter: how the window shows itself.
            cbTopMost.Anchor = AnchorStyles.Left;
            UIStyles.Localize(cbTopMost, t => t.AccessibleName = Loc.S("Always on top"));
            AddField("Always on top", cbTopMost);

            cmbFullscreen = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            cmbFullscreen.Items.Add(new FullscreenItem(FullscreenTarget.Screen, "Whole screen"));
            cmbFullscreen.Items.Add(new FullscreenItem(FullscreenTarget.Window, "Inside the window"));
            cmbFullscreen.SelectedIndex = 0;
            UIStyles.Localize(cmbFullscreen, c => c.AccessibleName = Loc.S("Fullscreen"));
            cmbFullscreen.SelectedIndexChanged += (sender, args) =>
            {
                if (!isUpdating && cmbFullscreen.SelectedItem is FullscreenItem item)
                    FullscreenTargetChanged?.Invoke(item.Target);
            };
            AddField("Fullscreen", cmbFullscreen);

            AddSection("Settings");
            AddField("Multiview layout", layoutPicker, layoutPicker.Height + 8);
            CreateAddressRows();
            AddField("Preset", cmbPreset);
            AddField("Manage preset", CreatePresetActionsPanel());
            UIStyles.LanguageChanged += OnLanguageChanged;
            UpdatePresetActionState();
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            cmbPreset.Refresh();
            cmbFullscreen.Refresh();
        }

        private void CreateAddressRows()
        {
            for (int index = 0; index < MaxAddressRows; index++)
            {
                int slot = index;
                var field = UIStyles.TextBoxes.CreateStandard("", Loc.S("Website {0}", slot + 1));
                UIStyles.Localize(field, f => ((ErikwnkWFUI.Controls.TextField)f).Placeholder = Loc.S("Website {0}", slot + 1));
                UIStyles.Localize(field, f => f.AccessibleName = Loc.S("Website {0}", slot + 1));
                DroppedTextReader.EnableLinkDrop(field, text =>
                {
                    field.Text = text;
                    StreamAddressSubmitted?.Invoke(slot, text);
                });
                field.KeyDown += (sender, args) =>
                {
                    if (args.KeyCode == Keys.Enter)
                    {
                        args.SuppressKeyPress = true;
                        StreamAddressSubmitted?.Invoke(slot, field.Text);
                    }
                };

                var row = Table.AddRow(() => Loc.S("Website {0}", slot + 1), field);
                row.Visible = false;
                addressFields.Add(field);
                addressRows.Add(row);
            }
        }

        internal void SetStreamAddresses(IReadOnlyList<string> addresses, int slots)
        {
            int fieldCount = Math.Max(0, Math.Min(slots, MaxAddressRows));
            for (int index = 0; index < MaxAddressRows; index++)
            {
                addressRows[index].Visible = index < fieldCount;
                SetStreamAddress(index, index < fieldCount && index < addresses.Count ? addresses[index] : "");
            }
        }

        internal int VisibleStreamAddressCount => addressRows.Count(row => row.Visible);

        internal void SetStreamAddress(int slot, string address)
        {
            if (slot >= 0 && slot < addressFields.Count)
                addressFields[slot].Text = address ?? "";
        }

        internal void FocusStreamAddress(int slot)
        {
            if (slot >= 0 && slot < addressFields.Count)
            {
                addressFields[slot].Focus();
                addressFields[slot].SelectAll();
            }
        }

        public void SetPresets(IEnumerable<StreamPreset> presets, string activePresetName, bool presetLoaded)
        {
            isUpdating = true;

            try
            {
                cmbPreset.Items.Clear();
                cmbPreset.Items.Add(new PresetComboBoxItem(NonePresetText, isNone: true));

                foreach (var preset in (presets ?? Enumerable.Empty<StreamPreset>())
                    .Where(item => !string.IsNullOrWhiteSpace(item.Name))
                    .OrderBy(item => item.Name))
                {
                    cmbPreset.Items.Add(new PresetComboBoxItem(preset.Name, preset.Name));
                }

                int selectedIndex = presetLoaded ? GetPresetComboBoxIndex(activePresetName) : 0;
                cmbPreset.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
            }
            finally
            {
                isUpdating = false;
                UpdatePresetActionState();
            }
        }

        public void SetSelectedLayout(string layoutName)
        {
            layoutPicker.Selected = layoutName;
        }

        public void SetTopMost(bool topMost)
        {
            isUpdating = true;

            try
            {
                cbTopMost.Checked = topMost;
            }
            finally
            {
                isUpdating = false;
            }
        }

        public void FocusPresets()
        {
            cmbPreset.Focus();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UIStyles.LanguageChanged -= OnLanguageChanged;
                toolTip?.Dispose();
            }

            base.Dispose(disposing);
        }

        private FlowLayoutPanel CreatePresetActionsPanel()
        {
            var panel = UIStyles.FlowLayoutPanels.CreateTransparent();
            panel.AutoSize = false;
            panel.MinimumSize = Size.Empty;
            panel.Height = ControlHeight + 4;
            panel.WrapContents = false;

            btnCreatePreset.Margin = new Padding(0, 2, 8, 2);
            btnRenamePreset.Margin = new Padding(0, 2, 8, 2);
            btnDeletePreset.Margin = new Padding(0, 2, 0, 2);
            panel.Controls.Add(btnCreatePreset);
            panel.Controls.Add(btnRenamePreset);
            panel.Controls.Add(btnDeletePreset);
            return panel;
        }

        private void CmbPreset_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!(cmbPreset.SelectedItem is PresetComboBoxItem selectedItem))
                return;

            UpdatePresetActionState();

            if (isUpdating)
                return;

            if (selectedItem.IsNone)
            {
                NonePresetSelected?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (!string.IsNullOrWhiteSpace(selectedItem.PresetName))
                PresetSelected?.Invoke(selectedItem.PresetName);
        }

        private void CbTopMost_CheckedChanged(object sender, EventArgs e)
        {
            if (isUpdating)
                return;

            TopMostChanged?.Invoke(cbTopMost.Checked);
        }

        private void RenameSelectedPreset()
        {
            if (TryGetSelectedPresetName(out string presetName))
                RenamePresetRequested?.Invoke(presetName);
        }

        private void DeleteSelectedPreset()
        {
            if (TryGetSelectedPresetName(out string presetName))
                DeletePresetRequested?.Invoke(presetName);
        }

        private bool TryGetSelectedPresetName(out string presetName)
        {
            presetName = null;

            if (!(cmbPreset.SelectedItem is PresetComboBoxItem selectedItem) ||
                selectedItem.IsNone ||
                string.IsNullOrWhiteSpace(selectedItem.PresetName))
            {
                return false;
            }

            presetName = selectedItem.PresetName;
            return true;
        }

        private void UpdatePresetActionState()
        {
            bool canManagePreset = TryGetSelectedPresetName(out _);
            btnRenamePreset.Enabled = canManagePreset;
            btnDeletePreset.Enabled = canManagePreset;
        }

        private int GetPresetComboBoxIndex(string presetName)
        {
            if (string.IsNullOrWhiteSpace(presetName))
                return -1;

            for (int i = 0; i < cmbPreset.Items.Count; i++)
            {
                if (cmbPreset.Items[i] is PresetComboBoxItem item &&
                    string.Equals(item.PresetName, presetName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
        }

        private sealed class FullscreenItem
        {
            public FullscreenItem(FullscreenTarget target, string english)
            {
                Target = target;
                this.english = english;
            }

            private readonly string english;
            public FullscreenTarget Target { get; }

            public override string ToString() => Loc.S(english);
        }

        private sealed class PresetComboBoxItem
        {
            public PresetComboBoxItem(
                string text,
                string presetName = null,
                bool isNone = false)
            {
                Text = text;
                PresetName = presetName;
                IsNone = isNone;
            }

            public string Text { get; }
            public string PresetName { get; }
            public bool IsNone { get; }

            public override string ToString() => IsNone ? Loc.S(NonePresetText) : Text;
        }
    }
}
