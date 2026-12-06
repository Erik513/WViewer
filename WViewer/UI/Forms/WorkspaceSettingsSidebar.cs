using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using ToggleSwitch = ErikwnkWFUI.Controls.ToggleSwitch;
using WViewer.Logic.Models;
using WViewer.UI.Controls;

namespace WViewer.UI.Forms
{
    internal sealed class WorkspaceSettingsSidebar : SettingsSidebar
    {
        internal const string NonePresetText = "None";
        internal const string CreatePresetText = "New preset...";

        private readonly IReadOnlyList<StreamLayoutOption> supportedLayouts;
        private readonly ComboBox cmbPreset;
        private readonly ComboBox cmbLayout;
        private readonly ToggleSwitch cbTopMost;
        private readonly Button btnCreatePreset;
        private readonly Button btnRenamePreset;
        private readonly Button btnDeletePreset;
        private readonly ToolTip toolTip;
        private readonly TableLayoutPanel streamAddresses;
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

        public WorkspaceSettingsSidebar(IEnumerable<StreamLayoutOption> supportedLayouts)
            : base("Settings")
        {
            this.supportedLayouts = (supportedLayouts ?? Enumerable.Empty<StreamLayoutOption>()).ToList();

            cmbPreset = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            cmbPreset.AccessibleName = "Preset";
            cmbPreset.SelectedIndexChanged += CmbPreset_SelectedIndexChanged;

            cmbLayout = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            cmbLayout.AccessibleName = "Multiview layout";
            cmbLayout.DisplayMember = nameof(StreamLayoutOption.DisplayName);
            cmbLayout.SelectedIndexChanged += CmbLayout_SelectedIndexChanged;

            foreach (var layout in this.supportedLayouts)
                cmbLayout.Items.Add(layout);

            cbTopMost = UIStyles.ToggleSwitches.CreateStandard(
                false,
                "Window stays above other windows",
                "Window can be covered by other windows");
            cbTopMost.Size = new Size(44, 24);
            cbTopMost.CheckedChanged += CbTopMost_CheckedChanged;

            btnCreatePreset = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Add, "Save new preset", new Size(ControlHeight, ControlHeight));
            btnCreatePreset.Click += (s, e) => CreatePresetRequested?.Invoke(this, EventArgs.Empty);

            btnRenamePreset = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Edit, "Rename preset", new Size(ControlHeight, ControlHeight));
            btnRenamePreset.Click += (s, e) => RenameSelectedPreset();

            btnDeletePreset = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Delete, "Delete preset", new Size(ControlHeight, ControlHeight));
            btnDeletePreset.Click += (s, e) => DeleteSelectedPreset();

            toolTip = UIStyles.ToolTips.CreateToolTip();
            toolTip.SetToolTip(cmbPreset, "Choose None to return to the start page");
            toolTip.SetToolTip(cmbLayout, "Select the stream grid layout");
            toolTip.SetToolTip(cbTopMost, "Keep this window above other windows");
            toolTip.SetToolTip(btnCreatePreset, "Create a new preset");
            toolTip.SetToolTip(btnRenamePreset, "Rename the selected preset");
            toolTip.SetToolTip(btnDeletePreset, "Delete the selected preset");

            AddField("Multiview layout", cmbLayout);
            streamAddresses = UIStyles.TableLayoutPanels.CreateTransparent(1, 0);
            streamAddresses.AutoSize = true;
            streamAddresses.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            streamAddresses.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            streamAddresses.Visible = false;
            AddRow(streamAddresses, 0);
            AddRow(UIStyles.Panels.CreateTransparent(), 8);
            AddField("Preset", cmbPreset);
            AddRow(CreatePresetActionsPanel(), 40);

            var windowRow = UIStyles.TableLayoutPanels.CreateTransparent(2, 1);
            windowRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            windowRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
            var topMostLabel = UIStyles.Labels.CreateStandard("Always on top");
            topMostLabel.Dock = DockStyle.Fill;
            cbTopMost.AccessibleName = "Always on top";
            cbTopMost.Anchor = AnchorStyles.Right;
            windowRow.Controls.Add(topMostLabel, 0, 0);
            windowRow.Controls.Add(cbTopMost, 1, 0);
            AddRow(windowRow);
            UpdatePresetActionState();
        }

        internal void SetStreamAddresses(IReadOnlyList<string> addresses, int slots)
        {
            int fieldCount = slots > 1 ? slots : 0;
            if (fieldCount != addressFields.Count)
            {
                streamAddresses.SuspendLayout();
                try
                {
                    while (streamAddresses.Controls.Count > 0)
                        streamAddresses.Controls[0].Dispose();
                    streamAddresses.RowStyles.Clear();
                    streamAddresses.RowCount = fieldCount;
                    addressFields.Clear();

                    for (int index = 0; index < fieldCount; index++)
                    {
                        int slot = index;
                        var field = UIStyles.TextBoxes.CreateStandard("", $"Website {slot + 1}");
                        field.AccessibleName = $"Website {slot + 1}";
                        field.AutoSize = false;
                        field.Dock = DockStyle.Fill;
                        field.Margin = new Padding(0, 4, 0, 0);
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
                        streamAddresses.RowStyles.Add(new RowStyle(SizeType.Absolute, ControlHeight + 4));
                        streamAddresses.Controls.Add(field, 0, slot);
                        addressFields.Add(field);
                    }
                    streamAddresses.Visible = fieldCount > 0;
                }
                finally
                {
                    streamAddresses.ResumeLayout();
                }
            }
            for (int index = 0; index < fieldCount; index++)
                SetStreamAddress(index, index < addresses.Count ? addresses[index] : "");
        }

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
            isUpdating = true;

            try
            {
                int selectedIndex = GetLayoutComboBoxIndex(layoutName);
                if (selectedIndex >= 0)
                    cmbLayout.SelectedIndex = selectedIndex;
                else if (cmbLayout.Items.Count > 0 && cmbLayout.SelectedIndex < 0)
                    cmbLayout.SelectedIndex = 0;
            }
            finally
            {
                isUpdating = false;
            }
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
                toolTip?.Dispose();

            base.Dispose(disposing);
        }

        private FlowLayoutPanel CreatePresetActionsPanel()
        {
            var panel = UIStyles.FlowLayoutPanels.CreateTransparent();
            panel.AutoSize = false;
            panel.MinimumSize = Size.Empty;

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

        private void CmbLayout_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (isUpdating || !cmbLayout.Enabled || !(cmbLayout.SelectedItem is StreamLayoutOption selectedLayout))
                return;

            LayoutSelected?.Invoke(selectedLayout);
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

        private int GetLayoutComboBoxIndex(string layoutName)
        {
            if (string.IsNullOrWhiteSpace(layoutName))
                return -1;

            for (int i = 0; i < cmbLayout.Items.Count; i++)
            {
                if (cmbLayout.Items[i] is StreamLayoutOption item &&
                    string.Equals(item.DisplayName, layoutName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return -1;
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

            public override string ToString() => Text;
        }
    }
}
