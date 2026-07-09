using System.Windows.Forms;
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

        public static IPowerManagementService PowerManagementService => powerManagementService;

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
