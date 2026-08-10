using System.Drawing;
using System.Windows.Forms;
using WViewer.UI.Controls;

namespace WViewer.UI.Forms
{
    /// <summary>
    /// Tracks which <see cref="StreamPanel"/> cell an external OS-level drag (from the browser,
    /// explorer, etc.) is currently hovering over inside a stream-layout <see cref="TableLayoutPanel"/>,
    /// previewing the drop target and collapsing the previous one as the pointer moves.
    /// </summary>
    internal class ExternalDragTracker
    {
        private StreamPanel currentTargetPanel;

        public bool IsActive { get; private set; }

        public void Activate()
        {
            IsActive = true;
        }

        public void SetTargetPanel(StreamPanel panel)
        {
            if (currentTargetPanel == panel)
            {
                if (panel?.StreamOverlay?.CurrentState != StreamOverlay.BarState.Settings)
                    panel?.PreviewExternalDrop();
                return;
            }

            CollapseTarget(currentTargetPanel);
            currentTargetPanel = panel;
            currentTargetPanel?.PreviewExternalDrop();
        }

        public void Reset()
        {
            CollapseTarget(currentTargetPanel);
            currentTargetPanel = null;
            IsActive = false;
        }

        public StreamPanel ResolveTarget(TableLayoutPanel layoutPanel, StreamPanel fallbackPanel, Point screenPos)
        {
            return FindPanelAt(layoutPanel, screenPos) ?? fallbackPanel ?? currentTargetPanel;
        }

        private static void CollapseTarget(StreamPanel panel)
        {
            if (panel == null)
                return;

            if (string.IsNullOrWhiteSpace(panel.StreamUrl))
                panel.PreviewExternalDrop();
            else
                panel.StreamOverlay?.SetState(StreamOverlay.BarState.Collapsed, false);
        }

        public static StreamPanel FindPanelAt(TableLayoutPanel layoutPanel, Point screenPos)
        {
            if (layoutPanel == null || layoutPanel.IsDisposed)
                return null;

            Point clientPos = layoutPanel.PointToClient(screenPos);
            if (!layoutPanel.ClientRectangle.Contains(clientPos))
                return null;

            return FindPanelAtClientPosition(layoutPanel, clientPos);
        }

        private static StreamPanel FindPanelAtClientPosition(TableLayoutPanel layoutPanel, Point clientPos)
        {
            if (layoutPanel.RowCount <= 0 || layoutPanel.ColumnCount <= 0)
                return null;

            int column = GetIndexAtOffset(clientPos.X, layoutPanel.GetColumnWidths());
            int row = GetIndexAtOffset(clientPos.Y, layoutPanel.GetRowHeights());

            if (row < 0 || column < 0)
                return null;

            return layoutPanel.GetControlFromPosition(column, row) as StreamPanel;
        }

        private static int GetIndexAtOffset(int offset, int[] sizes)
        {
            if (offset < 0 || sizes == null)
                return -1;

            int current = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                current += System.Math.Max(0, sizes[i]);
                if (offset < current)
                    return i;
            }

            return -1;
        }

        public static bool ContainsSupportedDropData(IDataObject data)
        {
            return data != null &&
                   (data.GetDataPresent(DataFormats.Text) ||
                    data.GetDataPresent("UniformResourceLocator") ||
                    data.GetDataPresent(DataFormats.FileDrop));
        }
    }
}
