using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// 1.2.1, player test round 4: a suggested stop on a line goes ON its route, the jam line is a sentence of its own, the card that
    /// shows something on the map goes to the top of the list, the badges of the tabs.
    /// </summary>
    public class V121Round4Tests
    {
        // ---------- suggested stops: on the route ----------

        private static TransitLine Line(int id, int number, float z)
        {
            List<MapPoint> points = new();
            for (float x = 0f; x <= 2000f; x += 50f) points.Add(new MapPoint(x, 0f, z));
            return new TransitLine { Id = id, Number = number, Points = points, Stops = new[] { new MapPoint(0f, 0f, z), new MapPoint(2000f, 0f, z) } };
        }

        private static List<LotPoint> Homes(float z, int count, int each, float x = 1000f)
        {
            List<LotPoint> lots = new();
            for (int i = 0; i < count; i++) lots.Add(new LotPoint(x + (i * 10f), z, each, 0));
            return lots;
        }

        private static StopPlan Plan(float stopZ, int residents, List<LotPoint> lots)
        {
            SuggestedStop stop = new(1040f, 0f, stopZ, residents, 0, 1);
            return LinePlanHint.Plan(new[] { stop }, new[] { Line(5, 3, 0f) }, lots, 400f, Enumerable.Range(0, lots.Count).ToList());
        }

        [Fact]
        public void TheStopOfALineMovesOntoTheRouteAndTheResidentsAreCountedAgainFromThere()
        {
            List<LotPoint> lots = Homes(250f, 10, 100);   // 1,000 residents 250 m from the route, all in reach of the point on it
            StopProposal p = Assert.Single(Plan(250f, 1000, lots).Proposals);
            Assert.Equal(PlanKind.AddStop, p.Kind);
            Assert.Equal(0f, p.First.Z, 1);       // The pin is on the line, not on the street 250 m away
            Assert.Equal(1040f, p.First.X, 1);
            Assert.Equal(1000, p.Residents);
            Assert.Equal(5, p.LineId);
            Assert.Null(p.LinePoint);
        }

        [Fact]
        public void TheRecountCanBeLowerThanTheClusterAndStillKeepSixtyPercent()
        {
            List<LotPoint> lots = Homes(250f, 7, 100);    // 700 reached from the route
            lots.AddRange(Homes(600f, 3, 100));           // 300 only from the street, not from the route
            StopProposal p = Assert.Single(Plan(250f, 1000, lots).Proposals);
            Assert.Equal(PlanKind.AddStop, p.Kind);
            Assert.Equal(700, p.Residents);
        }

        [Fact]
        public void IfTheRouteKeepsLessThanSixtyPercentTheLineIsExtendedToTheOriginalPin()
        {
            List<LotPoint> lots = Homes(250f, 5, 100);
            lots.AddRange(Homes(600f, 5, 100));            // Half of the people are out of reach of the route
            StopProposal p = Assert.Single(Plan(250f, 1000, lots).Proposals);
            Assert.Equal(PlanKind.Extend, p.Kind);
            Assert.Equal(250f, p.First.Z, 1);              // The pin stays where the people are
            Assert.Equal(1000, p.Residents);               // The count of the cluster, no recount
            Assert.Equal(250f, p.LineMeters, 1);           // About 250 m of new route
            Assert.True(p.LinePoint.HasValue);
            Assert.Equal(5, p.LineId);
        }

        [Fact]
        public void ARecountBelow200ResidentsIsNotEnoughEvenAtSixtyPercent()
        {
            List<LotPoint> lots = Homes(250f, 7, 25);      // 175 reached from the route: over 60 % of 250, under 200
            lots.AddRange(Homes(600f, 3, 25));
            Assert.Equal(PlanKind.Extend, Assert.Single(Plan(250f, 250, lots).Proposals).Kind);
        }

        [Fact]
        public void AStopBeyondTheLimitIsStillExtendedOrANewLineAsBefore()
        {
            Assert.Equal(PlanKind.Extend, Assert.Single(Plan(600f, 1000, Homes(600f, 10, 100)).Proposals).Kind);
            Assert.Equal(PlanKind.NewLine, Assert.Single(Plan(1500f, 1000, Homes(1500f, 10, 100)).Proposals).Kind);
        }

        [Fact]
        public void AStopOfTheGroupThatIsNotNearTheLineGetsAProposalOfItsOwn()
        {
            List<LotPoint> lots = Homes(250f, 10, 100);
            lots.AddRange(Homes(1150f, 10, 100, 1000f));
            SuggestedStop[] stops = { new(1040f, 0f, 250f, 1000, 0, 1), new(1040f, 0f, 1150f, 1000, 0, 2) };
            StopPlan plan = LinePlanHint.Plan(stops, new[] { Line(5, 3, 0f) }, lots, 400f, Enumerable.Range(0, lots.Count).ToList());
            Assert.Equal(2, plan.Proposals.Count);
            Assert.Equal(PlanKind.AddStop, plan.Proposals[0].Kind);
            Assert.Single(plan.Proposals[0].Stops);        // Never a pin of the proposal that is not on the line
            Assert.Equal(PlanKind.NewLine, plan.Proposals[1].Kind);
            Assert.Equal(2, plan.Proposals[1].Number);
        }

        [Fact]
        public void TheCoverageCardNamesThePinOnTheRouteAndDropsZeroJobs()
        {
            List<LotPoint> lots = Homes(250f, 10, 100);
            RoadSnapshot road = new()
            {
                Index = 1, Start = new MapPoint(1000f, 0f, 250f), Mid = new MapPoint(1040f, 0f, 250f), End = new MapPoint(1090f, 0f, 250f),
                LengthMeters = 90f, Flow = 1f, CarLanes = 2,
            };
            TransitAdviceResult r = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = new[] { road }, Lines = new[] { Line(5, 3, 0f) }, Lots = lots, CongestionPasses = 100 });
            Advice card = r.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId);
            Assert.Equal(BusAdviceKeys.CoverageCauseNoJobs, card.CauseKey);   // "1,000 residents here have none", not "and 0 jobs"
            StopProposal p = Assert.Single(r.StopPlan.Proposals);
            Assert.Equal(PlanKind.AddStop, p.Kind);
            Assert.Equal(0f, p.First.Z, 1);
            TextRef block = (TextRef)card.Args[5];
            TextRef item = Assert.Single(((LineList)block.Args[0]).Items);
            Assert.Equal(BusAdviceKeys.PlanAdd, item.Key);
            Assert.Equal(3, item.Args[1]);

            List<LotPoint> withJobs = Homes(250f, 10, 100).Select(l => new LotPoint(l.X, l.Z, l.Residents, 5)).ToList();
            TransitAdviceResult j = TransitAdvisor.Evaluate(new TransitAdviceInput { Roads = new[] { road }, Lines = new[] { Line(5, 3, 0f) }, Lots = withJobs, CongestionPasses = 100 });
            Assert.Equal(BusAdviceKeys.CoverageCause, j.Cards.Single(c => c.Id == TransitAdvisor.CoverageCardId).CauseKey);
        }

        [Fact]
        public void TheProposalTextsSayPinAndNeverHere()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            Assert.Equal("{0}. Add a stop on line {1} at pin {0} (on its route). Reaches about {3} residents.{7}", english[BusAdviceKeys.PlanAdd]);
            Assert.Equal("{0}. Extend line {1} to pin {0}: about {2} m of new route. Reaches about {3} residents.{7}", english[BusAdviceKeys.PlanExtend]);
            Assert.Equal("{0}. New line from pin {0} to the job area at pin {5} (about {2:0.0} km). Reaches about {3} residents.", english[BusAdviceKeys.PlanNew]);
            Assert.Equal("The game looks for a stop within {0} m walking distance. {1} residents here have none.{5}", english[BusAdviceKeys.CoverageCauseNoJobs]);
            foreach (string key in new[] { BusAdviceKeys.PlanAdd, BusAdviceKeys.PlanExtend, BusAdviceKeys.PlanNew })
            {
                Assert.DoesNotContain("here", english[key]);
                Assert.DoesNotContain("away", english[key]);
            }
            Assert.Contains("marcador {0}", LocFiles.Load("Spanish.json")[BusAdviceKeys.PlanAdd]);
        }

        [Fact]
        public void EveryLanguageHasTheNoJobsSentencesWithTheSamePlaceholders()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> t = LocFiles.Load(file);
                foreach (string key in new[] { BusAdviceKeys.CoverageCauseNoJobs, BusAdviceKeys.CoverageCauseTotalNoJobs })
                {
                    Assert.Contains("{0}", t[key]);
                    Assert.Contains("{1}", t[key]);
                    Assert.Contains("{5}", t[key]);
                    Assert.DoesNotContain("{2}", t[key]);   // No jobs in the sentence
                }
                Assert.Contains("{4}", t[BusAdviceKeys.CoverageCauseTotalNoJobs]);
            }
        }

        // ---------- the title of the What's new window ----------

        [Fact]
        public void TheWhatsNewTitleNamesTheModInEveryLanguage()
        {
            Assert.Equal("What's new in City Advisor {0}", LocFiles.Load("English.json")[TextKeys.WhatsNewTitle]);
            foreach (string file in LocFiles.AllFiles())
            {
                string title = LocFiles.Load(file)[TextKeys.WhatsNewTitle];
                Assert.Contains("City Advisor", title);
                Assert.Contains("{0}", title);
            }
        }

        // ---------- the jam line ----------

        [Fact]
        public void TheLineOfAJammedStreetIsASentenceOfItsOwn()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            string item = string.Format("{0}", english[BusAdviceKeys.JamItemTwoWay].Replace("{0}", "40").Replace("{1}", "120").Replace("{2}", "4"))
                + english[BusAdviceKeys.JamItemLine].Replace("{0}", "5");
            Assert.Equal("Speed 40% of normal, 120 m, car lanes: 4, two-way. Line 5 runs here and is slow.", item);
            foreach (string file in LocFiles.AllFiles())
            {
                string text = LocFiles.Load(file)[BusAdviceKeys.JamItemLine];
                Assert.True(text.StartsWith(". ") || text.StartsWith("。"), file + ": " + text);
            }
        }

        // ---------- scroll to the card ----------

        [Fact]
        public void ACardGoesToTheTopOfTheListWhenThereIsRoomBelow()
        {
            Assert.Equal(1200f, ListScroll.OffsetForRow(1200f, 5000f, 1000f));
        }

        [Fact]
        public void NearTheEndOfTheListTheCardStopsAsHighAsTheContentAllows()
        {
            Assert.Equal(4000f, ListScroll.OffsetForRow(4600f, 5000f, 1000f));   // The last 1,000 px are the viewport
        }

        [Fact]
        public void ShortContentDoesNotScrollAndNothingIsNegative()
        {
            Assert.Equal(0f, ListScroll.OffsetForRow(300f, 800f, 1000f));
            Assert.Equal(0f, ListScroll.OffsetForRow(-20f, 5000f, 1000f));
            Assert.Equal(0f, ListScroll.MaxOffset(900f, 1000f));
            Assert.Equal(4000f, ListScroll.MaxOffset(5000f, 1000f));
        }

        // ---------- badges ----------

        [Fact]
        public void TheBadgeSaysNinetyNinePlusOverNinetyNine()
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            Assert.Equal("9", BadgeLabel.Of(9, c));
            Assert.Equal("99", BadgeLabel.Of(99, c));
            Assert.Equal("99+", BadgeLabel.Of(100, c));
            Assert.Equal("99+", BadgeLabel.Of(4000, c));
        }

        [Fact]
        public void TheBadgeGrowsWithTheTextSize()
        {
            Assert.Equal(48f, BadgeLabel.Diameter(1f));
            Assert.True(BadgeLabel.Diameter(1.4f) > BadgeLabel.Diameter(1f));
            Assert.True(BadgeLabel.Diameter(0.7f) < BadgeLabel.Diameter(1f));
            Assert.Equal(48f, BadgeLabel.Diameter(0f));

            // Inside a tab of 52 with a gap of 6 the disc never passes 40, also with the largest text.
            Assert.Equal(40f, BadgeLabel.DiameterInside(1.5f, 52f, 6f));
            Assert.Equal(40f, BadgeLabel.DiameterInside(1f, 52f, 6f));
            Assert.True(BadgeLabel.DiameterInside(0.8f, 52f, 6f) < 40f);
        }
    }
}
