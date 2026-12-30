using System.Linq;
using System.Collections.Generic;
using System.IO;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The welcome guide: three cards with keys in the text file, the timing of its opening, and its length.</summary>
    public class GuideTests
    {
        // The guide is read in 30 seconds at most, at 150 words a minute.
        private const int MaxWords = 75;

        private static TextTable English()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        [Fact]
        public void The_guide_has_four_cards_each_with_a_picture()
        {
            Assert.Equal(4, GuideCards.Count);
            Assert.Equal(4, GuideCards.Keys.Length);
            Assert.Equal(4, GuideCards.Pictures.Length);
        }

        [Fact]
        public void Each_card_picture_file_is_in_the_project_images_folder()
        {
            string images = Path.Combine(System.AppContext.BaseDirectory, "Images");
            foreach (string file in GuideCards.Pictures.Concat(CityChallenges.Logic.WhatsNewRule.PicturesFor("1.5").Concat(CityChallenges.Logic.WhatsNewRule.PicturesFor("1.4")).Concat(CityChallenges.Logic.WhatsNewRule.PicturesFor("1.6"))))
            {
                Assert.True(File.Exists(Path.Combine(images, file)), "No picture file " + file + " in the project.");
            }
        }

        [Fact]
        public void Each_card_gets_its_own_picture_file_by_position()
        {
            string[] files = CityChallenges.Logic.WhatsNewRule.PicturesFor("1.5");

            Assert.Equal("new170.jpg", GuideCards.PictureOf(files, 0));
            Assert.Equal("new160.jpg", GuideCards.PictureOf(files, 1));
            Assert.Null(GuideCards.PictureOf(files, 2));
            Assert.Null(GuideCards.PictureOf(files, -1));
            Assert.Null(GuideCards.PictureOf(null, 0));
        }

        [Fact]
        public void Each_card_picture_file_is_a_jpeg()
        {
            string images = Path.Combine(System.AppContext.BaseDirectory, "Images");
            foreach (string file in GuideCards.Pictures.Concat(CityChallenges.Logic.WhatsNewRule.PicturesFor("1.5").Concat(CityChallenges.Logic.WhatsNewRule.PicturesFor("1.4")).Concat(CityChallenges.Logic.WhatsNewRule.PicturesFor("1.6"))))
            {
                byte[] head = File.ReadAllBytes(Path.Combine(images, file));
                Assert.True(head.Length > 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF, file + " is not a JPEG file.");
            }
        }

        [Fact]
        public void Every_card_key_is_a_fixed_key_and_is_in_English()
        {
            TextTable english = English();

            foreach (string key in GuideCards.Keys)
            {
                Assert.Contains(key, TextKeys.Fixed);
                Assert.True(english.Has(key), "English.json has no text for " + key);
            }
        }

        [Fact]
        public void The_button_says_next_and_the_last_card_says_close()
        {
            Assert.Equal(TextKeys.GuideNext, GuideCards.ButtonKey(0));
            Assert.Equal(TextKeys.GuideNext, GuideCards.ButtonKey(1));
            Assert.Equal(TextKeys.GuideNext, GuideCards.ButtonKey(2));
            Assert.Equal(TextKeys.GuideClose, GuideCards.ButtonKey(3));
        }

        [Fact]
        public void The_guide_texts_are_read_in_30_seconds_or_less()
        {
            TextTable english = English();
            int words = 0;
            foreach (string key in GuideCards.Keys)
            {
                words += english.Get(key).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length;
            }

            Assert.True(words <= MaxWords, "The guide has " + words + " words; the limit is " + MaxWords + " (30 s at 150 words a minute).");
        }

        [Fact]
        public void The_guide_opens_after_four_seconds_of_a_free_city()
        {
            var timing = new GuideTiming();

            Assert.False(timing.Step(10f, true));
            Assert.False(timing.Step(13.9f, true));
            Assert.True(timing.Step(14f, true));
        }

        [Fact]
        public void A_window_or_a_loading_city_restarts_the_wait()
        {
            var timing = new GuideTiming();
            timing.Step(0f, true);
            timing.Step(3f, false);

            Assert.False(timing.Step(4f, true));
            Assert.True(timing.Step(8f, true));
        }

        [Fact]
        public void Reset_starts_the_wait_again()
        {
            var timing = new GuideTiming();
            timing.Step(0f, true);
            timing.Step(5f, true);
            timing.Reset();

            Assert.False(timing.Step(6f, true));
            Assert.True(timing.Step(10f, true));
        }

        [Fact]
        public void The_wait_is_four_seconds()
        {
            Assert.Equal(4f, GuideTiming.WaitSeconds);
        }
    }
}
