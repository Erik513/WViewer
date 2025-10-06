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
using Button = System.Windows.Forms.Button;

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
        private TableLayoutPanel table;
        private List<OverlayState> overlayStates = new List<OverlayState>();
        private int overlayHeight = 30;
        //btnRefresh = 🔄
        //btnFullscreen = "⛶"
        public LayoutForm()
        {
            InitializeComponent();
            this.BringToFront();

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
            toolTip.SetToolTip(pboxSettings, "Settings");
            toolTip.SetToolTip(btnClose, "Close window");
            this.Size = new Size(960, 540);
            this.MinimumSize = new Size(320, 180);
            this.BackColor = Color.Black;
            this.CenterToScreen();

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

            // TopBar
            if (screenRect.Contains(mousePos))
            {
                topBarVisible = true;
                lastMoveTime = DateTime.Now;
            }
            else if ((DateTime.Now - lastMoveTime).TotalSeconds >= inactivitySeconds)
            {
                topBarVisible = false;
            }

            // Overlays
            foreach (var os in overlayStates)
            {
                var overlayRect = os.Overlay.RectangleToScreen(os.Overlay.ClientRectangle);
                if (overlayRect.Contains(mousePos))
                {
                    os.Visible = true;
                    os.LastMouseMove = DateTime.Now;
                }
                else if ((DateTime.Now - os.LastMouseMove).TotalSeconds >= inactivitySeconds)
                {
                    os.Visible = false;
                }
            }
        }
        // Smooth animation
        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            // TopBar Animation
            if (lblTitle != null)
            {
                if (topBarVisible && lblTitle.Height < topBarHeight)
                    lblTitle.Height = Math.Min(topBarHeight, lblTitle.Height + animationStep);
                else if (!topBarVisible && lblTitle.Height > 0)
                    lblTitle.Height = Math.Max(0, lblTitle.Height - animationStep);
            }

            // Overlay Animation
            foreach (var os in overlayStates)
            {
                int targetHeight = os.Visible ? os.Height : 0;
                if (os.Overlay.Height < targetHeight)
                    os.Overlay.Height = Math.Min(targetHeight, os.Overlay.Height + animationStep);
                else if (os.Overlay.Height > targetHeight)
                    os.Overlay.Height = Math.Max(targetHeight, os.Overlay.Height - animationStep);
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
            table = new TableLayoutPanel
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

                        // StreamControl nur hinzufügen, wenn URL existiert
                        if (!string.IsNullOrEmpty(cell.Url))
                        {
                            var streamCtrl = new StreamControl(cell.Url) { Dock = DockStyle.Fill };
                            cellPanel.Controls.Add(streamCtrl);
                        }
                        else
                        {
                            var lbl = new Label
                            {
                                Text = "",
                                ForeColor = Color.White,
                                Dock = DockStyle.Fill,
                                TextAlign = ContentAlignment.MiddleCenter
                            };
                            cellPanel.Controls.Add(lbl);
                        }

                        // Overlay + Tracker hinzufügen
                        AddOverlayWithTracker(cellPanel);

                        cellIndex++;
                    }

                    table.Controls.Add(cellPanel, c, r);
                }
            }
            this.Controls.Add(table);
            table.BringToFront();
        }
        private void AddOverlayWithTracker(Panel cellPanel)
        {
            int overlayWidth = 60;
            int overlayHeight = 30;

            // Panel für Buttons oben rechts (animiert)
            var btnPanel = new Panel
            {
                Size = new Size(overlayWidth, 0), // Höhe animiert
                BackColor = Color.FromArgb(60, 0, 0, 0),
                Location = new Point(cellPanel.Width - overlayWidth - 2, 2)
            };
            cellPanel.Controls.Add(btnPanel);
            btnPanel.BringToFront();

            // Buttons
            var btnFullscreen = new Button
            {
                Text = "⛶",
                Size = new Size(30, overlayHeight),
                FlatStyle = FlatStyle.Flat,
                TabStop = false,
                BackColor = Color.FromArgb(80, 0, 0, 0),
                ForeColor = Color.White,
                Location = new Point(overlayWidth - 30, 0) // ganz rechts
            };
            btnFullscreen.FlatAppearance.BorderSize = 0;

            var btnRefresh = new Button
            {
                Text = "↻",
                Size = new Size(30, overlayHeight),
                FlatStyle = FlatStyle.Flat,
                TabStop = false,
                BackColor = Color.FromArgb(80, 0, 0, 0),
                ForeColor = Color.White,
                Location = new Point(overlayWidth - 60, 0) // links daneben
            };
            btnRefresh.FlatAppearance.BorderSize = 0;

            btnPanel.Controls.Add(btnFullscreen);
            btnPanel.Controls.Add(btnRefresh);

            overlayStates.Add(new OverlayState
            {
                Overlay = btnPanel,
                Visible = false,
                LastMouseMove = DateTime.Now,
                Height = overlayHeight
            });

            // Maus-Rahmen um die Zelle
            int thickness = 2; // 1-3px
            var topTracker = new Panel { Dock = DockStyle.Top, Height = thickness, BackColor = Color.Transparent };
            var bottomTracker = new Panel { Dock = DockStyle.Bottom, Height = thickness, BackColor = Color.Transparent };
            var leftTracker = new Panel { Dock = DockStyle.Left, Width = thickness, BackColor = Color.Transparent };
            var rightTracker = new Panel { Dock = DockStyle.Right, Width = thickness, BackColor = Color.Transparent };

            cellPanel.Controls.AddRange(new Control[] { topTracker, bottomTracker, leftTracker, rightTracker });

            foreach (var tracker in new Panel[] { topTracker, bottomTracker, leftTracker, rightTracker })
            {
                tracker.BringToFront();
                tracker.MouseEnter += (s, e) =>
                {
                    var os = overlayStates.First(o => o.Overlay == btnPanel);
                    os.Visible = true;
                    os.LastMouseMove = DateTime.Now;
                };
                tracker.MouseLeave += (s, e) =>
                {
                    var os = overlayStates.First(o => o.Overlay == btnPanel);
                    os.LastMouseMove = DateTime.Now;
                };
            }

            // Button-Panel beim Resizen der Zelle oben rechts halten
            cellPanel.Resize += (s, e) =>
            {
                btnPanel.Location = new Point(cellPanel.Width - overlayWidth - 2, 2);
            };
        }


        public void RefreshPanels(List<MainForm.StreamCell> cells)
        {
            for (int i = 0; i < table.Controls.Count && i < cells.Count; i++)
            {
                var cellPanel = table.Controls[i] as Panel;
                if (cellPanel == null) continue;

                var streamCtrl = cellPanel.Controls.OfType<StreamControl>().FirstOrDefault();
                if (streamCtrl != null)
                {
                    streamCtrl.UpdateUrl(cells[i].Url); // nur URL setzen
                }
                else if (!string.IsNullOrEmpty(cells[i].Url))
                {
                    var newCtrl = new StreamControl(cells[i].Url) { Dock = DockStyle.Fill };
                    cellPanel.Controls.Clear();
                    cellPanel.Controls.Add(newCtrl);
                }
            }
        }
        public void SwapPanels(int index1, int index2)
        {
            if (table == null || index1 == index2) return;

            int cols = Math.Max(1, table.ColumnCount);
            int row1 = index1 / cols;
            int col1 = index1 % cols;
            int row2 = index2 / cols;
            int col2 = index2 % cols;

            var ctrl1 = table.GetControlFromPosition(col1, row1);
            var ctrl2 = table.GetControlFromPosition(col2, row2);

            if (ctrl1 == null && ctrl2 == null) return;

            // Physische Positionen tauschen
            if (ctrl1 != null) table.SetCellPosition(ctrl1, new TableLayoutPanelCellPosition(col2, row2));
            if (ctrl2 != null) table.SetCellPosition(ctrl2, new TableLayoutPanelCellPosition(col1, row1));
        }

        public void UpdatePanelUrls(List<MainForm.StreamCell> cells)
        {
            for (int i = 0; i < table.Controls.Count && i < cells.Count; i++)
            {
                var cellPanel = table.Controls[i] as Panel;
                if (cellPanel == null) continue;

                var streamCtrl = cellPanel.Controls.OfType<StreamControl>().FirstOrDefault();
                if (streamCtrl != null)
                    streamCtrl.UpdateUrl(cells[i].Url); // URL ändern, Stream lädt automatisch, aber Swap bleibt
            }
        }

        public void UpdateLayout(int rows, int cols, List<MainForm.StreamCell> cells)
        {
            var oldControls = table.Controls
                .OfType<Panel>()
                .Select(p => p.Controls.OfType<StreamControl>().FirstOrDefault())
                .ToList();

            table.Controls.Clear();
            table.RowCount = rows;
            table.ColumnCount = cols;
            table.RowStyles.Clear();
            table.ColumnStyles.Clear();

            for (int r = 0; r < rows; r++)
                table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            for (int c = 0; c < cols; c++)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));

            int idx = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var cellPanel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(2), BackColor = Color.Black };
                    StreamControl streamCtrl = null;

                    if (idx < oldControls.Count && oldControls[idx] != null)
                    {
                        streamCtrl = oldControls[idx];
                        streamCtrl.Dock = DockStyle.Fill;
                        if (idx < cells.Count) streamCtrl.UpdateUrl(cells[idx].Url);
                    }
                    else if (idx < cells.Count && !string.IsNullOrEmpty(cells[idx].Url))
                    {
                        streamCtrl = new StreamControl(cells[idx].Url) { Dock = DockStyle.Fill };
                    }

                    if (streamCtrl != null) cellPanel.Controls.Add(streamCtrl);

                    // Overlay + Tracker automatisch hinzufügen
                    AddOverlayWithTracker(cellPanel);

                    table.Controls.Add(cellPanel, c, r);
                    idx++;
                }
            }
        }
        private class OverlayState
        {
            public Panel Overlay { get; set; }
            public bool Visible { get; set; } = true;
            public DateTime LastMouseMove { get; set; } = DateTime.Now;
            public int Height { get; set; } // aktuelle Höhe für Animation
        }
    }
}