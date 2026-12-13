using System;
using System.Drawing;
using System.Windows.Forms;
using ErikwnkWFUI;
using WViewer.Localization;
using WViewer.Logic.Models;
using WViewer.UI.Forms;
using Label = System.Windows.Forms.Label;
using TextBox = System.Windows.Forms.TextBox;

namespace WViewer.UI.Controls
{
    /// <summary>The window in which a quick link is added or changed: its name and its address, each in a wide field.</summary>
    internal static class QuickLinkEditDialog
    {
        /// <summary>
        /// True when the link was saved. <paramref name="trySave"/> stores it and returns the problem, or null; a problem
        /// is shown in the window, which stays open.
        /// </summary>
        internal static bool Show(Control owner, StreamSite site, bool isNew, Func<StreamSite, string> trySave)
        {
            bool saved = false;
            using (var dialog = UIStyles.Forms.CreateDialogStandard(Loc.S(isNew ? "New quick link" : "Edit quick link"), icon: SettingsSidebar.AppLogo))
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(520, 290);
                dialog.ContentPanel.Padding = new Padding(16);

                var name = LibraryControls.CreateField(site?.Name ?? string.Empty, "Site name");
                var url = UIStyles.TextBoxes.CreateStandard(site?.Url ?? string.Empty, "https://example.com/");
                DroppedTextReader.EnableLinkDrop(url, dropped =>
                {
                    url.Text = dropped;
                    if (string.IsNullOrWhiteSpace(name.Text))
                        name.Focus();
                }, allowFiles: true);
                LinkValidation.Watch(url);
                PlaceholderRefit.Apply(url);
                foreach (var field in new[] { name, url })
                {
                    field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                    field.Margin = new Padding(0, 0, 0, 12);
                }

                var problem = LibraryControls.CreateText(string.Empty);
                problem.MaximumSize = new Size(480, 0);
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

                    saved = true;
                    dialog.DialogResult = DialogResult.OK;
                    dialog.Close();
                };
                LibraryControls.OnEnter(name, save);
                LibraryControls.OnEnter(url, save);

                var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = Padding.Empty, Anchor = AnchorStyles.Right };
                buttons.Controls.Add(LibraryControls.TextButton(Loc.S("Save"), save, primary: true));
                var cancel = LibraryControls.TextButton(Loc.S("Cancel"), () => dialog.Close());
                cancel.Margin = Padding.Empty;
                buttons.Controls.Add(cancel);

                var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = Color.Transparent };
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                void Add(Control control)
                {
                    table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    table.Controls.Add(control, 0, table.RowCount++);
                }

                Control Heading(string english)
                {
                    var text = LibraryControls.CreateText(Loc.S(english));
                    text.Margin = new Padding(0, 0, 0, 4);
                    UIStyles.Colors.Follow(text, () => text.ForeColor = UIStyles.Colors.TextSecondary);
                    return text;
                }

                Add(Heading("Name"));
                Add(name);
                Add(Heading("Address"));
                Add(url);
                Add(problem);
                Add(buttons);
                dialog.ContentPanel.Controls.Add(table);
                dialog.Shown += (sender, args) => (isNew ? url : name).Focus();

                if (owner != null && !owner.IsDisposed)
                    dialog.ShowDialog(owner.FindForm());
                else
                    dialog.ShowDialog();
            }

            return saved;
        }
    }
}
