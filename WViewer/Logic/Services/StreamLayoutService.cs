using System.Collections.Generic;
using System.Linq;
using WViewer.Logic.Interfaces;
using WViewer.Logic.Models;

namespace WViewer.Logic.Services
{
    public class StreamLayoutService : IStreamLayoutService
    {
        private static readonly IReadOnlyList<StreamLayoutOption> layouts =
            new List<StreamLayoutOption>
            {
                new StreamLayoutOption("1x1", 1, 1),
                new StreamLayoutOption("1x2", 1, 2),
                new StreamLayoutOption("2x1", 2, 1),
                new StreamLayoutOption("2x2", 2, 2),
                new StreamLayoutOption("2x3", 2, 3),
                new StreamLayoutOption("3x2", 3, 2),
                new StreamLayoutOption("3x3", 3, 3),
                new StreamLayoutOption("1x3", 1, 3),
                new StreamLayoutOption("3x1", 3, 1),
                new StreamLayoutOption("4x1", 4, 1),
                new StreamLayoutOption("1x4", 1, 4),
                new StreamLayoutOption("4x2", 4, 2),
                new StreamLayoutOption("2x4", 2, 4),
                new StreamLayoutOption("4x3", 4, 3),
                new StreamLayoutOption("3x4", 3, 4),
                new StreamLayoutOption("4x4", 4, 4)
            }.AsReadOnly();

        public IReadOnlyList<StreamLayoutOption> SupportedLayouts => layouts;

        public bool TryGetLayout(string displayName, out StreamLayoutOption layout)
        {
            layout = layouts.FirstOrDefault(
                item => string.Equals(item.DisplayName, displayName, System.StringComparison.OrdinalIgnoreCase));
            return layout != null;
        }

        public void EnsureCapacity(IList<string> streamUrls, int cellCount)
        {
            while (streamUrls.Count < cellCount)
                streamUrls.Add(string.Empty);
        }

        public bool IsActiveStream(string streamUrl)
        {
            return !string.IsNullOrWhiteSpace(streamUrl);
        }
    }
}
