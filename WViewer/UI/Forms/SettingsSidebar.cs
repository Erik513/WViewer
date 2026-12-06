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
            table.Dock = DockStyle.Fill;
            table.LabelWidth = 110;
            // Language and theme are the top chapter.
            table.AddSection(Loc.F("Appearance"));
            table.AddRow(Loc.F("Language"), UIStyles.ComboBoxes.CreateLanguageStandard());
            var themeButton = UIStyles.Buttons.CreateThemeToggleStandard(new Size(ControlHeight, ControlHeight));
            themeButton.Anchor = AnchorStyles.Left;
            table.AddRow(Loc.F("Theme"), themeButton);
            table.AddSection(Loc.F(title));

            Controls.Add(table);
            Controls.Add(VersionBar);
        }

        /// <summary>The strip at the bottom: version of the program and, when there is one, the update button.</summary>
        internal VersionPanel VersionBar { get; }

        internal PropertyTable Table => table;

        /// <summary>A section header; the English text is the key.</summary>
        internal void AddSection(string english) => table.AddSection(Loc.F(english));

        /// <summary>A row "label: editor"; the English text of the label is the key.</summary>
        internal PropertyRow AddField(string english, Control field, int height = 0)
        {
            return height > 0
                ? table.AddRow(Loc.F(english), height, field)
                : table.AddRow(Loc.F(english), field);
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
