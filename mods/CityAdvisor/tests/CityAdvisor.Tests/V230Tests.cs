using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.3.0 §10.4: the new tests of the release (the rows of "What's new", the guide's steps, the missed lanes and the detour texts).</summary>
    public class V230Tests
    {
        private static RoadSnapshot Street(int index, float length, bool busLane) => new()
        {
            Index = index, Start = new MapPoint(0f, 0f, 0f), Mid = new MapPoint(length / 2f, 0f, 0f), End = new MapPoint(length, 0f, 0f),
            LengthMeters = length, CarLanes = 2, HasBusLane = busLane, Flow = 0.6f, Volume = 1f,
        };

        private static readonly RoadSnapshot[] Roads = { Street(163, 347f, true), Street(243, 100f, false) };

        private static TransitLine MissedLine(params MissedBusLane[] missed) => new()
        {
            Id = 5, Number = 2, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(1000f, 0f, 0f) },
            Stats = new TransitLineStats { LineId = 5, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 1000f, Speed = 0.4f },
            Loss = LineTimeLosses.Of(new[] { new RouteEdge(163, 347.0, 16.0, 0.1, 0), new RouteEdge(243, 100.0, 16.0, 1.0, 0) }) with { Missed = missed },
        };

        private static Advice MissedCard(params MissedBusLane[] missed) =>
            TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = Roads, CongestionPasses = 20, Lines = new[] { MissedLine(missed) } })
                .Cards.Single(c => c.TitleKey == BusAdviceKeys.MissedTitle);

        /// <summary>The cards that have a guide, each with its real arguments: the three causes of a missed lane, and the detour.</summary>
        private static IEnumerable<Advice> GuidedCards()
        {
            var lanes = new LaneLink(163, 10, 243, 20, new MapPoint(0f, 0f, 0f), new MapPoint(10f, 0f, 0f));
            var junction = new MapPoint(10f, 0f, 0f);
            yield return MissedCard(new MissedBusLane(163, 347.0, 100.0, 243, MissedLaneReason.Exit, junction, lanes, Editable: true));
            yield return MissedCard(new MissedBusLane(163, 347.0, 100.0, 243, MissedLaneReason.Entry, junction, lanes, Editable: true));
            yield return MissedCard(new MissedBusLane(163, 347.0, 100.0, 243, MissedLaneReason.OldRoute));
            yield return DetourCardTests.DetourCard();
        }

        [Fact]
        public void NoStepOfTheGuideShowsAPlaceholderInAnyLanguage()
        {
            List<Advice> cards = GuidedCards().ToList();
            Assert.Equal(new[] { BusAdviceKeys.MissedFixExit, BusAdviceKeys.MissedFixEntry, BusAdviceKeys.MissedFixOldRoute, BusAdviceKeys.DetourFix },
                cards.Select(c => c.FixKey));
            List<string> files = LocFiles.AllFiles().ToList();
            Assert.Equal(14, files.Count);
            foreach (string file in files)
            {
                var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)));
                var texts = new AdviceTexts(formatter, new ProblemTexts(formatter), s => s.ToString());
                foreach (Advice card in cards)
                {
                    Assert.NotNull(card.Guide);
                    foreach (GuideText step in Enum.GetValues(typeof(GuideText)))
                    {
                        string text = texts.GuideStep(step, card, "Manage Transit Lines");
                        Assert.False(string.IsNullOrWhiteSpace(text), file + " " + step);
                        Assert.False(text.Contains('{') || text.Contains('}') || text.Contains("cityadvisor."), file + " " + card.FixKey + " " + step + ": " + text);
                    }
                    // The step on the map is the fix of the panel, word for word.
                    Assert.Contains(texts.GuideStep(GuideText.Fix, card, "Manage Transit Lines"), texts.Fix(card));
                }
            }
        }

        [Fact]
        public void TheFourRowsOfTheReleaseShowTheirCards()
        {
            // 2.7.0: 2.6.0 -> the achievements card only; 2.5.1 -> that card and the zones; 2.5.0 and older -> the three newest cards.
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle }, WhatsNew.CardsFor("2.6.0").Select(c => c.TitleKey));
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV260ZonesTitle }, WhatsNew.CardsFor("2.5.1").Select(c => c.TitleKey));
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV260ZonesTitle, TextKeys.WhatsNewV251TransitTitle }, WhatsNew.CardsFor("2.5.0").Select(c => c.TitleKey));
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV260ZonesTitle, TextKeys.WhatsNewV251TransitTitle }, WhatsNew.CardsFor("2.4.0").Select(c => c.TitleKey));
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV260ZonesTitle, TextKeys.WhatsNewV251TransitTitle }, WhatsNew.CardsFor("2.3.0").Select(c => c.TitleKey));
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV260ZonesTitle, TextKeys.WhatsNewV251TransitTitle }, WhatsNew.CardsFor("2.2.1").Select(c => c.TitleKey));
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV260ZonesTitle, TextKeys.WhatsNewV251TransitTitle }, WhatsNew.CardsFor("2.2.0").Select(c => c.TitleKey));
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV260ZonesTitle, TextKeys.WhatsNewV251TransitTitle }, WhatsNew.CardsFor("2.1.0").Select(c => c.TitleKey));
            Assert.Equal(new[] { TextKeys.WhatsNewV270AchievementsTitle, TextKeys.WhatsNewV260ZonesTitle, TextKeys.WhatsNewV251TransitTitle },
                WhatsNew.CardsFor("2.0.0").Select(c => c.TitleKey));
        }

        [Fact]
        public void TheGuideCardIsTheBusCardOfTheReleaseAndOpensTheBusAdvice()
        {
            WhatsNewCard card = WhatsNew.Table.First(c => c.Version == "2.3.0");
            Assert.Equal("2.3.0", card.Version);
            Assert.Equal(WhatsNewAction.ShowBusAdvice, card.Action);
            Assert.Equal(WhatsNewTheme.Transport, card.Theme);
            Assert.False(card.Minor);
        }

        [Fact]
        public void ConnectingTheLanesWithoutMovingAStopNeverGivesDone()
        {
            // Test 2: a lanes guide that is connected but whose route did not change is never done, in any screen state.
            foreach (bool laneEditor in new[] { false, true })
            foreach (bool busList in new[] { false, true })
            {
                GuideText step = BusGuide.Step(GuideKind.Lanes, laneEditor, busList, connected: true, routeChanged: false, routeUsesTarget: false);
                Assert.NotEqual(GuideText.Done, step);
            }
        }

        [Fact]
        public void ADetourWithANewRouteThatDoesNotUseTheGreenStreetStaysAtFix()
        {
            // Test 3: the line has a new route, but it does not pass the green street: the detour is not done.
            foreach (bool busList in new[] { false, true })
            foreach (bool laneEditor in new[] { false, true })
            {
                GuideText step = BusGuide.Step(GuideKind.Detour, laneEditor, busList, connected: false, routeChanged: true, routeUsesTarget: false);
                Assert.Equal(GuideText.Fix, step);
            }
        }

        [Fact]
        public void ALockedJunctionGivesTheLockedFixWithoutNoteLanesOrGuide()
        {
            // Test 4: a junction the game does not let the player edit.
            Advice card = MissedCard(new MissedBusLane(163, 347.0, 300.0, 243, MissedLaneReason.Exit, Editable: false));

            Assert.Equal(BusAdviceKeys.MissedFixLocked, card.FixKey);
            Assert.Equal(Severity.Info, card.Severity);
            Assert.Null(card.NoteKey);
            Assert.Null(card.Lanes);
            Assert.Null(card.Guide);
        }

        [Fact]
        public void AnEditableJunctionOf40SecondsBeatsALockedOneOf300()
        {
            // Test 5: the card treats the editable junction when it loses at least 30 s, even if a locked one loses more.
            var editable = new MissedBusLane(163, 347.0, 40.0, 243, MissedLaneReason.Exit, new MapPoint(10f, 0f, 0f), null, Editable: true);
            var locked = new MissedBusLane(243, 100.0, 300.0, 163, MissedLaneReason.Exit, new MapPoint(500f, 0f, 0f), null, Editable: false);

            Advice card = MissedCard(editable, locked);

            Assert.Equal(BusAdviceKeys.MissedFixExit, card.FixKey);
            Assert.Equal(40, Convert.ToInt32(card.Args[2]));   // the seconds of the editable junction, not the locked one's 300
        }

        [Fact]
        public void WithTheEditableJunctionUnder30SecondsTheLockedOneGoesFirst()
        {
            var editable = new MissedBusLane(163, 347.0, 10.0, 243, MissedLaneReason.Exit, new MapPoint(10f, 0f, 0f), null, Editable: true);
            var locked = new MissedBusLane(243, 100.0, 300.0, 163, MissedLaneReason.Exit, new MapPoint(500f, 0f, 0f), null, Editable: false);

            Advice card = MissedCard(editable, locked);

            Assert.Equal(BusAdviceKeys.MissedFixLocked, card.FixKey);
        }

        [Fact]
        public void AnEditableExitCardCarriesItsLanesAndTheGameMenuNames()
        {
            // Test 6: the lanes to connect, the guide of kind Lanes, and the names of the game's menu and list in the card's text.
            var lanes = new LaneLink(163, 10, 243, 20, new MapPoint(0f, 0f, 0f), new MapPoint(10f, 0f, 0f));
            Advice card = MissedCard(new MissedBusLane(163, 347.0, 100.0, 243, MissedLaneReason.Exit, new MapPoint(10f, 0f, 0f), lanes, Editable: true));

            Assert.NotNull(card.Lanes);
            Assert.NotNull(card.Guide);
            Assert.Equal(GuideKind.Lanes, card.Guide.Kind);
            Assert.Equal("Transport", card.Args[5]);
            Assert.Equal("Manage Transit Lines", card.Args[6]);
        }

        [Fact]
        public void AnOldRouteCardIsADragGuide()
        {
            // Test 7 (old route): the guide asks to drag the stop.
            Advice card = MissedCard(new MissedBusLane(163, 347.0, 100.0, 243, MissedLaneReason.OldRoute));

            Assert.NotNull(card.Guide);
            Assert.Equal(GuideKind.Drag, card.Guide.Kind);
        }

        [Fact]
        public void AOneWayStopCardOfferstheStopHintAfterItsFix()
        {
            // Test 10 (one-way): the hint of the game's stops is shown after the fix of a one-way card.
            var line = new TransitLine
            {
                Id = 1, Number = 1,
                Points = Enumerable.Range(0, 61).Select(i => new MapPoint(i * 50f, 0f, 0f)).Concat(Enumerable.Range(0, 61).Select(i => new MapPoint(3000f - (i * 50f), 0f, 100f))).ToList(),
                Stops = new[] { new MapPoint(500f, 0f, 0f), new MapPoint(1500f, 0f, 0f), new MapPoint(1500f, 0f, 100f) },
                Stats = new TransitLineStats { LineId = 1, Users = 100, Assigned = 4, Optimal = 4, Stops = 3, LengthMeters = 6100f, Speed = 1f },
            };
            var oneWay = new RoadSnapshot
            {
                Index = 1, Start = new MapPoint(0f, 0f, 0f), Mid = new MapPoint(1500f, 0f, 0f), End = new MapPoint(3000f, 0f, 0f),
                LengthMeters = 3000f, CarLanes = 2, Flow = 1f, Volume = 1f, OneWay = true,
            };
            var input = new TransitAdviceInput { Roads = new[] { oneWay }, Lines = new[] { line }, CongestionPasses = 100 };
            TransitAdviceResult first = TransitAdvisor.Evaluate(input);
            TransitAdviceResult r = TransitAdvisor.Evaluate(input with { State = first.State });

            Advice card = r.Cards.FirstOrDefault(c => c.Id.EndsWith("|oneWay"));
            Assert.NotNull(card);
            Assert.NotNull(card.FixAfter);
            Assert.Contains(card.FixAfter, t => t.Key == BusAdviceKeys.StopHint);
        }

        [Fact]
        public void TheDetourTitleWithoutNumbersHasNoStopNumberPlaceholders()
        {
            // Test 9: the title used when the two stops have no number must not print the zeros of the missing numbers.
            Dictionary<string, string> english = LocFiles.Load("English.json");
            string title = english[BusAdviceKeys.DetourTitleNoStops];
            Assert.DoesNotContain("{1}", title);
            Assert.DoesNotContain("{2}", title);
            Assert.Equal("Line {0}: a faster way", title);
        }

        [Fact]
        public void TheCoverageCardHintsTheStopOnlyWhenAStopExtendsALine()
        {
            // Test 10 (coverage): an extension of a line gets the stop hint after its fix; a stop on the route does not.
            RoadSnapshot road = new()
            {
                Index = 1, Start = new MapPoint(1000f, 0f, 250f), Mid = new MapPoint(1040f, 0f, 250f), End = new MapPoint(1090f, 0f, 250f),
                LengthMeters = 90f, Flow = 1f, CarLanes = 2,
            };
            TransitLine line = new()
            {
                Id = 5, Number = 3,
                Points = Enumerable.Range(0, 41).Select(i => new MapPoint(i * 50f, 0f, 0f)).ToList(),
                Stops = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(2000f, 0f, 0f) },
                Stats = new TransitLineStats { LineId = 5, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 2000f, Speed = 1f },
            };

            // Half the people are 600 m away from the route: the line must be extended, so the hint is shown.
            List<LotPoint> split = new();
            for (int i = 0; i < 5; i++) split.Add(new LotPoint(1000f + (i * 10f), 250f, 100, 5));
            for (int i = 0; i < 5; i++) split.Add(new LotPoint(1000f + (i * 10f), 600f, 100, 5));
            TransitAdviceResult extend = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = new[] { road }, Lines = new[] { line }, Lots = split, CongestionPasses = 100 });
            Advice card = extend.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId);
            Assert.Equal(PlanKind.Extend, Assert.Single(extend.StopPlan.Proposals).Kind);
            Assert.NotNull(card.FixAfter);
            Assert.Contains(card.FixAfter, t => t.Key == BusAdviceKeys.StopHint);

            // All people on the route: a new stop on the line, so no hint.
            List<LotPoint> onRoute = Enumerable.Range(0, 10).Select(i => new LotPoint(1000f + (i * 10f), 250f, 100, 5)).ToList();
            TransitAdviceResult addStop = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = new[] { road }, Lines = new[] { line }, Lots = onRoute, CongestionPasses = 100 });
            Advice plain = addStop.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId);
            Assert.Equal(PlanKind.AddStop, Assert.Single(addStop.StopPlan.Proposals).Kind);
            Assert.Null(plain.FixAfter);
        }

        [Fact]
        public void TheLaneEditorButtonIsShortInEveryLanguage()
        {
            // The button is 250 wide: a longer text is cut ("Open "Edit Lane Con..."). The game's name of the tool is in the tooltip.
            foreach (string path in Directory.GetFiles(LocFiles.Folder(), "*.json"))
            {
                string text = LocFiles.Load(Path.GetFileName(path))[TextKeys.ActionOpenTool];
                Assert.True(text.Length <= 19, Path.GetFileName(path) + ": " + text);
                Assert.DoesNotContain("{", text);
            }
        }

        [Theory]
        [InlineData("1.0.0")]
        [InlineData("1.9.0")]
        [InlineData("2.0.0")]
        [InlineData("2.1.0")]
        [InlineData("2.2.0")]
        [InlineData("2.2.1")]
        public void TheReleaseNewsTakeAtMost15SecondsInEveryLanguage(string lastSeen)
        {
            // Test 11: the same rule as the other news tests, in every language file (words / 4, plus one click per card).
            // Japanese, Simplified Chinese and Thai write without spaces, so this count is low for them: their numbers need a check by hand.
            IReadOnlyList<WhatsNewCard> cards = WhatsNew.CardsFor(WhatsNew.EffectiveLastSeen(true, lastSeen));
            foreach (string path in Directory.GetFiles(LocFiles.Folder(), "*.json"))
            {
                string file = Path.GetFileName(path);
                Dictionary<string, string> texts = LocFiles.Load(file);
                var all = new List<string> { texts[TextKeys.WhatsNewTitle] };
                all.AddRange(cards.SelectMany(c => new[] { texts[c.TitleKey], texts[c.BodyKey] }));
                double words = all.Sum(t => t.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length);
                double seconds = words / 4.0 + cards.Count;
                Assert.True(seconds <= 15.0, file + " " + lastSeen + ": " + seconds.ToString("0.00") + " s");
            }
        }
    }
}
