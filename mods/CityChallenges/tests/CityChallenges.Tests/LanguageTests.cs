using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>
    /// The 14 languages of the 1.0 texts (English plus 13). Same keys, no empty text, same placeholders.
    /// Files are named as in Fire Department's Loc folder: by English language name.
    /// </summary>
    public class LanguageTests
    {
        public static readonly string[] Languages =
        {
            "en", "nl", "de", "fr", "it", "ja", "ko", "pl", "pt-BR", "ru", "zh-CN", "es", "th", "tr"
        };

        /// <summary>
        /// Keys whose English text is copied into every language file until the owner approves the English text
        /// and the translations are made. Empty now: add a key only while its translation is missing.
        /// </summary>
        public static readonly string[] AwaitingTranslation = { };

        private static readonly Dictionary<string, string> FileNames = new Dictionary<string, string>
        {
            { "en", "English.json" }, { "nl", "Dutch.json" }, { "de", "German.json" }, { "fr", "French.json" },
            { "it", "Italian.json" }, { "ja", "Japanese.json" }, { "ko", "Korean.json" }, { "pl", "Polish.json" },
            { "pt-BR", "Portuguese Brazil.json" }, { "ru", "Russian.json" }, { "zh-CN", "Simplified Chinese.json" },
            { "es", "Spanish.json" }, { "th", "Thai.json" }, { "tr", "Turkish.json" }
        };

        private static string PathOf(string language)
        {
            return Path.Combine(System.AppContext.BaseDirectory, FileNames[language]);
        }

        private static TextTable Load(string language)
        {
            return TextTable.Parse(File.ReadAllText(PathOf(language)));
        }

        private static List<string> Placeholders(string text)
        {
            return Regex.Matches(text, @"\{\d+\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v).ToList();
        }

        [Fact]
        public void Fourteen_language_files_are_present()
        {
            Assert.Equal(14, Languages.Length);
            Assert.All(Languages, lang => Assert.True(File.Exists(PathOf(lang)), lang));
        }

        [Fact]
        public void Every_language_has_the_same_keys_as_english()
        {
            TextTable english = Load("en");

            foreach (string lang in Languages.Where(l => l != "en"))
            {
                TextTable other = Load(lang);
                Assert.Empty(english.Keys.Where(k => !other.Has(k)).Select(k => lang + " missing " + k));
                Assert.Empty(other.Keys.Where(k => !english.Has(k)).Select(k => lang + " extra " + k));
            }
        }

        [Fact]
        public void No_text_is_empty_in_any_language()
        {
            foreach (string lang in Languages)
            {
                TextTable texts = Load(lang);
                Assert.All(texts.Keys, k => Assert.False(string.IsNullOrWhiteSpace(texts.Get(k)), lang + " " + k));
            }
        }

        [Fact]
        public void Every_language_keeps_the_placeholders_of_english()
        {
            TextTable english = Load("en");

            foreach (string lang in Languages.Where(l => l != "en"))
            {
                TextTable other = Load(lang);
                foreach (string key in english.Keys)
                {
                    Assert.True(Placeholders(english.Get(key)).SequenceEqual(Placeholders(other.Get(key))),
                        lang + " " + key);
                }
            }
        }

        [Fact]
        public void Every_language_keeps_the_mod_name()
        {
            foreach (string lang in Languages)
            {
                Assert.Equal(ModInfo.Name, Load(lang).Get(TextKeys.ModName));
            }
        }

        [Fact]
        public void Keys_awaiting_translation_have_the_english_text_in_every_language()
        {
            TextTable english = Load("en");

            // Spanish is an original text too, so it is not in the list.
            foreach (string lang in Languages.Where(l => l != "en" && l != "es"))
            {
                TextTable other = Load(lang);
                foreach (string key in AwaitingTranslation)
                    Assert.True(english.Get(key) == other.Get(key), lang + " " + key);
            }
        }

        [Fact]
        public void Every_language_has_all_fixed_keys()
        {
            foreach (string lang in Languages)
            {
                TextTable texts = Load(lang);
                Assert.All(TextKeys.Fixed, k => Assert.True(texts.Has(k), lang + " " + k));
            }
        }
    }
}
