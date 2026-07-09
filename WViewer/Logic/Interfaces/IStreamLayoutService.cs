using System.Collections.Generic;
using WViewer.Logic.Models;

namespace WViewer.Logic.Interfaces
{
    public interface IStreamLayoutService
    {
        IReadOnlyList<StreamLayoutOption> SupportedLayouts { get; }
        bool TryGetLayout(string displayName, out StreamLayoutOption layout);
        void EnsureCapacity(IList<string> streamUrls, int cellCount);
        bool IsActiveStream(string streamUrl);
    }
}
