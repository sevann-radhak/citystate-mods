using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Results;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 §3.6: "before → after" follow-ups, their cards, and the checks of the saved list.</summary>
    public class V160FollowUpTests
    {
        private static ResultInputs Input(string name = "Line 1", int number = 1, int workers = 0, int jobs = 0, double income = 10000.0,
            double? goal = null, double rate = 15.0, bool mixed = false)
        {
            return new ResultInputs(name, number, workers, jobs, income, goal, rate, mixed);
        }

        private static FollowUp Made(FollowUpKind kind, double before, double beforeAux, double after, FollowUpState state = FollowUpState.Measured)
        {
            return new FollowUp(kind, "key", 10, before, beforeAux, after, state);
        }

        // §3.6 test 1: line 1, 28 % before, 34 % after the stable readings. The 100 % right after a change is never the "after".
        [Fact]
        public void LineOneGoesFrom28To34AndIsBetter()
        {
            var tracker = new FollowUpTracker();
            string key = FollowUpKeys.Line(7, 12, 3000.0);
            Assert.True(tracker.Open(FollowUpKind.BusLane, key, 4, 28.0, 0.0));
            Assert.True(tracker.Measure(FollowUpKind.BusLane, key, 34.0, final: false, month: 5));

            ResultCard card = ResultAdvisor.Evaluate(tracker.Find(FollowUpKind.BusLane, key), Input("Line 1", 1));

            Assert.Equal(ResultVerdict.Better, card.Verdict);
            Assert.Equal(ResultKeys.TitleBetter, card.Title.Key);
            Assert.Equal(ResultKeys.Line, card.Body.Key);
            Assert.Equal(new object[] { 1L, 28L, 34L }, card.Body.Args);
            Assert.Null(card.Next);
            Assert.Equal(ResultLevel.Info, card.Level);
        }

        // §3.6 test 2: the three kinds, on both sides of the 5-point margin.
        [Theory]
        [InlineData(FollowUpKind.Service, 50.0, 55.0, ResultVerdict.Better)]
        [InlineData(FollowUpKind.Service, 50.0, 54.9, ResultVerdict.Same)]
        [InlineData(FollowUpKind.Service, 50.0, 45.0, ResultVerdict.Worse)]
        [InlineData(FollowUpKind.Service, 50.0, 45.1, ResultVerdict.Same)]
        [InlineData(FollowUpKind.BusLane, 28.0, 33.0, ResultVerdict.Better)]
        [InlineData(FollowUpKind.BusLane, 28.0, 32.9, ResultVerdict.Same)]
        [InlineData(FollowUpKind.BusLane, 28.0, 23.0, ResultVerdict.Worse)]
        [InlineData(FollowUpKind.BusLane, 28.0, 23.1, ResultVerdict.Same)]
        public void PointsMarginDecidesTheVerdict(FollowUpKind kind, double before, double after, ResultVerdict expected)
        {
            FollowUp f = Made(kind, before, 0.0, after);
            Assert.Equal(expected, ResultAdvisor.VerdictOf(f, Input()));
        }

        // §3.6 test 2, balance: ₼100 a month and 1 % of the income (income 10 000 → 100). Above 1 % of income, the larger bar wins.
        [Theory]
        [InlineData(1000.0, 1100.0, 10000.0, ResultVerdict.Better)]
        [InlineData(1000.0, 1099.9, 10000.0, ResultVerdict.Same)]
        [InlineData(1000.0, 900.0, 10000.0, ResultVerdict.Worse)]
        [InlineData(1000.0, 1150.0, 20000.0, ResultVerdict.Same)]   // 1 % of 20 000 is 200
        [InlineData(1000.0, 1200.0, 20000.0, ResultVerdict.Better)]
        [InlineData(1000.0, 800.0, 20000.0, ResultVerdict.Worse)]
        public void BalanceNeedsTheMoneyAndTheIncomeShare(double before, double after, double income, ResultVerdict expected)
        {
            FollowUp f = Made(FollowUpKind.Tax, before, 20.0, after);
            Assert.Equal(expected, ResultAdvisor.VerdictOf(f, Input(income: income)));
        }

        [Fact]
        public void TheCardWithoutAReadingIsNull()
        {
            var tracker = new FollowUpTracker();
            Assert.True(tracker.Open(FollowUpKind.Service, "Hospital:1:2", 3, 40.0, 5.0));
            Assert.Null(ResultAdvisor.Evaluate(tracker.Find(FollowUpKind.Service, "Hospital:1:2"), Input()));
        }

        // §3.6 test 4: two changes in a row keep the first "before".
        [Fact]
        public void ASecondChangeKeepsTheFirstBeforeWhileWaiting()
        {
            var tracker = new FollowUpTracker();
            Assert.True(tracker.Open(FollowUpKind.Service, "Hospital:1:2", 3, 28.0, 0.0));
            Assert.True(tracker.Open(FollowUpKind.Service, "Hospital:1:2", 4, 40.0, 0.0));

            Assert.Single(tracker.Items);
            Assert.Equal(28.0, tracker.Find(FollowUpKind.Service, "Hospital:1:2").Before);
        }

        [Fact]
        public void ANewChangeAfterAReadingStartsAgain()
        {
            var tracker = new FollowUpTracker();
            string key = FollowUpKeys.Line(1, 5, 1000.0);
            tracker.Open(FollowUpKind.BusLane, key, 3, 28.0, 0.0);
            tracker.Measure(FollowUpKind.BusLane, key, 30.0, final: false, month: 4);
            Assert.True(tracker.Open(FollowUpKind.BusLane, key, 6, 31.0, 0.0));

            Assert.Equal(31.0, tracker.Find(FollowUpKind.BusLane, key).Before);
            Assert.Equal(FollowUpState.Waiting, tracker.Find(FollowUpKind.BusLane, key).State);
        }

        // §3.6 test 5: a tax lowered for the star's goal: the goal is the note, and there is no "go back" step.
        [Fact]
        public void TaxLoweredForTheStarGivesTheGoalNoStepBack()
        {
            FollowUp f = Made(FollowUpKind.Tax, 1000.0, 20.0, 800.0);
            ResultCard card = ResultAdvisor.Evaluate(f, Input("Residential", goal: 10.0, rate: 15.0));

            Assert.Equal(ResultVerdict.Worse, card.Verdict);
            Assert.Equal(ResultLevel.Info, card.Level);   // decision 5: the star's plan followed is information
            Assert.Single(card.Notes);
            Assert.Equal(ResultKeys.TaxGoal, card.Notes[0].Key);
            Assert.Equal(new object[] { 10L, 15L }, card.Notes[0].Args);
            Assert.Null(card.Next);
        }

        // Decision 5: the star's plan followed (rate lowered, balance fell): the title is "Result:", not a failure, at information level.
        [Fact]
        public void FollowingTheStarPlanGivesAResultTitleNotAFailure()
        {
            FollowUp f = Made(FollowUpKind.Tax, 1000.0, 20.0, 800.0);
            ResultCard card = ResultAdvisor.Evaluate(f, Input("Residential", goal: 10.0, rate: 15.0));

            Assert.Equal(ResultKeys.TitlePlan, card.Title.Key);
            Assert.Equal(ResultLevel.Info, card.Level);
            Assert.Equal(ResultVerdict.Worse, card.Verdict);
        }

        [Fact]
        public void ARaisedTaxWithAStarGoalIsStillAWatchedFailure()
        {
            FollowUp f = Made(FollowUpKind.Tax, 1000.0, 15.0, 800.0);
            ResultCard card = ResultAdvisor.Evaluate(f, Input("Residential", goal: 10.0, rate: 20.0));

            Assert.Equal(ResultKeys.TitleWorse, card.Title.Key);
            Assert.Equal(ResultLevel.Watch, card.Level);
        }

        [Fact]
        public void TaxThatFellWithoutAStarGoalOffersTheOldRate()
        {
            FollowUp f = Made(FollowUpKind.Tax, 1000.0, 20.0, 800.0);
            ResultCard card = ResultAdvisor.Evaluate(f, Input("Residential", rate: 15.0));

            Assert.Equal(ResultKeys.NextTax, card.Next.Key);
            Assert.Equal(new object[] { 20L }, card.Next.Args);
            Assert.Empty(card.Notes);
            Assert.Equal(new object[] { "Residential", 20L, 15L, 1000L, 800L }, card.Body.Args);
        }

        [Fact]
        public void AServiceWithoutWorkersAsksToFillTheJobs()
        {
            FollowUp f = Made(FollowUpKind.Service, 40.0, 3.0, 41.0);
            ResultCard card = ResultAdvisor.Evaluate(f, Input("Hospital", workers: 0, jobs: 12));

            Assert.Equal(ResultVerdict.Same, card.Verdict);
            Assert.Equal(ResultKeys.NextJobs, card.Next.Key);
            Assert.Equal(new object[] { 0L, 12L }, card.Next.Args);
        }

        [Fact]
        public void AServiceWithWorkersAsksToOpenThePlanAgain()
        {
            FollowUp f = Made(FollowUpKind.Service, 40.0, 3.0, 41.0);
            ResultCard card = ResultAdvisor.Evaluate(f, Input("Hospital", workers: 9, jobs: 12));

            Assert.Equal(ResultKeys.NextPlan, card.Next.Key);
        }

        [Fact]
        public void TheMixedNoteAppearsWhenOtherChangesFellInTheSameMonths()
        {
            FollowUp f = Made(FollowUpKind.BusLane, 28.0, 0.0, 34.0);
            ResultCard card = ResultAdvisor.Evaluate(f, Input(mixed: true));

            Assert.Contains(card.Notes, n => n.Key == ResultKeys.Mixed);
        }

        [Fact]
        public void AWorseLineIsWatchedAndSaysWhatItDid()
        {
            FollowUp f = Made(FollowUpKind.BusLane, 40.0, 0.0, 30.0);
            ResultCard card = ResultAdvisor.Evaluate(f, Input());

            Assert.Equal(ResultVerdict.Worse, card.Verdict);
            Assert.Equal(ResultLevel.Watch, card.Level);
            Assert.Equal(ResultKeys.TitleWorse, card.Title.Key);
            Assert.Equal(ResultKeys.NextLine, card.Next.Key);
        }

        // §3.6 test 3 and 7: the tracker keeps only what the city has now.
        [Fact]
        public void ClearEmptiesTheList()
        {
            var tracker = new FollowUpTracker();
            tracker.Open(FollowUpKind.Tax, "Residential", 2, 1000.0, 20.0);
            tracker.Clear();
            Assert.Empty(tracker.Items);
        }

        // §3.2 rule 1: at most six open.
        // Decision 2: a new change always enters. At six, the oldest one that already showed a card goes first (no card for it).
        [Fact]
        public void TheSeventhChangeEntersAndTheOldestReadOneLeaves()
        {
            var tracker = new FollowUpTracker();
            tracker.Open(FollowUpKind.Service, "Service:0", 1, 10.0, 0.0);
            tracker.Measure(FollowUpKind.Service, "Service:0", 12.0, final: false, month: 2);   // read: the first to go
            for (int i = 1; i < FollowUpTracker.MaxOpen; i++)
            {
                Assert.True(tracker.Open(FollowUpKind.Service, "Service:" + i, 1 + i, 10.0, 0.0));
            }

            Assert.True(tracker.Open(FollowUpKind.Service, "Service:99", 9, 10.0, 0.0));
            Assert.Equal(FollowUpTracker.MaxOpen, tracker.Items.Count);
            Assert.Null(tracker.Find(FollowUpKind.Service, "Service:0"));
            Assert.NotNull(tracker.Find(FollowUpKind.Service, "Service:99"));
        }

        [Fact]
        public void WithNoReadingTheOldestWaitingOneLeaves()
        {
            var tracker = new FollowUpTracker();
            for (int i = 0; i < FollowUpTracker.MaxOpen; i++)
            {
                tracker.Open(FollowUpKind.Service, "Service:" + i, 1 + i, 10.0, 0.0);
            }

            Assert.True(tracker.Open(FollowUpKind.Service, "Service:99", 9, 10.0, 0.0));
            Assert.Null(tracker.Find(FollowUpKind.Service, "Service:0"));
        }

        // Decision 1: three game months count from the month of the reading shown. A closed card is hidden; the follow-up ends with it.
        [Fact]
        public void ACardLivesThreeMonthsFromItsReadingAndCanBeClosed()
        {
            var tracker = new FollowUpTracker();
            tracker.Open(FollowUpKind.Service, "Hospital:1:2", 5, 40.0, 0.0);
            tracker.Measure(FollowUpKind.Service, "Hospital:1:2", 50.0, final: false, month: 9);
            tracker.Open(FollowUpKind.Service, "School:3:4", 5, 40.0, 0.0);
            tracker.Measure(FollowUpKind.Service, "School:3:4", 50.0, final: false, month: 10);

            FollowUp hospital = tracker.Find(FollowUpKind.Service, "Hospital:1:2");
            Assert.True(FollowUpTracker.CardShown(hospital, 11));
            Assert.False(FollowUpTracker.CardShown(hospital, 12));   // three months after the reading (9 + 3)

            Assert.Equal(0, tracker.Expire(11));
            Assert.Equal(1, tracker.Expire(12));   // the hospital card is over; the school one is still counted
            Assert.NotNull(tracker.Find(FollowUpKind.Service, "School:3:4"));

            Assert.True(tracker.Dismiss(FollowUpKind.Service, "School:3:4"));
            Assert.False(FollowUpTracker.CardShown(tracker.Find(FollowUpKind.Service, "School:3:4"), 10));
            Assert.Equal(1, tracker.Expire(10));
            Assert.Empty(tracker.Items);
        }

        // A demolished building closes with no card (§3.2 rule 7). A follow-up with no reading six months after its start closes too (decision 1).
        [Fact]
        public void ADemolishedBuildingClosesAndAWaitingOneEndsAfterSixMonths()
        {
            var tracker = new FollowUpTracker();
            tracker.Open(FollowUpKind.Service, "Hospital:1:2", 5, 40.0, 0.0);
            Assert.True(tracker.Close(FollowUpKind.Service, "Hospital:1:2"));
            Assert.Empty(tracker.Items);

            tracker.Open(FollowUpKind.Service, "School:3:4", 5, 40.0, 0.0);
            Assert.Equal(0, tracker.Expire(10));
            Assert.Equal(1, tracker.Expire(11));
            Assert.Empty(tracker.Items);
        }

        // Decision 1, tax: first reading at two full months, card for three months; the second reading at six months brings the card back with its figure.
        [Fact]
        public void ATaxHasTwoReadingsAndTheSecondBringsTheCardBack()
        {
            var tracker = new FollowUpTracker();
            tracker.Open(FollowUpKind.Tax, "Residential", 10, 1000.0, 20.0);
            Assert.Equal(ReadingStep.None, tracker.DueReading(FollowUpKind.Tax, "Residential", 11));
            Assert.Equal(ReadingStep.None, tracker.DueReading(FollowUpKind.Tax, "Residential", 12));   // one full month (11)
            Assert.Equal(ReadingStep.First, tracker.DueReading(FollowUpKind.Tax, "Residential", 13));  // two full months (11, 12)

            tracker.Measure(FollowUpKind.Tax, "Residential", 1100.0, final: false, month: 13);
            Assert.True(FollowUpTracker.CardShown(tracker.Find(FollowUpKind.Tax, "Residential"), 14));
            Assert.Equal(ReadingStep.None, tracker.DueReading(FollowUpKind.Tax, "Residential", 15));

            tracker.Dismiss(FollowUpKind.Tax, "Residential");
            Assert.False(FollowUpTracker.CardShown(tracker.Find(FollowUpKind.Tax, "Residential"), 13));
            Assert.Equal(0, tracker.Expire(15));   // still waiting for the 6-month reading
            Assert.Equal(ReadingStep.Final, tracker.DueReading(FollowUpKind.Tax, "Residential", 16));

            tracker.Measure(FollowUpKind.Tax, "Residential", 1150.0, final: true, month: 16);
            FollowUp f = tracker.Find(FollowUpKind.Tax, "Residential");
            Assert.True(FollowUpTracker.CardShown(f, 18));   // back, for its own three months
            Assert.Equal(FollowUpState.Final, f.State);
            Assert.Equal(1150.0, f.After);
            Assert.Equal(1, tracker.Expire(19));   // three months after the 6-month reading the follow-up ends
            Assert.Empty(tracker.Items);
        }

        [Fact]
        public void ATaxWithNoSixMonthReadingEndsAtNineMonths()
        {
            var tracker = new FollowUpTracker();
            tracker.Open(FollowUpKind.Tax, "Residential", 10, 1000.0, 20.0);
            tracker.Measure(FollowUpKind.Tax, "Residential", 1100.0, final: false, month: 12);
            Assert.Equal(0, tracker.Expire(18));
            Assert.Equal(1, tracker.Expire(19));
        }

        // §3.3: a version 4 file has no follow-up list: the result is empty. A version 5 list is restored, invalid entries are dropped.
        [Fact]
        public void AVersionFourFileGivesAnEmptyList()
        {
            var tracker = new FollowUpTracker();
            tracker.Restore(4, new[] { Made(FollowUpKind.Service, 40.0, 0.0, 50.0) });

            Assert.Empty(tracker.Items);
        }

        [Fact]
        public void AVersionFiveListIsRestoredWithoutDamagedEntries()
        {
            var tracker = new FollowUpTracker();
            var list = new List<FollowUp>
            {
                Made(FollowUpKind.Tax, 1000.0, 20.0, -50.0),   // a negative balance is allowed
                new FollowUp(FollowUpKind.Service, "bad", 1, double.NaN, 0.0, 1.0, FollowUpState.Measured),
                Made(FollowUpKind.Service, 40.0, 0.0, 50.0),
                Made(FollowUpKind.Service, 41.0, 0.0, 51.0),   // same kind and key as the one above: dropped
            };
            tracker.Restore(5, list);

            Assert.Equal(2, tracker.Items.Count);
            Assert.Equal(-50.0, tracker.Find(FollowUpKind.Tax, "key").After);
        }

        [Fact]
        public void TheSavedValuesAreChecked()
        {
            Assert.True(HistoryValidation.IsValidFollowUp(0, "Hospital:1:2", 3, 40.0, 0.0, 50.0, 1, 7));
            Assert.True(HistoryValidation.IsValidFollowUp(2, "Residential", 3, -500.0, 20.0, -900.0, 2, 0));   // negative balance
            Assert.False(HistoryValidation.IsValidFollowUp(9, "Hospital:1:2", 3, 40.0, 0.0, 50.0, 1, 7));      // unknown kind
            Assert.False(HistoryValidation.IsValidFollowUp(0, "Hospital:1:2", 3, 40.0, 0.0, 50.0, 7, 7));      // unknown state
            Assert.False(HistoryValidation.IsValidFollowUp(0, "", 3, 40.0, 0.0, 50.0, 1, 7));
            Assert.False(HistoryValidation.IsValidFollowUp(0, "Hospital:1:2", -1, 40.0, 0.0, 50.0, 1, 7));
            Assert.False(HistoryValidation.IsValidFollowUp(0, "Hospital:1:2", 3, double.NaN, 0.0, 50.0, 1, 7));
            Assert.False(HistoryValidation.IsValidFollowUp(0, "Hospital:1:2", 3, 40.0, 0.0, double.PositiveInfinity, 1, 7));
            Assert.False(HistoryValidation.IsValidFollowUp(0, "Hospital:1:2", 3, 40.0, 0.0, 50.0, 1, -1));   // negative reading month
        }

        // A line key keeps its stops and its length (within 30 %) so a reused route index is not the same line (§3.3).
        [Fact]
        public void ALineKeyTellsTheSameLine()
        {
            string key = FollowUpKeys.Line(3, 12, 2000.0);

            Assert.True(FollowUpKeys.LineMatches(key, 3, 12, 2300.0));
            Assert.False(FollowUpKeys.LineMatches(key, 3, 12, 2700.0));
            Assert.False(FollowUpKeys.LineMatches(key, 3, 13, 2000.0));
            Assert.False(FollowUpKeys.LineMatches(key, 4, 12, 2000.0));
            Assert.False(FollowUpKeys.LineMatches("not a line", 3, 12, 2000.0));
        }

        // §3.6 test 8: no result text says "because" or "porque"; the texts keep to 17 words a sentence and 158 characters a line.
        [Fact]
        public void ResultTextsNeverGiveACauseAndStayShort()
        {
            foreach (string file in new[] { "English.json", "Spanish.json" })
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in ResultKeys.Keys)
                {
                    string text = texts[key];
                    Assert.DoesNotContain("because", text.ToLowerInvariant());
                    Assert.DoesNotContain("porque", text.ToLowerInvariant());
                    foreach (string line in text.Split('\n'))
                    {
                        Assert.True(line.Length <= 158, file + " " + key + ": line too long");
                        foreach (string sentence in line.Split(new[] { ". " }, System.StringSplitOptions.RemoveEmptyEntries))
                        {
                            Assert.True(sentence.Split(' ').Length <= 17, file + " " + key + ": more than 17 words: " + sentence);
                        }
                    }
                    if (key.Contains(".title."))
                    {
                        Assert.True(text.Length <= 60, file + " " + key + ": title too long");
                    }
                }
            }
        }

        [Fact]
        public void EveryResultKeyIsInEveryLanguage()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in ResultKeys.Keys)
                {
                    Assert.True(texts.ContainsKey(key) && texts[key].Trim().Length > 0, file + " lacks " + key);
                }
            }
        }

        [Fact]
        public void ResultKeysUseTheResultPrefix()
        {
            Assert.All(ResultKeys.Keys, k => Assert.StartsWith("cityadvisor.result.", k));
            Assert.Equal(FollowUpTracker.FirstVersionWithFollowUps, 5);
        }
    }
}
