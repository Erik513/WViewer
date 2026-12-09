using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WViewer.Localization;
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

            bool menuOpen = PointerProbe.IsMenuOpen();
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
                else if (!isSwapping && pickSource == null)
                {
                    cell.HideDropTarget();
                    cell.CanMove = !IsLayoutOneByOne() && !fullscreenController.IsActive;
                    cell.UpdateOverlay(pointer, over, moved && !down, menuOpen);
                }
            }

            UpdateTitleBar(pointer, menuOpen);
        }

        private bool isSwapping;
        // The view that was clicked for swapping and waits for its partner.
        private StreamPanel pickSource;

        private void PickSwapPartner(StreamPanel source)
        {
            if (IsLayoutOneByOne() || fullscreenController.IsActive)
                return;

            pickSource = source;
            foreach (var cell in Cells())
            {
                cell.CloseOverlay();
                cell.ShowPickTarget(Loc.S(cell == source ? "Click to cancel" : "Click to swap"));
            }
        }

        private void OnCoverClicked(StreamPanel target)
        {
            var source = pickSource;
            if (source == null)
                return;

            CancelPick();
            SwapCells(source, target);
        }

        private void CancelPick()
        {
            if (pickSource == null)
                return;

            pickSource = null;
            foreach (var cell in Cells())
                cell.HideDropTarget();
        }

        private bool hideTitleBar;
        private const int NewWindowTitleBarMs = 10000;
        private long keepTitleBarUntil;
        private readonly TitleBarAutoHide titleBarAutoHide = new TitleBarAutoHide();

        // Showing or hiding the title bar moves everything below it: never while something there is in use.
        private void UpdateTitleBar(Point pointer, bool menuOpen)
        {
            // In fullscreen the bar always hides itself; a held button (moving or resizing the window) changes nothing.
            if ((!hideTitleBar && !FullScreen) || PointerProbe.IsPrimaryButtonDown())
                return;

            long now = Environment.TickCount64;
            // Settings and pages are worked with for a while; the bar stays for as long. With nothing but empty views there
            // is nothing to make room for.
            if (now < keepTitleBarUntil || settingsSidebar?.Visible == true || libraryOpen || Cells().All(cell => cell.IsEmpty))
            {
                titleBarAutoHide.Show(now);
                TitleBar.Visible = true;
                return;
            }

            bool over = PointerProbe.IsOver(this, pointer) ||
                (Bounds.Contains(pointer) && PointerProbe.IsOverOwnProcess(pointer));
            // From the top of the working area: the frame above it (also the part of a maximized window that lies beyond
            // the screen) is the edge as well, and the pointer cannot go further than the screen.
            int? fromTop = over ? Math.Max(0, pointer.Y - RectangleToScreen(ClientRectangle).Top) : (int?)null;
            bool atEdge = fromTop >= 0 && fromTop < TitleBarAutoHide.RevealZone;
            var cells = Cells();
            if (menuOpen || cells.Any(cell => cell.IsToolbarBusy) ||
                (!atEdge && cells.Any(cell => cell.IsToolbarInUse)))
            {
                titleBarAutoHide.Hold(now);
                return;
            }

            bool show = titleBarAutoHide.Update(fromTop, TitleBar.Height, now);
            if (TitleBar.Visible != show)
                TitleBar.Visible = show;
        }

        // Fullscreen begins without the title bar; resting at the top edge brings it, without the button to maximize.
        private void OnFullScreenChanged(object sender, EventArgs e)
        {
            titleBarAutoHide.Hide();
            keepTitleBarUntil = 0;
            TitleBar.ShowMaximizeButton = !FullScreen;
            if (!FullScreen && !hideTitleBar)
                TitleBar.Visible = true;
        }

        // Dragging the title bar pulls the window out of its full size: then fullscreen is over.
        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            if (FullScreen && WindowState == FormWindowState.Normal && TitleBar.Visible && IsHandleCreated)
                BeginInvoke(new Action(ExitStreamFullscreen));
        }

        private void SetHideTitleBar(bool hide)
        {
            ApplyHideTitleBar(hide);
            // With a preset it belongs to that preset, else it is the setting of all other windows.
            if (isPresetLoaded)
                RememberWindow();
            else
                viewSettings.SaveHideTitleBar(hide);
        }

        private void ApplyHideTitleBar(bool hide)
        {
            hideTitleBar = hide;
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
            UpdateSaveState();
        }
    }
}
