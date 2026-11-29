using System;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using ErikwnkCore.Updater;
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
            updateHttpClient);

        // The most recent update check's result, or null - remembered so
        // CreateUpdateAvailableButtonIfAvailable can add a settings button
        // without checking again.
        private static UpdateCheckResult pendingUpdateResult;

        public static IPowerManagementService PowerManagementService => powerManagementService;

        /// <summary>
        /// Best-effort update check against WViewer's GitHub releases - looks for a
        /// release tagged newer than the running build with a .exe asset attached.
        /// Never throws and shows nothing if it fails or finds nothing newer. Shows
        /// the unprompted "update available" popup only once per version (see
        /// <see cref="UpdateNotificationStore"/>) - after that, the settings
        /// screen's update button (<see cref="CreateUpdateAvailableButtonIfAvailable"/>)
        /// is the only way to bring the prompt back up.
        /// </summary>
        public static async Task CheckForUpdatesAsync(Form owner)
        {
            Version currentVersion = Assembly.GetExecutingAssembly().GetName().Version;
            pendingUpdateResult = await appUpdater.CheckForUpdateAsync(currentVersion, TimeSpan.FromSeconds(5));

            if (pendingUpdateResult == null)
            {
                return;
            }

            string latestVersionText = pendingUpdateResult.LatestVersion.ToString();
            if (string.Equals(UpdateNotificationStore.LoadLastNotifiedVersion(), latestVersionText, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            UpdateNotificationStore.SaveLastNotifiedVersion(latestVersionText);
            await appUpdater.ShowUpdatePromptAsync(pendingUpdateResult, currentVersion, owner);
        }

        /// <summary>
        /// A ready-to-add update button for the settings screen, or null if the
        /// last check (see <see cref="CheckForUpdatesAsync"/>) hasn't run yet or
        /// found nothing newer.
        /// </summary>
        public static Button CreateUpdateAvailableButtonIfAvailable(Form owner)
        {
            if (pendingUpdateResult == null)
            {
                return null;
            }

            Version currentVersion = Assembly.GetExecutingAssembly().GetName().Version;
            return appUpdater.CreateUpdateAvailableButton(pendingUpdateResult, currentVersion, owner);
        }

        public static ApplicationContext CreateApplicationContext()
        {
            var forms = new[]
            {
                CreateMainForm(StreamPreset.CreateEmptyStartupPreset())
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
