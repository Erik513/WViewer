using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using WViewer.Data.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.Data.Repositories
{
    public class XmlStreamSiteRepository : IStreamSiteRepository
    {
        private readonly string filePath;

        public XmlStreamSiteRepository()
            : this(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "WViewer",
                "stream-sites.xml"))
        {
        }

        public XmlStreamSiteRepository(string filePath)
        {
            this.filePath = filePath;
        }

        public bool Exists => File.Exists(filePath);

        public IReadOnlyList<StreamSite> LoadSites() =>
            XmlFile.Load<StreamSiteStoreFile>(filePath)?.Sites ?? new List<StreamSite>();

        public bool SaveSites(IEnumerable<StreamSite> sites) => XmlFile.Save(filePath, new StreamSiteStoreFile
        {
            Sites = (sites ?? Enumerable.Empty<StreamSite>())
                .Where(site => site != null)
                .Select(CloneSite)
                .ToList()
        });

        private static StreamSite CloneSite(StreamSite site)
        {
            return new StreamSite
            {
                Name = site.Name,
                Url = site.Url,
                LastUsedTicks = site.LastUsedTicks
            };
        }

        [Serializable]
        [XmlRoot("WViewerStreamSites")]
        public class StreamSiteStoreFile
        {
            public StreamSiteStoreFile()
            {
                Sites = new List<StreamSite>();
            }

            [XmlElement("Site")]
            public List<StreamSite> Sites { get; set; }
        }
    }
}
