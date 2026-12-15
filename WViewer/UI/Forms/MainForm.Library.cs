using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ErikwnkWFUI;
using ErikwnkWFUI.Forms;
using TitleBarControl = ErikwnkWFUI.Controls.TitleBarControl;
using WViewer.Logic.Interfaces;
using WViewer.Localization;
using WViewer.Logic.Models;
using WViewer.Data.Repositories;
using WViewer.Logic.Services;
using WViewer.UI.Controls;
using WViewer.UI.Notifications;

namespace WViewer.UI.Forms
{
    // The settings sidebar and the pages for presets and quick links that it opens.
    public partial class MainForm
    {
        private void ToggleSettingsSidebar()
        {
            if (settingsSidebar?.Visible == true)
            {
                HideSettingsSidebar();
                return;
            }

            ShowSettingsSidebar();
        }

        private void ShowSettingsSidebar()
        {
            if (settingsSidebar == null)
            {
                settingsSidebar = new WorkspaceSettingsSidebar(streamLayoutService.SupportedLayouts, streamSiteService);
                settingsSidebar.EditRequested += ToggleLibrary;
                settingsSidebar.PresetChosen += name =>
                {
                    if (name != null)
                        LoadPresetViews(name);
                    else if (isPresetLoaded && SaveOrDiscardBeforeSwitch())
                        ReturnToStartupPage();

                    RefreshSettingsPresets();
                };
                settingsSidebar.SaveRequested += (sender, args) => SaveWindowAsPreset();
                settingsSidebar.LayoutSelected += SettingsForm_LayoutSelected;
                settingsSidebar.AddressSubmitted += SetViewAddress;
                settingsSidebar.TopMostChanged += topMost =>
                {
                    TopMost = topMost;
                    RememberWindow();
                };
                settingsSidebar.SetTopMost(TopMost);
                // The button of the views is grey until something differs from the stored preset (the sidebar is made late).
                UpdateSaveState();
                settingsSidebar.CloseRequested += (sender, args) => HideSettingsSidebar();
                settingsSidebar.SetFullscreenTarget(fullscreenTarget);
                settingsSidebar.SetHideTitleBar(hideTitleBar);
                settingsSidebar.HideTitleBarChanged += SetHideTitleBar;
                settingsSidebar.SetCoverTaskbar(maximizeCoversTaskbar);
                settingsSidebar.SetViewGaps(viewGaps);
                settingsSidebar.ViewGapsChanged += SetViewGaps;
                settingsSidebar.SetPlayerFullscreen(PlayerFullscreen);
                settingsSidebar.PlayerFullscreenChanged += SetPlayerFullscreen;
                settingsSidebar.SetAdBlocker(viewSettings.LoadAdBlocker());
                settingsSidebar.AdBlockerChanged += SetAdBlocker;
                settingsSidebar.CoverTaskbarChanged += SetMaximizeCoversTaskbar;
                settingsSidebar.FullscreenTargetChanged += target =>
                {
                    SetFullscreenTarget(target);
                    // With a preset it belongs to that preset, else it is the setting of all other windows.
                    if (isPresetLoaded)
                        RememberWindow();
                    else
                        viewSettings.SaveFullscreenTarget(target);
                };
                workspace.Controls.Add(settingsSidebar);
                CreateLibrary();
            }

            RefreshSettingsFormState();
            CompositionRoot.ShowPendingUpdate(settingsSidebar.VersionBar);

            settingsSidebar.Show();
        }

        private void HideSettingsSidebar()
        {
            settingsSidebar.Hide();
            HideLibrary();
            // Not into the page: a page that gets the focus from outside shows its keyboard aids ("skip to content").
            Focus();
        }

        private void RefreshSettingsFormState()
        {
            if (settingsSidebar == null)
                return;

            settingsSidebar.SetSelectedLayout(currentLayoutName);
            settingsSidebar.SetTopMost(TopMost);
            RefreshSettingsAddresses();
            RefreshSettingsPresets();
        }

