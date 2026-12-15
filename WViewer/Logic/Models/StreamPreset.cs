using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace WViewer.Logic.Models
{
    /// <summary>Size and ways of a window, kept with its preset without asking.</summary>
    [Serializable]
    public class PresetWindow
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public bool TopMost { get; set; }
        public bool HideTitleBar { get; set; }
        public bool CoverTaskbar { get; set; }
        public bool PlayerFullscreen { get; set; } = true;
        /// <summary>A thin gap between the views and around them (on), or none (off).</summary>
        public bool ViewGaps { get; set; } = true;
        /// <summary>Fullscreen of a view fills only the window (true) or the whole screen (false); not set keeps what the window has.</summary>
        public bool? FullscreenInWindow { get; set; }
    }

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

        /// <summary>How the window of this preset was last; null for one that was never in a window.</summary>
        public PresetWindow Window { get; set; }

        /// <summary>Closing a window with this preset asks whether changes are saved; off: they are dropped without asking.</summary>
        public bool AskToSave { get; set; } = true;

        /// <summary>When the preset was loaded into a window last (UTC ticks); 0 for one that never was.</summary>
        public long LastUsedTicks { get; set; }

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
