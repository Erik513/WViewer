using System;
using System.Linq;

namespace WViewer.Logic.Services
{
    /// <summary>
    /// A short name for an address, with the channel where the address has one: "Twitch · eliasn97" instead of a long
    /// player link.
    /// </summary>
    internal static class PageName
    {
        /// <summary>Between the site and the channel.</summary>
        internal const string Separator = " · ";

        // Pages of the sites themselves, whose first part of the path is no channel.
        private static readonly string[] NoChannel =
            { "directory", "downloads", "search", "settings", "videos", "watch", "results", "feed", "browse", "categories", "embed", "playlist", "shorts", "live" };

        internal static string From(string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri uri) || uri.Host.Length == 0)
                return address ?? string.Empty;

            string host = uri.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.Host.Substring(4) : uri.Host;
            string[] path = uri.AbsolutePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(Uri.UnescapeDataString).ToArray();
            string first = path.FirstOrDefault();
            string channel = first == null || NoChannel.Contains(first.ToLowerInvariant()) ? null : first;

            if (IsSite(host, "twitch.tv"))
                return Join(Query(uri, "channel") ?? (host.StartsWith("player.", StringComparison.OrdinalIgnoreCase) ? null : channel), "Twitch");
            if (IsSite(host, "kick.com"))
                return Join(channel, "Kick");
            if (IsSite(host, "youtube.com") || IsSite(host, "youtu.be"))
            {
                // Only these forms name a channel; a video link has just its number.
                string name = channel != null && channel.StartsWith("@") ? channel
                    : path.Length > 1 && (first == "c" || first == "user") ? path[1] : null;
                return Join(name, "YouTube");
            }

            return first == null ? host : Join(path.Last(), host);
        }

        /// <summary>The front page of the platform of a web address, where its logo is; null for anything else.</summary>
        internal static string Home(string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri uri) || !WebsiteAddress.IsWebUri(uri))
                return null;

            if (IsSite(uri.Host, "twitch.tv"))
                return "https://www.twitch.tv/";
            if (IsSite(uri.Host, "youtube.com") || IsSite(uri.Host, "youtu.be"))
                return "https://www.youtube.com/";
            if (IsSite(uri.Host, "kick.com"))
                return "https://kick.com/";
            return uri.GetLeftPart(UriPartial.Authority) + "/";
        }

        private static bool IsSite(string host, string site) =>
            host.Equals(site, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + site, StringComparison.OrdinalIgnoreCase);

        private static string Join(string name, string site) => string.IsNullOrWhiteSpace(name) ? site : site + Separator + name;

        private static string Query(Uri uri, string key) => uri.Query.TrimStart('?').Split('&')
            .Select(part => part.Split(new[] { '=' }, 2))
            .Where(pair => pair.Length == 2 && pair[0].Equals(key, StringComparison.OrdinalIgnoreCase) && pair[1].Length > 0)
            .Select(pair => Uri.UnescapeDataString(pair[1]))
            .FirstOrDefault();
    }
}
