using FolderSync;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WViewer
{
    public partial class LayoutForm : BorderlessResizableForm
    {
        private DraggableControl draggableControl;
        public LayoutForm()
        {
            InitializeComponent();
            this.CenterToScreen();
            draggableControl = new DraggableControl(lblTitle);

            btnMinimize.Click += (e, s) => this.WindowState = FormWindowState.Minimized;
            btnMaximize.Click += (s, e) => this.WindowState = this.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            btnClose.Click += (e, s) => this.Close();
            cbTopMost.CheckedChanged += (s, e) => this.TopMost = cbTopMost.Checked;
            this.TopMost = false;
            cbTopMost.Checked = false;

            ToolTip toolTip = new ToolTip();
            toolTip.SetToolTip(cbTopMost, "Keep window always on top");
            toolTip.AutoPopDelay = 5000;
            toolTip.InitialDelay = 500;
            toolTip.ReshowDelay = 100;
            toolTip.ShowAlways = true;

            this.Size = new Size(800, 600);
            this.MinimumSize = new Size(320, 180);
            this.BackColor = Color.Black;
        }
        public LayoutForm(int rows, int cols, List<string> urls) : this()
        {
            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = rows,
                ColumnCount = cols,
                Margin = new Padding(2)
            };
            for (int r = 0; r < rows; r++)
                table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            int urlIndex = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var cellPanel = new Panel
                    {
                        Dock = DockStyle.Fill,
                        Margin = new Padding(2),
                        BackColor = Color.Black
                    };

                    // Prüfen, ob noch eine URL vorhanden ist und nicht leer
                    if (urlIndex < urls.Count && !string.IsNullOrWhiteSpace(urls[urlIndex]))
                    {
                        try
                        {
                            var streamCtrl = new StreamControl(urls[urlIndex]);
                            streamCtrl.Dock = DockStyle.Fill;
                            cellPanel.Controls.Add(streamCtrl);
                        }
                        catch
                        {
                            // Fehlerhafte URL -> Zelle bleibt leer
                        }

                        urlIndex++;
                    }

                    table.Controls.Add(cellPanel, c, r);
                }
            }
            this.Controls.Add(table);
            table.BringToFront();
        }
    }
}
