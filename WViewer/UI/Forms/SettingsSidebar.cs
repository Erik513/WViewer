using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;

namespace WViewer.UI.Forms
{
    internal class SettingsSidebar : ErikwnkWFUI.Controls.Panel
    {
        internal const int ControlHeight = 32;
        internal const int SidebarWidth = 228;
        internal static readonly Image AppLogo = Properties.Resources.WViewer.ToBitmap();

        private readonly TableLayoutPanel rows;

        internal SettingsSidebar(string title)
        {
            Dock = DockStyle.Left;
            Width = SidebarWidth;
            Padding = new Padding(12);
            AutoScroll = true;
            BackColor = UIStyles.Colors.BackgroundMedium;

            rows = UIStyles.TableLayoutPanels.CreateTransparent(1, 0);
            rows.AutoSize = true;
            rows.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            rows.Dock = DockStyle.Top;
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var header = UIStyles.TableLayoutPanels.CreateTransparent(2, 1);
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ControlHeight));
            header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var heading = UIStyles.Labels.CreateStandard(title);
            heading.Dock = DockStyle.Fill;
            heading.ForeColor = UIStyles.Colors.TextPrimary;
            var close = UIStyles.Buttons.CreateStandard("\u00D7", "Close settings", new Size(ControlHeight, ControlHeight));
            close.AccessibleName = "Close settings";
            close.Click += (sender, args) => CloseRequested?.Invoke(this, EventArgs.Empty);
            close.Margin = Padding.Empty;
            header.Controls.Add(heading, 0, 0);
            header.Controls.Add(close, 1, 0);
            AddRow(header, 44);
            Controls.Add(rows);
        }

        internal event EventHandler CloseRequested;

        internal void AddField(string label, Control field)
        {
            var caption = UIStyles.Labels.CreateStandard(label);
            caption.ForeColor = UIStyles.Colors.TextSecondary;
            AddRow(caption, 21);
            AddRow(field);
        }

        internal void AddRow(Control control, int height = ControlHeight)
        {
            int index = rows.RowCount++;
            rows.RowStyles.Add(height > 0 ? new RowStyle(SizeType.Absolute, height) : new RowStyle(SizeType.AutoSize));
            control.Margin = Padding.Empty;
            control.Dock = DockStyle.Fill;
            rows.Controls.Add(control, 0, index);
        }
    }
}
