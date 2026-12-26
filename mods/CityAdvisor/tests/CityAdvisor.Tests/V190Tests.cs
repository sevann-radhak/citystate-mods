using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.9.0: the "What's new" cards of the version (A main, C and D minor), and their reading time in every language.</summary>
    public class V190Tests
    {
        /// <summary>4 words a second, plus 1 s for each click (one per card), as in WhatsNewTests.</summary>
        private static double Seconds(IEnumerable<string> texts, int clicks)
        {
            int words = texts.Sum(t => t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length);
            return (words / 4.0) + clicks;
        }

        [Fact]
        public void TheMainCardOfA190PlayerIsTheFoldingOneAndTheTwoSmallOnesFollow()
        {
            Assert.Equal(
                new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV190ToolbarTitle, TextKeys.WhatsNewV190F1Title },
                WhatsNew.CardsFor(WhatsNew.Table, "1.8.0", "1.9.0").Select(c => c.TitleKey));
        }

        [Theory]
        [InlineData("1.8.1")]
        [InlineData("1.8.0")]
        public void ThePlayerFrom181Or180SeesTheThreeCards(string lastSeen)
        {
            Assert.Equal(3, WhatsNew.CardsFor(WhatsNew.Table, lastSeen, "1.9.0").Count);
        }

        [Fact]
        public void TheNewCardsShowForAPlayerOf180()
        {
            Assert.Equal("1.9.0", WhatsNew.CurrentVersion);
            Assert.Equal(3, WhatsNew.CardsFor("1.8.0").Count(c => c.Version == "1.9.0"));
        }

        [Theory]
        [InlineData("1.0.0")]
        [InlineData("1.6.0")]
        [InlineData("1.7.0")]
        [InlineData("1.7.1")]
        [InlineData("1.7.2")]
        [InlineData("1.8.0")]
        [InlineData("1.8.1")]
        public void TheNewsOfA190FitsIn15SecondsInEveryLanguage(string lastSeen)
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> text = LocFiles.Load(file);
                IReadOnlyList<WhatsNewCard> cards = WhatsNew.CardsFor(WhatsNew.Table, lastSeen, "1.9.0");
                var news = new List<string> { text[TextKeys.WhatsNewTitle] };
                news.AddRange(cards.SelectMany(c => new[] { text[c.TitleKey], text[c.BodyKey] }));
                Assert.True(Seconds(news, cards.Count) <= 15.0, file + " from " + lastSeen + ": " + Seconds(news, cards.Count) + " s");
            }
        }

        [Fact]
        public void TheLandTaxIsOptionalAndTheGameMembersNameItsFields()
        {
            var finance = new CityAdvisor.src.Core.City.FinanceSnapshot();
            Assert.Null(finance.LandTax);   // An older build: no row

            finance = finance with { LandTax = new CityAdvisor.src.Core.City.LandTaxLine(0.5f, 1234.0) };
            Assert.Equal(1234.0, finance.LandTax.Income);

            var names = CityAdvisor.src.Core.Robustness.GameMembers.LandTax.Select(m => m.Name).ToArray();
            Assert.Contains("landTax", names);
            Assert.Contains("landTaxIncome", names);
        }

        [Fact]
        public void EveryNewCardHasItsTextInEveryLanguage()
        {
            string[] keys =
            {
                TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV190FoldBody,
                TextKeys.WhatsNewV190ToolbarTitle, TextKeys.WhatsNewV190ToolbarBody,
                TextKeys.WhatsNewV190F1Title, TextKeys.WhatsNewV190F1Body,
            };
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> text = LocFiles.Load(file);
                foreach (string key in keys)
                {
                    Assert.True(text.ContainsKey(key) && !string.IsNullOrWhiteSpace(text[key]), file + ": " + key);
                }
            }
        }
    }
}
