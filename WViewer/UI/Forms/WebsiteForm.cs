using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Forms;
using Microsoft.Web.WebView2.WinForms;
using WViewer.Data.SystemServices;
using WViewer.Diagnostics;
using WViewer.UI.Controls;
using WViewer.UI.Notifications;

namespace WViewer.UI.Forms
{
    internal sealed class WebsiteForm : AppForm
    {
        private readonly TextBox address;
        private readonly WebView2 browser;
        private readonly Panel websiteContent;
        private readonly Button settingsButton;
        private SettingsSidebar settingsSidebar;
        private bool mobileMode;
        private static readonly WebsiteSize[] BuiltInFormats =
        {
            new WebsiteSize { Name = "Desktop", Width = 1200, Height = 760 },
            new WebsiteSize { Name = "Tablet", Width = 768, Height = 900, Mobile = true },
            new WebsiteSize { Name = "Phone", Width = 390, Height = 760, Mobile = true }
        };

        internal WebsiteForm(Uri initialAddress) : base(FormOptions.CreateStandard(
            "WViewer", icon: SettingsSidebar.AppLogo))
        {
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(320, 240);

            var toolbar = UIStyles.TableLayoutPanels.CreateDark(3, 1);
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 44;
            toolbar.Padding = new Padding(8, 6, 8, 6);
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 32));
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            address = UIStyles.TextBoxes.CreateStandard(initialAddress.AbsoluteUri, "Website address");
            address.AccessibleName = "Website address";
            address.Dock = DockStyle.Fill;
            address.Margin = new Padding(0, 0, 8, 0);
            address.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter)
                    return;

                args.SuppressKeyPress = true;
                Navigate();
            };

            var go = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Forward, "Open address", new Size(32, 32));
            go.AccessibleName = "Open address";
            go.Margin = Padding.Empty;
            go.Click += (sender, args) => Navigate();
            settingsButton = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Settings, "Window settings", new Size(32, 32));
            settingsButton.AccessibleName = "Window settings";
            settingsButton.Margin = Padding.Empty;
            settingsButton.Click += (sender, args) =>
            {
                if (settingsSidebar == null)
                    ShowSizeSettings();
                else
                    CloseSizeSettings();
            };
            toolbar.Controls.Add(settingsButton, 0, 0);
            toolbar.Controls.Add(address, 1, 0);
            toolbar.Controls.Add(go, 2, 0);

            browser = new WebView2 { Dock = DockStyle.Fill };
            websiteContent = UIStyles.Panels.CreateDark();
            websiteContent.Controls.Add(browser);
            ContentPanel.Controls.Add(websiteContent);
            ContentPanel.Controls.Add(toolbar);

            ApplySize(BuiltInFormats[0]);
            Shown += (sender, args) => Navigate();
            browser.SourceChanged += (sender, args) =>
            {
                if (browser.Source != null && IsWebsite(browser.Source))
                {
                    address.Text = browser.Source.AbsoluteUri;
                    Text = browser.Source.Host;
                }
            };
            browser.NavigationStarting += (sender, args) =>
            {
                args.Cancel = !Uri.TryCreate(args.Uri, UriKind.Absolute, out Uri target) || !IsWebsite(target);
            };
            browser.NavigationCompleted += (sender, args) =>
            {
                if (!args.IsSuccess && args.WebErrorStatus != Microsoft.Web.WebView2.Core.CoreWebView2WebErrorStatus.OperationCanceled)
                    ToastNotification.Show("The website could not be loaded.", this);
            };
        }

        internal static bool TryGetAddress(string input, out Uri uri)
        {
            string text = input?.Trim() ?? string.Empty;
            if (!text.Contains("://"))
                text = "https://" + text;

            return Uri.TryCreate(text, UriKind.Absolute, out uri) && IsWebsite(uri);
        }

        private static bool IsWebsite(Uri uri)
        {
            return (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && !string.IsNullOrWhiteSpace(uri.Host);
        }

        private async void Navigate()
        {
            if (!TryGetAddress(address.Text, out Uri uri))
            {
                ErrorNotification.ShowWarning("Enter a valid HTTP or HTTPS address.", "Website", this);
                return;
            }

            try
            {
                await BrowserEnvironment.InitializeAsync(browser);
                if (!IsDisposed && !Disposing)
                    browser.CoreWebView2.Navigate(uri.AbsoluteUri);
            }
            catch (Exception ex)
            {
                if (IsDisposed || Disposing)
                    return;

                UiLog.LogError("Could not open website window", ex);
                ErrorNotification.ShowError("The browser could not be started. Check that the WebView2 Runtime is installed.", "Website", this);
            }
        }

        private void ShowSizeSettings()
        {
            settingsSidebar = new SettingsSidebar("Window settings");
            settingsSidebar.CloseRequested += (sender, args) => CloseSizeSettings();

            var formats = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            formats.AccessibleName = "Window format";
            var sizeStore = WebsiteSizeStore.Default;
            foreach (var format in BuiltInFormats.Concat(sizeStore.Load()))
                formats.Items.Add(format);

            var width = UIStyles.NumericUpDowns.CreateStandard(320, 7680, value: Math.Max(320, Math.Min(7680, Width)));
            var height = UIStyles.NumericUpDowns.CreateStandard(240, 4320, value: Math.Max(240, Math.Min(4320, Height)));
            width.AccessibleName = "Width in pixels";
            height.AccessibleName = "Height in pixels";
            var mobile = UIStyles.CheckBoxes.CreateStandard("Mobile viewport", mobileMode);
            var delete = UIStyles.Buttons.CreateRed("Delete saved format", "Delete the selected custom format", new Size(100, 32));
            delete.Enabled = false;
            formats.SelectedIndexChanged += (sender, args) =>
            {
                delete.Enabled = formats.SelectedItem is WebsiteSize selected && !BuiltInFormats.Contains(selected);
            };
            formats.SelectionChangeCommitted += (sender, args) =>
            {
                if (formats.SelectedItem is WebsiteSize format)
                {
                    width.Value = format.Width;
                    height.Value = format.Height;
                    mobile.Checked = format.Mobile;
                }
            };
            delete.Click += (sender, args) =>
            {
                if (!(formats.SelectedItem is WebsiteSize selected) || BuiltInFormats.Contains(selected)
                    || !ErrorNotification.ShowConfirmation($"Delete format \"{selected.Name}\"?", "Delete format", this))
                    return;

                if (!sizeStore.Delete(selected.Name))
                {
                    ErrorNotification.ShowError("The format could not be deleted.", "Window settings", this);
                    return;
                }

                formats.Items.Remove(selected);
                delete.Enabled = false;
            };

            var name = UIStyles.TextBoxes.CreateStandard("", "Format name");
            name.AccessibleName = "Custom format name";
            var apply = UIStyles.Buttons.CreatePrimary("Apply", "Apply window size", new Size(100, 32));
            apply.Click += async (sender, args) =>
            {
                var requestedSize = new WebsiteSize
                {
                    Name = name.Text.Trim(), Width = (int)width.Value, Height = (int)height.Value, Mobile = mobile.Checked
                };
                if (requestedSize.Name.Length != 0)
                {
                    if (BuiltInFormats.Any(item => string.Equals(item.Name, requestedSize.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        ErrorNotification.ShowWarning("Choose a name other than Desktop, Tablet or Phone.", "Window settings", this);
                        return;
                    }

                    if (!sizeStore.Save(requestedSize))
                    {
                        ErrorNotification.ShowError("The window size could not be saved.", "Window settings", this);
                        return;
                    }
                }

                CloseSizeSettings();
                ApplySize(requestedSize);
                await ApplyMobileModeAsync(requestedSize.Mobile);
            };

            settingsSidebar.AddField("Format", formats);
            settingsSidebar.AddField("Width (px)", width);
            settingsSidebar.AddField("Height (px)", height);
            settingsSidebar.AddRow(mobile);
            settingsSidebar.AddField("Save as (optional)", name);
            settingsSidebar.AddRow(UIStyles.Panels.CreateTransparent(), 8);
            settingsSidebar.AddRow(apply);
            settingsSidebar.AddRow(UIStyles.Panels.CreateTransparent(), 6);
            settingsSidebar.AddRow(delete);
            settingsSidebar.AddRow(UIStyles.Panels.CreateTransparent(), 8);
            var addOns = UIStyles.Buttons.CreateStandard("Browser add-ons", "Manage browser add-ons", new Size(100, 32));
            addOns.Click += async (sender, args) =>
            {
                addOns.Enabled = false;
                try
                {
                    await BrowserEnvironment.InitializeAsync(browser);
                    if (!IsDisposed && !Disposing && !addOns.IsDisposed)
                        await BrowserAddOnsDialog.ShowAsync(this, browser.CoreWebView2.Profile);
                }
                catch (Exception ex)
                {
                    if (!IsDisposed && !Disposing)
                    {
                        UiLog.LogError("Could not open browser add-ons", ex);
                        ErrorNotification.ShowError("The browser add-ons could not be opened.", "Browser add-ons", this);
                    }
                }
                finally
                {
                    if (!addOns.IsDisposed)
                        addOns.Enabled = true;
                }
            };
            settingsSidebar.AddRow(addOns);
            websiteContent.Controls.Add(settingsSidebar);
            formats.Focus();
        }

        private async System.Threading.Tasks.Task ApplyMobileModeAsync(bool enabled)
        {
            if (mobileMode == enabled)
                return;

            settingsButton.Enabled = false;
            try
            {
                await BrowserEnvironment.InitializeAsync(browser);
                if (IsDisposed || Disposing)
                    return;

                var core = browser.CoreWebView2;
                if (enabled)
                    await core.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride",
                        "{\"width\":0,\"height\":0,\"deviceScaleFactor\":0,\"mobile\":true}");
                else
                    await core.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride", "{}");

                await core.CallDevToolsProtocolMethodAsync("Emulation.setTouchEmulationEnabled",
                    enabled ? "{\"enabled\":true}" : "{\"enabled\":false}");
                mobileMode = enabled;
            }
            catch (Exception ex)
            {
                if (!IsDisposed && !Disposing)
                {
                    UiLog.LogError("Could not change mobile viewport", ex);
                    ErrorNotification.ShowWarning("The browser could not change its mobile viewport.", "Window settings", this);
                }
            }
            finally
            {
                if (!IsDisposed && !Disposing)
                    settingsButton.Enabled = true;
            }
        }

        private void CloseSizeSettings()
        {
            var previousSidebar = settingsSidebar;
            settingsSidebar = null;
            previousSidebar.Dispose();
            settingsButton.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && settingsSidebar?.ContainsFocus == true)
            {
                CloseSizeSettings();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ApplySize(WebsiteSize format)
        {
            var area = Screen.FromControl(this).WorkingArea;
            WindowState = FormWindowState.Normal;
            Size = new Size(Math.Min(format.Width, area.Width), Math.Min(format.Height, area.Height));
            Location = new Point(
                Math.Max(area.Left, Math.Min(Left, area.Right - Width)),
                Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        }
    }
}
