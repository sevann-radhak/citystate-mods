using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    public class TextsTests
    {
        private static TextTable EnglishTexts()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        private static ChallengeCatalog BasePack()
        {
            return ChallengeCatalog.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "base.json")), Metric.Known);
        }

        [Fact]
        public void English_file_has_every_fixed_key()
        {
            TextTable texts = EnglishTexts();

            Assert.All(TextKeys.Fixed, k => Assert.True(texts.Has(k), k));
        }

        [Fact]
        public void Every_challenge_and_chapter_has_a_name_and_a_description()
        {
            TextTable texts = EnglishTexts();
            ChallengeCatalog catalog = BasePack();

            foreach (ChallengeDefinition def in catalog.Challenges)
            {
                Assert.True(texts.Has(TextKeys.ChallengeName(def.Id)), def.Id + " name");
                Assert.True(texts.Has(TextKeys.ChallengeDescription(def.Id)), def.Id + " description");
                Assert.True(texts.Has(TextKeys.ChapterName(def.Chapter)), def.Chapter + " chapter");
            }
        }

        [Fact]
        public void Mod_name_is_the_one_constant_and_the_update_title_carries_it()
        {
            TextTable texts = EnglishTexts();

            Assert.Equal(ModInfo.Name, texts.Get(TextKeys.ModName));
            Assert.Equal("What's new in City Challenges 1.7.0", ModInfo.WhatsNewTitle);
            Assert.Equal(ModInfo.WhatsNewTitle, texts.Get(TextKeys.WhatsNewTitle, ModInfo.Version));
        }

        [Fact]
        public void Every_wonder_has_an_English_name()
        {
            TextTable texts = EnglishTexts();
            WonderCatalog catalog = WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));

            foreach (WonderDefinition def in catalog.Wonders)
            {
                Assert.True(texts.Has(TextKeys.WonderName(def.Id)), def.Id + " name");
            }
        }

        [Fact]
        public void The_version_is_the_same_in_the_code_the_mod_file_and_the_project()
        {
            string modJson = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "mod.json"));
            string project = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "CityChallenges.csproj"));

            Assert.Contains("\"version\": \"" + ModInfo.Version + "\"", modJson);
            Assert.Contains("<Version>" + ModInfo.Version + "</Version>", project);
        }

        [Fact]
        public void No_text_is_empty()
        {
            TextTable texts = EnglishTexts();

            Assert.All(texts.Keys, k => Assert.False(string.IsNullOrWhiteSpace(texts.Get(k)), k));
        }

        [Fact]
        public void Placeholders_are_filled_in_order()
        {
            TextTable texts = EnglishTexts();

            Assert.Equal("The medal file could not be opened. No medals are counted until you load the city again.",
                texts.Get(TextKeys.NoticeFileNotOpened));
            Assert.Equal("7 of 12 months", texts.Get(TextKeys.ProgressMonths, 7, 12));
            Assert.Equal("Year 14", texts.Get(TextKeys.WindowHeader, 14));
            Assert.Equal("2/4", texts.Get(TextKeys.ChapterCount, 2, 4));
        }

        [Fact]
        public void Missing_key_shows_its_name_in_brackets()
        {
            var texts = new TextTable(new Dictionary<string, string>());

            Assert.Equal("[nothing.here]", texts.Get("nothing.here"));
        }

        [Fact]
        public void Texts_file_must_have_an_entries_array_of_key_and_text()
        {
            Assert.Throws<System.FormatException>(() => TextTable.Parse("[\"a\"]"));
            Assert.Throws<System.FormatException>(() => TextTable.Parse("{\"a\": \"flat form is refused\"}"));
            Assert.Throws<System.FormatException>(() => TextTable.Parse("{\"entries\":[{\"key\":\"cc_a\",\"text\":1}]}"));
            Assert.Throws<System.FormatException>(() => TextTable.Parse("{\"entries\":[{\"text\":\"no key\"}]}"));
            Assert.Throws<System.FormatException>(() => TextTable.Parse("{\"entries\":[{\"key\":\"cc_a\"}]}"));
        }

        [Fact]
        public void Texts_file_refuses_a_key_given_twice()
        {
            Assert.Throws<System.FormatException>(() => TextTable.Parse(
                "{\"entries\":[{\"key\":\"cc_a\",\"text\":\"x\"},{\"key\":\"cc_a\",\"text\":\"y\"}]}"));
        }

        [Fact]
        public void Texts_file_refuses_a_key_without_the_cc_prefix()
        {
            Assert.Throws<System.FormatException>(() => TextTable.Parse(
                "{\"entries\":[{\"key\":\"a.b\",\"text\":\"x\"}]}"));
            Assert.Throws<System.FormatException>(() => TextTable.Parse(
                "{\"entries\":[{\"key\":\"cc_\",\"text\":\"x\"}]}"));
        }

        [Fact]
        public void Texts_file_reads_entries_in_fire_department_form()
        {
            TextTable texts = TextTable.Parse("{\"entries\":[{\"key\":\"cc_a.b\",\"text\":\"Hi {0}\"}]}");

            Assert.Equal("Hi 5", texts.Get("a.b", 5));
            Assert.False(texts.Has("cc_a.b"));
        }
    }
}
