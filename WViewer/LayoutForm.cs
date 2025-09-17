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
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
using static WViewer.MainForm;

namespace WViewer
{
    public partial class LayoutForm : BorderlessResizableForm
    {
        private DraggableControl draggableControl;
        private Timer hideTimer;
        private int inactivitySeconds = 3; // Time in seconds before top bar hides
        private int topBarHeight = 27; // Original height of the top bar
        private int animationStep = 2; // Pixels per timer tick for animation
        private bool topBarVisible = true; // current state of top bar
        private Timer animationTimer;
        private DateTime lastMoveTime = DateTime.Now;
        public LayoutForm()
        {
            InitializeComponent();
            this.CenterToScreen();

            draggableControl = new DraggableControl(lblTitle);

            // Window buttons
            btnMinimize.Click += (e, s) => this.WindowState = FormWindowState.Minimized;
            btnMaximize.Click += (s, e) => this.WindowState = this.WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            btnClose.Click += (e, s) => this.Close();

            pboxSettings.Click += PboxSettings_Click;

            cbTopMost.CheckedChanged += (s, e) => this.TopMost = cbTopMost.Checked;
            this.TopMost = false;
            cbTopMost.Checked = false;

            // Tooltip for TopMost checkbox
            System.Windows.Forms.ToolTip toolTip = new System.Windows.Forms.ToolTip
            {
                AutoPopDelay = 5000,
                InitialDelay = 500,
                ReshowDelay = 100,
                ShowAlways = true
            };
            toolTip.SetToolTip(cbTopMost, "Keep window always on top");

            this.Size = new Size(960, 540);
            this.MinimumSize = new Size(320, 180);
            this.BackColor = Color.Black;

            SetupAutoHideTopBar();
        }

        // Setup auto-hide behavior for the top bar
        private void SetupAutoHideTopBar()
        {
            lastMoveTime = DateTime.Now;

            // Timer for checking mouse inactivity
            hideTimer = new Timer { Interval = 500 };
            hideTimer.Tick += HideTimer_Tick;
            hideTimer.Start();

            // Timer for animation
            animationTimer = new Timer { Interval = 15 }; // small interval for smooth animation
            animationTimer.Tick += AnimationTimer_Tick;
            animationTimer.Start();
        }
        // Timer tick to hide/show top bar based on mouse inactivity
        private void HideTimer_Tick(object sender, EventArgs e)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;

            var screenRect = this.RectangleToScreen(this.ClientRectangle);
            Point mousePos = Cursor.Position;

            if (screenRect.Contains(mousePos))
            {
                topBarVisible = true;
                lastMoveTime = DateTime.Now;
            }
            else if ((DateTime.Now - lastMoveTime).TotalSeconds >= inactivitySeconds)
            {
                topBarVisible = false;
            }
        }
        // Smooth animation for top bar
        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            if (lblTitle == null) return;

            if (topBarVisible && lblTitle.Height < topBarHeight)
            {
                lblTitle.Height = Math.Min(topBarHeight, lblTitle.Height + animationStep);
            }
            else if (!topBarVisible && lblTitle.Height > 0)
            {
                lblTitle.Height = Math.Max(0, lblTitle.Height - animationStep);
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
            var mainForm = Application.OpenForms.OfType<MainForm>().FirstOrDefault();
            if (mainForm == null)
            {
                MessageBox.Show("Form does not exist");
                return;
            }

            // Restore if minimized
            if (mainForm.WindowState == FormWindowState.Minimized) mainForm.WindowState = FormWindowState.Normal;
            // Center main form on screen
            var screen = Screen.FromControl(mainForm).WorkingArea;
            mainForm.Location = new Point(
                screen.Left + (screen.Width - mainForm.Width) / 2,
                screen.Top + (screen.Height - mainForm.Height) / 2
            );

            mainForm.BringToFront();
            mainForm.Activate();
        }
        // Constructor to build layout with streams
        public LayoutForm(string tabName, int rows, int cols, List<StreamCell> cells) : this()
        {
            lblTitle.Text = $"WViewer - ({tabName})";

            // Setup table layout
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
            // Populate each cell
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
                                var streamCtrl = new StreamControl(cell.Url)
                                {
                                    Dock = DockStyle.Fill
                                };
                                cellPanel.Controls.Add(streamCtrl);
                            }
                            catch
                            {
                                lbl.Text = "(invalid Link)";
                            }
                        }
                        // Add label only if no StreamControl is present
                        if (lbl.Parent == null) 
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
