using System;
using WViewer.Logic.Interfaces;

namespace WViewer.Logic.Services
{
    public class PlayerUrlResolver : IPlayerUrlResolver
    {
        private readonly IYouTubeUrlService youTubeUrlService;

        public PlayerUrlResolver(IYouTubeUrlService youTubeUrlService)
        {
            this.youTubeUrlService = youTubeUrlService;
        }

        public bool TryResolvePlayerUrl(string url, out string playerUrl)
        {
            playerUrl = string.Empty;

            if (string.IsNullOrWhiteSpace(url) ||
                !Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (TryResolveTwitch(uri, out playerUrl) ||
                TryResolveYouTube(url, out playerUrl) ||
                TryResolveKick(uri, out playerUrl))
            {
                return true;
            }

            return false;
        }

        private bool TryResolveTwitch(Uri uri, out string playerUrl)
        {
            playerUrl = string.Empty;

            // The player pages themselves are not turned into a player again.
            if (!IsHost(uri, "twitch.tv") || IsHost(uri, "player.twitch.tv") || IsHost(uri, "clips.twitch.tv") && uri.AbsolutePath.StartsWith("/embed", StringComparison.OrdinalIgnoreCase))
                return false;

            // twitch.tv/<channel>/clip/<clip> and twitch.tv/moderator/<channel> name their target in the second place.
            string[] parts = GetPathParts(uri);
            if (parts.Length >= 3 && parts[1].Equals("clip", StringComparison.OrdinalIgnoreCase))
                uri = new Uri("https://www.twitch.tv/clip/" + parts[2]);
            else if (parts.Length >= 2 && parts[0].Equals("moderator", StringComparison.OrdinalIgnoreCase))
                uri = new Uri("https://www.twitch.tv/" + parts[1]);
            else if (parts.Length >= 1 && IsHost(uri, "clips.twitch.tv"))
                uri = new Uri("https://www.twitch.tv/clip/" + parts[0]);

            string[] pathParts = GetPathParts(uri);
            if (pathParts.Length == 0)
                return false;

            if (pathParts[0].Equals("videos", StringComparison.OrdinalIgnoreCase) &&
                pathParts.Length >= 2)
            {
                string videoId = CleanSegment(pathParts[1]);
                if (string.IsNullOrWhiteSpace(videoId))
                    return false;

                if (!videoId.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                    videoId = "v" + videoId;

                playerUrl = $"https://player.twitch.tv/?video={Uri.EscapeDataString(videoId)}&parent=twitch.tv&autoplay=true";
                return true;
            }

            if (pathParts[0].Equals("clip", StringComparison.OrdinalIgnoreCase) &&
                pathParts.Length >= 2)
            {
                string clipSlug = CleanSegment(pathParts[1]);
                if (string.IsNullOrWhiteSpace(clipSlug))
                    return false;

                playerUrl = $"https://clips.twitch.tv/embed?clip={Uri.EscapeDataString(clipSlug)}&parent=twitch.tv&autoplay=true";
                return true;
            }

            string channel = CleanSegment(pathParts[0]);
            if (string.IsNullOrWhiteSpace(channel) || IsTwitchSystemPath(channel))
                return false;

            playerUrl = $"https://player.twitch.tv/?channel={Uri.EscapeDataString(channel)}&parent=twitch.tv&autoplay=true";
            return true;
        }

        private bool TryResolveYouTube(string url, out string playerUrl)
        {
            playerUrl = string.Empty;

            if (!youTubeUrlService.IsYouTubeUrl(url))
                return false;

            string videoId = youTubeUrlService.ExtractVideoId(url);
            if (string.IsNullOrWhiteSpace(videoId))
                return false;

            playerUrl = youTubeUrlService.BuildWatchUrl(videoId) + "&autoplay=1";
            return true;
        }

        private bool TryResolveKick(Uri uri, out string playerUrl)
        {
            playerUrl = string.Empty;

            if (!IsHost(uri, "kick.com"))
                return false;

            string[] pathParts = GetPathParts(uri);
            if (pathParts.Length == 0)
                return false;

            string channel = CleanSegment(pathParts[0]);
            if (string.IsNullOrWhiteSpace(channel) || IsKickSystemPath(channel))
                return false;

            playerUrl = $"https://player.kick.com/{Uri.EscapeDataString(channel)}";
            return true;
        }

        private static bool IsHost(Uri uri, string host)
        {
            string currentHost = uri.Host ?? string.Empty;
            return currentHost.Equals(host, StringComparison.OrdinalIgnoreCase) ||
                   currentHost.EndsWith("." + host, StringComparison.OrdinalIgnoreCase);
        }

        private static string[] GetPathParts(Uri uri)
        {
            return uri.AbsolutePath
                .Trim('/')
                .Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static string CleanSegment(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment))
                return string.Empty;

            return segment.Trim().Split('?')[0].Split('#')[0];
        }

        private static bool IsTwitchSystemPath(string segment)
        {
            return segment.Equals("directory", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("downloads", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("jobs", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("p", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("popout", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("settings", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("subscriptions", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsKickSystemPath(string segment)
        {
            return segment.Equals("about", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("browse", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("categories", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("dashboard", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("privacy", StringComparison.OrdinalIgnoreCase) ||
                   segment.Equals("terms-of-service", StringComparison.OrdinalIgnoreCase);
        }
    }
}
