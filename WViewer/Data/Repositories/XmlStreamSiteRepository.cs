using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using WViewer.Data.Interfaces;
using WViewer.Diagnostics;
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

        public IReadOnlyList<StreamSite> LoadSites()
        {
            try
            {
                if (!File.Exists(filePath))
                    return new List<StreamSite>();

                using (var stream = File.OpenRead(filePath))
                {
                    var serializer = new XmlSerializer(typeof(StreamSiteStoreFile));
                    var file = serializer.Deserialize(stream) as StreamSiteStoreFile;
                    return file?.Sites ?? new List<StreamSite>();
                }
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not load stream sites", ex);
                return new List<StreamSite>();
            }
        }

        public bool SaveSites(IEnumerable<StreamSite> sites)
        {
            try
            {
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                var file = new StreamSiteStoreFile
                {
                    Sites = (sites ?? Enumerable.Empty<StreamSite>())
                        .Where(site => site != null)
                        .Select(CloneSite)
                        .ToList()
                };

                using (var stream = File.Create(filePath))
                {
                    var serializer = new XmlSerializer(typeof(StreamSiteStoreFile));
                    serializer.Serialize(stream, file);
                }

                return true;
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not save stream sites", ex);
                return false;
            }
        }

        private static StreamSite CloneSite(StreamSite site)
        {
            return new StreamSite
            {
                Name = site.Name,
                Url = site.Url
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
