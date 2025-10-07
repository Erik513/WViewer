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
        public LayoutForm(string tabName, int rows, int cols, List<StreamCell> cells) : this()
        {
            try
            {
                lblTitle.Text = $"WViewer - ({tabName})";

                // Validate input
                if (rows <= 0 || cols <= 0)
                {
                    rows = 1; cols = 1;
                }

                SetupTableLayout(rows, cols, cells);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error creating layout: {ex.Message}", "Error",
                               MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Setup auto-hide behavior for the top bar
        private void SetupAutoHideTopBar()
        {
            lastMoveTime = DateTime.Now;

            // Timer for checking mouse inactivity
            hideTimer = new Timer { Interval = 1000 };
            hideTimer.Tick += HideTimer_Tick;
            hideTimer.Start();

            // Timer for animation
            animationTimer = new Timer { Interval = 20 }; // small interval for smooth animation
            animationTimer.Tick += AnimationTimer_Tick;
            animationTimer.Start();
        }
        // Timer tick to hide/show top bar based on mouse inactivity
        private void HideTimer_Tick(object sender, EventArgs e)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;

            try
            {
                var screenRect = this.RectangleToScreen(this.ClientRectangle);
                Point mousePos = Cursor.Position;

                // TopBar visibility
                if (screenRect.Contains(mousePos))
                {
                    topBarVisible = true;
                    lastMoveTime = DateTime.Now;
                }
                else if ((DateTime.Now - lastMoveTime).TotalSeconds >= inactivitySeconds)
                {
                    topBarVisible = false;
                }

                // Overlays visibility
                foreach (var os in overlayStates.ToArray()) // ToArray for thread safety
                {
                    if (os.Overlay.IsDisposed || os.Overlay.Parent == null)
                    {
                        overlayStates.Remove(os);
                        continue;
                    }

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
            catch (Exception ex)
            {
                Console.WriteLine($"HideTimer error: {ex.Message}");
            }
        }
        // Smooth animation
        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                // TopBar Animation
                if (lblTitle != null && !lblTitle.IsDisposed)
                {
                    AnimateControl(lblTitle, topBarVisible, topBarHeight);
                }

                // Overlay Animation
                foreach (var os in overlayStates.ToArray()) // ToArray for thread safety
                {
                    if (os.Overlay.IsDisposed || !os.ShouldAnimate)
                    {
                        overlayStates.Remove(os);
                        continue;
                    }
                    AnimateControl(os.Overlay, os.Visible, os.Height);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Animation error: {ex.Message}");
            }
        }
        private void AnimateControl(Control control, bool visible, int targetHeight)
        {
            int currentHeight = control.Height;
            int newHeight = currentHeight;

            if (visible && currentHeight < targetHeight)
            {
                newHeight = Math.Min(targetHeight, currentHeight + animationStep);
            }
            else if (!visible && currentHeight > 0)
            {
                newHeight = Math.Max(0, currentHeight - animationStep);
            }

            if (newHeight != currentHeight)
            {
                control.Height = newHeight;
                control.Invalidate();
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            hideTimer?.Stop();
            hideTimer?.Dispose();
            animationTimer?.Stop();
            animationTimer?.Dispose();
            base.OnFormClosing(e);
        }

        private void PboxSettings_Click(object sender, EventArgs e)
        {
            try
            {
                var mainForm = Application.OpenForms.OfType<MainForm>().FirstOrDefault();
                if (mainForm == null)
                {
                    MessageBox.Show("Main form does not exist");
                    return;
                }

                // Restore if minimized
                if (mainForm.WindowState == FormWindowState.Minimized)
                    mainForm.WindowState = FormWindowState.Normal;

                // Center main form on screen
                var screen = Screen.FromControl(mainForm).WorkingArea;
                mainForm.Location = new Point(
                    screen.Left + (screen.Width - mainForm.Width) / 2,
                    screen.Top + (screen.Height - mainForm.Height) / 2
                );

                mainForm.BringToFront();
                mainForm.Activate();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error accessing main form: {ex.Message}", "Error",
                               MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private void SetupTableLayout(int rows, int cols, List<StreamCell> cells)
        {
            table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = Math.Max(1, rows),
                ColumnCount = Math.Max(1, cols),
                Margin = new Padding(2)
            };

            // Setup styles
            for (int r = 0; r < table.RowCount; r++)
                table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / table.RowCount));
            for (int c = 0; c < table.ColumnCount; c++)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / table.ColumnCount));

            PopulateCells(cells);
            this.Controls.Add(table);
            table.BringToFront();
        }
        private void PopulateCells(List<StreamCell> cells)
        {
            int cellIndex = 0;

            for (int r = 0; r < table.RowCount; r++)
            {
                for (int c = 0; c < table.ColumnCount; c++)
                {
                    var cellPanel = CreateCellPanel(cellIndex < cells.Count ? cells[cellIndex] : null);
                    table.Controls.Add(cellPanel, c, r);
                    cellIndex++;
                }
            }
        }
        private Panel CreateCellPanel(StreamCell cell)
        {
            var cellPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(2),
                BackColor = Color.Black
            };

            // StreamControl nur hinzufügen, wenn URL existiert
            if (cell != null && !string.IsNullOrEmpty(cell.Url))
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

            return cellPanel;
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


        private void RefreshStream(Panel cellPanel)
        {
            if (cellPanel == null) return;

            var streamCtrl = cellPanel.Controls.OfType<StreamControl>().FirstOrDefault();
            if (streamCtrl != null)
            {
                //streamCtrl.RefreshStream();
            }
        }
        public void RefreshPanels(List<MainForm.StreamCell> cells)
        {
            try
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
                        AddOverlayWithTracker(cellPanel); // Overlay neu hinzufügen
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error refreshing panels: {ex.Message}");
            }
        }
        public void SwapPanels(int index1, int index2)
        {
            if (table == null || index1 == index2) return;

            try
            {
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
            catch (Exception ex)
            {
                Console.WriteLine($"Error swapping panels: {ex.Message}");
            }
        }
        public void UpdatePanelUrls(List<MainForm.StreamCell> cells)
        {
            try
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
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating panel URLs: {ex.Message}");
            }
        }

        public void UpdateLayout(int rows, int cols, List<MainForm.StreamCell> cells)
        {
            try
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
            catch (Exception ex)
            {
                MessageBox.Show($"Error updating layout: {ex.Message}", "Error",
                               MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        private class OverlayState
        {
            public Panel Overlay { get; set; }
            public bool Visible { get; set; } = true;
            public DateTime LastMouseMove { get; set; } = DateTime.Now;
            public int Height { get; set; } // aktuelle Höhe für Animation
            public bool ShouldAnimate => Overlay != null && !Overlay.IsDisposed && Overlay.Parent != null;
        }
    }
}