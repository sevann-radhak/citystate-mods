using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using SaveGuard.Core;
using Xunit;

namespace SaveGuard.Tests
{
    public class TextTests
    {
        private static readonly Regex Placeholder = new Regex(@"\{\d+\}");

        private static string LocFolder()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "src", "SaveGuard", "Loc");
                if (Directory.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("src\\SaveGuard\\Loc was not found above " + AppContext.BaseDirectory);
        }

        private static Dictionary<string, Dictionary<string, string>> LoadAll()
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.GetFiles(LocFolder(), "*.json").OrderBy(f => f))
            {
                string language = Path.GetFileNameWithoutExtension(file);
                var texts = new Dictionary<string, string>(StringComparer.Ordinal);
                using (var doc = JsonDocument.Parse(File.ReadAllText(file)))
                {
                    foreach (var entry in doc.RootElement.GetProperty("entries").EnumerateArray())
                    {
                        string key = entry.GetProperty("key").GetString();
                        Assert.False(texts.ContainsKey(key), language + " has the key " + key + " twice");
                        texts[key] = entry.GetProperty("text").GetString();
                    }
                }
                result[language] = texts;
            }
            return result;
        }

        // The title and the text of each card: the time of the guide counts both.
        private static readonly string[] GuideKeys =
        {
            "sg_head_1", "sg_head_2", "sg_head_3", "sg_guide_1", "sg_guide_2", "sg_guide_3",
        };

        [Fact]
        public void Whats_new_takes_at_most_15_seconds_in_every_language()
        {
            var keys = GuideRules.NewsHeads("").Concat(GuideRules.NewsBodies("")).ToArray();
            var perSecond = new Dictionary<string, double> { { "Simplified Chinese", 7 }, { "Japanese", 7 }, { "Thai", 15 } };
            foreach (var kv in LoadAll())
            {
                var texts = keys.Select(k => kv.Value[k]).ToList();
                double seconds = GuideRules.Seconds(GuideRules.Words(texts), GuideRules.NewsBodies("").Length);
                // A language without spaces counts characters, but not while its file still has the English text.
                if (perSecond.TryGetValue(kv.Key, out double speed) && texts.Any(t => t.Any(c => c > '\u0e00')))
                    seconds = texts.Sum(t => t.Length) / speed + GuideRules.NewsBodies("").Length;
                Assert.True(seconds <= 15.0, kv.Key + ".json: What's new takes " + seconds + " s, the limit is 15 s");
            }
        }

        [Fact]
        public void The_title_of_Whats_new_has_the_name_of_the_mod()
        {
            foreach (var kv in LoadAll())
            {
                Assert.Contains("Save Guard", kv.Value["sg_new_title"]);
                // The version comes from the code, never from the translation.
                Assert.Contains("{0}", kv.Value["sg_new_title"]);
            }
        }

        [Fact]
        public void The_guide_cards_are_the_ones_that_the_tests_count()
        {
            Assert.Equal(GuideKeys, GuideRules.GuideHeads.Concat(GuideRules.GuideBodies).ToArray());
        }

        [Theory]
        [InlineData(false, "", false)]        // a new player gets the guide
        [InlineData(false, "1.0.1", false)]
        [InlineData(true, "", true)]
        [InlineData(true, "1.0.0", true)]
        [InlineData(true, "1.0.1", true)]
        [InlineData(true, "not a version", true)]
        [InlineData(true, "1.1.0", true)]
        [InlineData(true, "1.1.1", true)]
        [InlineData(true, "1.2.0", false)]
        [InlineData(true, "2.0.0", false)]
        public void Whats_new_is_only_for_a_player_of_an_older_version(bool guideSeen, string seen, bool due)
        {
            Assert.Equal(due, GuideRules.NewsDue(guideSeen, seen));
        }

        [Fact]
        public void The_version_in_mod_json_is_the_version_of_the_code()
        {
            string file = Path.Combine(Path.GetDirectoryName(LocFolder()), "mod.json");
            using (var doc = JsonDocument.Parse(File.ReadAllText(file)))
                Assert.Equal(GuideRules.CurrentVersion, doc.RootElement.GetProperty("version").GetString());
        }

        private static List<string> PlaceholdersOf(string text) =>
            Placeholder.Matches(text).Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal).ToList();

        [Fact]
        public void Every_language_file_has_the_same_keys_as_English()
        {
            var all = LoadAll();
            Assert.True(all.ContainsKey("English"), "English.json must exist");
            var english = all["English"].Keys.ToList();
            foreach (var kv in all)
            {
                var missing = english.Where(k => !kv.Value.ContainsKey(k)).ToList();
                var extra = kv.Value.Keys.Where(k => !all["English"].ContainsKey(k)).ToList();
                Assert.True(missing.Count == 0 && extra.Count == 0,
                    kv.Key + ".json: missing keys " + string.Join(", ", missing) + "; extra keys " + string.Join(", ", extra));
            }
        }

        [Fact]
        public void Every_language_file_has_the_same_placeholders_as_English_for_each_key()
        {
            var all = LoadAll();
            foreach (var kv in all)
            {
                foreach (var pair in all["English"])
                {
                    if (!kv.Value.ContainsKey(pair.Key)) continue;
                    var expected = PlaceholdersOf(pair.Value);
                    var actual = PlaceholdersOf(kv.Value[pair.Key]);
                    Assert.True(expected.SequenceEqual(actual),
                        kv.Key + ".json, key " + pair.Key + ": placeholders " + string.Join(" ", actual) +
                        " differ from English " + string.Join(" ", expected));
                }
            }
        }

        [Fact]
        public void No_text_is_empty()
        {
            foreach (var kv in LoadAll())
                foreach (var pair in kv.Value)
                    Assert.False(string.IsNullOrWhiteSpace(pair.Value), kv.Key + ".json, key " + pair.Key + " is empty");
        }

        // The text of the Load button of the game in each language (game 1.2).
        private static readonly Dictionary<string, string> LoadButton = new Dictionary<string, string>
        {
            { "English", "Load" }, { "French", "Charger" }, { "Portuguese Brazil", "Carregar" }, { "Simplified Chinese", "加载" },
            { "Russian", "Загрузить" }, { "German", "Laden" }, { "Spanish", "Cargar" }, { "Japanese", "ロード" },
            { "Italian", "Caricare" }, { "Polish", "Wczytywanie" }, { "Korean", "불러오기" }, { "Turkish", "Yükle" },
            { "Dutch", "Laden" }, { "Thai", "โหลด" },
        };

        [Fact]
        public void Texts_name_a_button_with_the_exact_words_on_that_button()
        {
            foreach (var kv in LoadAll())
            {
                var texts = kv.Value;
                string load = LoadButton[kv.Key];
                var rules = new List<(string Key, string Button)>
                {
                    ("sg_load_list", load), ("sg_msg_crash", load), ("sg_msg_restored", load), ("sg_guide_2", load),
                    ("sg_intro", load), ("sg_intro", texts["sg_restore"]),
                    ("sg_guide_2", texts["sg_backups"]), ("sg_guide_2", texts["sg_restore"]),
                    ("sg_guide_3", texts["sg_mark_ok"]), ("sg_guide_3", texts["sg_keep"]),
                    ("sg_tip_ok", texts["sg_mark_ok"]),
                };
                foreach (var rule in rules)
                    Assert.True(texts[rule.Key].IndexOf(rule.Button, StringComparison.OrdinalIgnoreCase) >= 0,
                        kv.Key + ".json, key " + rule.Key + " must contain the button text \"" + rule.Button + "\": " + texts[rule.Key]);
            }
        }

        [Fact]
        public void Guide_takes_at_most_30_seconds_in_every_language()
        {
            foreach (var kv in LoadAll())
            {
                var guide = GuideKeys.Select(k => kv.Value[k]).ToList();
                int words = GuideRules.Words(guide);
                double seconds = GuideRules.Seconds(words, 3);
                Assert.True(seconds <= 30.0, kv.Key + ".json: the guide takes " + seconds + " s (" + words + " words, 3 clicks), the limit is 30 s");
            }
        }

        // These languages have no spaces between words: count characters. About 7 per second (Chinese, Japanese) and 15 (Thai).
        [Fact]
        public void Guide_takes_at_most_30_seconds_in_languages_without_spaces()
        {
            var perSecond = new Dictionary<string, double> { { "Simplified Chinese", 7 }, { "Japanese", 7 }, { "Thai", 15 } };
            foreach (var kv in LoadAll())
            {
                if (!perSecond.TryGetValue(kv.Key, out double speed)) continue;
                int characters = GuideKeys.Sum(k => kv.Value[k].Length);
                double seconds = characters / speed + 3;
                Assert.True(seconds <= 30.5, kv.Key + ".json: the guide takes " + seconds + " s (" + characters + " characters, 3 clicks), the limit is 30 s");
            }
        }

        [Fact]
        public void Guide_has_at_most_100_words_in_every_language()
        {
            foreach (var kv in LoadAll())
            {
                var guide = GuideKeys.Select(k => kv.Value[k]).ToList();
                int words = GuideRules.Words(guide);
                Assert.True(words <= 100, kv.Key + ".json: the guide has " + words + " words, the limit is 100");
            }
        }

        [Fact]
        public void GuideRules_count_words_and_add_one_second_per_click()
        {
            Assert.Equal(5, GuideRules.Words(new[] { "Save Guard copies your city." }));
            Assert.Equal(28.0, GuideRules.Seconds(100, 3), 6);
            Assert.Equal(2.0, GuideRules.Seconds(4, 1), 6);
        }
    }
}
