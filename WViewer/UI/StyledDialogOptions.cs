using System.Drawing;
using CustomWFUI;
using CustomWFUI.Forms;

namespace WViewer.UI
{
    /// <summary>
    /// The borderless, non-resizable dialog chrome shared by the preset-name prompt (MainForm)
    /// and the add/edit-site prompt (StreamOverlay).
    /// </summary>
    internal static class StyledDialogOptions
    {
        public static StyledFormOptions CreateStandard(string title)
        {
            return new StyledFormOptions
            {
                Type = StyledFormType.Dialog,
                Borderless = true,
                BorderSize = 2,
                Resizable = false,
                Title = title,
                TitleTextAlign = ContentAlignment.MiddleCenter,
                ShowMinimizeButton = false,
                ShowMaximizeButton = false,
                ShowCloseButton = true,
                AllowWindowSnapAndMaximize = false,
                TitleBarBackColor = UIStyles.Colors.BackgroundDark
            };
        }
    }
}
