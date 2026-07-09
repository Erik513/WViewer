using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Data.Interfaces
{
    public interface IStreamSiteRepository
    {
        bool Exists { get; }
        IReadOnlyList<StreamSite> LoadSites();
        void SaveSites(IEnumerable<StreamSite> sites);
    }
}
