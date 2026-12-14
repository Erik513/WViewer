using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using WViewer.Diagnostics;
using WViewer.Logic.Models;

namespace WViewer.UI.Controls
{
    /// <summary>
    /// Downloads, caches and draws the favicon for a <see cref="StreamSite"/>, falling back to a
    /// generated initial-letter icon when no favicon can be found.
    /// </summary>
    internal class SiteIconProvider
    {
        private readonly Dictionary<string, Image> cache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

        public event Action Loaded;

        /// <summary>The downloaded icon; null while there is none.</summary>
        public Image Find(StreamSite site) => cache.TryGetValue(GetKey(site), out Image icon) ? icon : null;

        public void BeginLoad(Control view, IEnumerable<StreamSite> sites)
        {
            foreach (StreamSite site in sites)
            {
                string key = GetKey(site);
                if (cache.ContainsKey(key))
                    continue;

                cache[key] = null;
                _ = LoadIconAsync(site, view);
            }
        }

        private async Task LoadIconAsync(StreamSite site, Control view)
        {
            string key = GetKey(site);
            Image icon = null;

            try
            {
                icon = await Task.Run(() => TryLoadFavicon(site.Url));
            }
            catch (Exception ex)
            {
                UiLog.WriteLine($"Could not load favicon for {site.Url}: {ex.Message}");
            }

            if (view.IsDisposed)
            {
                icon?.Dispose();
                // Asked for again by whoever needs it next.
                cache.Remove(key);
                return;
            }

            if (cache.TryGetValue(key, out Image oldIcon) && oldIcon != null && !ReferenceEquals(oldIcon, icon))
                oldIcon.Dispose();

            cache[key] = icon;
            view.Invalidate(true);
            Loaded?.Invoke();
        }

        private static Image TryLoadFavicon(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                return null;

            var candidates = new[]
            {
                new Uri(uri.GetLeftPart(UriPartial.Authority) + "/favicon.ico"),
                new Uri(uri.GetLeftPart(UriPartial.Authority) + "/favicon.png"),
                new Uri(uri.GetLeftPart(UriPartial.Authority) + "/apple-touch-icon.png")
            };

            foreach (var candidate in candidates)
            {
                Image icon = TryDownloadIcon(candidate);
                if (icon != null)
                    return icon;
            }

            foreach (var candidate in DiscoverIconUris(uri))
            {
                Image icon = TryDownloadIcon(candidate);
                if (icon != null)
                    return icon;
            }

            return null;
        }

