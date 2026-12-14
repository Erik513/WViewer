using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Styles;
using WViewer.Localization;
using WViewer.Logic.Services;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// The panel at the top edge of a cell with everything for its web view. It stays on an empty cell and slides
    /// in from the top over a page.
    /// </summary>
    internal sealed class CellToolbar : System.Windows.Forms.Panel
    {
        private const int ButtonSize = 30;
        private const int Inset = 4;
        private const int SlideStep = 10;

        private readonly Button quickLinks, save, back, forward, reload, link, fullscreen, clear;
        private readonly TextBox address;
        private readonly SiteLogo logo;
        private bool dragging;
        private Point dragStart;
        private readonly Timer slide = new Timer { Interval = 15 };
        private bool slidIn;
        private string shownAddress;
        private (int Width, bool Stream, bool Move)? arranged;

        /// <summary>The user is at the bar: nothing on it may move, appear or go away on its own.</summary>
        internal bool Hold { get; set; }

        internal event Action<Control> QuickLinksClicked;
        internal event EventHandler SaveClicked, BackClicked, ForwardClicked, ReloadClicked, LinkClicked, FullscreenClicked, ClearClicked;
        internal event Action<string> AddressSubmitted;
        internal event EventHandler MoveClicked;
        internal event Action<Point> MoveDragged;
        internal event Action<Point> MoveDropped;

        internal CellToolbar()
        {
            Height = ButtonSize + 2 * Inset;
            Visible = false;
            UIStyles.Colors.Follow(this, () => BackColor = UIStyles.Colors.BackgroundDark);

            slide.Tick += (sender, args) => SlideOn();

            quickLinks = Create(UIStyles.Symbols.ChevronDown, "Quick links", () => QuickLinksClicked?.Invoke(quickLinks));
            save = Create(UIStyles.Symbols.Save, "Save as preset", () => SaveClicked?.Invoke(this, EventArgs.Empty));
            MoveGrip = Create(
"\u21C4", "Swap with another view: click or drag", null);
            MoveGrip.Cursor = Cursors.SizeAll;
            MoveGrip.MouseDown += Grip_MouseDown;
            MoveGrip.MouseMove += Grip_MouseMove;
            MoveGrip.MouseUp += Grip_MouseUp;

            back = Create(UIStyles.Symbols.Back, "Back", () => BackClicked?.Invoke(this, EventArgs.Empty));
            forward = Create(UIStyles.Symbols.Forward, "Forward", () => ForwardClicked?.Invoke(this, EventArgs.Empty));
            reload = Create(UIStyles.Symbols.Refresh, "Reload (F5)", () => ReloadClicked?.Invoke(this, EventArgs.Empty));
            link = Create(UIStyles.Symbols.Link, "Link and quick links", () => LinkClicked?.Invoke(this, EventArgs.Empty));
            fullscreen = Create(UIStyles.Symbols.Fullscreen, "Fullscreen (F11)", () => FullscreenClicked?.Invoke(this, EventArgs.Empty));
            UIStyles.Localize(fullscreen, b => ShowFullscreenLook());
            clear = Create(UIStyles.Symbols.Close, "Close page", () => ClearClicked?.Invoke(this, EventArgs.Empty));

            address = UIStyles.TextBoxes.CreateStandard("", Loc.S("Website address"));
            UIStyles.Localize(address, a => ((ErikwnkWFUI.Controls.TextField)a).Placeholder = Loc.S("Website address"));
            address.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter)
                    return;

                args.SuppressKeyPress = true;
                AddressSubmitted?.Invoke(address.Text);
            };
            DroppedTextReader.EnableLinkDrop(address, text => AddressSubmitted?.Invoke(text));
            LinkDrag.EnableSource(address);
            Controls.Add(address);
            LinkValidation.Watch(address);
            PlaceholderRefit.Apply(address);
            AddressHighlight.Apply(address);
            logo = new SiteLogo(address, home => AddressSubmitted?.Invoke(home));
            Controls.Add(logo);
            // Disposing a TextBox asks for its window, even one that never had it (a panel that was never opened). Make
            // it now, on the UI thread, so that this cannot happen while the cell is being removed.
            _ = address.Handle;
        }

        internal Button MoveGrip { get; }

        private bool inFullscreen;

        /// <summary>Whether this view fills the screen: its button then leaves fullscreen (arrows inward) instead of entering it.</summary>
        internal void SetFullscreen(bool on)
        {
            if (inFullscreen == on)
                return;

            inFullscreen = on;
            ShowFullscreenLook();
        }

        private void ShowFullscreenLook()
        {
            string english = inFullscreen ? "Exit fullscreen (F11)" : "Fullscreen (F11)";
            UIButtonPreset preset = UIStyles.Buttons.Presets.Settings.WithColors(null)
                .WithSymbol(inFullscreen ? UIStyles.Symbols.ExitFullscreen : UIStyles.Symbols.Fullscreen);
            UIStyles.Buttons.SetPreset(fullscreen, preset, Loc.S(english));
            fullscreen.AccessibleName = Loc.S(english);
        }

        /// <summary>The bar must not close while this is true.</summary>
        internal bool IsBusy => dragging || address.ContainsFocus;

        internal void CancelDrag() => dragging = false;

        /// <summary>Whether the address field is there; otherwise the link button opens the link card.</summary>
        internal bool ShowsAddress { get; private set; }

        /// <summary>Brings the panel in from the top or sends it back there.</summary>
        internal void SlideTo(bool shown, bool animate)
        {
            slidIn = shown;
            if (shown && !Visible)
            {
                Top = animate ? -Height : 0;
                Visible = true;
                BringToFront();
            }

            if (!animate)
            {
                slide.Stop();
                Top = 0;
                Visible = shown;
            }
            else if (Visible && Top != (shown ? 0 : -Height))
                slide.Start();
        }

        private void SlideOn()
        {
            int target = slidIn ? 0 : -Height;
            Top = slidIn ? Math.Min(target, Top + SlideStep) : Math.Max(target, Top - SlideStep);
            if (Top != target)
                return;

            slide.Stop();
            Visible = slidIn;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                slide.Dispose();
            base.Dispose(disposing);
        }

        internal void FocusAddress()
        {
            address.Focus();
            address.SelectAll();
        }

        /// <summary>Sets what the panel shows and fits it to the width of the cell.</summary>
        internal void Arrange(int cellWidth, bool hasStream, bool canMove,
            bool canGoBack, bool canGoForward, string currentAddress, bool canSave = false)
        {
            // What a click of the user changes (page or none, size of the cell) is shown at once, the rest later.
            var shape = (cellWidth, hasStream, canMove);
            if (Hold && Visible && arranged == shape)
            {
                // Nothing left to save: the button only goes grey, so that no other one moves under the pointer.
                save.Enabled = canSave;
                // The address follows the page, above all while "Back" and "Forward" are being clicked.
                ShowAddress(currentAddress);
                // A logo that was not there before has no room until the bar is laid out again.
                logo.Visible = address.Visible && logo.Found && address.Left >= logo.Right;
                back.Enabled = canGoBack;
                forward.Enabled = canGoForward;
                return;
            }

            arranged = shape;
            save.Enabled = true;
            var items = CellToolbarItems.For(Math.Max(0, cellWidth - 2 * Inset), hasStream, canMove, canSave);
            ShowsAddress = items.Address;
            Left = 0;
            Width = cellWidth;

            int x = Inset;
            x = Place(save, items.Save, x);
            x = Place(MoveGrip, items.Move, x);
            x = Place(back, items.Back, x);
            x = Place(forward, items.Forward, x);
            x = Place(reload, items.Reload, x);
            // Closing the page sits left of the logo of the site, away from the buttons at the right edge.
            x = Place(clear, items.Clear, x);

            // The right group ends at the edge of the cell, with fullscreen always the last button (under the handle that opens the bar).
            int trailing = ((items.QuickLinks ? 1 : 0) + (items.Link ? 1 : 0) + (items.Fullscreen ? 1 : 0))
                * CellToolbarItems.ButtonSlot;
            int right = Math.Max(x, cellWidth - Inset - trailing + (CellToolbarItems.ButtonSlot - ButtonSize));
            address.Visible = items.Address;
            logo.Visible = items.Address && logo.Found;
            if (items.Address)
            {
                ShowAddress(currentAddress);
                logo.Location = new Point(x + 2, (Height - logo.Height) / 2);
                int start = logo.Found ? x + logo.Width + 8 : x;
                address.SetBounds(start, (Height - address.Height) / 2, Math.Max(0, right - start - 2), address.Height);
            }

            right = Place(quickLinks, items.QuickLinks, right);
            right = Place(link, items.Link, right);
            Place(fullscreen, items.Fullscreen, right);

            back.Enabled = canGoBack;
            forward.Enabled = canGoForward;
        }

        private void ShowAddress(string currentAddress)
        {
            if (!address.ContainsFocus && shownAddress != currentAddress)
                address.Text = shownAddress = currentAddress;
        }

        private static int Place(Control control, bool visible, int x)
        {
            control.Visible = visible;
            if (!visible)
                return x;

            control.Location = new Point(x, Inset);
            return x + CellToolbarItems.ButtonSlot;
        }

        private Button Create(string symbol, string english, Action action)
        {
            UIButtonPreset preset = UIStyles.Buttons.Presets.Settings.WithColors(null).WithSymbol(symbol);
            var button = UIStyles.Buttons.CreateSymbol(preset, Loc.S(english), new Size(ButtonSize, ButtonSize));
            Loc.BindButtonToolTip(button, english);
            UIStyles.Localize(button, b => b.AccessibleName = Loc.S(english));
            if (action != null)
                button.Click += (sender, args) => action();
            Controls.Add(button);
            return button;
        }

        private void Grip_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                dragStart = Cursor.Position;
        }

        private void Grip_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
                return;

            Point now = Cursor.Position;
            Size threshold = SystemInformation.DragSize;
            if (!dragging && Math.Abs(now.X - dragStart.X) < threshold.Width && Math.Abs(now.Y - dragStart.Y) < threshold.Height)
                return;

            dragging = true;
            MoveDragged?.Invoke(now);
        }

        private void Grip_MouseUp(object sender, MouseEventArgs e)
        {
            if (!dragging)
            {
                if (e.Button == MouseButtons.Left && MoveGrip.ClientRectangle.Contains(e.Location))
                    MoveClicked?.Invoke(this, EventArgs.Empty);
                return;
            }

            dragging = false;
            MoveDropped?.Invoke(Cursor.Position);
        }
    }
}
