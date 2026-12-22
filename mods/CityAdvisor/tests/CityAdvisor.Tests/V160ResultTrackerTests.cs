using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Results;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 §3.2 and §3.6: births, readings, closings and cards from the scans.</summary>
    public class V160ResultTrackerTests
    {
        private static LineSample Line(int id, double bus, double speed, bool card, int stops = 12, double length = 2000.0, int number = 1)
        {
            return new LineSample(id, number, stops, length, bus, speed, card);
        }

        private static ResultContext Context(double income = 10000.0)
        {
            return new ResultContext(f => "name", f => null, income);
        }

        private static readonly IReadOnlyList<TaxSample> NoTaxes = new List<TaxSample>();
        private static readonly IReadOnlyList<ServiceSite> NoSites = new List<ServiceSite>();
        private static readonly IReadOnlyList<LineSample> NoLines = new List<LineSample>();

        // §3.6 test 1 and §3.2 table: a line gets its "before" from three stable readings, and its "after" from three stable
        // readings taken after two game passes. The 100 % right after a change is not a stable reading.
        [Fact]
        public void ALineIsBornOnBusLaneMetresWithACardAndMeasuredAfterTwoPasses()
        {
            var tracker = new ResultTracker();
            tracker.Tick(1, 22, new[] { Line(1, 0, 28, false) }, NoTaxes, NoSites);
            tracker.Tick(2, 23, new[] { Line(1, 0, 28.5, false) }, NoTaxes, NoSites);
            tracker.Tick(3, 24, new[] { Line(1, 0, 29, false) }, NoTaxes, NoSites);

            tracker.Tick(4, 25, new[] { Line(1, 80, 29, true) }, NoTaxes, NoSites);   // born: bus lane +80 m, slow card on
            string key = FollowUpKeys.Line(1, 12, 2000.0);
            FollowUp born = tracker.Follow.Find(FollowUpKind.BusLane, key);
            Assert.NotNull(born);
            Assert.Equal(28.5, born.Before, 3);
            Assert.Equal(FollowUpState.Waiting, born.State);

            tracker.Tick(5, 27, new[] { Line(1, 80, 31, true) }, NoTaxes, NoSites);   // stable, two passes after the change (born at 25)
            tracker.Tick(6, 28, new[] { Line(1, 80, 32, true) }, NoTaxes, NoSites);
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Find(FollowUpKind.BusLane, key).State);
            tracker.Tick(7, 29, new[] { Line(1, 80, 33, true) }, NoTaxes, NoSites);

            FollowUp read = tracker.Follow.Find(FollowUpKind.BusLane, key);
            Assert.Equal(FollowUpState.Measured, read.State);
            Assert.Equal(32.0, read.After, 3);
            Assert.Equal(7, read.ReadMonth);
        }

        // Two scans in the same game pass are one reading: two stable readings are not three.
        [Fact]
        public void TwoScansInOnePassAreOneReading()
        {
            var tracker = new ResultTracker();
            tracker.Tick(1, 22, new[] { Line(1, 0, 28, false) }, NoTaxes, NoSites);
            tracker.Tick(2, 22, new[] { Line(1, 0, 28.5, false) }, NoTaxes, NoSites);   // same pass: not a reading
            tracker.Tick(3, 23, new[] { Line(1, 0, 29, false) }, NoTaxes, NoSites);
            tracker.Tick(4, 23, new[] { Line(1, 80, 29, true) }, NoTaxes, NoSites);     // only two readings so far: no birth
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void ALineWithoutAStableBeforeIsNotBorn()
        {
            var tracker = new ResultTracker();
            tracker.Tick(1, 22, new[] { Line(1, 0, 28, false) }, NoTaxes, NoSites);
            tracker.Tick(2, 23, new[] { Line(1, 80, 28, true) }, NoTaxes, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void ALineWithoutACardIsNotBorn()
        {
            var tracker = new ResultTracker();
            tracker.Tick(1, 22, new[] { Line(1, 0, 28, false) }, NoTaxes, NoSites);
            tracker.Tick(2, 23, new[] { Line(1, 0, 28.5, false) }, NoTaxes, NoSites);
            tracker.Tick(3, 24, new[] { Line(1, 0, 29, false) }, NoTaxes, NoSites);
            tracker.Tick(4, 25, new[] { Line(1, 80, 29, false) }, NoTaxes, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        // §3.2 rule 7: a deleted line closes its follow-up with no card.
        [Fact]
        public void ADeletedLineClosesItsFollowUp()
        {
            var tracker = new ResultTracker();
            tracker.Tick(1, 22, new[] { Line(1, 0, 28, false) }, NoTaxes, NoSites);
            tracker.Tick(2, 23, new[] { Line(1, 0, 28.5, false) }, NoTaxes, NoSites);
            tracker.Tick(3, 24, new[] { Line(1, 0, 29, false) }, NoTaxes, NoSites);
            tracker.Tick(4, 25, new[] { Line(1, 80, 29, true) }, NoTaxes, NoSites);
            Assert.Single(tracker.Follow.Items);

            tracker.Tick(5, 26, NoLines, NoTaxes, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        // A line whose stops change is another line (§3.3): its follow-up closes.
        [Fact]
        public void ALineWithOtherStopsIsAnotherLine()
        {
            var tracker = new ResultTracker();
            tracker.Tick(1, 22, new[] { Line(1, 0, 28, false) }, NoTaxes, NoSites);
            tracker.Tick(2, 23, new[] { Line(1, 0, 28.5, false) }, NoTaxes, NoSites);
            tracker.Tick(3, 24, new[] { Line(1, 0, 29, false) }, NoTaxes, NoSites);
            tracker.Tick(4, 25, new[] { Line(1, 80, 29, true) }, NoTaxes, NoSites);

            tracker.Tick(5, 26, new[] { Line(1, 80, 29, true, stops: 20) }, NoTaxes, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        // §3.6 test: a tax is read at two full months and again at six; the card comes back with the 6-month figure.
        [Fact]
        public void ATaxIsReadAtTwoAndSixMonths()
        {
            var tracker = new ResultTracker();
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("Residential", 20, 1000, 10000) }, NoSites);
            tracker.Tick(11, 0, NoLines, new[] { new TaxSample("Residential", 15, 1000, 10000) }, NoSites);   // rate moved 5 points: born
            Assert.Equal(1000.0, tracker.Follow.Find(FollowUpKind.Tax, "Residential").Before);

            tracker.Tick(12, 0, NoLines, new[] { new TaxSample("Residential", 15, 1100, 10000) }, NoSites);   // not yet
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Find(FollowUpKind.Tax, "Residential").State);

            tracker.Tick(13, 0, NoLines, new[] { new TaxSample("Residential", 15, 1100, 10000) }, NoSites);   // one full month (12): not yet
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Find(FollowUpKind.Tax, "Residential").State);

            tracker.Tick(14, 0, NoLines, new[] { new TaxSample("Residential", 15, 1100, 10000) }, NoSites);   // two full months (12, 13): first reading
            FollowUp first = tracker.Follow.Find(FollowUpKind.Tax, "Residential");
            Assert.Equal(FollowUpState.Measured, first.State);
            Assert.Equal(1100.0, first.After);

            tracker.Tick(17, 0, NoLines, new[] { new TaxSample("Residential", 15, 1150, 10000) }, NoSites);   // 6 months: final reading
            FollowUp final = tracker.Follow.Find(FollowUpKind.Tax, "Residential");
            Assert.Equal(FollowUpState.Final, final.State);
            Assert.Equal(1150.0, final.After);
        }

        // §3.2 rule 6 and decision 1: the card lives three months from its reading, then the follow-up is over.
        [Fact]
        public void ACardShowsForThreeMonthsFromItsReading()
        {
            var tracker = new ResultTracker();
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("Residential", 20, 1000, 10000) }, NoSites);
            tracker.Tick(11, 0, NoLines, new[] { new TaxSample("Residential", 15, 1000, 10000) }, NoSites);
            tracker.Tick(14, 0, NoLines, new[] { new TaxSample("Residential", 15, 1100, 10000) }, NoSites);

            Assert.Single(tracker.Cards(14, Context()));
            Assert.Empty(tracker.Cards(17, Context()));   // 14 + 3
        }

        [Fact]
        public void ADismissedCardDoesNotShow()
        {
            var tracker = new ResultTracker();
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("Residential", 20, 1000, 10000) }, NoSites);
            tracker.Tick(11, 0, NoLines, new[] { new TaxSample("Residential", 15, 1000, 10000) }, NoSites);
            tracker.Tick(14, 0, NoLines, new[] { new TaxSample("Residential", 15, 1100, 10000) }, NoSites);

            Assert.True(tracker.Dismiss(FollowUpKind.Tax, "Residential"));
            Assert.Empty(tracker.Cards(14, Context()));
            // The second reading still comes at six months, and its card shows again.
            tracker.Tick(17, 0, NoLines, new[] { new TaxSample("Residential", 15, 1150, 10000) }, NoSites);
            Assert.Single(tracker.Cards(18, Context()));
        }

        [Fact]
        public void TheNoteSaysOtherChangesFellInTheSameMonths()
        {
            var tracker = new ResultTracker();
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("Residential", 20, 1000, 10000), new TaxSample("Business", 20, 1000, 10000) }, NoSites);
            tracker.Tick(11, 0, NoLines, new[] { new TaxSample("Residential", 15, 1000, 10000), new TaxSample("Business", 10, 1000, 10000) }, NoSites);
            tracker.Tick(14, 0, NoLines, new[] { new TaxSample("Residential", 15, 1100, 10000), new TaxSample("Business", 10, 1100, 10000) }, NoSites);

            ResultCard card = tracker.Cards(14, Context()).First();
            Assert.Contains(card.Notes, n => n.Key == ResultKeys.Mixed);
        }

        // §3.2 table: a service's "after" is its use on the first month the new building is open with workers.
        [Fact]
        public void AServiceIsReadWhenItsBuildingOpensWithWorkers()
        {
            var tracker = new ResultTracker();
            Assert.True(tracker.ServiceBuilt("Hospital", 100f, 200f, 3, 40.0));

            tracker.Tick(4, 0, NoLines, NoTaxes, new[] { new ServiceSite("Hospital", 100f, 200f, false, 0, 10, 45.0) });
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Find(FollowUpKind.Service, FollowUpKeys.Service("Hospital", 100f, 200f)).State);

            // The month it opens is not a full one: the reading is in the next.
            tracker.Tick(5, 0, NoLines, NoTaxes, new[] { new ServiceSite("Hospital", 100f, 200f, true, 5, 10, 41.0) });
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Find(FollowUpKind.Service, FollowUpKeys.Service("Hospital", 100f, 200f)).State);
            tracker.Tick(6, 0, NoLines, NoTaxes, new[] { new ServiceSite("Hospital", 100f, 200f, true, 5, 10, 50.0) });
            FollowUp f = tracker.Follow.Find(FollowUpKind.Service, FollowUpKeys.Service("Hospital", 100f, 200f));
            Assert.Equal(FollowUpState.Measured, f.State);
            Assert.Equal(50.0, f.After);
            Assert.Equal(40.0, f.Before);
        }

        [Fact]
        public void ADemolishedServiceBuildingClosesWithoutACard()
        {
            var tracker = new ResultTracker();
            tracker.ServiceBuilt("Hospital", 100f, 200f, 3, 40.0);
            tracker.Tick(4, 0, NoLines, NoTaxes, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void AServiceWithoutWorkersHasTheJobsStepOnItsCard()
        {
            var tracker = new ResultTracker();
            tracker.ServiceBuilt("Hospital", 100f, 200f, 3, 40.0);
            tracker.Tick(4, 0, NoLines, NoTaxes, new[] { new ServiceSite("Hospital", 100f, 200f, true, 0, 12, 40.0) });
            // Open but no workers: no reading yet (the reading needs workers).
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Find(FollowUpKind.Service, FollowUpKeys.Service("Hospital", 100f, 200f)).State);
        }

        [Fact]
        public void ClearStartsOver()
        {
            var tracker = new ResultTracker();
            tracker.ServiceBuilt("Hospital", 100f, 200f, 3, 40.0);
            tracker.Clear();
            Assert.Empty(tracker.Follow.Items);
        }

        // ---- Review of part 3 (22/12/2026) ----

        /// <summary>A tracker whose line 1 has three stable readings (28, 28.5, 29) at passes 22 to 24, no bus lane yet.</summary>
        private static ResultTracker WithStableLine()
        {
            var tracker = new ResultTracker();
            tracker.Tick(1, 22, new[] { Line(1, 0, 28, false) }, NoTaxes, NoSites);
            tracker.Tick(1, 23, new[] { Line(1, 0, 28.5, false) }, NoTaxes, NoSites);
            tracker.Tick(1, 24, new[] { Line(1, 0, 29, false) }, NoTaxes, NoSites);
            return tracker;
        }

        [Fact]
        public void ReadingsBeforeTwentyPassesDoNotCount()
        {
            var tracker = new ResultTracker();
            for (int pass = 2; pass < 20; pass++)
            {
                tracker.Tick(1, pass, new[] { Line(1, 0, 28, false) }, NoTaxes, NoSites);
            }
            tracker.Tick(1, 20, new[] { Line(1, 80, 28, true) }, NoTaxes, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        // The route changes with the new lane, so its length does too: it is still one follow-up, with the first "before".
        [Fact]
        public void ASecondLaneWhileWaitingKeepsOneFollowUpAndMeasuresFromTheSecondChange()
        {
            ResultTracker tracker = WithStableLine();
            tracker.Tick(2, 25, new[] { Line(1, 80, 29, true) }, NoTaxes, NoSites);
            tracker.Tick(2, 27, new[] { Line(1, 80, 30, true) }, NoTaxes, NoSites);
            tracker.Tick(2, 28, new[] { Line(1, 80, 31, true) }, NoTaxes, NoSites);
            tracker.Tick(2, 29, new[] { Line(1, 200, 32, true, length: 2050) }, NoTaxes, NoSites);

            FollowUp f = Assert.Single(tracker.Follow.Items);
            Assert.Equal(28.5, f.Before, 3);
            Assert.Equal(FollowUpState.Waiting, f.State);

            for (int pass = 30; pass <= 32; pass++)
            {
                tracker.Tick(3, pass, new[] { Line(1, 200, 40, true, length: 2050) }, NoTaxes, NoSites);
            }
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Items[0].State);   // pass 30 is a jump: two stable readings so far
            tracker.Tick(3, 33, new[] { Line(1, 200, 40, true, length: 2050) }, NoTaxes, NoSites);
            Assert.Equal(40.0, tracker.Follow.Items[0].After, 3);
        }

        [Fact]
        public void AJumpStartsTheAfterAgain()
        {
            ResultTracker tracker = WithStableLine();
            tracker.Tick(2, 25, new[] { Line(1, 80, 29, true) }, NoTaxes, NoSites);
            tracker.Tick(2, 27, new[] { Line(1, 80, 30, true) }, NoTaxes, NoSites);
            tracker.Tick(2, 28, new[] { Line(1, 80, 31, true) }, NoTaxes, NoSites);
            tracker.Tick(2, 29, new[] { Line(1, 80, 60, true) }, NoTaxes, NoSites);
            tracker.Tick(2, 30, new[] { Line(1, 80, 60, true) }, NoTaxes, NoSites);
            Assert.Equal(FollowUpState.Waiting, tracker.Follow.Items[0].State);
            tracker.Tick(2, 31, new[] { Line(1, 80, 60, true) }, NoTaxes, NoSites);
            tracker.Tick(2, 32, new[] { Line(1, 80, 60, true) }, NoTaxes, NoSites);
            Assert.Equal(60.0, tracker.Follow.Items[0].After, 3);
        }

        // §3.7: after a load the card has its line number, and a waiting line is still measured.
        [Fact]
        public void ALoadedLineGetsItsLineBack()
        {
            var tracker = new ResultTracker();
            string shown = FollowUpKeys.Line(4, 12, 2000.0);
            string waiting = FollowUpKeys.Line(5, 12, 2000.0);
            tracker.Follow.Restore(5, new[]
            {
                new FollowUp(FollowUpKind.BusLane, shown, 1, 28, 0, 34, FollowUpState.Measured) { ReadMonth = 2 },
                new FollowUp(FollowUpKind.BusLane, waiting, 1, 28, 0, 0, FollowUpState.Waiting),
            });
            for (int pass = 0; pass <= 24; pass++)
            {
                tracker.Tick(2, pass, new[] { Line(4, 80, 34, false, number: 2), Line(5, 80, 40, false, number: 3) }, NoTaxes, NoSites);
            }

            ResultCard card = tracker.Cards(2, Context()).First(c => c.Key == shown);
            Assert.Equal(2L, card.Body.Args[0]);
            Assert.Equal(40.0, tracker.Follow.Find(FollowUpKind.BusLane, waiting).After, 3);
        }

        [Fact]
        public void ALoadedLineThatIsGoneCloses()
        {
            var tracker = new ResultTracker();
            tracker.Follow.Restore(5, new[] { new FollowUp(FollowUpKind.BusLane, FollowUpKeys.Line(4, 12, 2000.0), 1, 28, 0, 34, FollowUpState.Measured) { ReadMonth = 2 } });
            tracker.Tick(2, 0, NoLines, NoTaxes, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void ADataReadThatFailedClosesNothing()
        {
            ResultTracker tracker = WithStableLine();
            tracker.Tick(2, 25, new[] { Line(1, 80, 29, true) }, NoTaxes, NoSites);
            tracker.ServiceBuilt("Hospital", 100f, 200f, 2, 40.0);

            tracker.Tick(2, 26, new[] { Line(1, 0, double.NaN, true, length: 0) }, null, null);   // route and buildings not read
            tracker.Tick(2, 27, null, null, null);
            Assert.Equal(2, tracker.Follow.Items.Count);
        }

        // §3.3: the game gives the number of a deleted line to a new one.
        [Fact]
        public void ANewLineWithAnOldNumberHasNoBefore()
        {
            ResultTracker tracker = WithStableLine();
            tracker.Tick(2, 25, NoLines, NoTaxes, NoSites);
            tracker.Tick(2, 26, new[] { Line(1, 80, 29, true) }, NoTaxes, NoSites);
            Assert.Empty(tracker.Follow.Items);

            tracker = WithStableLine();
            tracker.Tick(2, 25, new[] { Line(1, 80, 29, true, stops: 5) }, NoTaxes, NoSites);   // the same scan: other stops
            Assert.Empty(tracker.Follow.Items);
        }

        // The balance now already has the new rate: the "before" is the one of the scan before.
        [Fact]
        public void TheTaxBeforeIsTheBalanceOfTheScanBefore()
        {
            var tracker = new ResultTracker();
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 12, 500, 10000) }, NoSites);
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 10, 100, 10000) }, NoSites);
            Assert.Equal(500.0, tracker.Follow.Find(FollowUpKind.Tax, "LowIncome").Before);
        }

        [Fact]
        public void ATaxChangeBeforeTheGameConfirmsTheBalanceIsNotFollowed()
        {
            var tracker = new ResultTracker();
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 12, double.NaN, 10000) }, NoSites);
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 10, double.NaN, 10000) }, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void ATaxPutBackClosesWithoutACard()
        {
            var tracker = new ResultTracker();
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 12, 500, 10000) }, NoSites);
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 11, 500, 10000) }, NoSites);
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 10, 500, 10000) }, NoSites);
            Assert.Equal(12.0, Assert.Single(tracker.Follow.Items).BeforeAux);
            tracker.Tick(11, 0, NoLines, new[] { new TaxSample("LowIncome", 12, 500, 10000) }, NoSites);
            Assert.Empty(tracker.Follow.Items);
        }

        // §3.2 rule 8: the player reached the star, and the game now shows the goals of the next one. It is still not a failure.
        [Fact]
        public void TheStarGoalStaysAfterTheStarIsReached()
        {
            var tracker = new ResultTracker();
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 14, 1000, 10000, 10) }, NoSites);
            tracker.Tick(10, 0, NoLines, new[] { new TaxSample("LowIncome", 10, 1000, 10000, 10) }, NoSites);
            tracker.Tick(13, 0, NoLines, new[] { new TaxSample("LowIncome", 10, 300, 10000) }, NoSites);

            ResultCard card = Assert.Single(tracker.Cards(13, Context()));
            Assert.Equal(ResultKeys.TitlePlan, card.Title.Key);
            Assert.Null(card.Next);
        }

        // Rule 4 with the 6-month reading: a change in month 4 is in the same months.
        [Fact]
        public void TheSixMonthReadingSeesTheChangesOfItsSixMonths()
        {
            var tracker = new ResultTracker();
            TaxSample[] At(double low, double shops) => new[] { new TaxSample("LowIncome", low, 1000, 10000), new TaxSample("BasicRetail", shops, 1000, 10000) };
            tracker.Tick(10, 0, NoLines, At(14, 10), NoSites);
            tracker.Tick(10, 0, NoLines, At(12, 10), NoSites);
            tracker.Tick(13, 0, NoLines, At(12, 10), NoSites);
            tracker.Tick(14, 0, NoLines, At(12, 8), NoSites);
            tracker.Tick(16, 0, NoLines, At(12, 8), NoSites);
            ResultCard card = tracker.Cards(16, Context()).First(c => c.Key == "LowIncome");
            Assert.Contains(card.Notes, n => n.Key == ResultKeys.Mixed);
        }

        [Theory]
        [InlineData(130.0, 80.0, ResultVerdict.Better)]   // it was full: there are places again
        [InlineData(100.0, 98.0, ResultVerdict.Same)]
        [InlineData(100.0, 120.0, ResultVerdict.Worse)]
        [InlineData(94.0, 80.0, ResultVerdict.Worse)]     // not full: the rule of the table
        public void AFullServiceGetsBetterWhenItsUseGoesDown(double before, double after, ResultVerdict expected)
        {
            var f = new FollowUp(FollowUpKind.Service, "k", 1, before, 0, after, FollowUpState.Measured);
            Assert.Equal(expected, ResultAdvisor.VerdictOf(f, new ResultInputs("n", 0, 5, 5, 1000, null, 0, false)));
        }

        // The mod looks for the new building up to 200 m from the pin; the follow-up needs the place of the building.
        [Fact]
        public void TheNewBuildingGivesItsOwnPlace()
        {
            var lots = new[] { (1, CoverageService.Hospital, 0f, 0f), (2, CoverageService.Hospital, 150f, 0f) };
            Assert.Equal((150f, 0f), PlanTracker.BuiltAt(lots, new HashSet<int> { 1 }, CoverageService.Hospital, 0f, 0f, 200f));
            Assert.Null(PlanTracker.BuiltAt(lots, new HashSet<int> { 1, 2 }, CoverageService.Hospital, 0f, 0f, 200f));
        }

        // Design 2.3: without the game's class limits there is no plan with 41 or 71 points.
        [Theory]
        [InlineData("ms_middle")]
        [InlineData("ms_upper5")]
        [InlineData("ms_upper20")]
        public void AClassGoalHasNoPlanWhenTheWealthRulesFailed(string key)
        {
            var goal = new MilestoneGoalView { LabelKey = key, Target = 20f };
            var stats = new ClassStats(10, 100, 30f, 1, 50f, 5f, 50f, 5f, 10f);
            var good = new CoachInputs(null, new CityEconomy(stats, stats, stats, new SchoolStats[0], 5f, 5f, 5f), null, null);
            Assert.NotEmpty(GoalCoach.Plan(goal, good));
            Assert.Empty(GoalCoach.Plan(goal, good with { WealthRules = false }));
            Assert.Empty(GoalCoach.Actions(goal, good with { WealthRules = false }));
        }
    }
}
