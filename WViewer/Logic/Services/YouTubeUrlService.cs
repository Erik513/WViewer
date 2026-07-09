using System;
using WViewer.Logic.Interfaces;

namespace WViewer.Logic.Services
{
    public class YouTubeUrlService : IYouTubeUrlService
    {
        private const string DesktopBrowserUserAgentValue =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/121.0.0.0 Safari/537.36";

        public string DesktopBrowserUserAgent => DesktopBrowserUserAgentValue;

        public bool IsYouTubeUrl(string url)
        {
            return !string.IsNullOrEmpty(url) &&
                   (url.IndexOf("youtube.com", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    url.IndexOf("youtu.be", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public string ExtractVideoId(string url)
        {
            if (string.IsNullOrEmpty(url))
                return null;

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                string host = uri.Host ?? string.Empty;
                string path = uri.AbsolutePath.Trim('/');

                if (host.EndsWith("youtu.be", StringComparison.OrdinalIgnoreCase))
                    return CleanVideoId(path.Split('/')[0]);

                if (host.IndexOf("youtube.com", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string queryVideoId = GetQueryValue(uri.Query, "v");
                    if (!string.IsNullOrWhiteSpace(queryVideoId))
                        return CleanVideoId(queryVideoId);

                    string[] pathParts = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                    if (pathParts.Length >= 2 &&
                        (pathParts[0].Equals("embed", StringComparison.OrdinalIgnoreCase) ||
                         pathParts[0].Equals("shorts", StringComparison.OrdinalIgnoreCase) ||
                         pathParts[0].Equals("live", StringComparison.OrdinalIgnoreCase) ||
                         pathParts[0].Equals("v", StringComparison.OrdinalIgnoreCase)))
                    {
                        return CleanVideoId(pathParts[1]);
                    }
                }
            }

            if (url.IndexOf("watch?v=", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string[] parts = url.Split(new[] { "watch?v=" }, StringSplitOptions.None);
                if (parts.Length > 1)
                    return CleanVideoId(parts[1].Split('&')[0]);
            }
            else if (url.IndexOf("youtu.be/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string[] parts = url.Split(new[] { "youtu.be/" }, StringSplitOptions.None);
                if (parts.Length > 1)
                    return CleanVideoId(parts[1].Split('?')[0]);
            }
            else if (url.IndexOf("/embed/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string[] parts = url.Split(new[] { "/embed/" }, StringSplitOptions.None);
                if (parts.Length > 1)
                    return CleanVideoId(parts[1].Split('?')[0].Split('/')[0]);
            }

            return null;
        }

        public string BuildWatchUrl(string videoId)
        {
            string cleanVideoId = CleanVideoId(videoId);
            if (string.IsNullOrWhiteSpace(cleanVideoId))
                return string.Empty;

            return $"https://www.youtube.com/watch?v={Uri.EscapeDataString(cleanVideoId)}";
        }

        private static string GetQueryValue(string query, string key)
        {
            if (string.IsNullOrEmpty(query) || string.IsNullOrEmpty(key))
                return null;

            string trimmedQuery = query.TrimStart('?');
            string[] pairs = trimmedQuery.Split('&');
            foreach (string pair in pairs)
            {
                string[] keyValue = pair.Split(new[] { '=' }, 2);
                if (keyValue.Length == 2 && keyValue[0].Equals(key, StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(keyValue[1].Replace("+", " "));
            }

            return null;
        }

        private static string CleanVideoId(string videoId)
        {
            if (string.IsNullOrWhiteSpace(videoId))
                return null;

            return videoId.Trim().Split('&')[0].Split('?')[0].Split('/')[0];
        }

    }
}
