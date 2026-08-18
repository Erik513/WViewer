using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CustomWFUI;
using CustomWFUI.Controls;
using WViewer.Logic.Models;

namespace WViewer.UI.Forms
{
    internal sealed class WViewerSettingsForm : CustomWFUI.Forms.StyledForm
    {
        internal const string NonePresetText = "None";
        internal const string CreatePresetText = "New preset...";

        private readonly IReadOnlyList<StreamLayoutOption> supportedLayouts;
        private readonly StyledPropertyTable propertyTable;
        private readonly ComboBox cmbPreset;
        private readonly ComboBox cmbLayout;
        private readonly ToggleSwitch cbTopMost;
        private readonly Button btnCreatePreset;
        private readonly Button btnRenamePreset;
        private readonly Button btnDeletePreset;
        private readonly ToolTip toolTip;

        private bool isUpdating;
        private bool openPresetDropDownWhenShown;

        private const string AddIcon = "\uE710";
        private const string EditIcon = "\uE70F";
        private const string DeleteIcon = "\uE74D";
        private const string IconFontName = "Segoe MDL2 Assets";
        private const int WM_SYSCOMMAND = 0x0112;
        private const int SC_MOVE = 0xF010;

        public event EventHandler NonePresetSelected;
        public event EventHandler CreatePresetRequested;
        public event Action<string> PresetSelected;
        public event Action<string> RenamePresetRequested;
        public event Action<string> DeletePresetRequested;
        public event Action<StreamLayoutOption> LayoutSelected;
        public event Action<bool> TopMostChanged;

