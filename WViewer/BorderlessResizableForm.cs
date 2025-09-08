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
    public partial class BorderlessResizableForm : Form
    {
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;
        private const int RESIZE_BORDER = 6; // Größe des "resizable" Bereichs

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x84;
            const int HTCLIENT = 1;

            base.WndProc(ref m);

            if (m.Msg == WM_NCHITTEST)
            {
                Point pos = PointToClient(new Point(m.LParam.ToInt32()));
                if (pos.X < RESIZE_BORDER && pos.Y < RESIZE_BORDER)
                    m.Result = (IntPtr)HTTOPLEFT;
                else if (pos.X > ClientSize.Width - RESIZE_BORDER && pos.Y < RESIZE_BORDER)
                    m.Result = (IntPtr)HTTOPRIGHT;
                else if (pos.X < RESIZE_BORDER && pos.Y > ClientSize.Height - RESIZE_BORDER)
                    m.Result = (IntPtr)HTBOTTOMLEFT;
                else if (pos.X > ClientSize.Width - RESIZE_BORDER && pos.Y > ClientSize.Height - RESIZE_BORDER)
                    m.Result = (IntPtr)HTBOTTOMRIGHT;
                else if (pos.X < RESIZE_BORDER)
                    m.Result = (IntPtr)HTLEFT;
                else if (pos.X > ClientSize.Width - RESIZE_BORDER)
                    m.Result = (IntPtr)HTRIGHT;
                else if (pos.Y < RESIZE_BORDER)
                    m.Result = (IntPtr)HTTOP;
                else if (pos.Y > ClientSize.Height - RESIZE_BORDER)
                    m.Result = (IntPtr)HTBOTTOM;
            }
        }

        public BorderlessResizableForm()
        {
            InitializeComponent();
            this.FormBorderStyle = FormBorderStyle.None; // keine Standardleiste
            this.DoubleBuffered = true;
            this.Padding = new Padding(0,0,1,1);
        }
    }

}
