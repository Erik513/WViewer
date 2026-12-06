using System;
using System.Windows.Forms;
using ErikwnkCore;
using ErikwnkWFUI;

namespace WViewer.Localization
{
    /// <summary>
    /// The texts of WViewer in English and German. The English text is the key: <c>Loc.S("Delete preset")</c> returns it
    /// as it is, and the German table (<see cref="LocDe"/>) maps it to the German one. The current language is the
    /// one of the library (<c>UIStyles.Language</c>), so every switch of the language - in the sidebar, or anywhere
    /// else - changes the texts of WViewer too.
    /// <para>
    /// Texts that stay on a control (labels, tooltips, button texts) are given through <see cref="Bind"/> /
    /// <see cref="BindToolTip"/> so they follow a switch; texts that are made when they are shown (dialogs, toasts)
    /// are simply asked with <see cref="S(string)"/>. A text with values uses {0}, {1} ... in both languages.
    /// </para>
    /// </summary>
    internal static class Loc
    {
        static Loc()
        {
            AppLocalization.Register(AppLanguage.German, LocDe.Texts);
        }

        /// <summary>The text in the current language (the English text when there is no German one).</summary>
        internal static string S(string english) => AppLocalization.Get(english);

        /// <summary>The text with {0}, {1} ... replaced by the values.</summary>
        internal static string S(string english, params object[] args) => AppLocalization.Get(english, args);

        /// <summary>Asks the text each time: for controls that must follow the language.</summary>
        internal static Func<string> F(string english) => () => S(english);

        /// <summary>Sets <c>Text</c> of the control now and after every switch of the language.</summary>
        internal static T Bind<T>(T control, string english) where T : Control
        {
            return UIStyles.Localize(control, F(english));
        }

        /// <summary>Sets the tooltip of a library button now and after every switch of the language.</summary>
        internal static Button BindButtonToolTip(Button button, string english)
        {
            return UIStyles.Localize(button, b => UIStyles.Buttons.UpdateTooltip(b, S(english)));
        }

        /// <summary>Sets the text of a tooltip component for a control now and after every switch of the language.</summary>
        internal static T BindToolTip<T>(ToolTip toolTip, T control, string english) where T : Control
        {
            return UIStyles.Localize(control, c => toolTip.SetToolTip(c, S(english)));
        }
    }
}
