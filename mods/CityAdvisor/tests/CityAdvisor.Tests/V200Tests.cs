using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.0.0: the "What's new" cards of the new look, for every older version and in every language.</summary>
    public class V200Tests
    {
        public static IEnumerable<object[]> OlderVersions() =>
            WhatsNew.Table.Select(c => c.Version).Concat(new[] { "1.0.0", "1.1.0", "1.2.0", "1.2.1", "1.7.2" })
                .Where(v => Version.Parse(v) < new Version(2, 0, 0)).Distinct().Select(v => new object[] { v });   // only the versions before 2.0.0 (2.1.0 and later are newer)

        [Theory]
        [MemberData(nameof(OlderVersions))]
        public void EveryOlderPlayerReadsTheThreeCardsOf200InAtMost15Seconds(string lastSeen)
        {
            IReadOnlyList<WhatsNewCard> cards = WhatsNew.CardsFor(lastSeen, "2.0.0");
            Assert.Equal(new[] { "2.0.0", "2.0.0", "2.0.0" }, cards.Select(c => c.Version));
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> text = LocFiles.Load(file);
                List<string> news = new() { text[TextKeys.WhatsNewTitle] };
                news.AddRange(cards.SelectMany(c => new[] { text[c.TitleKey], text[c.BodyKey] }));
                Assert.All(news, s => Assert.False(string.IsNullOrWhiteSpace(s), file));
                double seconds = (news.Sum(s => s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length) / 4.0) + cards.Count;
                Assert.True(seconds <= 15.0, file + ": " + seconds + " s");
            }
        }

        [Fact]
        public void TheLookCardTriesTheOtherTheme()
        {
            // An older player keeps his light theme: the button of the card shows the dark one, and takes it back.
            WhatsNewCard look = WhatsNew.CardsFor("1.9.0", "2.0.0")[0];
            Assert.Equal(TextKeys.WhatsNewTry, look.ButtonKeyFor(false));
            Assert.Equal(TextKeys.ConfigThemeLight, look.ButtonKeyFor(true));
        }

        [Theory]
        [InlineData(500f, 900f, 776f, 376f)]   // The legend above (124) went away: the list moves up as much, the card stays
        [InlineData(500f, 900f, 900f, 500f)]   // Nothing changed above
        [InlineData(50f, 200f, 76f, 0f)]       // Near the top: as far as the list allows
        [InlineData(1350f, 1700f, 1800f, 1400f)]   // Near the end: not past it
        public void TheClickedCardKeepsItsPlace(float offset, float before, float after, float expected)
        {
            Assert.Equal(expected, ListScroll.OffsetToKeepRow(offset, before, after, 2000f, 600f));
        }
    }
}
