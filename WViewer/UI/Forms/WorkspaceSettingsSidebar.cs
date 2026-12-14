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
        private readonly IReadOnlyList<StreamLayoutOption> supportedLayouts;
        private readonly LayoutPicker layoutPicker;
        private readonly ComboBox cmbFullscreen;
        private readonly ErikwnkWFUI.Controls.ToggleSwitch cbHideTitleBar;
        private readonly ErikwnkWFUI.Controls.ToggleSwitch cbCoverTaskbar;
        private readonly ToggleSwitch cbTopMost;
        private readonly ToggleSwitch cbGaps;
        private readonly ToggleSwitch cbPlayer;
        private readonly ToggleSwitch cbAds;
        private readonly ToolTip toolTip;
        private bool isUpdating;
        public event Action<StreamLayoutOption> LayoutSelected;
        public event Action<bool> TopMostChanged;
        internal event Action<LibraryPage> EditRequested;
        internal event Action<FullscreenTarget> FullscreenTargetChanged;
        internal event Action<bool> HideTitleBarChanged;
        internal event Action<bool> CoverTaskbarChanged;
        internal event Action<bool> ViewGapsChanged;
        internal event Action<bool> PlayerFullscreenChanged;
        internal event Action<bool> AdBlockerChanged;
        internal event Action AddOnsRequested;

        /// <summary>Off while the ad blocker is being loaded.</summary>
        internal void SetAdBlockerBusy(bool busy) => cbAds.Enabled = !busy;

        internal void SetAdBlocker(bool block)
        {
            bool wasUpdating = isUpdating;
            isUpdating = true;
            cbAds.Checked = block;
            isUpdating = wasUpdating;
        }

        internal void SetPlayerFullscreen(bool show)
        {
            bool wasUpdating = isUpdating;
            isUpdating = true;
            cbPlayer.Checked = show;
            isUpdating = wasUpdating;
        }

        internal void SetCoverTaskbar(bool covers)
        {
            bool wasUpdating = isUpdating;
            isUpdating = true;
            cbCoverTaskbar.Checked = covers;
            isUpdating = wasUpdating;
        }

        internal void SetViewGaps(bool gaps)
        {
            bool wasUpdating = isUpdating;
            isUpdating = true;
            cbGaps.Checked = gaps;
            isUpdating = wasUpdating;
        }

        internal void SetHideTitleBar(bool hide)
        {
            bool wasUpdating = isUpdating;
            isUpdating = true;
            cbHideTitleBar.Checked = hide;
            isUpdating = wasUpdating;
        }

        internal void SetFullscreenTarget(FullscreenTarget target)
        {
            bool wasUpdating = isUpdating;
            isUpdating = true;
            cmbFullscreen.SelectedItem = cmbFullscreen.Items.OfType<FullscreenItem>().First(item => item.Target == target);
            isUpdating = wasUpdating;
        }

        public WorkspaceSettingsSidebar(IEnumerable<StreamLayoutOption> supportedLayouts)
            : base(null)
        {
            this.supportedLayouts = (supportedLayouts ?? Enumerable.Empty<StreamLayoutOption>()).ToList();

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

            toolTip = UIStyles.ToolTips.CreateToolTip();
            Loc.BindToolTip(toolTip, cbTopMost, "Keep this window above other windows");

            AddSection("Views");
            AddField("Multiview layout", layoutPicker, layoutPicker.Height + 8);
            cbGaps = UIStyles.ToggleSwitches.CreateStandard(
                true,
                Loc.S("The views are set apart by a thin gap"),
                Loc.S("The views touch each other and the window edge"));
            UIStyles.Localize(cbGaps, t =>
            {
                t.ToolTipTextChecked = Loc.S("The views are set apart by a thin gap");
                t.ToolTipTextUnchecked = Loc.S("The views touch each other and the window edge");
                t.AccessibleName = Loc.S("View gaps");
            });
            cbGaps.Size = new Size(44, 24);
            cbGaps.Anchor = AnchorStyles.Left;
            cbGaps.CheckedChanged += (sender, args) =>
            {
                if (!isUpdating)
                    ViewGapsChanged?.Invoke(cbGaps.Checked);
            };
            AddToggleField("View gaps", cbGaps, "A thin gap of 2 pixels separates the views from each other and from the window edge. Without it the views fill the whole window. With a preset the setting is kept with that preset; without one it applies to all windows.");
            CreateAddressRows();
            AddField("Current views", CreateSaveButton(), fill: true);
            AddField("Presets", CreateEditButton(LibraryPage.Presets, "Edit presets"), fill: true);
            AddField("Quick links", CreateEditButton(LibraryPage.QuickLinks, "Edit quick links"), fill: true);

            AddSection("Window");
            cbTopMost.Anchor = AnchorStyles.Left;
            UIStyles.Localize(cbTopMost, t => t.AccessibleName = Loc.S("Always on top"));
            AddToggleField("Always on top", cbTopMost, "Keeps the window above all other windows, also while you work in another program. With a preset the setting is kept with that preset; without one it applies to all windows.");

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

            cbHideTitleBar = UIStyles.ToggleSwitches.CreateStandard(
                false,
                Loc.S("The title bar appears at the top edge of the window"),
                Loc.S("The title bar is always visible"));
            UIStyles.Localize(cbHideTitleBar, t =>
            {
                t.ToolTipTextChecked = Loc.S("The title bar appears at the top edge of the window");
                t.ToolTipTextUnchecked = Loc.S("The title bar is always visible");
                t.AccessibleName = Loc.S("Hide title bar");
            });
            cbHideTitleBar.Size = new Size(44, 24);
            cbHideTitleBar.Anchor = AnchorStyles.Left;
            cbHideTitleBar.CheckedChanged += (sender, args) =>
            {
                if (!isUpdating)
                    HideTitleBarChanged?.Invoke(cbHideTitleBar.Checked);
            };
            AddToggleField("Hide title bar", cbHideTitleBar, "The title bar hides itself and comes back when the mouse rests at the top edge of the window, so the views get more room. With a preset the setting is kept with that preset; without one it applies to all windows.");

            cbCoverTaskbar = UIStyles.ToggleSwitches.CreateStandard(
                false,
                Loc.S("The maximized window covers the taskbar"),
                Loc.S("The maximized window ends at the taskbar"));
            UIStyles.Localize(cbCoverTaskbar, t =>
            {
                t.ToolTipTextChecked = Loc.S("The maximized window covers the taskbar");
                t.ToolTipTextUnchecked = Loc.S("The maximized window ends at the taskbar");
                t.AccessibleName = Loc.S("Cover taskbar");
            });
            cbCoverTaskbar.Size = new Size(44, 24);
            cbCoverTaskbar.Anchor = AnchorStyles.Left;
            cbCoverTaskbar.CheckedChanged += (sender, args) =>
            {
                if (!isUpdating)
                    CoverTaskbarChanged?.Invoke(cbCoverTaskbar.Checked);
            };
            AddToggleField("Cover taskbar", cbCoverTaskbar, "A maximized window also covers the taskbar of Windows instead of ending above it. With a preset the setting is kept with that preset; without one it applies to all windows.");

            AddSection("Extras");
            cbPlayer = UIStyles.ToggleSwitches.CreateStandard(
                false,
                Loc.S("Players of streams and videos fill their view (Esc leads back to the page)"),
                Loc.S("Pages are shown as they are"));
            UIStyles.Localize(cbPlayer, t =>
            {
                t.ToolTipTextChecked = Loc.S("Players of streams and videos fill their view (Esc leads back to the page)");
                t.ToolTipTextUnchecked = Loc.S("Pages are shown as they are");
                t.AccessibleName = Loc.S("Player fullscreen");
            });
            cbPlayer.Size = new Size(44, 24);
            cbPlayer.Anchor = AnchorStyles.Left;
            cbPlayer.CheckedChanged += (sender, args) =>
            {
                if (!isUpdating)
                    PlayerFullscreenChanged?.Invoke(cbPlayer.Checked);
            };
            AddToggleField("Player fullscreen", cbPlayer, "On pages of YouTube, Twitch and Kick the player fills its view. Esc or the button of the player leads back to the page. With a preset the setting is kept with that preset; without one it applies to all windows.");

            cbAds = UIStyles.ToggleSwitches.CreateStandard(
                false,
                Loc.S("Ads and their popups are blocked (uBlock Origin Lite)"),
                Loc.S("Ads are not blocked"));
            UIStyles.Localize(cbAds, t =>
            {
                t.ToolTipTextChecked = Loc.S("Ads and their popups are blocked (uBlock Origin Lite)");
                t.ToolTipTextUnchecked = Loc.S("Ads are not blocked");
                t.AccessibleName = Loc.S("Block ads");
            });
            cbAds.Size = new Size(44, 24);
            cbAds.Anchor = AnchorStyles.Left;
            cbAds.CheckedChanged += (sender, args) =>
            {
                if (!isUpdating)
                    AdBlockerChanged?.Invoke(cbAds.Checked);
            };
            AddToggleField("Block ads", cbAds, "Blocks ads and their popups with the free add-on uBlock Origin Lite. It is downloaded once and kept up to date. Ads that are part of the video stream itself stay. The setting applies to all windows.");

            var addOns = UIStyles.Buttons.CreateStandard(Loc.S("Open"));
            addOns.Size = new Size(140, ControlHeight);
            addOns.Anchor = AnchorStyles.Left;
            UIStyles.Localize(addOns, b =>
            {
                b.Text = Loc.S("Open");
                b.AccessibleName = Loc.S("Browser add-ons");
            });
            addOns.Click += (sender, args) => AddOnsRequested?.Invoke();
            AddField("Browser add-ons", addOns, fill: true);
            UIStyles.LanguageChanged += OnLanguageChanged;
        }

        /// <summary>No setting can be changed while a page covers the views.</summary>
        internal void SetEditable(bool editable) => Table.Enabled = editable;

        internal event EventHandler SaveRequested;
        internal event Action<int, string> AddressSubmitted;

        private readonly List<System.Windows.Forms.TextBox> addressFields = new List<System.Windows.Forms.TextBox>();
        private readonly List<ErikwnkWFUI.Controls.PropertyRow> addressRows = new List<ErikwnkWFUI.Controls.PropertyRow>();

        // The field with the logo of its platform in front, once there is one.
        private static Control WithLogo(System.Windows.Forms.TextBox field)
        {
            var line = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Height = ControlHeight, BackColor = Color.Transparent, Margin = Padding.Empty };
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            var logo = new SiteLogo(field) { Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 6, 0) };
            field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            field.Margin = Padding.Empty;
            line.Controls.Add(logo, 0, 0);
            line.Controls.Add(field, 1, 0);
            return line;
        }

        private int shownRows;

        private void CreateAddressRows()
        {
            int count = supportedLayouts.Max(layout => layout.CellCount);
            for (int index = 0; index < count; index++)
            {
                int slot = index;
                var field = UIStyles.TextBoxes.CreateStandard("", Loc.S("Website {0}", slot + 1));
                UIStyles.Localize(field, f =>
                {
                    ((ErikwnkWFUI.Controls.TextField)f).Placeholder = Loc.S("Website {0}", slot + 1);
                    f.AccessibleName = Loc.S("Website {0}", slot + 1);
                });
                LinkDrag.EnableSource(field, selectOnClick: true);
                // A link dragged from another view's field swaps the two views.
                LinkDrag.EnableTarget(field, text => AddressSubmitted?.Invoke(slot, text), other =>
                {
                    int otherSlot = addressFields.IndexOf(other);
                    string mine = field.Text, theirs = other.Text;
                    AddressSubmitted?.Invoke(slot, theirs);
                    if (otherSlot >= 0)
                        AddressSubmitted?.Invoke(otherSlot, mine);
                });
                field.KeyDown += (sender, args) =>
                {
                    if (args.KeyCode != Keys.Enter)
                        return;

                    args.SuppressKeyPress = true;
                    AddressSubmitted?.Invoke(slot, field.Text);
                };

                AddressHighlight.Apply(field);
                var row = Table.AddRow(() => Loc.S("Website {0}", slot + 1), WithLogo(field));
                row.Visible = false;
                addressFields.Add(field);
                addressRows.Add(row);
            }
        }

        /// <summary>One field per view; the one that is typed in is left alone.</summary>
        internal void SetAddresses(IReadOnlyList<string> addresses)
        {
            // Only another number of views moves the rows.
            if (addresses.Count != shownRows)
            {
                shownRows = addresses.Count;
                QuietChange.Run(Table, () =>
                {
                    for (int index = 0; index < addressRows.Count; index++)
                        addressRows[index].Visible = index < addresses.Count;
                });
            }

            for (int index = 0; index < addressRows.Count; index++)
            {
                string address = index < addresses.Count ? addresses[index] ?? "" : "";
                if (!addressFields[index].ContainsFocus && addressFields[index].Text != address)
                    addressFields[index].Text = address;
            }
        }

        private Button saveButton;

        /// <summary>There is something to save: otherwise the button goes grey.</summary>
        internal void SetCanSave(bool canSave)
        {
            if (saveButton != null)
                saveButton.Enabled = canSave;
        }

        private Button CreateSaveButton()
        {
            var button = saveButton = UIStyles.Buttons.CreatePrimary(Loc.S("Save as preset"));
            button.Size = new Size(180, ControlHeight);
            UIStyles.Localize(button, b => b.Text = Loc.S("Save as preset"));
            button.Click += (sender, args) => SaveRequested?.Invoke(this, EventArgs.Empty);
            return button;
        }

        private Button CreateEditButton(LibraryPage page, string english)
        {
            var button = UIStyles.Buttons.CreateStandard(Loc.S("Open"));
            button.Size = new Size(140, ControlHeight);
            UIStyles.Localize(button, b =>
            {
                b.Text = Loc.S("Open");
                b.AccessibleName = Loc.S(english);
            });
            Loc.BindToolTip(toolTip, button, english);
            button.Click += (sender, args) => EditRequested?.Invoke(page);
            return button;
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            cmbFullscreen.Refresh();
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

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UIStyles.LanguageChanged -= OnLanguageChanged;
                toolTip?.Dispose();
            }

            base.Dispose(disposing);
        }

        private void CbTopMost_CheckedChanged(object sender, EventArgs e)
        {
            if (isUpdating)
                return;

            TopMostChanged?.Invoke(cbTopMost.Checked);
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
    }
}
