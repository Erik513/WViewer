using System;
using System.Windows.Forms;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Lets a button open its menu and close it again. A click on the button closes an open menu before the button
    /// hears of it, so the button has to know that this click is already used up.
    /// </summary>
    internal sealed class MenuToggle
    {
        private const int SameClickMs = 500;

        private long? closedByButtonAt;

        internal void Watch(ContextMenuStrip menu, Control button)
        {
            menu.Closing += (sender, args) =>
            {
                if (args.CloseReason == ToolStripDropDownCloseReason.AppClicked &&
                    button.ClientRectangle.Contains(button.PointToClient(Cursor.Position)))
                    closedByButtonAt = Environment.TickCount64;
            };
        }

        /// <summary>False for the click that has just closed the menu.</summary>
        internal bool ShouldOpen()
        {
            bool sameClick = Environment.TickCount64 - closedByButtonAt < SameClickMs;
            closedByButtonAt = null;
            return !sameClick;
        }
    }
}