        private static IEnumerable<Uri> DiscoverIconUris(Uri pageUri)
        {
            var icons = new List<Uri>();
            var rootUri = new Uri(pageUri.GetLeftPart(UriPartial.Authority) + "/");
            string html = TryDownloadText(rootUri);
            if (string.IsNullOrWhiteSpace(html))
                return icons;

            try
            {
                var document = new HtmlAgilityPack.HtmlDocument();
                document.LoadHtml(html);

                var nodes = document.DocumentNode.SelectNodes("//link[@href]");
                if (nodes == null)
                    return icons;

                foreach (var node in nodes)
                {
                    string rel = node.GetAttributeValue("rel", string.Empty);
                    if (rel.IndexOf("icon", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    string href = WebUtility.HtmlDecode(node.GetAttributeValue("href", string.Empty));
                    if (string.IsNullOrWhiteSpace(href))
                        continue;

                    try
                    {
                        icons.Add(new Uri(rootUri, href));
                    }
                    catch
                    {
                        // A link that is no address is skipped on purpose; the other icons are still tried.
                    }
                }
            }
            catch
            {
                // On purpose: a page that cannot be read has no icon list, and the default places are tried instead.
            }

            return icons;
        }

        private static readonly System.Net.Http.HttpClient Client = CreateClient();

        private static System.Net.Http.HttpClient CreateClient()
        {
            var client = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMilliseconds(1800) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WViewer");
            return client;
        }

        // The body of a successful answer, or null; the callers run off the UI thread.
        private static byte[] TryDownload(Uri uri)
        {
            try
            {
                using (var response = Client.GetAsync(uri).GetAwaiter().GetResult())
                    return response.StatusCode == HttpStatusCode.OK
                        ? response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
                        : null;
            }
            catch
            {
                // On purpose: an icon that cannot be loaded is no error, the tile shows a letter instead.
                return null;
            }
        }

        private static string TryDownloadText(Uri uri)
        {
            var bytes = TryDownload(uri);
            return bytes == null ? string.Empty : System.Text.Encoding.UTF8.GetString(bytes);
        }

        private static Image TryDownloadIcon(Uri uri)
        {
            var bytes = TryDownload(uri);
            if (bytes == null || bytes.Length == 0)
                return null;

            try
            {
                using (var memory = new MemoryStream(bytes))
                {
                    try
                    {
                        using (var icon = new Icon(memory, new Size(32, 32)))
                            return icon.ToBitmap();
                    }
                    catch
                    {
                        // Not an icon file: a plain image such as PNG.
                        memory.Position = 0;
                        using (var image = Image.FromStream(memory))
                            return new Bitmap(image);
                    }
                }
            }
            catch
            {
                // On purpose: an icon that cannot be loaded is no error, the tile shows a letter instead.
                return null;
            }
        }

        public void Draw(Graphics graphics, Rectangle bounds, StreamSite site)
        {
            string key = GetKey(site);
            cache.TryGetValue(key, out Image icon);

            if (icon != null)
            {
                InterpolationMode previousInterpolation = graphics.InterpolationMode;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(icon, bounds);
                graphics.InterpolationMode = previousInterpolation;
                return;
            }

            DrawFallback(graphics, bounds, site);
        }

        private static void DrawFallback(Graphics graphics, Rectangle bounds, StreamSite site)
        {
            SmoothingMode previousSmoothing = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (var path = CreateRoundedRectanglePath(bounds, 4f))
            using (var brush = new SolidBrush(GetFallbackColor(site)))
            {
                graphics.FillPath(brush, path);
            }

            string initial = GetInitial(site);
            using (var font = new Font(FontFamily.GenericSansSerif, Math.Max(8f, bounds.Height * 0.52f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var textBrush = new SolidBrush(Color.White))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                graphics.DrawString(initial, font, textBrush, bounds, format);
            }

            graphics.SmoothingMode = previousSmoothing;
        }

        private static Color GetFallbackColor(StreamSite site)
        {
            Color[] colors =
            {
                Color.FromArgb(79, 70, 229),
                Color.FromArgb(14, 165, 233),
                Color.FromArgb(16, 185, 129),
                Color.FromArgb(245, 158, 11),
                Color.FromArgb(239, 68, 68),
                Color.FromArgb(168, 85, 247)
            };

            string key = site?.Url ?? site?.Name ?? string.Empty;
            int index = (key.GetHashCode() & 0x7fffffff) % colors.Length;
            return colors[index];
        }

        private static string GetInitial(StreamSite site)
        {
            string source = site?.Name;
            if (string.IsNullOrWhiteSpace(source) && Uri.TryCreate(site?.Url, UriKind.Absolute, out Uri uri))
                source = uri.Host;

            source = string.IsNullOrWhiteSpace(source) ? "?" : source.Trim();
            return source.Substring(0, 1).ToUpperInvariant();
        }

        private static string GetKey(StreamSite site)
        {
            if (site != null && Uri.TryCreate(site.Url, UriKind.Absolute, out Uri uri))
                return uri.GetLeftPart(UriPartial.Authority);

            return site?.Url ?? site?.Name ?? string.Empty;
        }

        public void Remove(StreamSite site)
        {
            string key = GetKey(site);
            if (string.IsNullOrWhiteSpace(key))
                return;

            if (cache.TryGetValue(key, out Image icon))
            {
                icon?.Dispose();
                cache.Remove(key);
            }
        }

        public void DisposeAll()
        {
            foreach (var icon in cache.Values)
                icon?.Dispose();

            cache.Clear();
        }

        private static GraphicsPath CreateRoundedRectanglePath(Rectangle bounds, float radius)
        {
            float diameter = radius * 2f;
            var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
