using System.Linq;
using System;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using ErikwnkCore.Updater;
using ErikwnkWFUI.Controls;
using ErikwnkWFUI.Forms;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;
using WViewer.Logic.Services;
using WViewer.Data.Interfaces;
using WViewer.Data.Repositories;
using WViewer.Data.SystemServices;
using WViewer.UI.Forms;

namespace WViewer
{
    internal static class CompositionRoot
    {
        private static readonly IUrlValidator urlValidator = new UrlValidator();
        private static readonly IYouTubeUrlService youTubeUrlService = new YouTubeUrlService();
        private static readonly IPlayerUrlResolver playerUrlResolver = new PlayerUrlResolver(youTubeUrlService);
        private static readonly IStreamLayoutService streamLayoutService = new StreamLayoutService();
        private static readonly IPresetRepository presetRepository = new XmlPresetRepository();
        private static readonly IPresetService presetService = new PresetService(presetRepository, streamLayoutService);
        private static readonly IStreamSiteRepository streamSiteRepository = new XmlStreamSiteRepository();
        private static readonly IStreamSiteService streamSiteService = new StreamSiteService(streamSiteRepository, urlValidator);
        private static readonly IPowerManagementService powerManagementService = new SleepPreventer();

        // Reused across the app's whole lifetime, not created per check - a fresh
        // HttpClient per call is the well-known way to exhaust sockets under load.
        // Requires WViewer's GitHub repo/releases to be publicly readable: the check
        // request carries no auth token, so against a private repo it just fails
        // silently (AppUpdater swallows all errors) and no prompt is ever shown.
        private static readonly HttpClient updateHttpClient = new HttpClient();
        private static readonly AppUpdater appUpdater = new AppUpdater(
            "Erik513",
            "WViewer",
            updateHttpClient,
            updateHttpClient)
        {
            // "Skip this version": the library keeps it, a newer release asks again; the update button
            // of the settings sidebar always asks.
            RememberSkippedVersion = true,
            // An update ends the program without a chance to ask then: the windows ask before the download.
            BeforeUpdate = owner => SaveBeforeUpdate()
        };

        internal static bool SaveBeforeUpdate() =>
            Application.OpenForms.OfType<MainForm>().ToList().All(window => window.SaveOrDiscardChanges());

        // The most recent update check's result, or null - remembered so
        // CreateUpdateAvailableButtonIfAvailable can add a settings button
        // without checking again.
        private static UpdateCheckResult pendingUpdateResult;

        public static IPowerManagementService PowerManagementService => powerManagementService;

        /// <summary>
        /// Best-effort update check against WViewer's GitHub releases - looks for a
        /// release tagged newer than the running build with a .exe asset attached.
        /// Never throws and shows nothing if it fails or finds nothing newer. Shows
        /// the unprompted "update available" popup unless the user skipped that version
        /// - after that, the settings sidebar's update button
        /// (<see cref="CreateUpdateAvailableButtonIfAvailable"/>) brings the prompt back.
        /// </summary>
        public static async Task CheckForUpdatesAsync(Form owner)
        {
            Version currentVersion = Assembly.GetExecutingAssembly().GetName().Version;
            pendingUpdateResult = await appUpdater.CheckForUpdateAsync(currentVersion, TimeSpan.FromSeconds(5));

            if (pendingUpdateResult == null)
            {
                return;
            }

            if (appUpdater.IsSkipped(pendingUpdateResult))
            {
                return;
            }

            await appUpdater.ShowUpdatePromptAsync(pendingUpdateResult, currentVersion, owner, allowSkip: true);
        }

        /// <summary>
        /// Shows the update button in the version strip of a window when the last check (see
        /// <see cref="CheckForUpdatesAsync"/>) found a newer release; does nothing otherwise.
        /// </summary>
        public static void ShowPendingUpdate(VersionPanel versionBar)
        {
            if (pendingUpdateResult == null)
            {
                return;
            }

            versionBar.ShowUpdate(appUpdater, pendingUpdateResult, Assembly.GetExecutingAssembly().GetName().Version);
        }

        // The preset that was open last; the empty start page without one or when it is gone.
        private static StreamPreset LoadStartupPreset()
        {
            string last = new ViewSettingsStore().LoadLastPreset();
            return presetService.LoadPresets().FirstOrDefault(preset => string.Equals(preset.Name, last, StringComparison.OrdinalIgnoreCase))
                ?? StreamPreset.CreateEmptyStartupPreset();
        }

        public static ApplicationContext CreateApplicationContext()
        {
            var forms = new[]
            {
                CreateMainForm(LoadStartupPreset())
            };

            return new PresetApplicationContext(forms, powerManagementService);
        }

        public static MainForm CreateMainForm(StreamPreset preset)
        {
            return new MainForm(
                streamLayoutService,
                presetService,
                preset,
                urlValidator,
                youTubeUrlService,
                playerUrlResolver,
                streamSiteService);
        }
    }
}
