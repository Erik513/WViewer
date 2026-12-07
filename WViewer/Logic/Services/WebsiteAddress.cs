using System;

namespace WViewer.Logic.Services
{
    internal static class WebsiteAddress
    {
        /// <summary>
        /// Whether two addresses mean the same page: "http", "www." and a slash at the end make no difference, and a
        /// channel or video is the same on its page and in the player of its platform.
        /// </summary>
        internal static bool SamePage(string left, string right) => string.Equals(Plain(left), Plain(right), StringComparison.Ordinal);

        // What a streaming address shows, whatever its form; null for every other address.
        private static string Content(Uri uri, string host)
        {
            string[] path = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (host == "twitch.tv" || host == "m.twitch.tv" || host == "player.twitch.tv")
            {
                string video = Query(uri, "video") ?? (path.Length == 2 && path[0] == "videos" ? path[1] : null);
                if (video != null)
                    return "twitch video " + video.TrimStart('v');

                string channel = host == "player.twitch.tv" ? Query(uri, "channel") : path.Length == 1 ? path[0] : null;
                return channel == null ? null : "twitch " + channel.ToLowerInvariant();
            }

            if (host == "kick.com" || host == "player.kick.com")
                return path.Length == 1 ? "kick " + path[0].ToLowerInvariant() : null;

            string id = null;
            if (host == "youtu.be")
                id = path.Length == 1 ? path[0] : null;
            else if (host == "youtube.com" || host == "m.youtube.com" || host == "youtube-nocookie.com")
                id = Query(uri, "v") ?? (path.Length == 2 && (path[0] == "embed" || path[0] == "live") ? path[1] : null);
            return id == null ? null : "youtube video " + id;
        }

        private static string Query(Uri uri, string key)
        {
            foreach (string part in uri.Query.TrimStart('?').Split('&'))
            {
                if (part.Length > key.Length + 1 && part.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase))
                    return Uri.UnescapeDataString(part.Substring(key.Length + 1));
            }

            return null;
        }

        private static string Plain(string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri uri) || !IsWebUri(uri))
                return address ?? string.Empty;

            string host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host.Substring(4) : uri.Host;
            string content = Content(uri, host);
            if (content != null)
                return content;

            return host + ":" + (uri.IsDefaultPort ? "" : uri.Port.ToString()) + uri.AbsolutePath.TrimEnd('/') + uri.Query + uri.Fragment;
        }

        internal static bool TryParse(string input, out Uri uri)
        {
            string text = input?.Trim() ?? string.Empty;
            if (!text.Contains("://"))
                text = "https://" + text;

            return Uri.TryCreate(text, UriKind.Absolute, out uri) && IsWebUri(uri);
        }

        internal static bool IsWebUri(Uri uri)
        {
            return uri != null && uri.IsAbsoluteUri
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && !string.IsNullOrWhiteSpace(uri.Host);
        }
    }
}
