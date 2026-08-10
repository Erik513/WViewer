using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Data.Interfaces
{
    public interface IStreamSiteRepository
    {
        bool Exists { get; }
        IReadOnlyList<StreamSite> LoadSites();

        /// <returns>true if the sites were persisted; false if the save failed (see the log for details).</returns>
        bool SaveSites(IEnumerable<StreamSite> sites);
    }
}
