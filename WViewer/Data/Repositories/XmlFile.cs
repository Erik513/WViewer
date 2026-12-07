using System;
using System.IO;
using System.Xml.Serialization;
using WViewer.Diagnostics;

namespace WViewer.Data.Repositories
{
    /// <summary>
    /// The XML files of the user's data. They are written beside the old file and then put in its place, so a crash
    /// leaves one of the two whole; a file that cannot be read is kept as a copy before anything can overwrite it.
    /// </summary>
    internal static class XmlFile
    {
        internal const string DamagedSuffix = ".damaged";

        /// <returns>Null when there is no file or it cannot be read.</returns>
        internal static T Load<T>(string path) where T : class
        {
            if (!File.Exists(path))
                return null;

            try
            {
                using (var stream = File.OpenRead(path))
                    return new XmlSerializer(typeof(T)).Deserialize(stream) as T;
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not load " + path, ex);
                // Only a broken content: a file that is merely locked is not damaged.
                if (ex is InvalidOperationException)
                    KeepCopy(path);
                return null;
            }
        }

        internal static bool Save<T>(string path, T content)
        {
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                string temporary = path + ".tmp";
                using (var stream = File.Create(temporary))
                    new XmlSerializer(typeof(T)).Serialize(stream, content);

                File.Move(temporary, path, true);
                return true;
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not save " + path, ex);
                return false;
            }
        }

        private static void KeepCopy(string path)
        {
            try
            {
                File.Copy(path, path + DamagedSuffix, true);
            }
            catch (Exception ex)
            {
                UiLog.LogError("Could not keep a copy of " + path, ex);
            }
        }
    }
}
