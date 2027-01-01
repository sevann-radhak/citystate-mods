using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.7.0 part H: the parking advice names the game's two buttons only where a parking can be drawn.</summary>
    public class V270ParkingTests
    {
        private static CitySnapshot Snapshot(int[] counts, IReadOnlyList<AlertSpot> spots, IReadOnlyList<AlertLot> lots)
        {
            var city = new CityState { Population = 50000, GameAlerts = counts, AlertSpots = spots, AlertLots = lots };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);
            return new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>());
        }

        private static int[] Counts(int parking)
        {
            int[] counts = new int[(int)GameAlert.Expenses + 1];
            counts[(int)GameAlert.Parking] = parking;
            return counts;
        }

        private static Advice Card(params (int Lot, bool CanDraw)[] lots)
        {
            var spots = lots.Select(l => new AlertSpot(GameAlert.Parking, l.Lot, 0f, 0f, 0f)).ToList();
            var alerts = lots.Select(l => new AlertLot { LotIndex = l.Lot, Parking = 3f, CarShare = 70f, CanDraw = l.CanDraw }).ToList();
            return Assert.Single(new AlertAdvisor().Evaluate(Snapshot(Counts(lots.Length), spots, alerts)).Where(a => a.Id == "alert|parking"));
        }

        [Fact]
        public void WhereAParkingCanBeDrawnTheAdviceNamesTheTwoButtons()
        {
            Advice card = Card((1, true), (2, true));
            Assert.Equal(AlertKeys.ParkingFixDraw, card.FixKey);
            Assert.Equal(6, card.Args.Count);
            Assert.Equal(new GameTextRef("lotedit"), card.Args[3]);
            Assert.Equal(new GameTextRef("draisle"), card.Args[4]);
            Assert.Equal(new GameTextRef("drspace"), card.Args[5]);
        }

        [Fact]
        public void WhereNoParkingCanBeDrawnTheAdviceKeepsItsOwnText()
        {
            Advice card = Card((1, false), (2, false));
            Assert.Equal(AlertKeys.ParkingFix, card.FixKey);
            Assert.Equal(6, card.Args.Count);   // the same six arguments; the text reads only the first three
        }

        [Fact]
        public void AMixOfLotsIsDrawableWhenAnyOfThemIs()
        {
            Assert.Equal(AlertKeys.ParkingFixDraw, Card((1, false), (2, true)).FixKey);
        }

        [Fact]
        public void ALotThatCouldNotBeReadIsNotDrawable()
        {
            Assert.False(new AlertLot { LotIndex = 1 }.CanDraw);   // the default: a failed read names no buttons
        }

        [Fact]
        public void NoSentenceSaysParkingOnTheSidewalk()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> loc = LocFiles.Load(file);
                // The sentence may say "not on the sidewalk"; it must never say that the parking is on the sidewalk.
                Assert.DoesNotContain("parking on the sidewalk", loc[AlertKeys.ParkingFix].ToLowerInvariant());
                Assert.DoesNotContain("aparcamiento en la acera", loc[AlertKeys.ParkingFix].ToLowerInvariant());
                Assert.DoesNotContain("Parken am Gehweg", loc[AlertKeys.ParkingFix]);
            }
        }

        [Fact]
        public void EveryLanguageHasTheDrawableText()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> loc = LocFiles.Load(file);
                Assert.Contains("{5}", loc[AlertKeys.ParkingFixDraw]);
            }
        }
    }
}