        // The list of presets in the settings follows the order of the start page.
        private void RefreshSettingsPresets() =>
            settingsSidebar?.SetPresets(PresetOrder.Names(presetService.LoadPresets(), viewSettings.LoadPresetSort()), isPresetLoaded ? activePresetName : null);

        // What is to be seen in the views, as their panels show it.
        private void RefreshSettingsAddresses()
        {
            if (settingsSidebar == null || streamLayoutPanel == null)
                return;

            var addresses = streamUrls.Take(rows * columns).ToList();
            foreach (var cell in Cells())
            {
                if (cell.Tag is int slot && slot >= 0 && slot < addresses.Count)
                    addresses[slot] = cell.ShownAddress;
            }

            settingsSidebar.SetAddresses(addresses);
        }

        private void SetViewAddress(int slot, string input)
        {
            var cell = Cells().FirstOrDefault(item => item.Tag is int index && index == slot);
            if (cell == null)
                return;

            var result = urlValidator.ValidateAndRepairUrl(input, true);
            if (!result.IsValid)
            {
                ErrorNotification.ShowWarning(result.ErrorMessage, Loc.S("Invalid URL"), this);
                return;
            }

            cell.ApplyAddress(string.IsNullOrWhiteSpace(input) ? string.Empty : result.RepairedUrl);
            RefreshSettingsAddresses();
        }

        private void SettingsForm_LayoutSelected(StreamLayoutOption layout)
        {
            if (layout == null)
                return;

            ApplyLayoutSelection(layout);
        }

        private void ToggleLibrary(LibraryPage page)
        {
            if (libraryOpen && library.Page == page)
                HideLibrary();
            else
                ShowLibrary(page);
        }

        private void ShowLibrary(LibraryPage page)
        {
            // The pages edit what all windows share: open in one window at a time. What was typed there is saved first.
            foreach (var other in OtherWindows().Where(window => !window.InvokeRequired))
                other.HideLibrary();

            libraryOpen = true;
            library.ShowPage(page);
            ReloadLibrary();
            library.Show();
            library.BringToFront();
            settingsSidebar.SetEditable(false);
        }

        private void ReloadLibrary()
        {
            UpdateStreamUrlsList();
            library.Reload(isPresetLoaded ? activePresetName : null, currentLayoutName,
                streamUrls.Take(rows * columns).ToList());
        }

        private void HideLibrary()
        {
            if (!libraryOpen)
                return;

            library.Commit();
            libraryOpen = false;
            library.Hide();
            settingsSidebar.SetEditable(true);
            ApplyPresetChanges();
            UpdateStartPage();
        }

        private void CreateLibrary()
        {
            library = new LibraryView(presetService, streamSiteService, streamLayoutService.SupportedLayouts, viewSettings) { Visible = false };
            library.CloseRequested += (sender, args) => HideLibrary();
            library.LoadRequested += LoadPresetByName;
            library.PresetChanged += name =>
            {
                if (isPresetLoaded && string.Equals(activePresetName, name, StringComparison.OrdinalIgnoreCase))
                    activePresetStale = true;
            };
            library.PresetRenamed += (oldName, newName) =>
            {
                if (isPresetLoaded && string.Equals(activePresetName, oldName, StringComparison.OrdinalIgnoreCase))
                {
                    activePresetName = newName;
                    UpdateWindowTitle();
                }
            };
            workspaceContent.Controls.Add(library);
        }

        private void ManageSites(StreamSite site, bool delete)
        {
            ShowSettingsSidebar();
            ShowLibrary(LibraryPage.QuickLinks);
            // Without a link it is the page itself that is wanted.
            if (site != null)
                library.FocusSite(site, delete);
        }

        private void ManagePresets()
        {
            ShowSettingsSidebar();
            ShowLibrary(LibraryPage.Presets);
        }
    }
}
