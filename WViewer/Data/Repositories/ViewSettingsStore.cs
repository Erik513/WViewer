using System;
using System.IO;
using WViewer.Diagnostics;

namespace WViewer.Data.Repositories
{
    /// <summary>What "fullscreen" of a view fills.</summary>
    internal enum FullscreenTarget
    {
        Screen,
        Window
    }

    /// <summary>Remembers how views are shown, next to the presets in the user's app data.</summary>
    internal sealed class ViewSettingsStore
    {
        private readonly string path;

        internal ViewSettingsStore(string path = null)
        {
            this.path = path ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WViewer", "view-settings.txt");
        }

        internal FullscreenTarget LoadFullscreenTarget()
        {
            try
            {
                return File.Exists(path) && Enum.TryParse(File.ReadAllText(path).Trim(), true, out FullscreenTarget target)
                    ? target
                    : FullscreenTarget.Screen;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                UiLog.LogError("Could not read the view settings", ex);
                return FullscreenTarget.Screen;
            }
        }

        internal void SaveFullscreenTarget(FullscreenTarget target)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, target.ToString());
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                UiLog.LogError("Could not save the view settings", ex);
            }
        }
    }
}
