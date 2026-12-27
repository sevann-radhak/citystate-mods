using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class TextTests
    {
        private const int GuideCards = 4;

        private static readonly string ModFolder = FindModFolder();
        private static readonly Dictionary<string, Dictionary<string, string>> Languages = LoadLanguages();

        public static IEnumerable<object[]> AllLanguages => Languages.Keys.Select(language => new object[] { language });

        [Fact]
        public void The_mod_has_the_14_languages_of_the_game()
        {
            Assert.Equal(new[]
            {
                "Dutch", "English", "French", "German", "Italian", "Japanese", "Korean", "Polish", "Portuguese Brazil", "Russian",
                "Simplified Chinese", "Spanish", "Thai", "Turkish",
            }, Languages.Keys.OrderBy(language => language, System.StringComparer.Ordinal));
        }

        [Theory]
        [MemberData(nameof(AllLanguages))]
        public void A_language_has_the_same_texts_and_values_as_English(string language)
        {
            Assert.Equal(Describe("English"), Describe(language));
        }

        [Theory]
        [MemberData(nameof(AllLanguages))]
        public void No_text_is_empty(string language)
        {
            Assert.DoesNotContain(Languages[language], text => string.IsNullOrWhiteSpace(text.Value));
        }

        [Theory]
        [MemberData(nameof(AllLanguages))]
        public void The_guide_takes_30_seconds_at_most(string language)
        {
            string[] cards = Enumerable.Range(1, GuideCards).Select(card => Languages[language]["fd_guide_" + card]).ToArray();
            double seconds = GuideRules.Seconds(cards);
            // Owner's exception for version 1.7.1 only: the Spanish guide keeps its approved last sentence, 30.8 s.
            // The limit of 30 s stays for every other language and version.
            double limit = language == "Spanish" && GuideRules.CurrentVersion == "1.7.1" ? 31.0 : GuideRules.MaxSeconds;
            Assert.True(seconds <= limit, $"{language}: {seconds:0.0} s");
        }

        // Release rule: the window covers the whole gap in 15 s, whatever version the player had. An empty version is 1.0.0.
        [Theory]
        [InlineData("")]
        [InlineData("1.0.0")]
        [InlineData("1.1.0")]
        [InlineData("1.2.0")]
        [InlineData("1.2.1")]
        [InlineData("1.3.0")]
        [InlineData("1.3.2")]
        [InlineData("1.4.0")]
        [InlineData("1.5.0")]
        [InlineData("1.6.0")]
        public void Each_last_seen_version_reads_its_English_news_in_15_seconds(string seen)
        {
            double seconds = GuideRules.Seconds(new[] { Languages["English"][GuideRules.NewsText(seen)] });
            Assert.True(seconds <= GuideRules.MaxNewsSeconds, $"seen {seen}: {seconds:0.0} s");
        }

        [Theory]
        [MemberData(nameof(AllLanguages))]
        public void What_s_new_takes_15_seconds_at_most(string language)
        {
            foreach (string key in new[] { "fd_new_170", "fd_new_170_150", "fd_new_170_140", "fd_new_170_older", "fd_new_170_first" })
            {
                double seconds = GuideRules.Seconds(new[] { Languages[language][key] });
                Assert.True(seconds <= GuideRules.MaxNewsSeconds, $"{language} {key}: {seconds:0.0} s");
            }
        }

        [Fact]
        public void The_code_and_the_texts_use_the_same_keys()
        {
            // A literal that ends with "_" is the start of a key: "fd_guide_" + number.
            string[] literals = Directory.GetFiles(Path.Combine(ModFolder, "src"), "*.cs", SearchOption.AllDirectories)
                .SelectMany(file => Regex.Matches(File.ReadAllText(file), "\"(fd_[a-z0-9_]+)\"").Select(match => match.Groups[1].Value))
                .Distinct().ToArray();
            string[] keys = Languages["English"].Keys.ToArray();

            Assert.DoesNotContain(literals, literal => !keys.Any(key => Uses(literal, key)));
            Assert.DoesNotContain(keys, key => !literals.Any(literal => Uses(literal, key)));
        }

        [Theory]
        [InlineData(1.25 + 1, "one two three four five")]
        [InlineData(1.0 + 1, "一二三四五六七八九十")]
        [InlineData(0.5 + 2, "one", "two")]
        public void Reading_time_counts_words_letters_of_packed_languages_and_clicks(double seconds, params string[] cards)
        {
            Assert.Equal(seconds, GuideRules.Seconds(cards), 3);
        }

        [Theory]
        [InlineData(0, 0, false)] // 1.7.1: the guide never comes back by itself
        [InlineData(1, 0, false)]
        [InlineData(2, 0, false)]
        [InlineData(3, 0, false)] // the last card
        public void A_guide_that_the_player_did_not_read_does_not_come_back(int card, int returns, bool comesBack)
        {
            Assert.Equal(comesBack, GuideRules.ComesBack(card, GuideCards, returns));
        }

        [Fact]
        public void No_language_has_a_key_of_the_removed_vote()
        {
            foreach (var language in Languages)
            {
                Assert.DoesNotContain(language.Value.Keys, key => key.StartsWith("fd_vote", StringComparison.Ordinal));
            }
        }

        [Fact]
        public void The_news_of_1_7_0_no_longer_talks_about_a_report()
        {
            foreach (string key in new[] { "fd_new_170", "fd_new_170_150", "fd_new_170_140", "fd_new_170_older", "fd_new_170_first" })
            {
                Assert.DoesNotContain("report", Languages["English"][key], StringComparison.OrdinalIgnoreCase);
            }
        }

        private static bool Uses(string literal, string key) => literal == key || literal.EndsWith('_') && key.StartsWith(literal, StringComparison.Ordinal);

        private static string[] Describe(string language) => Languages[language]
            .Select(text => text.Key + " " + string.Join(" ", Regex.Matches(text.Value, @"\{\d+\}").Select(match => match.Value).OrderBy(value => value)))
            .OrderBy(line => line, StringComparer.Ordinal).ToArray();

        private static string FindModFolder()
        {
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string mod = Path.Combine(folder.FullName, "src", "FireDepartment");
                if (Directory.Exists(Path.Combine(mod, "Loc"))) return mod;
            }
            throw new DirectoryNotFoundException("The Loc folder is not above " + AppContext.BaseDirectory);
        }

        private static Dictionary<string, Dictionary<string, string>> LoadLanguages()
        {
            return Directory.GetFiles(Path.Combine(ModFolder, "Loc"), "*.json").ToDictionary(Path.GetFileNameWithoutExtension, file =>
            {
                using JsonDocument json = JsonDocument.Parse(File.ReadAllText(file));
                return json.RootElement.GetProperty("entries").EnumerateArray()
                    .ToDictionary(entry => entry.GetProperty("key").GetString(), entry => entry.GetProperty("text").GetString());
            });
        }
    }
}
