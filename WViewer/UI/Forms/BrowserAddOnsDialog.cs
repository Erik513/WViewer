using WViewer.Localization;
using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using ErikwnkWFUI;
using Microsoft.Web.WebView2.Core;
using WViewer.Diagnostics;
using WViewer.UI.Controls;
using WViewer.UI.Notifications;

namespace WViewer.UI.Forms
{
    internal static class BrowserAddOnsDialog
    {
        internal static async Task ShowAsync(Form owner, CoreWebView2Profile profile)
        {
            using (var dialog = UIStyles.Forms.CreateDialogStandard(Loc.S("Browser add-ons"), icon: SettingsSidebar.AppLogo))
            {
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(460, 160);
                dialog.ContentPanel.Padding = new Padding(12);
                var layout = UIStyles.TableLayoutPanels.CreateTransparent(1, 3);
                layout.Dock = DockStyle.Top;
                layout.Height = 104;
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
                var label = UIStyles.Labels.CreateStandard(Loc.S("Installed add-ons"));
                label.Dock = DockStyle.Fill;
                var items = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
                items.Dock = DockStyle.Fill;
                items.AccessibleName = Loc.S("Installed add-ons");

                var actions = UIStyles.FlowLayoutPanels.CreateTransparent();
                actions.AutoSize = false;
                actions.MinimumSize = Size.Empty;
                actions.Dock = DockStyle.Fill;
                var add = UIStyles.Buttons.CreateStandard(Loc.S("Add folder"), Loc.S("Install an unpacked add-on"), new Size(120, 32));
                var toggle = UIStyles.Buttons.CreateStandard(Loc.S("Enable"), Loc.S("Enable or disable the add-on"), new Size(100, 32));
                var remove = UIStyles.Buttons.CreateRed(Loc.S("Remove"), Loc.S("Remove the selected add-on"), new Size(100, 32));
                actions.Controls.Add(add);
                actions.Controls.Add(toggle);
                actions.Controls.Add(remove);
                layout.Controls.Add(label, 0, 0);
                layout.Controls.Add(items, 0, 1);
                layout.Controls.Add(actions, 0, 2);
                dialog.ContentPanel.Controls.Add(layout);
                bool busy = false;

                void UpdateActions()
                {
                    var selected = items.SelectedItem as AddOn;
                    toggle.Text = selected?.Extension.IsEnabled == true ? Loc.S("Disable") : Loc.S("Enable");
                    add.Enabled = !busy;
                    items.Enabled = !busy;
                    toggle.Enabled = remove.Enabled = !busy && selected != null;
                }

                async Task ReloadAsync(string selectedId = null)
                {
                    var extensions = await profile.GetBrowserExtensionsAsync();
                    if (dialog.IsDisposed)
                        return;

                    items.Items.Clear();
                    foreach (var extension in extensions)
                    {
                        // Parts of the browser itself (PDF viewer, clipboard) are not the user's to remove.
                        // The ad blocker has its switch in the settings, which would undo a change made here.
                        if (extension.Name.StartsWith("Microsoft ", StringComparison.Ordinal) || extension.Name == AdBlocker.Name)
                            continue;

                        int index = items.Items.Add(new AddOn(extension));
                        if (extension.Id == selectedId)
                            items.SelectedIndex = index;
                    }
                    if (items.SelectedIndex < 0 && items.Items.Count > 0)
                        items.SelectedIndex = 0;
                }

                async Task ChangeAsync(Func<Task> change)
                {
                    busy = true;
                    UpdateActions();
                    try
                    {
                        await change();
                    }
                    catch (Exception ex)
                    {
                        UiLog.LogError("Could not manage browser add-ons", ex);
                        if (!dialog.IsDisposed)
                            ErrorNotification.ShowError(Loc.S("The browser could not complete the add-on operation."), Loc.S("Browser add-ons"), dialog);
                    }
                    finally
                    {
                        busy = false;
                        if (!dialog.IsDisposed)
                            UpdateActions();
                    }
                }

                items.SelectedIndexChanged += (sender, args) => UpdateActions();
                dialog.FormClosing += (sender, args) =>
                {
                    if (busy && args.CloseReason == CloseReason.UserClosing)
                        args.Cancel = true;
                };
                add.Click += async (sender, args) =>
                {
                    using (var picker = new FolderBrowserDialog { Description = Loc.S("Select an unpacked add-on folder") })
                    {
                        if (picker.ShowDialog(dialog) != DialogResult.OK)
                            return;
                        if (!File.Exists(Path.Combine(picker.SelectedPath, "manifest.json")))
                        {
                            ErrorNotification.ShowWarning(Loc.S("The selected folder must contain a manifest.json file."), Loc.S("Browser add-ons"), dialog);
                            return;
                        }
                        if (!ErrorNotification.ShowConfirmation(
                            Loc.S("Install this add-on from the selected folder? It can access websites according to its permissions."),
                            Loc.S("Install browser add-on"), dialog))
                            return;
                        await ChangeAsync(async () =>
                        {
                            var extension = await profile.AddBrowserExtensionAsync(picker.SelectedPath);
                            await ReloadAsync(extension.Id);
                        });
                    }
                };
                toggle.Click += async (sender, args) =>
                {
                    if (items.SelectedItem is AddOn item)
                    {
                        await ChangeAsync(async () =>
                        {
                            await item.Extension.EnableAsync(!item.Extension.IsEnabled);
                            await ReloadAsync(item.Extension.Id);
                        });
                    }
                };
                remove.Click += async (sender, args) =>
                {
                    if (items.SelectedItem is AddOn item && ErrorNotification.ShowConfirmation(
                        Loc.S("Remove \"{0}\"?", item.Extension.Name), Loc.S("Browser add-ons"), dialog))
                    {
                        await ChangeAsync(async () =>
                        {
                            await item.Extension.RemoveAsync();
                            await ReloadAsync();
                        });
                    }
                };

                await ChangeAsync(() => ReloadAsync());
                if (!owner.IsDisposed && !owner.Disposing)
                    dialog.ShowDialog(owner);
            }
        }

        private sealed class AddOn
        {
            internal CoreWebView2BrowserExtension Extension { get; }
            internal AddOn(CoreWebView2BrowserExtension extension) => Extension = extension;
            public override string ToString() => Extension.IsEnabled ? Extension.Name : Extension.Name + " (" + Loc.S("disabled") + ")";
        }
    }
}
