using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// 1.2.1, player test round 3: the "What's new" window shows once per update (marked when shown), what to do with each suggested stop,
    /// and the ink of the second lines of the category cards.
    /// </summary>
    public class V121Round3Tests
    {
        // ---------- What's new: once ----------

        /// <summary>A settings file and a game session, as the host drives them.</summary>
        private sealed class Player
        {
            public bool WelcomeDone;
            public string LastSeen;
            public int Saves;   // Immediate writes of settings.json
            public NewsSession Session = new();

            /// <summary>One start of the game: the city is ready, the host asks what to open. Returns the cards shown, or null.</summary>
            public IReadOnlyList<WhatsNewCard> Start(out StartupWindow window)
            {
                window = Session.Decide(WelcomeDone, LastSeen, out IReadOnlyList<WhatsNewCard> cards, out string mark);
                if (mark != null)
                {
                    LastSeen = mark;   // The host stores it and flushes at once
                    Saves++;
                }
                return cards;
            }

            /// <summary>The game is closed and opened again: settings.json stays, the session is new.</summary>
            public void Restart() => Session = new NewsSession();
        }

        [Fact]
        public void ANewInstallGetsTheTourAndNoNews()
        {
            Player p = new();
            Assert.Null(p.Start(out StartupWindow window));
            Assert.Equal(StartupWindow.Tour, window);
            Assert.Equal(0, p.Saves);
        }

        [Fact]
        public void From120TheNewsOf121ShowOnceEvenWhenTheFileHasNoVersion()
        {
            // A 1.2.0 settings file: no lastSeenVersion. It counts from 1.0.0, so the cards are those of 1.1.0, 1.2.0, 1.2.1 and 1.3.0.
            Player p = new() { WelcomeDone = true };
            IReadOnlyList<WhatsNewCard> cards = p.Start(out StartupWindow window);
            Assert.Equal(StartupWindow.News, window);
            Assert.Equal(new[] { "1.3.0", "1.3.0", "1.3.0", "1.2.1", "1.2.0", "1.1.0" }, cards.Select(c => c.Version));
            Assert.Equal(WhatsNew.CurrentVersion, p.LastSeen);
            Assert.Equal(1, p.Saves);

            p.Restart();
            Assert.Null(p.Start(out window));
            Assert.Equal(StartupWindow.None, window);
        }

        [Fact]
        public void From100TheCardsOf110120And121ShowOnce()
        {
            Player p = new() { WelcomeDone = true, LastSeen = "1.0.0" };
            IReadOnlyList<WhatsNewCard> cards = p.Start(out _);
            Assert.Contains(cards, c => c.Version == "1.1.0");
            Assert.Contains(cards, c => c.Version == "1.2.0");
            Assert.Equal(3, cards.Count(c => c.Version == "1.3.0"));
            Assert.Single(cards, c => c.Version == "1.2.1");
            p.Restart();
            Assert.Null(p.Start(out StartupWindow window));
            Assert.Equal(StartupWindow.None, window);
        }

        [Fact]
        public void From120WithTheVersionSavedOnlyTheNewCardsShow()
        {
            Player p = new() { WelcomeDone = true, LastSeen = "1.2.0" };
            Assert.Equal(new[] { "1.3.0", "1.3.0", "1.3.0", "1.2.1" }, p.Start(out _).Select(c => c.Version));
        }

        [Fact]
        public void UpToDateNothingShowsEver()
        {
            Player p = new() { WelcomeDone = true, LastSeen = WhatsNew.CurrentVersion };
            for (int i = 0; i < 3; i++)
            {
                Assert.Null(p.Start(out StartupWindow window));
                Assert.Equal(StartupWindow.None, window);
                p.Restart();
            }
            Assert.Equal(0, p.Saves);
        }

        [Fact]
        public void ClosingTheWindowWithTheCrossTheCloseButOrTheGameNeverBringsItBack()
        {
            // The version is marked when the window is first shown: whatever the player does next, the next start has nothing.
            Player p = new() { WelcomeDone = true, LastSeen = "1.2.0" };
            Assert.NotNull(p.Start(out _));
            // The game quits with the window open (no Finished call at all), or the scene unloads:
            p.Session.Reset();
            Assert.Null(p.Start(out StartupWindow window));
            Assert.Equal(StartupWindow.None, window);
            p.Restart();
            Assert.Null(p.Start(out window));
            Assert.Equal(StartupWindow.None, window);
        }

        [Fact]
        public void AGameToolReopensTheSameCardsAtMostTwiceAndDoesNotMarkAgain()
        {
            Player p = new() { WelcomeDone = true, LastSeen = "1.2.0" };
            IReadOnlyList<WhatsNewCard> first = p.Start(out _);
            Assert.Equal(1, p.Saves);

            p.Session.Interrupted();
            IReadOnlyList<WhatsNewCard> again = p.Start(out StartupWindow window);
            Assert.Equal(StartupWindow.News, window);
            Assert.Same(first, again);
            Assert.Equal(1, p.Saves);   // No second mark

            p.Session.Interrupted();
            Assert.Same(first, p.Start(out _));

            p.Session.Interrupted();   // The third time it stays closed: two reopenings at most
            Assert.Null(p.Start(out window));
            Assert.Equal(StartupWindow.None, window);
        }

        [Fact]
        public void ShowPausesTheNewsUntilThePanelClosesThenTheSameCardsComeBack()
        {
            Player p = new() { WelcomeDone = true, LastSeen = "1.2.0" };
            IReadOnlyList<WhatsNewCard> first = p.Start(out _);

            p.Session.Pause();   // Show: the panel opens, the window steps aside
            Assert.True(p.Session.Paused);
            Assert.Null(p.Start(out StartupWindow window));
            Assert.Equal(StartupWindow.None, window);
            Assert.Equal(0, p.Session.Interrupts);   // Not a game tool: it does not use up a reopening

            p.Session.Resume();  // The player closed the panel
            Assert.False(p.Session.Paused);
            Assert.Same(first, p.Start(out window));
            Assert.Equal(StartupWindow.News, window);
            Assert.Equal(1, p.Saves);   // No second mark

            p.Session.Pause();
            p.Session.Finished();
            Assert.False(p.Session.Paused);
            Assert.Null(p.Start(out window));
        }

        [Fact]
        public void AfterFinishingTheWindowItIsNotOpenedAgainInTheSession()
        {
            Player p = new() { WelcomeDone = true, LastSeen = "1.2.0" };
            Assert.NotNull(p.Start(out _));
            p.Session.Finished();
            Assert.Null(p.Start(out StartupWindow window));
            Assert.Equal(StartupWindow.None, window);
        }

        [Fact]
        public void ADamagedVersionCountsAsMissing()
        {
            Player p = new() { WelcomeDone = true, LastSeen = "abc" };
            Assert.Equal(6, p.Start(out _).Count);
        }

        [Fact]
        public void EveryNewCardTextExistsInEveryLanguage()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (WhatsNewCard card in WhatsNew.Table)
                {
                    Assert.False(string.IsNullOrWhiteSpace(texts[card.TitleKey]), file + " " + card.TitleKey);
                    Assert.False(string.IsNullOrWhiteSpace(texts[card.BodyKey]), file + " " + card.BodyKey);
                }
            }
        }

        [Fact]
        public void TheTourCoversTheBusAdviceAndTheSuggestedStops()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            string body = english["cityadvisor.welcome.s7.body"];
            Assert.Contains("bus", body, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("suggested stops", body, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("new line", body, StringComparison.OrdinalIgnoreCase);
        }

        // ---------- what to do with a suggested stop ----------

        private static TransitLine Line(int id, int number, float z, float fromX = 0f, float toX = 2000f, params float[] stopsX)
        {
            List<MapPoint> points = new();
            for (float x = fromX; x <= toX; x += 50f) points.Add(new MapPoint(x, 0f, z));
            return new TransitLine
            {
                Id = id, Number = number, Points = points,
                Stops = (stopsX.Length > 0 ? stopsX : new[] { fromX, toX }).Select(x => new MapPoint(x, 0f, z)).ToList(),
            };
        }

        private static SuggestedStop Stop(float x, float z, int residents) => new(x, 0f, z, residents, 0, 1);

        private static LotPoint Jobs(float x, float z, int jobs) => new(x, z, 0, jobs);

        [Fact]
        public void ALineWithin300MetresGetsTheStopOnIt()
        {
            StopPlan plan = LinePlanHint.Plan(new[] { Stop(1000f, 250f, 800) }, new[] { Line(1, 3, 0f) }, Array.Empty<LotPoint>(), 400f);
            StopProposal p = Assert.Single(plan.Proposals);
            Assert.Equal(PlanKind.AddStop, p.Kind);
            Assert.Equal(3, p.LineNumber);
            Assert.Equal(250f, p.LineMeters, 1);
            Assert.Equal(1000f, p.First.X, 1);   // The pin moved ONTO the route, straight below where the suggestion was
            Assert.Equal(0f, p.First.Z, 1);
            Assert.Null(p.LinePoint);            // ...so there is no guide to the line
            Assert.Equal(1, p.Number);
        }

        [Fact]
        public void ALineBetween300And1000MetresIsExtended()
        {
            StopPlan plan = LinePlanHint.Plan(new[] { Stop(1000f, 600f, 800) }, new[] { Line(1, 2, 0f), Line(2, 5, 3000f) }, Array.Empty<LotPoint>(), 400f);
            StopProposal p = Assert.Single(plan.Proposals);
            Assert.Equal(PlanKind.Extend, p.Kind);
            Assert.Equal(2, p.LineNumber);
            Assert.Equal(600f, p.LineMeters, 1);
        }

        [Fact]
        public void TheLimitsAre300AndOneThousandMetres()
        {
            Assert.Equal(PlanKind.AddStop, LinePlanHint.Plan(new[] { Stop(1000f, 300f, 800) }, new[] { Line(1, 1, 0f) }, null, 400f).Proposals[0].Kind);
            Assert.Equal(PlanKind.Extend, LinePlanHint.Plan(new[] { Stop(1000f, 301f, 800) }, new[] { Line(1, 1, 0f) }, null, 400f).Proposals[0].Kind);
            Assert.Equal(PlanKind.Extend, LinePlanHint.Plan(new[] { Stop(1000f, 1000f, 800) }, new[] { Line(1, 1, 0f) }, null, 400f).Proposals[0].Kind);
            Assert.Equal(PlanKind.NewLine, LinePlanHint.Plan(new[] { Stop(1000f, 1001f, 800) }, new[] { Line(1, 1, 0f) }, null, 400f).Proposals[0].Kind);
        }

        [Fact]
        public void WithNoLineNearTheStopNeedsANewLineToTheNearestJobAreaWithAPin()
        {
            List<LotPoint> lots = new();
            for (int i = 0; i < 10; i++) lots.Add(Jobs(4000f + (i * 20f), 100f, 100));   // 1,000 jobs around x 4000..4180
            for (int i = 0; i < 5; i++) lots.Add(Jobs(9000f + (i * 20f), 100f, 100));    // 500 jobs far away
            StopPlan plan = LinePlanHint.Plan(new[] { Stop(1500f, 3000f, 800) }, new[] { Line(1, 1, 0f) }, lots, 400f);
            StopProposal p = Assert.Single(plan.Proposals);
            Assert.Equal(PlanKind.NewLine, p.Kind);
            Assert.Null(p.LinePoint);
            Assert.NotNull(p.Job);
            Assert.InRange(p.Job.X, 4000f, 4200f);
            Assert.Equal("J", p.JobLabel);
            JobPin pin = Assert.Single(plan.JobPins);
            Assert.Equal("J", pin.Label);
            Assert.Equal(p.Job, pin.Area);
            Assert.InRange(p.JobMeters, 3000f, 4000f);
        }

        [Fact]
        public void WithNoLinesAtAllTheStopGetsANewLine()
        {
            StopPlan plan = LinePlanHint.Plan(new[] { Stop(1000f, 0f, 800) }, Array.Empty<TransitLine>(), new[] { Jobs(3000f, 0f, 500) }, 400f);
            Assert.Equal(PlanKind.NewLine, plan.Proposals[0].Kind);
            Assert.NotNull(plan.Proposals[0].Job);
        }

        [Fact]
        public void ANewLineWithoutAnyJobAreaSaysSoAndHasNoPin()
        {
            StopPlan plan = LinePlanHint.Plan(new[] { Stop(1000f, 0f, 800) }, Array.Empty<TransitLine>(), Array.Empty<LotPoint>(), 400f);
            Assert.Null(plan.Proposals[0].Job);
            Assert.Empty(plan.JobPins);
        }

        [Fact]
        public void ALineThatAlreadyReachesJobsSaysSoAndNeedsNoJobPin()
        {
            // Jobs next to the end stop of the line: riders can get off at work.
            List<LotPoint> lots = new() { Jobs(1980f, 50f, 400), Jobs(2000f, 60f, 300) };
            StopPlan plan = LinePlanHint.Plan(new[] { Stop(800f, 200f, 800) }, new[] { Line(1, 4, 0f) }, lots, 400f);
            StopProposal p = plan.Proposals[0];
            Assert.Equal(PlanKind.AddStop, p.Kind);
            Assert.True(p.LineReachesJobs);
            Assert.Equal(700, p.LineJobs);
            Assert.Null(p.Job);
            Assert.Empty(plan.JobPins);
        }

        [Fact]
        public void ALineWithFewJobsGetsTheJobAreaPinToo()
        {
            List<LotPoint> lots = new() { Jobs(6000f, 0f, 600), Jobs(6020f, 0f, 600) };   // Far from the line's stops
            StopPlan plan = LinePlanHint.Plan(new[] { Stop(800f, 200f, 800) }, new[] { Line(1, 4, 0f) }, lots, 400f);
            StopProposal p = plan.Proposals[0];
            Assert.Equal(PlanKind.AddStop, p.Kind);
            Assert.False(p.LineReachesJobs);
            Assert.NotNull(p.Job);
            Assert.Equal("J", p.JobLabel);
        }

        [Fact]
        public void CloseStopsAreOneProposalAndFarStopsAreTwo()
        {
            SuggestedStop[] stops = { Stop(1000f, 0f, 900), Stop(1700f, 100f, 500), Stop(1000f, 250f, 400), Stop(5000f, 0f, 600) };
            StopPlan plan = LinePlanHint.Plan(stops, new[] { Line(1, 1, 0f) }, null, 400f);
            Assert.Equal(2, plan.Proposals.Count);
            Assert.Equal(3, plan.Proposals[0].Stops.Count);   // 700 m and 250 m from the first, all within 300 m of the line
            Assert.Equal(1800, plan.Proposals[0].Residents);
            Assert.Single(plan.Proposals[1].Stops);
            Assert.Equal(2, plan.Proposals[1].Number);
        }

        [Fact]
        public void AStopMoreThan1200MetresFromTheFirstIsNotInItsProposal()
        {
            // Chain: 1,000 m + 1,000 m. The third is 2,000 m from the first: a proposal of its own, never "one set".
            SuggestedStop[] stops = { Stop(0f, 0f, 900), Stop(1000f, 0f, 500), Stop(2000f, 0f, 400) };
            StopPlan plan = LinePlanHint.Plan(stops, Array.Empty<TransitLine>(), null, 400f);
            Assert.Equal(2, plan.Proposals.Count);
            Assert.Equal(2, plan.Proposals[0].Stops.Count);
            Assert.Single(plan.Proposals[1].Stops);
        }

        [Fact]
        public void SeveralJobAreasGetNumberedPins()
        {
            List<LotPoint> lots = new();
            for (int i = 0; i < 6; i++) lots.Add(Jobs(0f + (i * 20f), 8000f, 100));
            for (int i = 0; i < 6; i++) lots.Add(Jobs(0f + (i * 20f), -8000f, 100));
            SuggestedStop[] stops = { Stop(0f, 7000f, 900), Stop(0f, -7000f, 800) };
            StopPlan plan = LinePlanHint.Plan(stops, Array.Empty<TransitLine>(), lots, 400f);
            Assert.Equal(new[] { "J1", "J2" }, plan.JobPins.Select(p => p.Label));
            Assert.Equal("J1", plan.Proposals[0].JobLabel);
            Assert.Equal("J2", plan.Proposals[1].JobLabel);
        }

        [Fact]
        public void TinyJobAreasGetNoPin()
        {
            Assert.Empty(LinePlanHint.JobAreas(new[] { Jobs(0f, 0f, LinePlanHint.MinJobAreaJobs - 1) }, 400f));
            Assert.Single(LinePlanHint.JobAreas(new[] { Jobs(0f, 0f, LinePlanHint.MinJobAreaJobs) }, 400f));
        }

        [Fact]
        public void SuggestionsBelow200ResidentsOrBelowTenPercentOfTheBestAreDropped()
        {
            List<LotPoint> lots = new();
            List<RoadSnapshot> roads = new();
            int[] residents = { 5000, 450, 300, 199 };
            for (int i = 0; i < residents.Length; i++)
            {
                lots.Add(new LotPoint(1000f + (i * 3000f), 0f, residents[i], 0));
                roads.Add(new RoadSnapshot
                {
                    Index = i, Start = new MapPoint(950f + (i * 3000f), 0f, 0f), Mid = new MapPoint(1000f + (i * 3000f), 0f, 0f),
                    End = new MapPoint(1050f + (i * 3000f), 0f, 0f), LengthMeters = 100f, CarLanes = 2,
                });
            }
            IReadOnlyList<SuggestedStop> stops = StopSuggester.Suggest(lots, Enumerable.Range(0, lots.Count).ToList(), roads, 400f);
            // 5,000 best; 10 % = 500, so 450 and 300 are dropped; 199 is under 200 anyway.
            Assert.Single(stops);
            Assert.Equal(5000, stops[0].Residents);
            Assert.Equal(200, StopSuggester.MinResidents);
            Assert.Equal(0.10f, StopSuggester.MinShareOfBest);
        }

        [Fact]
        public void TheCoverageCardListsOneProposalPerStopGroupWithTheRightKey()
        {
            List<LotPoint> lots = new();
            for (int i = 0; i < 10; i++) lots.Add(new LotPoint(5000f + (i * 20f), 20f, 100, 0));
            RoadSnapshot road = new()
            {
                Index = 1, Start = new MapPoint(4950f, 0f, 0f), Mid = new MapPoint(5050f, 0f, 0f), End = new MapPoint(5100f, 0f, 0f),
                LengthMeters = 150f, Flow = 1f, CarLanes = 2,
            };
            TransitAdviceResult r = TransitAdvisor.Evaluate(new TransitAdviceInput
            {
                Roads = new[] { road }, Lines = new[] { Line(7, 1, 0f) }, Lots = lots, CongestionPasses = 100,
            });
            Advice card = r.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId);
            TextRef block = Assert.IsType<TextRef>(card.Args[5]);
            Assert.Equal(BusAdviceKeys.CoverageStops, block.Key);
            LineList list = Assert.IsType<LineList>(block.Args[0]);
            TextRef item = Assert.Single(list.Items);
            Assert.Equal(BusAdviceKeys.PlanNewNoJobs, item.Key);   // No line near, no jobs in this city
            Assert.Equal(1, item.Args[0]);
            Assert.Single(r.StopPlan.Proposals);
        }

        [Fact]
        public void EveryPlanTextKeepsItsPlaceholdersInEveryLanguage()
        {
            string[] keys =
            {
                BusAdviceKeys.PlanAdd, BusAdviceKeys.PlanAddMany, BusAdviceKeys.PlanExtend, BusAdviceKeys.PlanExtendMany,
                BusAdviceKeys.PlanNew, BusAdviceKeys.PlanNewMany, BusAdviceKeys.PlanNewNoJobs, BusAdviceKeys.PlanLineJobs, BusAdviceKeys.PlanLineFewJobs,
            };
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in keys)
                {
                    Assert.Contains("{", texts[key]);
                }
                Assert.Contains("{3}", texts[BusAdviceKeys.PlanAdd]);
                Assert.Contains("{7}", texts[BusAdviceKeys.PlanExtend]);
                Assert.Contains("{5}", texts[BusAdviceKeys.PlanNew]);
            }
        }

        // ---------- the ink of the category cards ----------

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void TheCardInkReadsAtSevenToOneOnEveryCardOfBothThemes(UiTheme theme)
        {
            string ink = ThemeColors.CardMutedHex(theme);
            Assert.Matches("^#[0-9A-F]{6}$", ink);   // Opaque: no alpha channel for the code to fade
            foreach (Category category in Enum.GetValues(typeof(Category)).Cast<Category>())
            {
                string colour = ThemeColors.FallbackHex(category);
                foreach (bool active in new[] { false, true })
                {
                    string tint = ThemeColors.CategoryCardTint(theme, colour, active);
                    double ratio = ThemeColors.Contrast(ink, tint);
                    Assert.True(ratio >= ThemeColors.CardMutedMinContrast, theme + " " + category + " active=" + active + " = " + ratio.ToString("0.00"));
                }
            }
        }

        [Theory]
        [InlineData(UiTheme.Light)]
        [InlineData(UiTheme.Dark)]
        public void TheCardInkReadsOnTheGameColoursToo(UiTheme theme)
        {
            // Bright and dark colours the game may give a category: the tint is cut until the ink reads.
            foreach (string colour in new[] { "#FFFF00", "#00FFFF", "#FFFFFF", "#000000", "#FF0000", "#0000FF", "#00FF00", "#808080" })
            {
                foreach (bool active in new[] { false, true })
                {
                    string tint = ThemeColors.CategoryCardTint(theme, colour, active);
                    Assert.True(ThemeColors.Contrast(ThemeColors.CardMutedHex(theme), tint) >= ThemeColors.CardMutedMinContrast, theme + " " + colour);
                }
            }
        }

        [Fact]
        public void TheCardInkIsStrongerThanTheMutedInkOfThePanel()
        {
            foreach (UiTheme theme in new[] { UiTheme.Light, UiTheme.Dark })
            {
                string surface = ThemeColors.CategoryCardTint(theme, ThemeColors.FallbackHex(Category.Education), false);
                Assert.True(ThemeColors.Contrast(ThemeColors.CardMutedHex(theme), surface) > ThemeColors.Contrast(ThemeColors.Hex(theme, ColorRole.InkMuted), surface));
            }
        }
    }
}
