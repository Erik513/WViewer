using ErikwnkWFUI;
using ErikwnkWFUI.Styles;

namespace WViewer
{
    /// <summary>
    /// WViewer has one fixed accent: black on the light theme, white on the dark one
    /// (<see cref="UIAccentColors.BlackOrWhite"/>). The library works that color out when it is read, so it has to be
    /// applied again after every change of the theme - a color that was chosen before (and kept by
    /// <c>RememberAppearance</c>) is overwritten at the start.
    /// </summary>
    internal static class Appearance
    {
        private static bool applying;

        /// <summary>Call once, right after <c>UIStyles.RememberAppearance()</c> and before the first window.</summary>
        internal static void UseBlackAndWhiteAccent()
        {
            Apply();
            UIColors.ThemeChanged += (sender, args) =>
            {
                // SetAccent raises ThemeChanged itself.
                if (!applying)
                    Apply();
            };
        }

        private static void Apply()
        {
            applying = true;
            try
            {
                UIStyles.Colors.SetAccent(UIAccentColors.BlackOrWhite);
            }
            finally
            {
                applying = false;
            }
        }
    }
}
