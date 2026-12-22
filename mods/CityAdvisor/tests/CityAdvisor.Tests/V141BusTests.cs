using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.4.1: bus advice fixes from the bus playtest (B2 to B5; B1 is in V132PlaytestFixTests).</summary>
    public class V141BusTests
    {
        private static TransitLine Line(int id, int number, float length, float[] stopX, int users = 100, int assigned = 4, int optimal = 4)
        {
            List<MapPoint> points = new();
            for (float x = 0f; x <= length; x += 50f) points.Add(new MapPoint(x, 0f, 0f));
            if (points[points.Count - 1].X < length) points.Add(new MapPoint(length, 0f, 0f));
            return new TransitLine
            {
                Id = id, Number = number, Points = points,
                Stops = stopX.Select(x => new MapPoint(x, 0f, 0f)).ToList(),
                Stats = new TransitLineStats { LineId = id, Users = users, Assigned = assigned, Optimal = optimal, Stops = stopX.Length, LengthMeters = length, Speed = 1f },
            };
        }

        private static TransitAdviceResult Settled(TransitAdviceInput input)
        {
            TransitAdviceResult r = TransitAdvisor.Evaluate(input);
            return TransitAdvisor.Evaluate(input with { State = r.State });
        }

        // ---------- B2: a new line waits months for riders ----------

        [Fact]
        public void ANewEmptyLineGetsNoCardBeforeSixMonths()
        {
            TransitLine empty = Line(1, 1, 1000f, new[] { 0f, 1000f }, users: 0);
            IReadOnlyList<Advice> first = TransitRules.Evaluate(new[] { empty }, null, out Dictionary<int, int> counts, month: 40);
            Assert.Empty(first);
            Assert.Equal(40, counts[1]);

            IReadOnlyList<Advice> later = TransitRules.Evaluate(new[] { empty }, counts, out counts, month: 45);
            Assert.Empty(later);
            Assert.Equal(40, counts[1]);   // the first month stays
        }

        [Fact]
        public void AnEmptyLineGetsTheCardAfterSixMonthsWithTheMonths()
        {
            TransitLine empty = Line(1, 1, 1000f, new[] { 0f, 1000f }, users: 0);
            _ = TransitRules.Evaluate(new[] { empty }, null, out Dictionary<int, int> counts, month: 40);
            Advice card = TransitRules.Evaluate(new[] { empty }, counts, out _, month: 47).Single();
            Assert.Equal(TransitRules.NoRidersTitle, card.TitleKey);
            Assert.Equal(Severity.Info, card.Severity);
            Assert.Equal(7, card.Args[2]);
        }

        [Fact]
        public void RidersStartTheMonthsAgain()
        {
            _ = TransitRules.Evaluate(new[] { Line(1, 1, 1000f, new[] { 0f, 1000f }, users: 0) }, null, out Dictionary<int, int> counts, month: 40);
            _ = TransitRules.Evaluate(new[] { Line(1, 1, 1000f, new[] { 0f, 1000f }, users: 3) }, counts, out counts, month: 44);
            Assert.False(counts.ContainsKey(1));
            Assert.Empty(TransitRules.Evaluate(new[] { Line(1, 1, 1000f, new[] { 0f, 1000f }, users: 0) }, counts, out _, month: 50));
        }

        // ---------- B3: a gap counts only people with no stop ----------

        [Fact]
        public void AGapCountsOnlyPeopleWithNoStopOfAnyLine()
        {
            TransitLine line = Line(1, 1, 3000f, new[] { 0f, 3000f });
            List<LotPoint> lots = new() { new LotPoint(1500f, 0f, 500, 0) };
            TransitAdviceInput alone = new() { Lines = new[] { line }, Lots = lots, CongestionPasses = 100 };
            Advice card = Settled(alone).Cards.First(c => c.Id.EndsWith("|far"));
            Assert.Equal(500, card.Args[3]);

            TransitLine other = Line(2, 2, 3000f, new[] { 1400f, 1600f });   // line 2 serves the lot
            TransitAdviceInput both = alone with { Lines = new[] { line, other } };
            Assert.DoesNotContain(Settled(both).Cards, c => c.Id.EndsWith("|far"));
        }

        // ---------- B4: one bus shortage, one card ----------

        private static Advice Short(int line) => new() { Id = "transit|Bus|" + line + "|short", TitleKey = TransitRules.ShortTitle };

        [Fact]
        public void TheDepotsCardHidesTheOnlyShortLine()
        {
            IReadOnlyList<Advice> cards = new[] { Short(1), new Advice { Id = "transit|Bus|1|noRiders" } };
            Assert.Single(TransitRules.WithoutRepeatedShortage(cards, depotsCard: true));
            Assert.Equal(2, TransitRules.WithoutRepeatedShortage(cards, depotsCard: false).Count);
        }

        [Fact]
        public void TwoShortLinesKeepTheirCardsBecauseTheyNameTheLines()
        {
            IReadOnlyList<Advice> cards = new[] { Short(1), Short(2) };
            Assert.Equal(2, TransitRules.WithoutRepeatedShortage(cards, depotsCard: true).Count);
        }

        // ---------- B5: no depot, no bus ----------

        [Fact]
        public void WithoutADepotTheCoverageCardSaysBuildOneFirst()
        {
            Advice coverage = new() { Id = TransitAdvisor.CoverageCardId };
            Advice other = new() { Id = "transit|Bus|jam" };
            IReadOnlyList<Advice> cards = TransitAdvisor.WithDepotFirst(new[] { coverage, other }, hasDepot: false);
            Assert.Equal(BusAdviceKeys.DepotFirst, cards[0].FixFirst[0].Key);
            Assert.Null(cards[1].FixFirst);
            Assert.Null(TransitAdvisor.WithDepotFirst(new[] { coverage }, hasDepot: true)[0].FixFirst);
        }
    }
}
