using System;
using System.Drawing;
using System.Windows.Forms;
using WViewer.Localization;
using WViewer.Logic.Models;
using WViewer.Logic.Services;

namespace WViewer.UI.Controls
{
    /// <summary>The logos of the platforms of addresses, loaded once for all windows.</summary>
    internal static class SiteLogos
    {
        internal const int Size = 20;

        private static readonly SiteIconProvider provider = new SiteIconProvider();

        /// <summary>A logo has arrived.</summary>
        internal static event Action Loaded
        {
            add => provider.Loaded += value;
            remove => provider.Loaded -= value;
        }

        /// <summary>The logo, or null when there is none (yet); asking for it the first time loads it.</summary>
        internal static Image Find(string address, Control view)
        {
            string home = PageName.Home(address);
            if (home == null)
                return null;

            var site = new StreamSite(PageName.From(address), home);
            provider.BeginLoad(view, new[] { site });
            return provider.Find(site);
        }
    }

    /// <summary>
    /// The logo of the address in a text field, to stand next to it; hidden while there is none. Where a handler is given,
    /// a click asks for the front page of its platform; elsewhere the logo is only a picture.
    /// </summary>
    internal sealed class SiteLogo : Control
    {
        private readonly TextBox field;
        private readonly ToolTip toolTip = ErikwnkWFUI.UIStyles.ToolTips.CreateToolTip();

        private readonly Action<string> openHome;

        internal SiteLogo(TextBox field, Action<string> openHome = null)
        {
            this.field = field;
            this.openHome = openHome;
            Size = new Size(SiteLogos.Size, SiteLogos.Size);
            Visible = false;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.Transparent;
            if (openHome != null)
            {
                Cursor = Cursors.Hand;
                AccessibleName = Loc.S("Open the front page");
                Loc.BindToolTip(toolTip, this, "Open the front page");
            }

            field.TextChanged += (sender, args) => Refit();
            SiteLogos.Loaded += Refit;
        }

        /// <summary>Whether there is a logo for what the field holds.</summary>
        internal bool Found { get; private set; }

        private void Refit()
        {
            if (IsDisposed || InvokeRequired)
                return;

            Found = SiteLogos.Find(field.Text, field) != null;
            Visible = Found;
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            string home = PageName.Home(field.Text);
            if (home != null)
                openHome?.Invoke(home);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Image logo = SiteLogos.Find(field.Text, field);
            if (logo != null)
                e.Graphics.DrawImage(logo, ClientRectangle);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SiteLogos.Loaded -= Refit;
                toolTip.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
