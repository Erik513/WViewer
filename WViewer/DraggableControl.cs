using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FolderSync
{
    public partial class DraggableControl
    {
        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HT_CAPTION = 0x2;

        [DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        public Control TargetControl { get; private set; }
        public DraggableControl(Control control)
        {
            TargetControl = control ?? throw new ArgumentNullException(nameof(control));
            TargetControl.MouseMove += TargetControl_MouseMove;
            TargetControl.DoubleClick += TargetControl_DoubleClick;
        }

        private void TargetControl_DoubleClick(object sender, EventArgs e)
        {
            var form = TargetControl.FindForm();
            if (form != null)
            {
                form.WindowState = form.WindowState == FormWindowState.Normal
                    ? FormWindowState.Maximized
                    : FormWindowState.Normal;
            }
        }

        private void TargetControl_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                var form = TargetControl.FindForm();
                if (form != null)
                {
                    ReleaseCapture();
                    SendMessage(form.Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
                    CenterToScreenIfControlIsUnderTaskbar();
                    SnapToTopIfNeeded();
                }
            }
        }
        private void SnapToTopIfNeeded()
        {
            var form = TargetControl.FindForm();
            if (form != null)
            {
                var screen = Screen.FromControl(form);
                var mousePos = Cursor.Position;

                if (mousePos.Y <= screen.WorkingArea.Top + 2)
                {
                    form.WindowState = FormWindowState.Maximized;
                }
            }
        }
        private void CenterToScreenIfControlIsUnderTaskbar()
        {
            // Überprüfen, ob die PanelLeiste teilweise außerhalb des sichtbaren Bildschirmbereichs liegt (unter der Taskleiste z.B.)
            var form = TargetControl.FindForm();
            if (form != null)
            {
                int taskBarHeight = Screen.PrimaryScreen.Bounds.Height - Screen.PrimaryScreen.WorkingArea.Height;
                int visibleAreaTop = Screen.PrimaryScreen.WorkingArea.Top + taskBarHeight;
                int panelTopRelativeToScreen = form.Top + 20;

                if (panelTopRelativeToScreen > Screen.PrimaryScreen.Bounds.Height - visibleAreaTop)
                {
                    int centerX = Screen.PrimaryScreen.Bounds.Width / 2;
                    int centerY = Screen.PrimaryScreen.Bounds.Height / 2;
                    form.Location = new Point(centerX - form.Width / 2, centerY - form.Height / 2);
                }
            }
        }
    }
}
