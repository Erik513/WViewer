using WViewer.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using WViewer.Data.Interfaces;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.Logic.Services
{
    public class StreamSiteService : IStreamSiteService
    {
        internal static readonly IReadOnlyList<StreamSite> DefaultSites =
            new List<StreamSite>
            {
                new StreamSite("Twitch", "https://www.twitch.tv/"),
                new StreamSite("YouTube", "https://www.youtube.com/")
            }.AsReadOnly();

        private readonly IStreamSiteRepository streamSiteRepository;
        private readonly IUrlValidator urlValidator;

        public StreamSiteService(IStreamSiteRepository streamSiteRepository, IUrlValidator urlValidator)
        {
            this.streamSiteRepository = streamSiteRepository;
            this.urlValidator = urlValidator;
        }

        public IReadOnlyList<StreamSite> LoadSites()
        {
            var sites = streamSiteRepository.Exists
                ? streamSiteRepository.LoadSites()
                : DefaultSites;

            return NormalizeSites(sites).ToList();
        }

        public bool SaveSite(StreamSite site, string originalUrl, out string errorMessage)
        {
            errorMessage = null;

            if (!TryNormalizeSite(site, out StreamSite normalizedSite, out errorMessage))
                return false;

            string normalizedOriginalUrl = NormalizeUrl(originalUrl);
            var sites = LoadSites().ToList();

            bool duplicateExists = sites.Any(item =>
                !string.Equals(item.Url, normalizedOriginalUrl, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.Url, normalizedSite.Url, StringComparison.OrdinalIgnoreCase));

            if (duplicateExists)
            {
                errorMessage = Loc.S("A site with this URL already exists.");
                return false;
            }

            int existingIndex = sites.FindIndex(item =>
                string.Equals(item.Url, normalizedOriginalUrl, StringComparison.OrdinalIgnoreCase));

            if (existingIndex >= 0)
            {
                if (normalizedSite.LastUsedTicks == 0)
                    normalizedSite.LastUsedTicks = sites[existingIndex].LastUsedTicks;
                sites[existingIndex] = normalizedSite;
            }
            else
                sites.Add(normalizedSite);

            if (!streamSiteRepository.SaveSites(NormalizeSites(sites)))
            {
                errorMessage = Loc.S("The site could not be saved.");
                return false;
            }

            return true;
        }

        public bool DeleteSite(string url)
        {
            string normalizedUrl = NormalizeUrl(url);
            if (string.IsNullOrWhiteSpace(normalizedUrl))
                return false;

            var sites = LoadSites().ToList();
            int removedCount = sites.RemoveAll(item =>
                string.Equals(item.Url, normalizedUrl, StringComparison.OrdinalIgnoreCase));

            if (removedCount <= 0)
                return false;

            return streamSiteRepository.SaveSites(NormalizeSites(sites));
        }

        public bool MarkUsed(string url)
        {
            string normalizedUrl = NormalizeUrl(url);
            var sites = LoadSites().ToList();
            var site = sites.FirstOrDefault(item => string.Equals(item.Url, normalizedUrl, StringComparison.OrdinalIgnoreCase));
            if (site == null)
                return false;

            site.LastUsedTicks = Math.Max(DateTime.UtcNow.Ticks, sites.Max(item => item.LastUsedTicks) + 1);
            return streamSiteRepository.SaveSites(sites);
        }

        public bool MoveSite(string url, int offset)
        {
            string normalizedUrl = NormalizeUrl(url);
            var sites = LoadSites().ToList();
            int from = sites.FindIndex(item => string.Equals(item.Url, normalizedUrl, StringComparison.OrdinalIgnoreCase));
            int to = from + offset;
            if (from < 0 || to < 0 || to >= sites.Count || to == from)
                return false;

            var site = sites[from];
            sites.RemoveAt(from);
            sites.Insert(to, site);
            return streamSiteRepository.SaveSites(sites);
        }

        private IEnumerable<StreamSite> NormalizeSites(IEnumerable<StreamSite> sites)
        {
            return (sites ?? Enumerable.Empty<StreamSite>())
                .Select(site =>
                {
                    TryNormalizeSite(site, out StreamSite normalizedSite, out _);
                    return normalizedSite;
                })
                .Where(site => site != null)
                .GroupBy(site => site.Url, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();
        }

        private bool TryNormalizeSite(StreamSite site, out StreamSite normalizedSite, out string errorMessage)
        {
            normalizedSite = null;
            errorMessage = null;

            if (site == null)
            {
                errorMessage = Loc.S("Site data is missing.");
                return false;
            }

            var validation = urlValidator.ValidateAndRepairUrl(site.Url, false);
            if (!validation.IsValid)
            {
                errorMessage = validation.ErrorMessage;
                return false;
            }

            string url = NormalizeUrl(validation.RepairedUrl);
            if (string.IsNullOrWhiteSpace(url))
            {
                errorMessage = Loc.S("Site URL cannot be empty.");
                return false;
            }

            string name = string.IsNullOrWhiteSpace(site.Name)
                ? BuildNameFromUrl(url)
                : site.Name.Trim();

            normalizedSite = new StreamSite(name, url) { LastUsedTicks = site.LastUsedTicks };
            return true;
        }

        private string NormalizeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return string.Empty;

            string repairedUrl = urlValidator.TryRepairUrl(url);
            if (!Uri.TryCreate(repairedUrl, UriKind.Absolute, out Uri uri))
                return repairedUrl?.Trim() ?? string.Empty;

            var builder = new UriBuilder(uri)
            {
                Fragment = string.Empty
            };

            string normalized = builder.Uri.AbsoluteUri;
            if (string.IsNullOrEmpty(builder.Path) || builder.Path == "/")
                normalized = normalized.TrimEnd('/') + "/";

            return normalized;
        }

        private static string BuildNameFromUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                return "Site";

            string host = uri.Host;
            if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                host = host.Substring(4);

            string name = host.Split('.').FirstOrDefault();
            return string.IsNullOrWhiteSpace(name)
                ? "Site"
                : char.ToUpperInvariant(name[0]) + name.Substring(1);
        }
    }
}
