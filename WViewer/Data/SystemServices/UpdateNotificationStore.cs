using System;
using System.IO;

namespace WViewer.Data.SystemServices
{
    /// <summary>
    /// Persists which release version the startup "update available" popup
    /// has already been shown for, so CompositionRoot.CheckForUpdatesAsync
    /// notifies about a given release only once instead of on every launch
    /// until the user actually updates.
    /// </summary>
    internal static class UpdateNotificationStore
    {
        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WViewer",
            "lastNotifiedUpdate.txt");

        public static string LoadLastNotifiedVersion()
        {
            try
            {
                return File.Exists(FilePath) ? File.ReadAllText(FilePath).Trim() : null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static void SaveLastNotifiedVersion(string version)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, version ?? "");
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
