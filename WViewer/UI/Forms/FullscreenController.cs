using System;
using System.Collections.Generic;
using System.Windows.Forms;
using WViewer.Diagnostics;
using WViewer.UI.Controls;

namespace WViewer.UI.Forms
{
    /// <summary>
    /// Temporarily collapses a <see cref="TableLayoutPanel"/> grid down to a single cell to show
    /// one <see cref="StreamPanel"/> fullscreen, and restores the original grid on exit.
    /// </summary>
    internal class FullscreenController
    {
        private sealed class SavedLayout
        {
            public int RowCount { get; set; }
            public int ColumnCount { get; set; }
            public List<RowStyle> RowStyles { get; } = new List<RowStyle>();
            public List<ColumnStyle> ColumnStyles { get; } = new List<ColumnStyle>();
        }

        private SavedLayout savedLayout;

        public bool IsActive { get; private set; }
        public StreamPanel Panel { get; private set; }
        public int OriginalRow { get; private set; }
        public int OriginalColumn { get; private set; }

        public void Toggle(TableLayoutPanel layoutPanel, StreamPanel panel)
        {
            if (panel == null || string.IsNullOrWhiteSpace(panel.StreamUrl))
            {
                UiLog.WriteLine("Fullscreen not possible without a stream URL");
                return;
            }

            if (!IsActive)
                Enter(layoutPanel, panel);
            else if (Panel == panel)
                Exit(layoutPanel);
            else
            {
                Exit(layoutPanel);
                Enter(layoutPanel, panel);
            }
        }

        public void ExitIfActive(TableLayoutPanel layoutPanel)
        {
            if (IsActive)
                Exit(layoutPanel);
        }

        private void Enter(TableLayoutPanel layoutPanel, StreamPanel panel)
        {
            try
            {
                UiLog.WriteLine("Entering fullscreen for panel");

                SaveCurrentLayout(layoutPanel);

                Panel = panel;

                var position = layoutPanel.GetPositionFromControl(panel);
                OriginalRow = position.Row;
                OriginalColumn = position.Column;

                layoutPanel.Controls.Remove(panel);

                foreach (Control control in layoutPanel.Controls)
                {
                    control.Visible = false;
                }

                layoutPanel.SuspendLayout();
                layoutPanel.RowCount = 1;
                layoutPanel.ColumnCount = 1;
                layoutPanel.RowStyles.Clear();
                layoutPanel.ColumnStyles.Clear();
                layoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                layoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

                layoutPanel.Controls.Add(panel, 0, 0);
                panel.Dock = DockStyle.Fill;
                layoutPanel.ResumeLayout(true);

                if (panel.StreamOverlay != null)
                {
                    panel.StreamOverlay.Visible = true;
                    panel.StreamOverlay.BringToFront();
                    panel.StreamOverlay.UpdatePosition();
                }

                IsActive = true;
                UiLog.WriteLine("Entered fullscreen mode");
            }
            catch (Exception ex)
            {
                UiLog.WriteLine($"Error entering fullscreen: {ex.Message}");
                Exit(layoutPanel);
            }
        }

        private void Exit(TableLayoutPanel layoutPanel)
        {
            try
            {
                if (Panel == null)
                    return;

                UiLog.WriteLine("Exiting fullscreen");

                StreamPanel panel = Panel;
                layoutPanel.Controls.Remove(panel);
                RestoreSavedLayout(layoutPanel);

                layoutPanel.Controls.Add(panel, OriginalColumn, OriginalRow);
                panel.Dock = DockStyle.Fill;

                foreach (Control control in layoutPanel.Controls)
                {
                    control.Visible = true;
                }

                if (panel.StreamOverlay != null)
                {
                    panel.StreamOverlay.Visible = true;
                    panel.StreamOverlay.UpdatePosition();
                }

                Panel = null;
                IsActive = false;
                UiLog.WriteLine("Exited fullscreen mode");
            }
            catch (Exception ex)
            {
                UiLog.WriteLine($"Error exiting fullscreen: {ex.Message}");
            }
        }

        private void SaveCurrentLayout(TableLayoutPanel layoutPanel)
        {
            savedLayout = new SavedLayout
            {
                RowCount = layoutPanel.RowCount,
                ColumnCount = layoutPanel.ColumnCount
            };

            foreach (RowStyle style in layoutPanel.RowStyles)
                savedLayout.RowStyles.Add(new RowStyle(style.SizeType, style.Height));

            foreach (ColumnStyle style in layoutPanel.ColumnStyles)
                savedLayout.ColumnStyles.Add(new ColumnStyle(style.SizeType, style.Width));
        }

        private void RestoreSavedLayout(TableLayoutPanel layoutPanel)
        {
            if (savedLayout == null)
                return;

            layoutPanel.SuspendLayout();

            layoutPanel.RowCount = savedLayout.RowCount;
            layoutPanel.ColumnCount = savedLayout.ColumnCount;

            layoutPanel.RowStyles.Clear();
            foreach (var style in savedLayout.RowStyles)
                layoutPanel.RowStyles.Add(new RowStyle(style.SizeType, style.Height));

            layoutPanel.ColumnStyles.Clear();
            foreach (var style in savedLayout.ColumnStyles)
                layoutPanel.ColumnStyles.Add(new ColumnStyle(style.SizeType, style.Width));

            layoutPanel.ResumeLayout(true);
        }
    }
}
