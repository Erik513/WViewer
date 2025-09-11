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
using static WViewer.MainForm;

namespace WViewer
{
    public partial class LayoutForm : BorderlessResizableForm
    {
        private DraggableControl draggableControl;
        private Timer hideTimer;
        private int inactivitySeconds = 3;
        private DateTime lastMoveTime = DateTime.Now;
        public LayoutForm()
        {
            InitializeComponent();
            this.CenterToScreen();
            draggableControl = new DraggableControl(lblTitle);
            pboxSettings.Click += PboxSettings_Click;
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

            this.Size = new Size(960, 540);
            this.MinimumSize = new Size(320, 180);
            this.BackColor = Color.Black;

            SetupAutoHideTopBar();
        }

        private void SetupAutoHideTopBar()
        {
            lastMoveTime = DateTime.Now;

            hideTimer = new Timer();
            hideTimer.Interval = 500; // check every 0,5 Sec.
            hideTimer.Tick += HideTimer_Tick;
            hideTimer.Start();
        }
        private void HideTimer_Tick(object sender, EventArgs e)
        {
            if (this.IsDisposed || !this.IsHandleCreated)
                return; // If Form doesnt exist, timer wont do anything

            var screenRect = this.RectangleToScreen(this.ClientRectangle);
            Point mousePos = Cursor.Position;

            if (screenRect.Contains(mousePos))
            {
                lblTitle.Visible = true;
                lastMoveTime = DateTime.Now;
            }
            else
            {
                if ((DateTime.Now - lastMoveTime).TotalSeconds >= inactivitySeconds)
                    lblTitle.Visible = false;
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            hideTimer?.Stop();
            hideTimer?.Dispose();
            base.OnFormClosing(e);
        }

        private void PboxSettings_Click(object sender, EventArgs e)
        {
            var mainForm = Application.OpenForms.OfType<MainForm>().First();

            // if minimized -> normalize
            if (mainForm.WindowState == FormWindowState.Minimized) mainForm.WindowState = FormWindowState.Normal;
            if (mainForm != null)
            {
                var screen = Screen.FromControl(mainForm).WorkingArea;

                // Form center to screen
                mainForm.Location = new Point(
                    screen.Left + (screen.Width - mainForm.Width) / 2,
                    screen.Top + (screen.Height - mainForm.Height) / 2
                );

                mainForm.BringToFront();
                mainForm.Activate();
            }
            else
            {
                MessageBox.Show("Form does not exist");
            }
        }

        public LayoutForm(string tabName, int rows, int cols, List<StreamCell> cells) : this()
        {
            lblTitle.Text = $"WViewer - ({tabName})";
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

            int cellIndex = 0;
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

                    if (cellIndex < cells.Count)
                    {
                        var cell = cells[cellIndex];

                        Label lbl = new Label
                        {
                            Dock = DockStyle.Fill,
                            ForeColor = Color.White,
                            TextAlign = ContentAlignment.MiddleCenter
                        };

                        if (cell.IsEmpty)
                        {
                            lbl.Text = "";
                        }
                        else if (!cell.IsValid)
                        {
                            lbl.Text = "invalid Link.";
                        }
                        else
                        {
                            try
                            {
                                var streamCtrl = new StreamControl(cell.Url);
                                streamCtrl.Dock = DockStyle.Fill;
                                cellPanel.Controls.Add(streamCtrl);
                            }
                            catch
                            {
                                lbl.Text = "(invalid Link)";
                            }
                        }

                        if (lbl.Parent == null) // Label nur hinzufügen, wenn StreamControl nicht gesetzt wurde
                            cellPanel.Controls.Add(lbl);

                        cellIndex++;
                    }

                    table.Controls.Add(cellPanel, c, r);
                }
            }
            this.Controls.Add(table);
            table.BringToFront();
        }
    }
}
