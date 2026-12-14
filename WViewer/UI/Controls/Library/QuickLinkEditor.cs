using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Models;
using Label = System.Windows.Forms.Label;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>A quick link added or changed in the place of the list: its name and its address, each in a wide field.</summary>
    internal sealed class QuickLinkEditor : TableLayoutPanel
    {
        internal QuickLinkEditor(StreamSite site, bool isNew, Func<StreamSite, string> trySave, Action saved, Action cancel)
        {
            LibraryControls.Setup(this, 100f);
            Name = nameof(QuickLinkEditor);

            var name = LibraryControls.CreateField(site?.Name ?? string.Empty, "Site name");
            var url = UIStyles.TextBoxes.CreateStandard(site?.Url ?? string.Empty, "https://example.com/");
            LinkDrag.EnableSource(url);
            LinkDrag.EnableTarget(url, dropped =>
            {
                url.Text = dropped;
                if (string.IsNullOrWhiteSpace(name.Text))
                    name.Focus();
            }, null);
            LinkValidation.Watch(url);
            PlaceholderRefit.Apply(url);
            foreach (var field in new[] { name, url })
            {
                field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                field.Margin = new Padding(0, 0, 0, 16);
            }

            var problem = LibraryControls.CreateText(string.Empty);
            problem.Margin = new Padding(0, 0, 0, 8);
            UIStyles.Colors.Follow(problem, () => problem.ForeColor = UIStyles.Colors.RedLight);

            Action save = () =>
            {
                if (string.IsNullOrWhiteSpace(url.Text))
                {
                    problem.Text = Loc.S("Enter a valid HTTP or HTTPS address.");
                    url.Focus();
                    return;
                }

                string failure = trySave(new StreamSite(name.Text.Trim(), url.Text.Trim()));
                if (failure != null)
                {
                    problem.Text = failure;
                    return;
                }

                saved();
            };
            LibraryControls.OnEnter(name, save);
            LibraryControls.OnEnter(url, save);

            var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = Padding.Empty };
            buttons.Controls.Add(LibraryControls.TextButton(Loc.S("Save"), save, primary: true));
            buttons.Controls.Add(LibraryControls.TextButton(Loc.S("Cancel"), cancel));

            Controls.Add(Heading("Name"));
            Controls.Add(name);
            Controls.Add(Heading("Address"));
            Controls.Add(url);
            Controls.Add(problem);
            Controls.Add(buttons);
            HandleCreated += (sender, args) => BeginInvoke(new Action(() => (isNew ? url : name).Focus()));
        }

        private static Label Heading(string english)
        {
            var text = LibraryControls.CreateText(Loc.S(english));
            text.Margin = new Padding(0, 0, 0, 4);
            UIStyles.Colors.Follow(text, () => text.ForeColor = UIStyles.Colors.TextSecondary);
            return text;
        }
    }
}
