using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using WViewer.UI.Controls;

namespace WViewer.UI.Forms
{
    /// <summary>
    /// Lets one cell of the grid fill the whole grid. The other cells are only hidden and their rows and columns
    /// shrunk to nothing: no control changes its parent, so no page is loaded again, and a hidden web view stops drawing.
    /// </summary>
    internal class FullscreenController
    {
        private List<RowStyle> rowStyles;
        private List<ColumnStyle> columnStyles;

        public bool IsActive { get; private set; }
        public StreamPanel Panel { get; private set; }
        public int OriginalRow { get; private set; }
        public int OriginalColumn { get; private set; }

        public void Toggle(TableLayoutPanel layoutPanel, StreamPanel panel)
        {
            if (panel == null || string.IsNullOrWhiteSpace(panel.StreamUrl))
                return;

            bool wasShown = Panel == panel;
            ExitIfActive(layoutPanel);
            if (!wasShown)
                Enter(layoutPanel, panel);
        }

        internal void Enter(TableLayoutPanel layoutPanel, StreamPanel panel)
        {
            var position = layoutPanel.GetPositionFromControl(panel);
            OriginalRow = position.Row;
            OriginalColumn = position.Column;
            rowStyles = layoutPanel.RowStyles.Cast<RowStyle>().Select(s => new RowStyle(s.SizeType, s.Height)).ToList();
            columnStyles = layoutPanel.ColumnStyles.Cast<ColumnStyle>().Select(s => new ColumnStyle(s.SizeType, s.Width)).ToList();
            Panel = panel;
            IsActive = true;

            layoutPanel.SuspendLayout();
            foreach (var cell in layoutPanel.Controls.OfType<StreamPanel>())
            {
                cell.CloseOverlay();
                if (cell != panel)
                    cell.SetCovered(true);
            }

            for (int row = 0; row < layoutPanel.RowStyles.Count; row++)
                SetSize(layoutPanel.RowStyles[row], row == OriginalRow);
            for (int column = 0; column < layoutPanel.ColumnStyles.Count; column++)
                SetSize(layoutPanel.ColumnStyles[column], column == OriginalColumn);
            layoutPanel.ResumeLayout(true);
        }

        public void ExitIfActive(TableLayoutPanel layoutPanel)
        {
            if (!IsActive)
                return;

            layoutPanel.SuspendLayout();
            for (int row = 0; row < rowStyles.Count && row < layoutPanel.RowStyles.Count; row++)
            {
                layoutPanel.RowStyles[row].SizeType = rowStyles[row].SizeType;
                layoutPanel.RowStyles[row].Height = rowStyles[row].Height;
            }

            for (int column = 0; column < columnStyles.Count && column < layoutPanel.ColumnStyles.Count; column++)
            {
                layoutPanel.ColumnStyles[column].SizeType = columnStyles[column].SizeType;
                layoutPanel.ColumnStyles[column].Width = columnStyles[column].Width;
            }

            foreach (var cell in layoutPanel.Controls.OfType<StreamPanel>())
            {
                cell.CloseOverlay();
                cell.SetCovered(false);
            }

            layoutPanel.ResumeLayout(true);
            Panel = null;
            IsActive = false;
        }

        private static void SetSize(TableLayoutStyle style, bool shown)
        {
            style.SizeType = shown ? SizeType.Percent : SizeType.Absolute;
            if (style is RowStyle row)
                row.Height = shown ? 100f : 0f;
            else
                ((ColumnStyle)style).Width = shown ? 100f : 0f;
        }
    }
}
