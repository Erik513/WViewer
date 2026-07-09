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

        public override string ToString() => Name;
    }
}
