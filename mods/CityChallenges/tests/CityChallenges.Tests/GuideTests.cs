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
        public void The_guide_has_three_cards()
        {
            Assert.Equal(3, GuideCards.Count);
            Assert.Equal(3, GuideCards.Keys.Length);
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
            Assert.Equal(TextKeys.GuideClose, GuideCards.ButtonKey(2));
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
