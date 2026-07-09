namespace WViewer.Logic.Interfaces
{
    public interface IUrlValidator
    {
        string TryRepairUrl(string input);
        bool IsValidUrl(string url);
        (bool IsValid, string RepairedUrl, string ErrorMessage) ValidateAndRepairUrl(string url, bool allowEmpty = false);
    }
}
