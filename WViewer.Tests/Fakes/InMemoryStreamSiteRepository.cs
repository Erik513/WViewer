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

        public IReadOnlyList<StreamSite> LoadSites() => sites.ToList();

        public void SaveSites(IEnumerable<StreamSite> sites)
        {
            this.sites = (sites ?? Enumerable.Empty<StreamSite>()).ToList();
            Exists = true;
        }
    }
}
