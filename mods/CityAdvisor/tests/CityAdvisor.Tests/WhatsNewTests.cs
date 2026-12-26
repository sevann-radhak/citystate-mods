using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.1: the "What's new" window, the NEW chips, the six-step tour and the window height.</summary>
    public class WhatsNewTests
    {
        private static WhatsNewCard Card(string version, string name, WhatsNewAction action = WhatsNewAction.None)
        {
            return new WhatsNewCard(version, "t." + name, "b." + name, action);
        }

        [Fact]
        public void TheCurrentVersionIsTheOneInModJson()
        {
            string dir = AppContext.BaseDirectory;
            string json = null;
            while (dir != null && json == null)
            {
                string candidate = Path.Combine(dir, "src", "CityAdvisor", "mod.json");
                json = File.Exists(candidate) ? File.ReadAllText(candidate) : null;
                dir = Directory.GetParent(dir)?.FullName;
            }
            Assert.NotNull(json);
            using JsonDocument doc = JsonDocument.Parse(json);
            Assert.Equal(WhatsNew.CurrentVersion, doc.RootElement.GetProperty("version").GetString());
        }

        [Theory]
        [InlineData("1.2.1")]
        [InlineData("1.2.0")]
        [InlineData("1.1.0")]
        [InlineData("1.0.0")]
        [InlineData(null)]
        [InlineData("")]
        public void EveryOlderPlayerSeesTheThreeNewestCards(string lastSeen)
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor(lastSeen).Select(c => c.TitleKey));
        }

        [Fact]
        public void A130PlayerSeesTheTruckCardAndTheTwoCardsOf170()
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor("1.3.0").Select(c => c.TitleKey));
        }

        [Fact]
        public void A131PlayerSeesTheTruckCardAndTheTwoCardsOf170()
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor("1.3.1").Select(c => c.TitleKey));
        }

        [Fact]
        public void A170PlayerSeesTheFoldTrucksAndToolbarCards()
        {
            // 1.9.0: the 1.8.1 keys card and the 1.7.1 fire card are minor, so the 1.9.0 minor card takes the third slot.
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV190ToolbarTitle }, WhatsNew.CardsFor("1.7.0").Select(c => c.TitleKey));
        }

        [Theory]
        [InlineData("1.7.1")]
        [InlineData("1.7.2")]
        public void A171And172PlayersSeeTheTruckAndKeyCards(string lastSeen)
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV190ToolbarTitle }, WhatsNew.CardsFor(lastSeen).Select(c => c.TitleKey));
        }

        [Fact]
        public void A160PlayerSeesTheTruckCardAndTheTwoCardsOf170()
        {
            // 1.8.0: the fire card (minor) comes after the main cards, so the three slots go to the main ones.
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor("1.6.0").Select(c => c.TitleKey));
        }

        [Fact]
        public void AMinorCardNeverTakesThePlaceOfAMainOne()
        {
            WhatsNewCard[] table = { Card("1.3.1", "small") with { Minor = true }, Card("1.3.0", "c"), Card("1.2.1", "b"), Card("1.2.0", "a") };
            Assert.Equal(new[] { "t.c", "t.b", "t.a" }, WhatsNew.CardsFor(table, "1.1.0", "1.3.1").Select(c => c.TitleKey));
            Assert.Equal(new[] { "t.c", "t.small" }, WhatsNew.CardsFor(table, "1.2.1", "1.3.1").Select(c => c.TitleKey));
        }

        [Fact]
        public void A180PlayerSeesTheThreeCardsOf190()
        {
            // The 1.8.1 keys card is minor and drops out for a player from 1.8.0: the three 1.9.0 cards take the slots.
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV190ToolbarTitle, TextKeys.WhatsNewV190F1Title }, WhatsNew.CardsFor("1.8.0").Select(c => c.TitleKey));
        }

        [Theory]
        [InlineData("1.9.0")]
        [InlineData("2.0")]
        public void APlayerWhoSawThisVersionSeesNothing(string lastSeen)
        {
            Assert.Empty(WhatsNew.CardsFor(lastSeen));
        }

        [Fact]
        public void A132PlayerSeesTheTruckCardAndTheTwoCardsOf170()
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor("1.3.2").Select(c => c.TitleKey));
        }

        [Fact]
        public void A141PlayerSeesTheTruckCardAndTheTwoCardsOf170()
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor("1.4.1").Select(c => c.TitleKey));
        }

        [Fact]
        public void A142PlayerSeesTheTruckCardAndTheTwoCardsOf170()
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor("1.4.2").Select(c => c.TitleKey));
        }

        [Fact]
        public void A150PlayerSeesTheTruckCardAndTheTwoCardsOf170()
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor("1.5.0").Select(c => c.TitleKey));
        }

        [Fact]
        public void A140PlayerSeesTheTruckCardAndTheTwoCardsOf170()
        {
            Assert.Equal(new[] { TextKeys.WhatsNewV190FoldTitle, TextKeys.WhatsNewV180TrucksTitle, TextKeys.WhatsNewV170BusinessTitle }, WhatsNew.CardsFor("1.4.0").Select(c => c.TitleKey));
        }

        [Fact]
        public void TheCardsOfThisVersionHaveNoButton()
        {
            IReadOnlyList<WhatsNewCard> cards = WhatsNew.CardsFor("1.2.0");
            Assert.All(cards, c => Assert.Equal(WhatsNewAction.None, c.Action));
            Assert.All(cards, c => Assert.Null(c.ButtonKey));
        }

        [Fact]
        public void TheBusAdviceAndTheThemeButtonsStillWork()
        {
            var bus = new WhatsNewCard("1.2.1", "t", "b", WhatsNewAction.ShowBusAdvice);
            var theme = new WhatsNewCard("1.2.1", "t", "b", WhatsNewAction.TryDarkTheme);
            Assert.Equal(TextKeys.WhatsNewShow, bus.ButtonKey);
            Assert.Equal(TextKeys.WhatsNewTry, theme.ButtonKey);
            Assert.Equal(TextKeys.WhatsNewTry, theme.ButtonKeyFor(false));
            Assert.Equal(TextKeys.ConfigThemeLight, theme.ButtonKeyFor(true));
            Assert.Equal(TextKeys.WhatsNewShow, bus.ButtonKeyFor(true));
            Assert.Null(new WhatsNewCard("1.2.1", "t", "b", WhatsNewAction.None).ButtonKeyFor(true));
        }

        [Fact]
        public void TheNewestVersionComesFirstAndAtMostTwoCardsShow()
        {
            WhatsNewCard[] table =
            {
                Card("1.2.0", "a"), Card("1.2.1", "b"), Card("1.3.0", "c"),
            };

            Assert.Equal(3, WhatsNew.MaxCards);
            List<string> shown = WhatsNew.CardsFor(table, "1.1.0", "1.3.0").Select(c => c.TitleKey).ToList();
            Assert.Equal(new[] { "t.c", "t.b", "t.a" }, shown);
        }

        [Fact]
        public void OnlyVersionsAfterTheLastSeenAndUpToTheCurrentShow()
        {
            WhatsNewCard[] table = { Card("1.2.0", "a"), Card("1.2.1", "b"), Card("1.3.0", "c") };
            Assert.Equal(new[] { "t.b" }, WhatsNew.CardsFor(table, "1.2.0", "1.2.1").Select(c => c.TitleKey));
            Assert.Equal(new[] { "t.c", "t.b" }, WhatsNew.CardsFor(table, "1.2.0", "1.3.0").Select(c => c.TitleKey));
            Assert.Empty(WhatsNew.CardsFor(table, "1.3.0", "1.3.0"));
        }

        [Fact]
        public void VersionsAreComparedAsNumbersNotAsText()
        {
            WhatsNewCard[] table = { Card("1.10.0", "a") };
            Assert.Single(WhatsNew.CardsFor(table, "1.9.0", "1.10.0"));
        }

        [Fact]
        public void ANewPlayerGetsTheTourAndNeverTheNews()
        {
            Assert.Equal(StartupWindow.Tour, WhatsNew.Startup(false, null));
            Assert.Equal(StartupWindow.Tour, WhatsNew.Startup(false, "1.2.0"));
        }

        [Fact]
        public void AnUpdatingPlayerGetsTheNews()
        {
            Assert.Equal(StartupWindow.News, WhatsNew.Startup(true, null));
            Assert.Equal(StartupWindow.News, WhatsNew.Startup(true, "1.2.0"));
            Assert.Equal(StartupWindow.None, WhatsNew.Startup(true, WhatsNew.CurrentVersion));
        }

        [Fact]
        public void ATourDonePlayerWithoutAVersionCountsFrom100()
        {
            // lastSeenVersion is new in 1.2.1 and welcomeDone is older (1.0.0): the file cannot say if he comes from 1.0.0, 1.1.0 or 1.2.0.
            Assert.Equal(WhatsNew.BaselineVersion, WhatsNew.EffectiveLastSeen(true, null));
            Assert.Equal(WhatsNew.BaselineVersion, WhatsNew.EffectiveLastSeen(true, " "));
            Assert.Equal("1.2.0", WhatsNew.EffectiveLastSeen(true, "1.2.0"));
            Assert.Null(WhatsNew.EffectiveLastSeen(false, null));
        }

        [Fact]
        public void EveryCardTextExistsInEnglish()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            foreach (WhatsNewCard card in WhatsNew.Table)
            {
                Assert.True(english.ContainsKey(card.TitleKey), card.TitleKey);
                Assert.True(english.ContainsKey(card.BodyKey), card.BodyKey);
                Assert.True(card.ButtonKey == null || english.ContainsKey(card.ButtonKey), card.ButtonKey);
            }
        }

        [Fact]
        public void ANewChipShowsUntilItIsClickedOrThreeCitiesLoaded()
        {
            Assert.True(WhatsNew.ChipVisible(WhatsNew.ChipTheme, new List<string>(), 0));
            Assert.True(WhatsNew.ChipVisible(WhatsNew.ChipTheme, new List<string>(), 2));
            Assert.False(WhatsNew.ChipVisible(WhatsNew.ChipTheme, new List<string>(), 3));
            Assert.False(WhatsNew.ChipVisible(WhatsNew.ChipTheme, new List<string> { WhatsNew.ChipTheme }, 0));
            Assert.True(WhatsNew.ChipVisible(WhatsNew.ChipBusAdvice, new List<string> { WhatsNew.ChipTheme }, 0));
            Assert.True(WhatsNew.ChipVisible(WhatsNew.ChipTheme, null, 0));
            Assert.False(WhatsNew.ChipVisible(null, null, 0));
        }

        [Fact]
        public void ANewInstallSeesTheTourOnceAndNeverTheNews()
        {
            bool done = false;
            string seen = string.Empty;   // A fresh settings file
            Assert.Equal(StartupWindow.Tour, WhatsNew.Startup(done, seen));
            (done, seen) = WhatsNew.AfterTour(done, seen);
            Assert.True(done);
            Assert.Equal(WhatsNew.CurrentVersion, seen);
            Assert.Equal(StartupWindow.None, WhatsNew.Startup(done, seen));   // The next load: nothing
            Assert.Equal(StartupWindow.None, new NewsSession().Decide(done, seen, out _, out string mark));
            Assert.Null(mark);
        }

        [Fact]
        public void AnExistingPlayerNeverSeesTheTourByItself()
        {
            foreach (string seen in new[] { null, string.Empty, "1.1.0", "1.2.0", WhatsNew.CurrentVersion })
            {
                Assert.NotEqual(StartupWindow.Tour, WhatsNew.Startup(true, seen));
            }
            // Watching the tour again from the options changes nothing in the version he saw.
            Assert.Equal((true, "1.2.0"), WhatsNew.AfterTour(true, "1.2.0"));
        }

        [Fact]
        public void Version130HasNoNewChips()
        {
            Assert.Empty(WhatsNew.ChipIds);
            Assert.False(WhatsNew.ChipShown(WhatsNew.ChipBusAdvice, new List<string>(), 0));
            Assert.False(WhatsNew.ChipShown(WhatsNew.ChipTheme, null, 0));
        }

        [Fact]
        public void TheTourHasFiveStepsWithTheirTexts()
        {
            Assert.Equal(5, WelcomeTour.StepCount);
            Dictionary<string, string> english = LocFiles.Load("English.json");
            for (int i = 1; i <= WelcomeTour.StepCount; i++)
            {
                Assert.True(english.ContainsKey("cityadvisor.welcome.s" + i + ".title"), "title " + i);
                Assert.True(english.ContainsKey("cityadvisor.welcome.s" + i + ".body"), "body " + i);
            }
        }

        [Fact]
        public void TheTourTalksAboutFirstTheCityTabTheMarkersAndTheGear()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            Assert.Contains(english[TextKeys.CardFirst], english[TextKeys.WelcomeStep3Body]);
            Assert.Contains("City", english[TextKeys.WelcomeStep4Title]);
            Assert.Contains("alerts", english[TextKeys.WelcomeStep4Body]);
            Assert.Contains("{0}", english[TextKeys.WelcomeStep5Body]);
            Assert.Contains("gear", english[TextKeys.WelcomeStep5Body]);
        }

        // ---------- Release rule (skill city-advisor-release-tutorials): tour <= 30 s, What's new <= 15 s for any gap ----------

        /// <summary>4 words a second, plus 1 s for each click (one per step or card).</summary>
        private static double Seconds(IEnumerable<string> texts, int clicks)
        {
            int words = texts.Sum(t => t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length);
            return (words / 4.0) + clicks;
        }

        [Fact]
        public void TheTourTakesAtMost30Seconds()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            var texts = new List<string>();
            for (int i = 1; i <= WelcomeTour.StepCount; i++)
            {
                texts.Add(english["cityadvisor.welcome.s" + i + ".title"]);
                texts.Add(english["cityadvisor.welcome.s" + i + ".body"]);
            }
            Assert.True(Seconds(texts, WelcomeTour.StepCount) <= 30.0, Seconds(texts, WelcomeTour.StepCount) + " s");
        }

        [Theory]
        [InlineData("1.7.0")]
        [InlineData("1.6.0")]
        [InlineData("1.5.0")]
        [InlineData("1.4.2")]
        [InlineData("1.4.1")]
        [InlineData("1.3.2")]
        [InlineData("1.4.0")]
        [InlineData("1.3.1")]
        [InlineData("1.3.0")]
        [InlineData("1.8.0")]
        [InlineData("1.7.2")]
        [InlineData("1.7.1")]
        [InlineData("1.2.1")]
        [InlineData("1.2.0")]
        [InlineData("1.1.0")]
        [InlineData("1.0.0")]
        [InlineData(WhatsNew.BaselineVersion)]
        [InlineData(null)]
        public void TheNewsTakeAtMost15SecondsForAnyGap(string lastSeen)
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            IReadOnlyList<WhatsNewCard> cards = WhatsNew.CardsFor(WhatsNew.EffectiveLastSeen(true, lastSeen));
            var texts = new List<string> { english[TextKeys.WhatsNewTitle] };
            texts.AddRange(cards.SelectMany(c => new[] { english[c.TitleKey], english[c.BodyKey] }));
            Assert.True(Seconds(texts, cards.Count) <= 15.0, lastSeen + ": " + Seconds(texts, cards.Count) + " s");
        }

        /// <summary>
        /// 1.7.0 release rule in every language, kept for 1.8.0: the news cards a player reads take at most 15 s,
        /// and the welcome tour at most 30 s. Same rule as the English tests (words / 4 + one click per card or step). Japanese,
        /// Simplified Chinese and Thai write without spaces, so this rule counts them very low: their numbers need a check by hand.
        /// </summary>
        [Fact]
        public void EveryLanguageFitsTheTimeLimits()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> t = LocFiles.Load(file);
                // 1.8.1: the cards of each older version, as the window shows them.
                foreach (string lastSeen in new[] { "1.0.0", "1.6.0", "1.7.0", "1.7.1", "1.7.2", "1.8.0" })
                {
                    IReadOnlyList<WhatsNewCard> cards = WhatsNew.CardsFor(lastSeen);
                    var news = new List<string> { t[TextKeys.WhatsNewTitle] };
                    news.AddRange(cards.SelectMany(c => new[] { t[c.TitleKey], t[c.BodyKey] }));
                    Assert.True(Seconds(news, cards.Count) <= 15.0, file + " news from " + lastSeen + ": " + Seconds(news, cards.Count) + " s");
                }

                var tour = new List<string>();
                for (int i = 1; i <= WelcomeTour.StepCount; i++)
                {
                    tour.Add(t["cityadvisor.welcome.s" + i + ".title"]);
                    tour.Add(t["cityadvisor.welcome.s" + i + ".body"]);
                }
                Assert.True(Seconds(tour, WelcomeTour.StepCount) <= 30.0, file + " tour: " + Seconds(tour, WelcomeTour.StepCount) + " s");
            }
        }

        [Fact]
        public void TheNewsTitleKeepsItsPlaceholder()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                Assert.Contains("{0}", texts[TextKeys.PanelAndMore]);
                Assert.Contains("{0}", texts[TextKeys.WhatsNewTitle]);
            }
        }

        [Theory]
        [InlineData(2160f, 1900f)]   // 100 % UI scale at 4K
        [InlineData(1980f, 1900f)]
        [InlineData(1800f, 1720f)]
        [InlineData(1440f, 1360f)]   // 150 % UI scale
        [InlineData(1080f, 1300f)]   // 200 %: the fixed parts need 1300
        public void TheWindowFollowsTheGameCanvas(float canvas, float expected)
        {
            Assert.Equal(expected, PanelLayout.WindowHeight(canvas));
        }

        [Fact]
        public void TheWindowNeverGrowsPastTheMaximum()
        {
            Assert.Equal(PanelLayout.MaxWindowHeight, PanelLayout.WindowHeight(100000f));
        }
    }
}
