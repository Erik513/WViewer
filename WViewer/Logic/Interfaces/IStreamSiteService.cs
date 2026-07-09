using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Logic.Interfaces
{
    public interface IStreamSiteService
    {
        IReadOnlyList<StreamSite> LoadSites();
        bool SaveSite(StreamSite site, string originalUrl, out string errorMessage);
        bool DeleteSite(string url);
    }
}
