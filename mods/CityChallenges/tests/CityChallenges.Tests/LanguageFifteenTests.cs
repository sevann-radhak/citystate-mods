using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>
    /// The texts of 1.5: the landmark keys, the guide and What's new. The 12 other languages are machine translated;
    /// these tests check their structure, not their quality.
    /// </summary>
    public class LanguageFifteenTests
    {
        private static readonly string[] NameKeys =
        {
            "wonder.factory.name", "wonder.market.name", "wonder.offices.name",
            "wonder.palmhouse.name", "wonder.library.name", "wonder.arch.name"
        };

        private static readonly string[] ButtonKeys = { "landmark.choose", "landmark.back", "landmark.backConfirm" };

        private static readonly string[] Files =
        {
            "English.json", "Dutch.json", "German.json", "French.json", "Italian.json", "Japanese.json", "Korean.json",
            "Polish.json", "Portuguese Brazil.json", "Russian.json", "Simplified Chinese.json", "Spanish.json", "Thai.json", "Turkish.json"
        };

        private static TextTable Table(string file)
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, file)));
        }

        private static IEnumerable<string> FifteenKeys()
        {
            return TextKeys.Fixed.Where(k => k.StartsWith("landmark.") || k.StartsWith("notice.landmark")
                || k.StartsWith("guide.") || k.StartsWith("whatsnew.") || NameKeys.Contains(k));
        }

        [Fact]
        public void All_14_files_have_the_same_keys_in_the_same_order()
        {
            var order = Regex.Matches(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")), "\"key\": \"([^\"]+)\"")
                .Select(m => m.Groups[1].Value).ToList();
            foreach (string file in Files)
            {
                var keys = Regex.Matches(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, file)), "\"key\": \"([^\"]+)\"")
                    .Select(m => m.Groups[1].Value).ToList();
                Assert.True(order.SequenceEqual(keys), file + " has a different key order from English.");
            }
        }

        [Fact]
        public void Every_1_5_key_has_the_same_placeholders_as_English_in_every_language()
        {
            TextTable english = Table("English.json");
            foreach (string file in Files)
            {
                TextTable table = Table(file);
                foreach (string key in FifteenKeys())
                {
                    Assert.Equal(Placeholders(english.Get(key)), Placeholders(table.Get(key)));
                }
            }
        }

        [Fact]
        public void No_landmark_text_is_the_English_one_in_the_12_languages_except_the_names()
        {
            TextTable english = Table("English.json");
            foreach (string file in Files.Where(f => f != "English.json" && f != "Spanish.json"))
            {
                TextTable table = Table(file);
                foreach (string key in FifteenKeys().Where(k => k.StartsWith("landmark.") || k.StartsWith("notice.landmark")))
                {
                    Assert.False(table.Get(key) == english.Get(key), file + " still has the English text of " + key);
                }
            }
        }

        [Fact]
        public void Button_texts_are_at_most_24_letters_in_every_language()
        {
            foreach (string file in Files)
            {
                TextTable table = Table(file);
                foreach (string key in ButtonKeys)
                {
                    Assert.True(table.Get(key).Length <= 24, file + ": " + key + " has " + table.Get(key).Length + " letters.");
                }
            }
        }

        [Fact]
        public void Cut_button_texts_are_at_most_28_characters_in_every_language()
        {
            string[] keys = { "landmark.choose", "landmark.back", "landmark.backConfirm", "wonder.choosePlace" };
            foreach (string file in Files)
            {
                TextTable table = Table(file);
                foreach (string key in keys)
                {
                    Assert.True(table.Get(key).Length <= 28, file + ": " + key + " has " + table.Get(key).Length + " characters.");
                }
            }
        }

        [Fact]
        public void The_guide_is_read_in_30_seconds_or_less_in_all_14_languages()
        {
            foreach (string file in Files)
            {
                TextTable table = Table(file);
                var texts = GuideCards.Keys.Select(k => table.Get(k)).ToList();
                double seconds = CityChallenges.Logic.GuideSeconds.Seconds(texts);
                Assert.True(seconds <= 30.0, file + ": the guide takes " + seconds.ToString("0.0") + " s; the limit is 30 s.");
            }
        }

        [Fact]
        public void What_s_new_takes_15_seconds_or_less_for_every_version_in_all_14_languages()
        {
            foreach (string file in Files)
            {
                TextTable table = Table(file);
                foreach (string seen in new[] { "1.6", "1.5", "1.4", "1.3", "1.2", "1.1", "", "0.9" })
                {
                    var texts = WhatsNewRule.KeysFor(seen).Select(k => table.Get(k)).ToList();
                    double seconds = CityChallenges.Logic.GuideSeconds.Seconds(texts);
                    Assert.True(seconds <= 15.0, file + ", seen " + seen + ": " + seconds.ToString("0.0") + " s; the limit is 15 s.");
                }
            }
        }

        [Fact]
        public void The_first_what_s_new_text_in_English_names_the_eight_new_challenges()
        {
            string text = Table("English.json").Get("whatsnew.1");
            Assert.Contains("eight challenges", text);
            Assert.DoesNotContain("Moai", text);
        }

        [Fact]
        public void The_landmark_confirm_text_has_its_price_placeholder_in_every_language()
        {
            foreach (string file in Files)
            {
                Assert.Contains("{0}", Table(file).Get("landmark.confirm"));
            }
        }

        private static string Placeholders(string text)
        {
            return string.Join(",", Regex.Matches(text, "\\{\\d\\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v));
        }
    }
}
