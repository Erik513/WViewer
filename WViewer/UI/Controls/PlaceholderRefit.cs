using System;
using System.Windows.Forms;
using TextField = ErikwnkWFUI.Controls.TextField;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Works around ErikwnkWFUI: a text field measures where to paint its placeholder before it has set its margins
    /// for the new size, so a box that grew shows the placeholder cut off.
    /// </summary>
    internal static class PlaceholderRefit
    {
        internal static void Apply(TextBox box)
        {
            var field = (TextField)box;
            Action refit = () =>
            {
                if (field.IsDisposed)
                    return;

                // Only a change of the placeholder makes the library measure again.
                string placeholder = field.Placeholder;
                field.Placeholder = string.Empty;
                field.Placeholder = placeholder;
            };
            // Posted: the margins follow after these events.
            Action later = () =>
            {
                if (field.IsHandleCreated)
                    field.BeginInvoke(refit);
            };
            field.SizeChanged += (sender, args) => later();
            field.HandleCreated += (sender, args) => later();
            field.VisibleChanged += (sender, args) => later();
        }
    }
}
