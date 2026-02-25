using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace WViewer.Helpers.UI
{
    public class FormDragHandle : IDisposable
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HT_CAPTION = 0x2;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        /// <summary>
        /// Das Control, das als Drag-Handle fungiert
        /// </summary>
        public Control DragHandle { get; private set; }

        /// <summary>
        /// Erstellt einen neuen FormDragHandle für das angegebene Control
        /// </summary>
        /// <param name="control">Das Control, das als Drag-Handle fungieren soll</param>
        public FormDragHandle(Control control)
        {
            DragHandle = control ?? throw new ArgumentNullException(nameof(control));
            DragHandle.MouseMove += OnMouseMove;
            DragHandle.DoubleClick += OnDoubleClick;
            DragHandle.MouseUp += OnMouseUp;
        }
        private void OnDoubleClick(object sender, EventArgs e)
        {
            var form = DragHandle.FindForm();
            if (form != null)
            {
                form.SuspendLayout();
                form.WindowState = form.WindowState == FormWindowState.Normal
                    ? FormWindowState.Maximized
                    : FormWindowState.Normal;
                form.ResumeLayout(true);

                // VERZÖGERT refreshen
                form.BeginInvoke(new Action(() => RefreshFormControls(form)));
            }
        }

        private List<Control> GetAllControls(Control container)
        {
            var controls = new List<Control>();
            foreach (Control c in container.Controls)
            {
                controls.Add(c);
                controls.AddRange(GetAllControls(c));
            }
            return controls;
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                var form = DragHandle.FindForm();
                if (form != null)
                {
                    // WENN maximiert -> zuerst in Normal wechseln
                    if (form.WindowState == FormWindowState.Maximized)
                    {
                        form.WindowState = FormWindowState.Normal;
                        // WICHTIG: Sofort refreshen
                        RefreshFormNow(form);

                        // Position für Drag neu berechnen (nicht oben links)
                        var screen = Screen.FromControl(form);
                        form.Location = new Point(
                            Cursor.Position.X - (form.Width / 2),
                            Math.Max(screen.WorkingArea.Top, Cursor.Position.Y - 10)
                        );
                    }

                    ReleaseCapture();
                    SendMessage(form.Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
                    CenterToScreenIfUnderTaskbar();
                    SnapToTopIfNeeded();
                }
            }
        }
        private void OnMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                var form = DragHandle.FindForm();
                if (form != null)
                {
                    // NACH Drag-Release refreshen
                    form.BeginInvoke(new Action(() => RefreshFormControls(form)));
                }
            }
        }

        private void SnapToTopIfNeeded()
        {
            var form = DragHandle.FindForm();
            if (form != null && form.WindowState != FormWindowState.Maximized)
            {
                var screen = Screen.FromControl(form);
                var mousePos = Cursor.Position;

                if (mousePos.Y <= screen.WorkingArea.Top + 2)
                {
                    form.SuspendLayout();
                    form.WindowState = FormWindowState.Maximized;
                    form.ResumeLayout(true);
                    form.BeginInvoke(new Action(() => RefreshFormControls(form)));
                }
            }
        }

        private void RefreshFormNow(Form form)
        {
            form.SuspendLayout();
            form.PerformLayout();
            form.ResumeLayout(false);
            form.Invalidate(true);
            form.Update();
        }
        private void RefreshFormControls(Form form)
        {
            form.SuspendLayout();
            foreach (Control c in GetAllControls(form))
            {
                if (c.Visible)
                {
                    c.Invalidate();
                    c.Update();
                }
            }
            form.ResumeLayout(true);
            form.Invalidate(true);
            form.Update();
        }

        private void CenterToScreenIfUnderTaskbar()
        {
            var form = DragHandle.FindForm();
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

        /// <summary>
        /// Statische Hilfsmethode für einfache Verwendung
        /// </summary>
        public static FormDragHandle Create(Control control)
        {
            return new FormDragHandle(control);
        }

        /// <summary>
        /// Entfernt alle Event-Handler und gibt Ressourcen frei
        /// </summary>
        public void Dispose()
        {
            if (DragHandle != null)
            {
                DragHandle.MouseMove -= OnMouseMove;
                DragHandle.DoubleClick -= OnDoubleClick;
                DragHandle.MouseUp -= OnMouseUp;
                DragHandle = null;
            }
        }
    }

    /// <summary>
    /// Statische Hilfsklasse für schnellen Zugriff
    /// </summary>
    public static class FormDragExtensions
    {
        /// <summary>
        /// Macht dieses Control zu einem Form-Drag-Handle
        /// </summary>
        public static FormDragHandle MakeDragHandle(this Control control)
        {
            return new FormDragHandle(control);
        }
    }
}