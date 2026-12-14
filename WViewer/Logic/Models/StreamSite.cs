using System;

namespace WViewer.Logic.Models
{
    [Serializable]
    public class StreamSite
    {
        public StreamSite()
        {
            Name = string.Empty;
            Url = string.Empty;
        }

        public StreamSite(string name, string url)
        {
            Name = name ?? string.Empty;
            Url = url ?? string.Empty;
        }

        public string Name { get; set; }
        public string Url { get; set; }

        /// <summary>When the link was used last (UTC ticks); 0 for one that never was.</summary>
        public long LastUsedTicks { get; set; }

        public override string ToString() => Name;
    }
}
