using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WViewer
{
    public static class StreamHelper
    {
        public static string ConvertToEmbedUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return null;

            try
            {
                url = url.Trim();

                // YouTube Watch
                if (url.Contains("youtube.com/watch"))
                {
                    var parts = url.Split(new[] { "v=" }, StringSplitOptions.None);
                    if (parts.Length > 1)
                    {
                        var videoId = parts[1].Split('&')[0];
                        if (!string.IsNullOrEmpty(videoId))
                            return $"https://www.youtube.com/embed/{videoId}?autoplay=1&controls=1";
                    }
                }

                // YouTube Shorts
                else if (url.Contains("youtube.com/shorts/"))
                {
                    var parts = url.Split(new[] { "shorts/" }, StringSplitOptions.None);
                    if (parts.Length > 1)
                    {
                        var videoId = parts[1].Split('?')[0].Split('/')[0];
                        if (!string.IsNullOrEmpty(videoId))
                            return $"https://www.youtube.com/embed/{videoId}?autoplay=1&controls=1";
                    }
                }

                // YouTube Shortlinks
                else if (url.Contains("youtu.be/"))
                {
                    var parts = url.Split(new[] { "youtu.be/" }, StringSplitOptions.None);
                    if (parts.Length > 1)
                    {
                        var videoId = parts[1].Split('?')[0].Split('/')[0];
                        if (!string.IsNullOrEmpty(videoId))
                            return $"https://www.youtube.com/embed/{videoId}?autoplay=1&controls=1";
                    }
                }

                // Twitch
                else if (url.Contains("twitch.tv/"))
                {
                    var parts = url.Split(new[] { "twitch.tv/" }, StringSplitOptions.None);
                    if (parts.Length > 1)
                    {
                        var channel = parts[1].Split('?', '/', '&')[0].Trim();
                        if (!string.IsNullOrEmpty(channel))
                            return $"https://player.twitch.tv/?channel={channel}&parent=localhost&autoplay=true&controls=true";
                    }
                }

                // Kick
                else if (url.Contains("kick.com/"))
                {
                    var parts = url.Split(new[] { "kick.com/" }, StringSplitOptions.None);
                    if (parts.Length > 1)
                    {
                        var channel = parts[1].Split('?', '/', '&')[0].Trim();
                        if (!string.IsNullOrEmpty(channel))
                            return $"https://player.kick.com/{channel}?autoplay=false&controls=true";
                    }
                }

                // Unbekannt → Rückgabe original URL prüfen?
                return null; // explizit null zurückgeben
            }
            catch
            {
                return null; // Fehler abfangen, statt Exception weiterzuwerfen
            }
        }
    }
}
