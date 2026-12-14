using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Logic.Interfaces
{
    public interface IStreamSiteService
    {
        IReadOnlyList<StreamSite> LoadSites();
        bool SaveSite(StreamSite site, string originalUrl, out string errorMessage);
        bool DeleteSite(string url);
        /// <summary>Moves a site up (negative) or down in the list. False when it cannot move or be saved.</summary>
        bool MoveSite(string url, int offset);
        /// <summary>Notes that the link was used now.</summary>
        bool MarkUsed(string url);
    }
}
