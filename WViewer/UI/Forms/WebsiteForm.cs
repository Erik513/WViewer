using WViewer.Localization;
using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Forms;
using ErikwnkWFUI.Styles;
using Microsoft.Web.WebView2.WinForms;
using WViewer.Data.SystemServices;
using WViewer.Diagnostics;
using WViewer.Logic.Services;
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
        private readonly Button backButton;
        private readonly Button forwardButton;
        private readonly Button refreshButton;
        private readonly Button fullscreenButton;
        private readonly TableLayoutPanel toolbar;
        private readonly Timer toolbarTimer;
        private Uri currentAddress;
        private int toolbarLastUsed;
        private const int ToolbarButtonSize = 32;
        private const int ToolbarRevealHeight = 12;
        private const int ToolbarHideDelay = 500;
        private const uint RootWindow = 2;
        private static readonly UIButtonPreset ExpandPreset = new UIButtonPreset("\u2922");
        private static bool overlayHintShown;

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr window, uint flags);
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

            browser = new WebView2 { Dock = DockStyle.Fill };
            websiteContent = UIStyles.Panels.CreateDark();
            websiteContent.Controls.Add(browser);
            ContentPanel.Controls.Add(websiteContent);
            currentAddress = initialAddress;

            var buttonSize = new Size(ToolbarButtonSize, ToolbarButtonSize);
            toolbar = UIStyles.TableLayoutPanels.CreateDark(6, 1);
            toolbar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            toolbar.Bounds = new Rectangle(0, 0, ContentPanel.ClientSize.Width, ToolbarButtonSize + 12);
            toolbar.Padding = new Padding(6);
            toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            for (int index = 0; index < 4; index++)
                toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ToolbarButtonSize + 4));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ToolbarButtonSize));
            toolbar.Visible = false;

            settingsButton = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Settings, Loc.S("Window settings"), buttonSize);
            Loc.BindButtonToolTip(settingsButton, "Window settings");
            settingsButton.AccessibleName = Loc.S("Window settings");
            settingsButton.Click += (sender, args) =>
            {
                if (settingsSidebar == null)
                    ShowSizeSettings();
                else
                    CloseSizeSettings();
            };

            backButton = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Back, Loc.S("Back"), buttonSize);
            Loc.BindButtonToolTip(backButton, "Back");
            backButton.AccessibleName = Loc.S("Back");
            backButton.Click += (sender, args) =>
            {
                if (browser.CanGoBack)
                    browser.GoBack();
            };
            forwardButton = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Forward, Loc.S("Forward"), buttonSize);
            Loc.BindButtonToolTip(forwardButton, "Forward");
            forwardButton.AccessibleName = Loc.S("Forward");
            forwardButton.Click += (sender, args) =>
            {
                if (browser.CanGoForward)
                    browser.GoForward();
            };
            refreshButton = UIStyles.Buttons.CreateSymbol(UIStyles.Buttons.Presets.Settings.WithSymbol(UIStyles.Symbols.Refresh), Loc.S("Reload"), buttonSize);
            Loc.BindButtonToolTip(refreshButton, "Reload");
            refreshButton.AccessibleName = Loc.S("Reload");
            refreshButton.Click += (sender, args) => browser.CoreWebView2?.Reload();

            address = UIStyles.TextBoxes.CreateStandard("", Loc.S("Website address"));
            address.AccessibleName = Loc.S("Website address");
            address.AutoSize = false;
            address.Height = ToolbarButtonSize;
            address.Dock = DockStyle.Fill;
            address.Margin = new Padding(0, 0, 4, 0);
            DroppedTextReader.EnableLinkDrop(address, text =>
            {
                address.Text = text;
                OpenEditedAddress();
            });
            address.KeyDown += (sender, args) =>
            {
                if (args.KeyCode != Keys.Enter)
                    return;

                args.SuppressKeyPress = true;
                OpenEditedAddress();
            };
            fullscreenButton = UIStyles.Buttons.CreateSymbol(ExpandPreset, Loc.S("Enter fullscreen (F11)"), buttonSize);
            fullscreenButton.Click += (sender, args) => ToggleFullScreen();
            fullscreenButton.AccessibleName = Loc.S("Enter fullscreen");
            FullScreenChanged += (sender, args) =>
            {
                string label = Loc.S(FullScreen ? "Exit fullscreen" : "Enter fullscreen");
                UIStyles.Buttons.SetPreset(fullscreenButton, FullScreen ? UIStyles.Buttons.Presets.Restore : ExpandPreset, label + " (F11)");
                fullscreenButton.AccessibleName = label;
            };

            var buttons = new[] { settingsButton, backButton, forwardButton, refreshButton };
            for (int index = 0; index < buttons.Length; index++)
            {
                buttons[index].Margin = new Padding(0, 0, 4, 0);
                toolbar.Controls.Add(buttons[index], index, 0);
            }
            fullscreenButton.Margin = Padding.Empty;
            toolbar.Controls.Add(address, 4, 0);
            toolbar.Controls.Add(fullscreenButton, 5, 0);
            ContentPanel.Controls.Add(toolbar);

            toolbarTimer = new Timer { Interval = 100 };
            toolbarTimer.Tick += (sender, args) => UpdateToolbarVisibility();
            ApplySize(BuiltInFormats[0]);
            Shown += (sender, args) =>
            {
                toolbarTimer.Start();
                Navigate(initialAddress);
                if (!overlayHintShown)
                {
                    overlayHintShown = true;
                    ToastNotification.Show(Loc.S("Move the pointer to the top edge of the page to show the browser controls."), this);
                }
            };
            browser.CoreWebView2InitializationCompleted += (sender, args) =>
            {
                if (args.IsSuccess)
                    browser.CoreWebView2.HistoryChanged += (source, change) => UpdateNavigationButtons();
                UpdateNavigationButtons();
            };
            browser.KeyDown += (sender, args) =>
            {
                if (HandleBrowserShortcut(args.KeyData))
                {
                    args.Handled = true;
                    args.SuppressKeyPress = true;
                }
            };
            UpdateNavigationButtons();
            browser.SourceChanged += (sender, args) =>
            {
                if (WebsiteAddress.IsWebUri(browser.Source))
                {
                    currentAddress = browser.Source;
                    if (!address.ContainsFocus)
                        address.Text = currentAddress.AbsoluteUri;
                    Text = browser.Source.Host;
                }
            };
            browser.NavigationStarting += (sender, args) =>
            {
                args.Cancel = !Uri.TryCreate(args.Uri, UriKind.Absolute, out Uri target) || !WebsiteAddress.IsWebUri(target);
            };
            browser.NavigationCompleted += (sender, args) =>
            {
                UpdateNavigationButtons();
                if (!args.IsSuccess && args.WebErrorStatus != Microsoft.Web.WebView2.Core.CoreWebView2WebErrorStatus.OperationCanceled)
                    ToastNotification.Show(Loc.S("The website could not be loaded."), this);
            };
        }

        private void OpenEditedAddress()
        {
            if (!WebsiteAddress.TryParse(address.Text, out Uri uri))
            {
                ErrorNotification.ShowWarning(Loc.S("Enter a valid HTTP or HTTPS address."), Loc.S("Website"), this);
                return;
            }

            browser.Focus();
            Navigate(uri);
        }

        private async void Navigate(Uri uri)
        {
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
                ErrorNotification.ShowError(Loc.S("The browser could not be started. Check that the WebView2 Runtime is installed."), Loc.S("Website"), this);
            }
        }

        private void UpdateNavigationButtons()
        {
            backButton.Enabled = browser.CanGoBack;
            forwardButton.Enabled = browser.CanGoForward;
            refreshButton.Enabled = browser.CoreWebView2 != null;
        }

        private void UpdateToolbarVisibility()
        {
            if (WindowState == FormWindowState.Minimized)
            {
                toolbar.Hide();
                return;
            }

            Point cursorPosition = Cursor.Position;
            var position = ContentPanel.PointToClient(cursorPosition);
            int height = toolbar.Visible ? toolbar.Height : ToolbarRevealHeight;
            bool overToolbar = position.X >= 0 && position.X < ContentPanel.ClientSize.Width
                && position.Y >= 0 && position.Y < height
                && GetAncestor(WindowFromPoint(cursorPosition), RootWindow) == Handle;

            if ((Form.ActiveForm == this && address.ContainsFocus) || overToolbar)
            {
                ShowToolbar();
                return;
            }

            if (unchecked(Environment.TickCount - toolbarLastUsed) >= ToolbarHideDelay)
                toolbar.Hide();
        }

        private void ShowToolbar()
        {
            toolbarLastUsed = Environment.TickCount;
            if (!toolbar.Visible)
            {
                address.Text = currentAddress.AbsoluteUri;
                toolbar.BringToFront();
                toolbar.Show();
            }
        }

        private void ShowAddressEditor()
        {
            ShowToolbar();
            address.Focus();
            address.SelectAll();
        }

        private void ShowSizeSettings()
        {
            settingsSidebar = new SettingsSidebar("Window settings");

            var formats = UIStyles.ComboBoxes.CreateStandard(ComboBoxStyle.DropDownList);
            formats.AccessibleName = Loc.S("Window format");
            var sizeStore = WebsiteSizeStore.Default;
            foreach (var format in BuiltInFormats.Concat(sizeStore.Load()))
                formats.Items.Add(format);

            var width = UIStyles.NumericUpDowns.CreateStandard(320, 7680, value: Math.Max(320, Math.Min(7680, Width)));
            var height = UIStyles.NumericUpDowns.CreateStandard(240, 4320, value: Math.Max(240, Math.Min(4320, Height)));
            width.AccessibleName = Loc.S("Width in pixels");
            height.AccessibleName = Loc.S("Height in pixels");
            var mobile = UIStyles.CheckBoxes.CreateStandard(Loc.S("Mobile viewport"), mobileMode);
            var delete = UIStyles.Buttons.CreateRed(Loc.S("Delete saved format"), Loc.S("Delete the selected custom format"), new Size(100, 32));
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
                    || !ErrorNotification.ShowConfirmation(Loc.S("Delete format \"{0}\"?", selected.Name), Loc.S("Delete format"), this))
                    return;

                if (!sizeStore.Delete(selected.Name))
                {
                    ErrorNotification.ShowError(Loc.S("The format could not be deleted."), Loc.S("Window settings"), this);
                    return;
                }

                formats.Items.Remove(selected);
                delete.Enabled = false;
            };

            var name = UIStyles.TextBoxes.CreateStandard("", Loc.S("Format name"));
            name.AccessibleName = Loc.S("Custom format name");
            var apply = UIStyles.Buttons.CreatePrimary(Loc.S("Apply"), Loc.S("Apply window size"), new Size(100, 32));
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
                        ErrorNotification.ShowWarning(Loc.S("Choose a name other than Desktop, Tablet or Phone."), Loc.S("Window settings"), this);
                        return;
                    }

                    if (!sizeStore.Save(requestedSize))
                    {
                        ErrorNotification.ShowError(Loc.S("The window size could not be saved."), Loc.S("Window settings"), this);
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
            settingsSidebar.AddRow(apply);
            settingsSidebar.AddRow(delete);
            var addOns = UIStyles.Buttons.CreateStandard(Loc.S("Browser add-ons"), Loc.S("Manage browser add-ons"), new Size(100, 32));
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
                        ErrorNotification.ShowError(Loc.S("The browser add-ons could not be opened."), Loc.S("Browser add-ons"), this);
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
                    ErrorNotification.ShowWarning(Loc.S("The browser could not change its mobile viewport."), Loc.S("Window settings"), this);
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
            return HandleBrowserShortcut(keyData) || base.ProcessCmdKey(ref msg, keyData);
        }

        private bool HandleBrowserShortcut(Keys keyData)
        {
            if (keyData == Keys.F5)
            {
                browser.CoreWebView2?.Reload();
                return true;
            }

            if (keyData == (Keys.Control | Keys.L))
            {
                ShowAddressEditor();
                return true;
            }

            if (keyData == Keys.F11)
            {
                ToggleFullScreen();
                return true;
            }

            if (keyData != Keys.Escape)
                return false;

            if (address.ContainsFocus)
            {
                address.Text = currentAddress.AbsoluteUri;
                browser.Focus();
                toolbar.Hide();
                return true;
            }

            if (settingsSidebar?.ContainsFocus == true)
            {
                CloseSizeSettings();
                return true;
            }

            if (FullScreen)
            {
                FullScreen = false;
                return true;
            }

            return false;
        }

        private void ApplySize(WebsiteSize format)
        {
            var area = Screen.FromControl(this).WorkingArea;
            FullScreen = false;
            WindowState = FormWindowState.Normal;
            Size = new Size(Math.Min(format.Width, area.Width), Math.Min(format.Height, area.Height));
            Location = new Point(
                Math.Max(area.Left, Math.Min(Left, area.Right - Width)),
                Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                toolbarTimer?.Dispose();

            base.Dispose(disposing);
        }
    }
}
