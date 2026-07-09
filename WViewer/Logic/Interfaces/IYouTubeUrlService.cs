namespace WViewer.Logic.Interfaces
{
    public interface IYouTubeUrlService
    {
        string DesktopBrowserUserAgent { get; }
        bool IsYouTubeUrl(string url);
        string ExtractVideoId(string url);
        string BuildWatchUrl(string videoId);
    }
}
