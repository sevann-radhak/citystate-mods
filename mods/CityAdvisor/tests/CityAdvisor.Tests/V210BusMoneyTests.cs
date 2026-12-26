using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Results;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.1.0: the money of each bus line (tickets, cost, balance) and the free-ticket follow-up.</summary>
    public class V210BusMoneyTests
    {
        private static TransitLineStats Stats(int users, float tickets, float cost, bool free = false, float price = 1f) => new()
        {
            Users = users,
            Tickets = tickets,
            TotalCost = cost,
            FreeTickets = free,
            TicketPrice = price,
        };

        [Fact]
        public void TheBalanceIsTicketsMinusCost()
        {
            TransitLineStats s = Stats(500, 500f, 640f);
            Assert.Equal(-140f, s.Balance, 3);
            Assert.Equal(500f, s.TicketsIfPaid, 3);
            Assert.Equal(140, s.RidersMissing);
        }

        [Fact]
        public void AFreeLineHasNoTicketsAndAllCostIsLoss()
        {
            TransitLineStats s = Stats(500, 0f, 640f, free: true);
            Assert.Equal(-640f, s.Balance, 3);
            Assert.Equal(500f, s.TicketsIfPaid, 3);
        }

        [Fact]
        public void NoRidersMeansNoMissingRidersBeyondTheCost()
        {
            TransitLineStats s = Stats(0, 0f, 640f);
            Assert.Equal(0f, s.TicketsIfPaid, 3);
            Assert.Equal(640, s.RidersMissing);
        }

        [Fact]
        public void ZeroTicketPriceGivesNoMissingRiders()
        {
            TransitLineStats s = Stats(500, 0f, 640f, price: 0f);
            Assert.Equal(0, s.RidersMissing);
            Assert.Equal(0f, s.TicketsIfPaid, 3);
        }

        [Fact]
        public void CoveredLineHasNoMissingRiders()
        {
            TransitLineStats s = Stats(700, 700f, 640f);
            Assert.Equal(60f, s.Balance, 3);
            Assert.Equal(0, s.RidersMissing);
        }

        private static LineSample Sample(int id, bool free, int riders, double balance) =>
            new(id, 7, 6, 1000.0, 0.0, 80.0, false) { Free = free, Riders = riders, Balance = balance, TicketsIfPaid = riders };

        [Fact]
        public void AFreeFollowUpOpensWhenALineTurnsFreeWithThePreviousScan()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, false, 200, -300) });
            Assert.Empty(tracker.Follow.Items);

            tracker.TickTickets(11, new[] { Sample(1, true, 200, -640) });
            FollowUp f = Assert.Single(tracker.Follow.Items);
            Assert.Equal(FollowUpKind.FreeTickets, f.Kind);
            Assert.Equal(200, f.Before, 3);
            Assert.Equal(-300, f.BeforeAux, 3);
            Assert.Equal(FollowUpState.Waiting, f.State);
        }

        [Fact]
        public void NoFollowUpOnTheFirstScanOfALoadedLine()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, true, 200, -640) });
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void NoFollowUpWhenTheRidersOfThePreviousScanAreUnknown()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, false, -1, -300) });
            tracker.TickTickets(11, new[] { Sample(1, true, 200, -640) });
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void TurningPaidAgainClosesTheFollowUpWithoutACard()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, false, 200, -300) });
            tracker.TickTickets(11, new[] { Sample(1, true, 200, -640) });
            tracker.TickTickets(12, new[] { Sample(1, false, 200, -300) });
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void ReadingsComeAtThreeAndTwelveMonths()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, false, 200, -300) });
            tracker.TickTickets(11, new[] { Sample(1, true, 200, -640) });

            tracker.TickTickets(14, new[] { Sample(1, true, 260, -640) });
            Assert.Equal(FollowUpState.Measured, tracker.Follow.Items.Single().State);
            Assert.Equal(260, tracker.Follow.Items.Single().After, 3);

            tracker.TickTickets(23, new[] { Sample(1, true, 120, -640) });
            FollowUp f = tracker.Follow.Items.Single();
            Assert.Equal(FollowUpState.Final, f.State);
            Assert.Equal(120, f.After, 3);
        }

        [Fact]
        public void TheFreeFollowUpCardShowsTheRidersChange()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, false, 200, -300) });
            tracker.TickTickets(11, new[] { Sample(1, true, 200, -640) });
            tracker.TickTickets(14, new[] { Sample(1, true, 260, -640) });

            ResultCard card = Assert.Single(tracker.Cards(14, new ResultContext(_ => "line", _ => null, 0.0)));
            Assert.Equal(FollowUpKind.FreeTickets, card.Kind);
            Assert.Equal(ResultVerdict.Better, card.Verdict);
            Assert.Null(card.Next);
        }

        [Fact]
        public void TheMarginIsTenPercentAndAtLeastTenRiders()
        {
            var f = new FollowUp(FollowUpKind.FreeTickets, "k", 1, 50, -300, 55, FollowUpState.Measured);
            Assert.Equal(ResultVerdict.Same, ResultAdvisor.VerdictOf(f, new ResultInputs("n", 1, 0, 0, 0, null, 0, false)));

            var big = new FollowUp(FollowUpKind.FreeTickets, "k", 1, 300, -300, 330, FollowUpState.Measured);
            Assert.Equal(ResultVerdict.Better, ResultAdvisor.VerdictOf(big, new ResultInputs("n", 1, 0, 0, 0, null, 0, false)));
        }

        /// <summary>2.1.0: "Better" over a balance that fell confused the player: the title says what changed.</summary>
        [Theory]
        [InlineData(1150, 2047, -894, -2291, ResultKeys.TitleFreeMoreCost)]
        [InlineData(1150, 2047, -894, -894, ResultKeys.TitleFreeMore)]
        [InlineData(1150, 2047, -894, -500, ResultKeys.TitleFreeMore)]
        [InlineData(1150, 1160, -894, -2291, ResultKeys.TitleFreeSame)]
        [InlineData(1150, 900, -894, -2291, ResultKeys.TitleFreeFewer)]
        public void TheTitleOfAFreeLineSaysRiders(double before, double after, double balanceBefore, double balanceNow, string expected)
        {
            var f = new FollowUp(FollowUpKind.FreeTickets, "k", 1, before, balanceBefore, after, FollowUpState.Measured);
            ResultCard card = ResultAdvisor.Evaluate(f, new ResultInputs("Line 1", 1, 0, 0, 0, null, 0, false) { LineBalance = balanceNow });
            Assert.Equal(expected, card.Title.Key);
            Assert.Equal("Line 1", card.Title.Args[0]);
        }

        [Fact]
        public void TheNextStepOnlyWhenItDidNotImprove()
        {
            var worse = new FollowUp(FollowUpKind.FreeTickets, "k", 1, 300, -300, 200, FollowUpState.Measured);
            ResultCard card = ResultAdvisor.Evaluate(worse, new ResultInputs("n", 1, 0, 0, 0, null, 0, false) { LineBalance = -640, TicketsIfPaid = 480 });
            Assert.NotNull(card);
            Assert.Equal(ResultVerdict.Worse, card.Verdict);
            Assert.NotNull(card.Next);
            Assert.Equal(ResultKeys.NextFree, card.Next.Key);

            var better = new FollowUp(FollowUpKind.FreeTickets, "k", 1, 300, -300, 400, FollowUpState.Measured);
            Assert.Null(ResultAdvisor.Evaluate(better, new ResultInputs("n", 1, 0, 0, 0, null, 0, false)).Next);
        }

        /// <summary>2.1.0: the card had "from 1263 to 1477" and "-2081", without the thousands mark.</summary>
        [Fact]
        public void WholeNumbersOfACardHaveTheThousandsMark()
        {
            var formatter = new CityAdvisor.src.Core.Localization.TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            Assert.Contains("from 1,263 to 1,477", formatter.Get(ResultKeys.Free, 3L, 1263L, 1477L, "a", "b"));
        }

        /// <summary>Only the advice texts change a MoneyArg to money. A text of the panel gets host.Money, or the player reads "MoneyArg { Value = 42.3 }".</summary>
        [Fact]
        public void ThePanelNeverGivesAMoneyArgToAText()
        {
            string dir = System.AppContext.BaseDirectory;
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir, "src", "CityAdvisor", "src", "UI")))
            {
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            Assert.NotNull(dir);
            foreach (string file in System.IO.Directory.GetFiles(System.IO.Path.Combine(dir, "src", "CityAdvisor", "src", "UI"), "*.cs"))
            {
                Assert.DoesNotContain("new MoneyArg(", System.IO.File.ReadAllText(file));
            }
        }

        private static LineSample Unread(int id, bool free, int riders) => new(id, 7, 6, 0.0, 0.0, double.NaN, false) { Free = free, Riders = riders, Balance = -640 };

        private static ResultTracker Followed()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, false, 200, -300) });
            tracker.TickTickets(11, new[] { Sample(1, true, 200, -640) });
            return tracker;
        }

        [Fact]
        public void ARouteThatWasNotReadKeepsTheFollowUp()
        {
            ResultTracker tracker = Followed();
            tracker.TickTickets(12, new[] { Unread(1, true, 200) });
            Assert.Single(tracker.Follow.Items);
        }

        [Fact]
        public void ALineThatTurnsFreeWhileUnreadOpensInTheNextScan()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, false, 200, -300) });
            tracker.TickTickets(11, new[] { Unread(1, true, 200) });
            Assert.Empty(tracker.Follow.Items);
            tracker.TickTickets(11, new[] { Sample(1, true, 200, -640) });
            Assert.Equal(200, Assert.Single(tracker.Follow.Items).Before, 3);
        }

        [Fact]
        public void ALoadedFollowUpGetsItsLineBackAndIsMeasured()
        {
            var loaded = new ResultTracker();
            loaded.Follow.Restore(FollowUpTracker.FirstVersionWithFollowUps, Followed().Follow.Items.ToList());
            loaded.TickTickets(12, new[] { Unread(1, true, -1) });
            Assert.Single(loaded.Follow.Items);
            loaded.TickTickets(14, new[] { Sample(1, true, 260, -640) });
            Assert.Equal(260, loaded.Follow.Items.Single().After, 3);
            Assert.Equal(7, loaded.LineNumberOf(loaded.Follow.Items.Single()));
        }

        [Fact]
        public void ALineThatIsGoneOrHasOtherStopsClosesTheFollowUp()
        {
            ResultTracker gone = Followed();
            gone.TickTickets(12, new[] { Sample(2, false, 50, -100) });
            Assert.Empty(gone.Follow.Items);

            ResultTracker changed = Followed();
            changed.TickTickets(12, new[] { Sample(1, true, 200, -640) with { Stops = 9 } });
            Assert.Empty(changed.Follow.Items);
        }

        [Fact]
        public void NoFinalReadingRemovesTheFollowUpAfterFifteenMonths()
        {
            ResultTracker tracker = Followed();
            tracker.TickTickets(14, new[] { Sample(1, true, 260, -640) });
            tracker.Follow.Expire(25);
            Assert.Single(tracker.Follow.Items);
            tracker.Follow.Expire(26);
            Assert.Empty(tracker.Follow.Items);
        }

        [Fact]
        public void WithoutRidersThereIsNoNextStep()
        {
            var worse = new FollowUp(FollowUpKind.FreeTickets, "k", 1, 300, -300, 200, FollowUpState.Measured);
            Assert.Null(ResultAdvisor.Evaluate(worse, new ResultInputs("n", 1, 0, 0, 0, null, 0, false) { LineBalance = -640 }).Next);
        }

        [Fact]
        public void TheFollowUpSurvivesAFileRoundTrip()
        {
            var tracker = new ResultTracker();
            tracker.TickTickets(10, new[] { Sample(1, false, 200, -300) });
            tracker.TickTickets(11, new[] { Sample(1, true, 200, -640) });
            var saved = tracker.Follow.Items.ToList();

            var loaded = new ResultTracker();
            loaded.Follow.Restore(FollowUpTracker.FirstVersionWithFollowUps, saved);
            Assert.Single(loaded.Follow.Items);
            Assert.Equal(FollowUpKind.FreeTickets, loaded.Follow.Items[0].Kind);
        }
    }
}
