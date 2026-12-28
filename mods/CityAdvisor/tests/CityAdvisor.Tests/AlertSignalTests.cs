using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.4.0: the official alert signal (citystate.advisor.alerts.v1). The counts, what counts as a new alert, and the slot.</summary>
    public class AlertSignalTests
    {
        private static Advice Card(string id, Severity severity)
        {
            return new Advice { Id = id, Severity = severity };
        }

        private static IReadOnlyList<Advice> Cards(params Advice[] cards)
        {
            return cards;
        }

        private static int Raised(AlertSignal signal)
        {
            return (int)signal.Read()["raised"];
        }

        private static int Total(AlertSignal signal)
        {
            return (int)signal.Read()["total"];
        }

        [Fact]
        public void BeforeTheFirstScan_NotReady_AllZero()
        {
            var signal = new AlertSignal();
            IDictionary<string, object> r = signal.Read();
            Assert.False((bool)r["ready"]);
            Assert.Equal(0, (int)r["total"]);
            Assert.Equal(0, (int)r["city"]);
            Assert.Equal(0, (int)r["services"]);
            Assert.Equal(0, (int)r["critical"]);
            Assert.Equal(0, (int)r["raised"]);
        }

        [Fact]
        public void FirstScan_IsTheBase_RaisesNothing()
        {
            var signal = new AlertSignal();
            signal.Update(Cards(Card("demand|abandon", Severity.Warning), Card("services|Police|shortage", Severity.Critical),
                Card("services|Fire|shortage", Severity.Warning)), 0f);
            Assert.Equal(3, Total(signal));
            Assert.Equal(0, Raised(signal));
            Assert.True((bool)signal.Read()["ready"]);
        }

        [Fact]
        public void NewProblem_RaisesOnce_SameScanAgain_DoesNotRaise()
        {
            var signal = new AlertSignal();
            signal.Update(Cards(Card("demand|abandon", Severity.Warning)), 0f);
            signal.Update(Cards(Card("demand|abandon", Severity.Warning), Card("services|Police|shortage", Severity.Warning)), 1f);
            Assert.Equal(1, Raised(signal));
            signal.Update(Cards(Card("demand|abandon", Severity.Warning), Card("services|Police|shortage", Severity.Warning)), 2f);
            Assert.Equal(1, Raised(signal));
        }

        [Fact]
        public void OneEndsAndAnotherStarts_SameTotal_RaisesOnce()
        {
            var signal = new AlertSignal();
            signal.Update(Cards(Card("demand|abandon", Severity.Warning)), 0f);
            signal.Update(Cards(Card("services|Police|shortage", Severity.Warning)), 1f);
            Assert.Equal(1, Total(signal));
            Assert.Equal(1, Raised(signal));
        }

        [Fact]
        public void WatchToWarning_Raises_WarningToCritical_DoesNotRaise_ButCountsCritical()
        {
            var signal = new AlertSignal();
            signal.Update(Cards(Card("services|Police|shortage", Severity.Watch)), 0f);
            Assert.Equal(0, Total(signal));
            signal.Update(Cards(Card("services|Police|shortage", Severity.Warning)), 1f);
            Assert.Equal(1, Raised(signal));
            signal.Update(Cards(Card("services|Police|shortage", Severity.Critical)), 2f);
            Assert.Equal(1, Raised(signal));
            Assert.Equal(1, (int)signal.Read()["critical"]);
        }

        [Theory]
        [InlineData(119f, 0)]
        [InlineData(120f, 1)]
        public void ProblemThatReturns_RaisesOnlyAfterReturnSeconds(float gap, int expectedRaised)
        {
            var signal = new AlertSignal();
            signal.Update(Cards(Card("demand|abandon", Severity.Warning)), 0f);
            signal.Update(Cards(), 10f);
            signal.Update(Cards(Card("demand|abandon", Severity.Warning)), 10f + gap);
            Assert.Equal(expectedRaised, Raised(signal));
        }

        [Fact]
        public void OkInfoAndWatch_DoNotCount()
        {
            var signal = new AlertSignal();
            signal.Update(Cards(), 0f);
            signal.Update(Cards(Card("a|ok", Severity.Ok), Card("a|info", Severity.Info), Card("a|watch", Severity.Watch)), 1f);
            Assert.Equal(0, Total(signal));
            Assert.Equal(0, Raised(signal));
        }

        [Fact]
        public void CityPlusServices_EqualsTotal_AndSplitMatchesProblemCounts()
        {
            var list = Cards(Card("demand|abandon", Severity.Warning), Card("demand|max", Severity.Critical),
                Card("services|Police|shortage", Severity.Warning), Card("services|Fire|shortage", Severity.Watch));
            var signal = new AlertSignal();
            signal.Update(list, 0f);
            IDictionary<string, object> r = signal.Read();
            ProblemCounts.Totals t = ProblemCounts.Split(list);
            Assert.Equal(t.City, (int)r["city"]);
            Assert.Equal(t.Services, (int)r["services"]);
            Assert.Equal((int)r["city"] + (int)r["services"], (int)r["total"]);
            Assert.Equal(3, (int)r["total"]);
        }

        [Fact]
        public void Clear_NotReady_TotalsZero_RaisedStays_NextCityFirstScanRaisesNothing()
        {
            var signal = new AlertSignal();
            signal.Update(Cards(Card("demand|abandon", Severity.Warning)), 0f);
            signal.Update(Cards(Card("demand|abandon", Severity.Warning), Card("services|Police|shortage", Severity.Warning)), 1f);
            Assert.Equal(1, Raised(signal));
            signal.Clear();
            IDictionary<string, object> r = signal.Read();
            Assert.False((bool)r["ready"]);
            Assert.Equal(0, (int)r["total"]);
            Assert.Equal(1, (int)r["raised"]);
            signal.Update(Cards(Card("services|Police|shortage", Severity.Warning)), 2f);
            Assert.Equal(1, Raised(signal));
        }

        [Fact]
        public void Recount_ChangesTotals_NotRaised_AndDoesNothingWithoutCity()
        {
            var signal = new AlertSignal();
            signal.Recount(Cards(Card("demand|abandon", Severity.Warning)));
            Assert.False((bool)signal.Read()["ready"]);
            Assert.Equal(0, Total(signal));

            signal.Update(Cards(Card("demand|abandon", Severity.Warning), Card("services|Police|shortage", Severity.Warning)), 0f);
            signal.Recount(Cards(Card("demand|abandon", Severity.Warning)));
            Assert.Equal(1, Total(signal));
            Assert.Equal(0, Raised(signal));
        }

        [Fact]
        public void HundredProblems_TotalIsHundred()
        {
            var list = Enumerable.Range(0, 100).Select(i => Card("services|Police|shortage" + i, Severity.Warning)).ToArray();
            var signal = new AlertSignal();
            signal.Update(list, 0f);
            Assert.Equal(100, Total(signal));
        }

        [Fact]
        public void Publish_PutsAReaderInTheSlot_EachReadIsANewDictionary()
        {
            var signal = new AlertSignal();
            AppDomain.CurrentDomain.SetData(AlertSignal.Slot, null);
            try
            {
                signal.Publish();
                var reader = AppDomain.CurrentDomain.GetData(AlertSignal.Slot) as Func<IDictionary<string, object>>;
                Assert.NotNull(reader);
                IDictionary<string, object> first = reader();
                IDictionary<string, object> second = reader();
                Assert.NotSame(first, second);
                Assert.False((bool)first["ready"]);
            }
            finally
            {
                AppDomain.CurrentDomain.SetData(AlertSignal.Slot, null);
            }
        }
    }
}
