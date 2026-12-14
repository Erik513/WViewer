using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Controls;
using WViewer.Localization;
using Control = System.Windows.Forms.Control;

namespace WViewer.UI.Forms
{
    /// <summary>
    /// The side panel of a window, opened and closed by its settings button: a <see cref="PropertyTable"/> of the library for the
    /// settings (labels follow the language by themselves) and a <see cref="VersionPanel"/> at the bottom.
    /// </summary>
    internal class SettingsSidebar : ErikwnkWFUI.Controls.Panel
    {
        internal const int ControlHeight = 32;
        internal const int SidebarWidth = 340;
        private const int HeaderPadding = 6;
        internal static readonly Image AppLogo = Properties.Resources.WViewer.ToBitmap();

        private readonly PropertyTable table;

        internal SettingsSidebar(string title)
        {
            Dock = DockStyle.Left;
            Width = SidebarWidth;
            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundMedium);

            VersionBar = UIStyles.VersionPanels.CreateElevated();
            VersionBar.Dock = DockStyle.Bottom;

            table = UIStyles.PropertyTables.CreatePrimary();
            table.LabelWidth = 110;
            // Language and theme are the top chapter.
            table.AddSection(Loc.F("Appearance"));
            table.AddRow(Loc.F("Language"), UIStyles.ComboBoxes.CreateLanguageStandard());
            var themeButton = UIStyles.Buttons.CreateThemeToggleStandard(new Size(ControlHeight, ControlHeight));
            themeButton.Anchor = AnchorStyles.Left;
            table.AddRow(Loc.F("Theme"), themeButton);
            if (title != null)
                table.AddSection(Loc.F(title));

            // The table grows with its rows; the panel around it scrolls when the window is too low for them.
            var scroll = new ErikwnkWFUI.Controls.Panel { Dock = DockStyle.Fill, AutoScroll = true };
            UIStyles.Colors.Follow(scroll, () => scroll.BackColor = UIStyles.Colors.BackgroundMedium);
            table.Dock = DockStyle.Top;
            scroll.Controls.Add(table);
            // Scrolling copies the pixels that were visible; the edges which the text fields of the library paint in a
            // window of their own stay dark for rows that come into view. Repaint all after every move.
            table.LocationChanged += (sender, args) => scroll.Invalidate(true);

            var close = UIStyles.Buttons.CreateSymbol(
                UIStyles.Buttons.Presets.Settings.WithColors(null).WithSymbol(UIStyles.Symbols.Close), Loc.S("Close settings"), new Size(ControlHeight, ControlHeight));
            Loc.BindButtonToolTip(close, "Close settings");
            UIStyles.Localize(close, b => b.AccessibleName = Loc.S("Close settings"));
            close.Click += (sender, args) => CloseRequested?.Invoke(this, EventArgs.Empty);

            var header = new ErikwnkWFUI.Controls.Panel { Dock = DockStyle.Top, Height = ControlHeight + 2 * HeaderPadding };
            UIStyles.Colors.Follow(header, () => header.BackColor = UIStyles.Colors.BackgroundMedium);
            header.Controls.Add(close);
            // Placed from the real width of the strip, which it only has once it is docked.
            header.Resize += (sender, args) => close.Location = new Point(header.ClientSize.Width - close.Width - HeaderPadding, HeaderPadding);

            Controls.Add(scroll);
            Controls.Add(VersionBar);
            Controls.Add(header);
        }

        internal event EventHandler CloseRequested;

        /// <summary>The strip at the bottom: version of the program and, when there is one, the update button.</summary>
        internal VersionPanel VersionBar { get; }

        internal PropertyTable Table => table;

        /// <summary>A section header; the English text is the key.</summary>
        internal void AddSection(string english) => table.AddSection(Loc.F(english));

        /// <summary>A row "label: editor"; the English text of the label is the key.</summary>
        internal PropertyRow AddField(string english, Control field, int height = 0, bool fill = false)
        {
            var row = height > 0
                ? table.AddRow(Loc.F(english), height, field)
                : table.AddRow(Loc.F(english), field);
            // The table keeps a button at its own width; asked for after the row exists, it takes the width of the cell.
            if (fill)
                field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            return row;
        }

        private ErikwnkWFUI.Forms.InfoPopupForm infoPopup;

        /// <summary>A row with a switch and, at its right, an "i" whose popup explains the setting; English texts are the keys.</summary>
        internal PropertyRow AddToggleField(string english, Control toggle, string infoEnglish)
        {
            var icon = new WViewer.UI.Controls.InfoIcon();
            UIStyles.Localize(icon, i => i.AccessibleName = Loc.S("Information"));
            // The explanations are long: the popup stays as long as the mouse rests on the symbol.
            infoPopup = infoPopup ?? UIStyles.InfoPopups.CreateStandard(transparency: ErikwnkWFUI.Forms.PopupTransparency.Low, delay: ErikwnkWFUI.Forms.PopupDelay.Instant, stayWhileHovered: true);
            infoPopup.AttachTo(icon, () => new[] { new ErikwnkWFUI.Forms.InfoPopupSection(Loc.S(english), Loc.S(infoEnglish)) });
            return table.AddRow(Loc.F(english), PropertyColumn.Auto(toggle), PropertyColumn.Absolute(icon, 44));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                infoPopup?.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>A row with a control and the label <paramref name="english"/>.</summary>
        internal PropertyRow AddRow(Control control, string english = "", int height = 0)
        {
            Func<string> label = english.Length == 0 ? (Func<string>)(() => "") : Loc.F(english);
            return height > 0
                ? table.AddRow(label, height, control)
                : table.AddRow(label, control);
        }
    }
}
