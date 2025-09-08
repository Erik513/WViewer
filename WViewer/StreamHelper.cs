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
            if (url.Contains("youtube.com/watch"))
            {
                var videoId = url.Split(new[] { "v=" }, StringSplitOptions.None)[1].Split('&')[0];
                return $"https://www.youtube.com/embed/{videoId}?autoplay=1&controls=1";
            }
            else if (url.Contains("youtube.com/shorts/"))
            {
                var videoId = url.Split(new[] { "shorts/" }, StringSplitOptions.None)[1].Split('?')[0].Split('/')[0];
                return $"https://www.youtube.com/embed/{videoId}?autoplay=1&controls=1";
            }
            else if (url.Contains("youtu.be/"))
            {
                var videoId = url.Split(new[] { "youtu.be/" }, StringSplitOptions.None)[1].Split('?')[0].Split('/')[0];
                return $"https://www.youtube.com/embed/{videoId}?autoplay=1&controls=1";
            }
            else if (url.Contains("twitch.tv/"))
            {
                var part = url.Split(new[] { "twitch.tv/" }, StringSplitOptions.None)[1].Split('?')[0].Split('/')[0].Trim();
                return $"https://player.twitch.tv/?channel={part}&parent=localhost&autoplay=true&controls=true";
            }
            else if (url.Contains("kick.com/"))
            {
                var part = url.Split(new[] { "kick.com/" }, StringSplitOptions.None)[1].Split('?')[0].Split('/')[0].Trim();
                return $"https://player.kick.com/{part}?autoplay=false&controls=true";
            }

            return url;
        }
    }
}
