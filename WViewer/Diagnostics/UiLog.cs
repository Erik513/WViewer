using System;
using System.Diagnostics;
using System.IO;

namespace WViewer.Diagnostics
{
    internal static class UiLog
    {
        private static readonly string LogFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WViewer", "logs", "wviewer.log");

        private static readonly object WriteLock = new object();

        [Conditional("TRACE_UI")]
        public static void WriteLine(string message)
        {
            Debug.WriteLine(message);
        }

        /// <summary>
        /// Records an unexpected failure. Unlike <see cref="WriteLine"/>, this is always active
        /// (not gated behind TRACE_UI) and persists to a log file, so failures that are otherwise
        /// caught and swallowed still leave a trace to diagnose after the fact.
        /// </summary>
        public static void LogError(string context, Exception ex = null)
        {
            string message = ex == null ? context : $"{context}: {ex.Message}";
            Debug.WriteLine($"ERROR: {message}");
            AppendToLogFile(message, ex);
        }

        private static void AppendToLogFile(string message, Exception ex)
        {
            try
            {
                string directory = Path.GetDirectoryName(LogFilePath);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}";
                if (ex != null)
                    line += Environment.NewLine + ex.StackTrace;

                lock (WriteLock)
                {
                    File.AppendAllText(LogFilePath, line + Environment.NewLine);
                }
            }
            catch
            {
                // Logging must never crash the app; if the log file can't be written there's
                // nothing more we can do about it here.
            }
        }
    }
}