        public WViewerSettingsForm(IEnumerable<StreamLayoutOption> supportedLayouts)
            : base(CreateFormOptions())
        {
            this.supportedLayouts = (supportedLayouts ?? Enumerable.Empty<StreamLayoutOption>()).ToList();

            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            ClientSize = new Size(520, 340);
            MinimumSize = new Size(520, 340);
            MaximumSize = new Size(520, 340);
            TitleBar?.DisposeDragHandle();

            ContentPanel.BackColor = UIStyles.Colors.BackgroundDark;
            ContentPanel.Padding = new Padding(14);

            propertyTable = UIStyles.PropertyTables.Create();
            propertyTable.Dock = DockStyle.Fill;

            cmbPreset = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            cmbPreset.Width = 260;
            cmbPreset.SelectedIndexChanged += CmbPreset_SelectedIndexChanged;

            cmbLayout = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            cmbLayout.Size = new Size(108, 34);
            cmbLayout.DrawMode = DrawMode.OwnerDrawFixed;
            cmbLayout.ItemHeight = 40;
            cmbLayout.DropDownHeight = 280;
            cmbLayout.DropDownWidth = 116;
            cmbLayout.DrawItem += CmbLayout_DrawItem;
            cmbLayout.SelectedIndexChanged += CmbLayout_SelectedIndexChanged;

            foreach (var layout in this.supportedLayouts)
                cmbLayout.Items.Add(layout);

            cbTopMost = UIStyles.ToggleSwitches.CreateSmall(
                false,
                "Window stays above other windows",
                "Window can be covered by other windows");
            cbTopMost.Size = new Size(44, 24);
            cbTopMost.CheckedChanged += CbTopMost_CheckedChanged;

            btnCreatePreset = UIStyles.Buttons.CreatePrimary(AddIcon, "Create new preset", new Size(34, 30));
            StyleActionIconButton(btnCreatePreset);
            btnCreatePreset.Click += (s, e) => CreatePresetRequested?.Invoke(this, EventArgs.Empty);

            btnRenamePreset = UIStyles.Buttons.CreateStandard(EditIcon, "Rename selected preset", new Size(34, 30));
            StyleActionIconButton(btnRenamePreset);
            btnRenamePreset.Click += (s, e) => RenameSelectedPreset();

            btnDeletePreset = UIStyles.Buttons.CreateDanger(DeleteIcon, "Delete selected preset", new Size(34, 30));
            StyleActionIconButton(btnDeletePreset);
            btnDeletePreset.Click += (s, e) => DeleteSelectedPreset();

            toolTip = UIStyles.ToolTips.CreateToolTip();
            toolTip.SetToolTip(cmbPreset, "Choose None to return to the start page");
            toolTip.SetToolTip(cmbLayout, "Select the stream grid layout");
            toolTip.SetToolTip(cbTopMost, "Keep this window above other windows");
            toolTip.SetToolTip(btnCreatePreset, "Create a new preset");
            toolTip.SetToolTip(btnRenamePreset, "Rename the selected preset");
            toolTip.SetToolTip(btnDeletePreset, "Delete the selected preset");

            BuildPropertyTable();
            ContentPanel.Controls.Add(propertyTable);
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
                SetPresetDependentControlsEnabled(presetLoaded);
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

        public void OpenPresetDropDown()
        {
            if (IsDisposed)
                return;

            if (!Visible || !IsHandleCreated || !cmbPreset.IsHandleCreated)
            {
                openPresetDropDownWhenShown = true;
                return;
            }

            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed && cmbPreset.IsHandleCreated)
                        cmbPreset.DroppedDown = true;
                }));
            }
            catch (InvalidOperationException)
            {
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            base.OnFormClosing(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Hide();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            TitleBar?.DisposeDragHandle();

            if (openPresetDropDownWhenShown)
            {
                openPresetDropDownWhenShown = false;
                OpenPresetDropDown();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SYSCOMMAND && ((m.WParam.ToInt32() & 0xFFF0) == SC_MOVE))
                return;

            base.WndProc(ref m);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                toolTip?.Dispose();

            base.Dispose(disposing);
        }

        private static CustomWFUI.Forms.StyledFormOptions CreateFormOptions()
        {
            return new CustomWFUI.Forms.StyledFormOptions
            {
                Type = CustomWFUI.Forms.StyledFormType.Dialog,
                Borderless = true,
                BorderSize = 2,
                Resizable = false,
                Title = "Workspace settings",
                TitleTextAlign = ContentAlignment.MiddleCenter,
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true,
                AllowWindowSnapAndMaximize = false,
                TitleBarBackColor = UIStyles.Colors.BackgroundDark
            };
        }

        private static void StyleActionIconButton(Button button)
        {
            button.Font = new Font(IconFontName, 10f, FontStyle.Regular);
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.Padding = new Padding(0);
            button.Margin = new Padding(0);
        }

        private void BuildPropertyTable()
        {
            propertyTable.ClearRows();
            propertyTable.AddSection("Window");
            propertyTable.AddRow("Always on top", new Control[] { cbTopMost });
            propertyTable.AddSection("Preset");
            propertyTable.AddRow("Preset", new Control[] { cmbPreset });
            propertyTable.AddRow("Actions", new Control[] { CreatePresetActionsPanel() });
            propertyTable.AddSection("Layout");
            propertyTable.AddRow("Grid", new Control[] { cmbLayout });
        }

        private FlowLayoutPanel CreatePresetActionsPanel()
        {
            var panel = new FlowLayoutPanel
            {
                AutoSize = false,
                Size = new Size(360, 34),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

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
            SetPresetDependentControlsEnabled(!selectedItem.IsNone);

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

        private void SetPresetDependentControlsEnabled(bool enabled)
        {
            cmbLayout.Enabled = enabled;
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

        private void CmbLayout_DrawItem(object sender, DrawItemEventArgs e)
        {
            // Kein e.DrawBackground() hier: UIStyles.ComboBoxes.CreateStandard() hat schon
            // einen eigenen DrawItem-Handler registriert, der den Hintergrund akzentfarben
            // füllt (läuft vor diesem hier). e.DrawBackground() würde das mit Systemfarben
            // (SystemColors.Window/Highlight) übermalen.

            if (e.Index < 0 || e.Index >= cmbLayout.Items.Count)
                return;

            if (!(cmbLayout.Items[e.Index] is StreamLayoutOption layout))
                return;

            bool isDisplayArea = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool isSelected = !isDisplayArea && (e.State & DrawItemState.Selected) != 0;

            Rectangle bounds = e.Bounds;
            Rectangle gridBounds = new Rectangle(bounds.Left + 12, bounds.Top + 5, bounds.Width - 24, bounds.Height - 10);
            DrawLayoutIcon(e.Graphics, gridBounds, layout.Rows, layout.Columns, isSelected);
            e.DrawFocusRectangle();
        }

        private static void DrawLayoutIcon(Graphics graphics, Rectangle bounds, int rows, int columns, bool selected)
        {
            if (rows <= 0 || columns <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
                return;

            int cellGap = 2;
            int maxCellWidth = Math.Max(2, (bounds.Width - ((columns - 1) * cellGap)) / columns);
            int maxCellHeight = Math.Max(2, (bounds.Height - ((rows - 1) * cellGap)) / rows);
            int cellSize = Math.Max(2, Math.Min(maxCellWidth, maxCellHeight));
            int gridWidth = (columns * cellSize) + ((columns - 1) * cellGap);
            int gridHeight = (rows * cellSize) + ((rows - 1) * cellGap);
            int startX = bounds.Left + Math.Max(0, (bounds.Width - gridWidth) / 2);
            int startY = bounds.Top + Math.Max(0, (bounds.Height - gridHeight) / 2);

            Color fillColor = selected ? UIStyles.Colors.AccentForeColor : Color.FromArgb(170, 210, 210, 210);
            Color borderColor = selected ? Color.FromArgb(70, 70, 70) : Color.FromArgb(95, 95, 95);

            using (var fill = new SolidBrush(fillColor))
            using (var border = new Pen(borderColor, 1))
            {
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        var cell = new Rectangle(
                            startX + (c * (cellSize + cellGap)),
                            startY + (r * (cellSize + cellGap)),
                            cellSize,
                            cellSize);

                        graphics.FillRectangle(fill, cell);
                        graphics.DrawRectangle(border, cell);
                    }
                }
            }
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
