using System;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Controls;
using WViewer.Localization;
using WViewer.Logic.Services;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>Marks a link field red while what it holds cannot be opened.</summary>
    internal static class LinkValidation
    {
        private static readonly UrlValidator Validator = new UrlValidator();

        internal static bool IsLink(string text) => Validator.ValidateAndRepairUrl(text, true).IsValid;

        internal static bool IsWebsite(string text) =>
            string.IsNullOrWhiteSpace(text) || WebsiteAddress.TryParse(text, out _);

        internal static void Watch(TextBox box, Func<string, bool> isValid = null)
        {
            isValid = isValid ?? IsLink;
            var field = (TextField)box;
            // The library would take the mark away on every key; here every key decides anew.
            field.ClearErrorOnTyping = false;
            Action check = () => field.ErrorText = isValid(field.Text) ? null : Loc.S("This is not a valid link.");
            field.TextChanged += (sender, args) => check();
            UIStyles.Localize(field, f => check());
        }
    }
}
