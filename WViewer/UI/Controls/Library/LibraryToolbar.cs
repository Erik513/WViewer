using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Models;
using ComboBox = System.Windows.Forms.ComboBox;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>The row above the list of a library page: search, sorting and the button that adds an entry.</summary>
    internal sealed class LibraryToolbar
    {
        private readonly ComboBox sortBox;
        private bool isSelecting;

        internal LibraryToolbar(string searchEnglish, string sortEnglish, string addText, Action add,
            Action searchChanged, Action<PresetSortMode> sortChosen)
        {
            Search = LibraryControls.CreateField("", searchEnglish);
            Search.TextChanged += (sender, args) => searchChanged();

            sortBox = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            sortBox.Items.AddRange(new object[] { Loc.S("Own order"), Loc.S("Name (A–Z)"), Loc.S("Last used") });
            sortBox.AccessibleName = Loc.S(sortEnglish);
            sortBox.SelectionChangeCommitted += (sender, args) =>
            {
                if (!isSelecting)
                    sortChosen((PresetSortMode)sortBox.SelectedIndex);
            };

            Row = LibraryControls.CreateRow(new Control[] { Search, sortBox }, new[] { 100f, 0f },
                LibraryControls.TextButton("+  " + addText, add, primary: true));
            Row.ColumnStyles[1] = new ColumnStyle(SizeType.Absolute, 170);
            // The box reports less height than it takes; a row sized by that cuts it off.
            Row.MinimumSize = new Size(0, LibraryControls.ButtonSize);
            Row.Margin = new Padding(0, 0, 0, 16);
        }

        internal TableLayoutPanel Row { get; }

        internal TextBox Search { get; }

        /// <summary>Shows the mode without telling anyone about it.</summary>
        internal void Select(PresetSortMode mode)
        {
            isSelecting = true;
            sortBox.SelectedIndex = (int)mode;
            isSelecting = false;
        }
    }
}
