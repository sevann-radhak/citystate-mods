using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>
    /// Every text key the game side uses must exist in English.json after TextTable.Parse.
    /// The UI and notice sources are read as text: each TextKeys.Name they use is checked. A text key given as a
    /// plain string is refused, so the check cannot miss one.
    /// </summary>
    public class UiTextKeysTests
    {
        private static readonly Regex KeyUse = new Regex(@"TextKeys\.(\w+)", RegexOptions.Compiled);
        private static readonly Regex LiteralKey = new Regex(@"ModTexts\.Get\(\s*""", RegexOptions.Compiled);

        /// <summary>The source folders of the game side, found from this test file (not from the output folder).</summary>
        private static IEnumerable<string> GameSourceFiles([CallerFilePath] string thisFile = "")
        {
            string tests = Path.GetDirectoryName(thisFile);
            string src = Path.GetFullPath(Path.Combine(tests, "..", "..", "src", "CityChallenges", "src"));
            foreach (string folder in new[] { "UI", "Game" })
            {
                string dir = Path.Combine(src, folder);
                if (!Directory.Exists(dir)) continue;
                foreach (string file in Directory.GetFiles(dir, "*.cs")) yield return file;
            }
        }

        private static TextTable English()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        [Fact]
        public void Game_side_sources_are_found()
        {
            List<string> files = GameSourceFiles().ToList();

            Assert.Contains(files, f => f.EndsWith("ChallengeWindow.cs"));
            Assert.Contains(files, f => f.EndsWith("NoticeText.cs"));
        }

        [Fact]
        public void Every_text_key_the_game_side_uses_is_in_English()
        {
            TextTable english = English();
            var missing = new List<string>();
            var names = new HashSet<string>();

            foreach (string file in GameSourceFiles())
            {
                string text = File.ReadAllText(file);
                foreach (Match match in KeyUse.Matches(text))
                {
                    string name = match.Groups[1].Value;
                    FieldInfo field = typeof(TextKeys).GetField(name, BindingFlags.Public | BindingFlags.Static);
                    if (field == null) continue; // a method such as TextKeys.ChallengeName: checked by TextsTests
                    if (field.FieldType != typeof(string)) continue;
                    names.Add(name);
                    string key = (string)field.GetValue(null);
                    if (!english.Has(key)) missing.Add(Path.GetFileName(file) + ": " + key);
                }
            }

            // The scan must have found the keys of the window and of the notices, or it looked at the wrong files.
            Assert.All(new[] { "ChapterClosed", "TierWon", "FollowAdd", "NoticeMedal", "NoticePrize", "WindowNow" },
                n => Assert.Contains(n, names));
            Assert.Empty(missing);
        }

        [Fact]
        public void Game_side_takes_every_text_from_a_key_constant()
        {
            var plain = new List<string>();
            foreach (string file in GameSourceFiles())
            {
                if (LiteralKey.IsMatch(File.ReadAllText(file))) plain.Add(Path.GetFileName(file));
            }

            Assert.Empty(plain);
        }

        [Fact]
        public void Every_notice_and_window_key_has_a_name_in_English()
        {
            TextTable english = English();
            string[] keys =
            {
                TextKeys.NoticeMedal, TextKeys.NoticeMedalWithHelp, TextKeys.NoticeChapterGold, TextKeys.NoticeHistory,
                TextKeys.NoticePrize, TextKeys.WindowWaiting, TextKeys.WindowUnreadable, TextKeys.WindowNow,
                TextKeys.TierBefore, TextKeys.TierAnyYear, TextKeys.TierMonths, TextKeys.TierWon, TextKeys.TierInProgress,
                TextKeys.TierYearPassed, TextKeys.FollowAdd, TextKeys.FollowRemove, TextKeys.ChapterClosed,
                TextKeys.ChaptersLater, TextKeys.LaterSafe, TextKeys.LaterRails, TextKeys.LaterGateway,
                TextKeys.LaterVisitors, TextKeys.KeyWindow, TextKeys.ModName, TextKeys.MedalGold, TextKeys.MedalSilver,
                TextKeys.MedalBronze
            };

            Assert.All(keys, k => Assert.True(english.Has(k), k));
        }
    }
}
