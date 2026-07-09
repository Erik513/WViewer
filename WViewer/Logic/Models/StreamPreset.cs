using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace WViewer.Logic.Models
{
    [Serializable]
    public class StreamPreset
    {
        public StreamPreset()
        {
            Name = "Default";
            LayoutName = "1x1";
            StreamUrls = new List<string>();
        }

        public string Name { get; set; }
        public string LayoutName { get; set; }

        [XmlArray("StreamUrls")]
        [XmlArrayItem("Url")]
        public List<string> StreamUrls { get; set; }

        public static StreamPreset CreateDefault()
        {
            return new StreamPreset();
        }

        public static StreamPreset CreateEmptyStartupPreset()
        {
            return new StreamPreset
            {
                Name = string.Empty,
                LayoutName = "1x1",
                StreamUrls = new List<string> { string.Empty }
            };
        }
    }
}
