using System.Collections.Generic;
using System.Linq;
using WViewer.Data.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.Tests.Fakes
{
    internal class InMemoryStreamSiteRepository : IStreamSiteRepository
    {
        private List<StreamSite> sites;

        public InMemoryStreamSiteRepository(IEnumerable<StreamSite> initialSites = null)
        {
            sites = (initialSites ?? Enumerable.Empty<StreamSite>()).ToList();
            Exists = initialSites != null;
        }

        public bool Exists { get; private set; }

        public bool SucceedsSave { get; set; } = true;

        public IReadOnlyList<StreamSite> LoadSites() => sites.ToList();

        public bool SaveSites(IEnumerable<StreamSite> sites)
        {
            if (!SucceedsSave)
                return false;

            this.sites = (sites ?? Enumerable.Empty<StreamSite>()).ToList();
            Exists = true;
            return true;
        }
    }
}
