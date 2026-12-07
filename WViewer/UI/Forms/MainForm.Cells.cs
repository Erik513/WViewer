using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WViewer.Logic.Services;
using WViewer.UI.Controls;

namespace WViewer.UI.Forms
{
    // The overlays of the cells: where the pointer is, links dragged from outside, swapping cells.
    public partial class MainForm
    {
        private const int PointerIntervalMs = 60;
        private const int DropGraceMs = 500;

        private Timer pointerTimer;
        private Point lastPointer;
        private bool buttonWasDown;
        private bool dragFromOutside;
        private bool draggingIn;
        private long buttonReleasedAt;
        private Point dragOrigin;

        private void InitializeCellTracking()
        {
            pointerTimer = new Timer(components) { Interval = PointerIntervalMs };
            pointerTimer.Tick += PointerTimer_Tick;
            pointerTimer.Start();
        }

        private StreamPanel[] Cells() => streamLayoutPanel?.Controls.OfType<StreamPanel>().ToArray() ?? Array.Empty<StreamPanel>();

        private void PointerTimer_Tick(object sender, EventArgs e)
        {
            if (!Visible || WindowState == FormWindowState.Minimized)
                return;

            Point pointer = Cursor.Position;
            UpdateTitleBar(pointer);
            bool moved = pointer != lastPointer;
            lastPointer = pointer;

            bool down = PointerProbe.IsPrimaryButtonDown();
            if (down && !buttonWasDown)
            {
                // A drag that starts in another program is the only one that can bring a link from outside.
                // Our own dialogs and menus are windows of their own, but not outside.
                dragFromOutside = !PointerProbe.IsOver(this, pointer) && !PointerProbe.IsOverOwnProcess(pointer);
                draggingIn = false;
                dragOrigin = pointer;
            }
            else if (!down)
            {
                if (buttonWasDown)
                    buttonReleasedAt = Environment.TickCount64;

                // The program that was dragged from delivers the drop only after the release: the cover has to stay
                // for a moment, otherwise the link would fall through to the page.
                if (dragFromOutside && Environment.TickCount64 - buttonReleasedAt >= DropGraceMs)
                    dragFromOutside = false;

                // A move whose mouse release never arrived (the window lost the mouse) ends here.
                if (isSwapping && Environment.TickCount64 - buttonReleasedAt >= DropGraceMs)
                    CancelSwap();
            }
            buttonWasDown = down;

            // Only movement with the button held is a drag: moving on after a click elsewhere is not.
            if (down && dragFromOutside &&
                (Math.Abs(pointer.X - dragOrigin.X) > SystemInformation.DragSize.Width ||
                 Math.Abs(pointer.Y - dragOrigin.Y) > SystemInformation.DragSize.Height))
                draggingIn = true;

            foreach (var cell in Cells())
            {
                if (!cell.Visible)
                    continue;

                bool over = PointerProbe.IsOver(cell, pointer);
                if (dragFromOutside && draggingIn)
                {
                    cell.CloseOverlay();
                    if (over)
                        cell.ShowDropTarget();
                    else
                        cell.HideDropTarget();
                }
                else if (!isSwapping)
                {
                    cell.HideDropTarget();
                    cell.CanMove = !IsLayoutOneByOne() && !fullscreenController.IsActive;
                    cell.UpdateOverlay(pointer, over, moved && !down);
                }
            }
        }

        private bool isSwapping;
        private bool hideTitleBar;
        private readonly TitleBarAutoHide titleBarAutoHide = new TitleBarAutoHide();

        private void UpdateTitleBar(Point pointer)
        {
            // In fullscreen there is no title bar at all; a held button (moving or resizing the window) changes nothing.
            if (!hideTitleBar || FullScreen || PointerProbe.IsPrimaryButtonDown())
                return;

            int? fromTop = PointerProbe.IsOver(this, pointer) ? pointer.Y - Top : (int?)null;
            bool show = titleBarAutoHide.Update(fromTop, TitleBar.Height, Environment.TickCount64);
            if (TitleBar.Visible != show)
                TitleBar.Visible = show;
        }

        private void SetHideTitleBar(bool hide)
        {
            hideTitleBar = hide;
            viewSettings.SaveHideTitleBar(hide);
            if (!hide && !FullScreen)
                TitleBar.Visible = true;
        }

        private StreamPanel CellAt(Point screen) => Cells()
            .FirstOrDefault(cell => cell.Visible && cell.RectangleToScreen(cell.ClientRectangle).Contains(screen));

        private void OnCellMoveDragged(StreamPanel source, Point screen)
        {
            isSwapping = true;
            var target = CellAt(screen);
            foreach (var cell in Cells())
            {
                // The source keeps its toolbar: its grip holds the mouse until the button is released.
                if (cell == target && cell != source)
                    cell.ShowSwapTarget();
                else
                    cell.HideDropTarget();
            }
        }

        private void CancelSwap()
        {
            isSwapping = false;
            foreach (var cell in Cells())
            {
                cell.CancelMove();
                cell.HideDropTarget();
            }
        }

        private void OnCellMoveDropped(StreamPanel source, Point screen)
        {
            isSwapping = false;
            var target = CellAt(screen);
            foreach (var cell in Cells())
                cell.HideDropTarget();
            source.CloseOverlay();

            if (target != null)
                SwapCells(source, target);
        }

        /// <summary>Lets two cells change places without reloading their pages.</summary>
        internal void SwapCells(StreamPanel first, StreamPanel second)
        {
            if (first == null || second == null || first == second || fullscreenController.IsActive ||
                first.Parent != streamLayoutPanel || second.Parent != streamLayoutPanel)
                return;

            var firstPosition = streamLayoutPanel.GetPositionFromControl(first);
            var secondPosition = streamLayoutPanel.GetPositionFromControl(second);
            object firstSlot = first.Tag;

            streamLayoutPanel.SuspendLayout();
            streamLayoutPanel.SetCellPosition(first, secondPosition);
            streamLayoutPanel.SetCellPosition(second, firstPosition);
            first.Tag = second.Tag;
            second.Tag = firstSlot;
            streamLayoutPanel.ResumeLayout(true);

            UpdateStreamUrlsList();
            RefreshSettingsFormState();
            SavePresetState(false);
        }
    }
}
