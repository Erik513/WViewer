using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ErikwnkCore;
using ErikwnkWFUI;
using WViewer.Localization;
using Xunit;

namespace WViewer.Tests.Logic
{
    public class LocalizationTests
    {
        private static readonly Regex KeyCall = new Regex(
            "(?:Loc\\.(?:S|F|Bind|BindButtonToolTip|BindToolTip)\\((?:[^\"()]*?,\\s*)?|AddField\\(|SettingsSidebar\\()\"((?:[^\"\\\\]|\\\\.)*)\"",
            RegexOptions.Compiled);

        private static string FindSourceFolder()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "WViewer.sln")))
                directory = directory.Parent;

            Assert.NotNull(directory);
            return Path.Combine(directory.FullName, "WViewer");
        }

        private static string Unescape(string text) => Regex.Unescape(text);

        private static IEnumerable<string> KeysInSource()
        {
            string folder = FindSourceFolder();
            return Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                            && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)
                            && !path.EndsWith("LocDe.cs") && !path.EndsWith("Loc.cs"))
                .SelectMany(path => KeyCall.Matches(File.ReadAllText(path)).Cast<Match>())
                .Select(match => Unescape(match.Groups[1].Value))
                .Distinct()
                .OrderBy(key => key);
        }

        [Fact]
        public void EveryTextAskedInTheSourceHasAGermanTranslation()
        {
            var missing = KeysInSource().Where(key => !LocDe.Texts.ContainsKey(key)).ToList();

            Assert.True(missing.Count == 0, "Missing German texts:\n" + string.Join("\n", missing));
        }

        [Fact]
        public void GermanTextsKeepThePlaceholdersOfTheEnglishText()
        {
            var placeholder = new Regex("\\{\\d+\\}");
            var wrong = LocDe.Texts
                .Where(pair => !placeholder.Matches(pair.Key).Cast<Match>().Select(m => m.Value).OrderBy(v => v)
                    .SequenceEqual(placeholder.Matches(pair.Value).Cast<Match>().Select(m => m.Value).OrderBy(v => v)))
                .Select(pair => pair.Key)
                .ToList();

            Assert.True(wrong.Count == 0, "Placeholders differ:\n" + string.Join("\n", wrong));
        }

        [Fact]
        public void TheLanguageOfTheLibraryChoosesTheTextOfTheProgram()
        {
            AppLanguage before = AppLocalization.Language;
            try
            {
                AppLocalization.Language = AppLanguage.English;
                Assert.Equal("Delete preset", Loc.S("Delete preset"));
                Assert.Equal("Preset saved: Gaming", Loc.S("Preset saved: {0}", "Gaming"));

                AppLocalization.Language = AppLanguage.German;
                Assert.Equal("Preset löschen", Loc.S("Delete preset"));
                Assert.Equal("Preset gespeichert: Gaming", Loc.S("Preset saved: {0}", "Gaming"));
            }
            finally
            {
                AppLocalization.Language = before;
            }
        }
    }
}
