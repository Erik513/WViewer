using System;
using System.Linq;
using System.Windows.Forms;
using WViewer.UI.Controls;

namespace WViewer.UI.Forms
{
    // The gap between the views: a thin one (the default) or none. It belongs to a preset, like the other switches of a window.
    public partial class MainForm
    {
        private bool viewGaps = true;

        // Half of the gap: a view keeps it on each side, and the area around all views has it too, so the gap is the same between
        // two views and between a view and the window edge.
        private int HalfGap => viewGaps ? ViewGap / 2 : 0;

        private void SetViewGaps(bool gaps)
        {
            ApplyViewGaps(gaps);
            // With a preset it belongs to that preset, else it is the setting of all other windows.
            if (isPresetLoaded)
                RememberWindow();
            else
                viewSettings.SaveViewGaps(gaps);
        }

        private void ApplyViewGaps(bool gaps)
        {
            viewGaps = gaps;
            if (streamLayoutPanel == null || workspaceContent == null)
                return;

            foreach (var cell in streamLayoutPanel.Controls.OfType<StreamPanel>())
                cell.Margin = new Padding(HalfGap);

            UpdateStreamLayoutPosition();
            streamLayoutPanel.PerformLayout();
            UpdateMinimumSize();
        }
    }
}
