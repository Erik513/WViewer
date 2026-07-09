namespace WViewer.Logic.Interfaces
{
    public interface IPlayerUrlResolver
    {
        bool TryResolvePlayerUrl(string url, out string playerUrl);
    }
}
