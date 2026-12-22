using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 parte 4A: the texts and the action of the list (design 4.2, 4.4, 4.9.4, 4.9.5).</summary>
    public class LotCheckTextTests
    {
        private static TextFormatter English() => new(new TestData.DictionarySource(LocFiles.Load("English.json")));

        private static ClassFacts Class(string estate, bool demand = true, bool land = true, int fit = 100, int side = 0,
            bool tooLarge = false) => new ClassFacts
        {
            Estate = estate,
            Demand = demand ? 50 : -10,
            Required = 10,
            DemandOk = demand,
            TooLarge = tooLarge,
            LandNow = land ? 60 : 20,
            LandNeeded = 40,
            LandOk = land,
            FitPer100 = fit,
            FitSide = side,
        };

        /// <summary>A middle-income home that can move up to UC (high income). Each option changes one fact.</summary>
        private static UpgradeFacts Upgrade(LotMissing missing = LotMissing.None, int months = 5, bool zoneTooLow = false,
            HalfLimit half = HalfLimit.None, bool halfKept = true, bool allowed = true) => new UpgradeFacts
        {
            HasHigherClass = true,
            NextEstate = "UC",
            Missing = missing,
            MonthsSinceWork = months,
            WealthNow = 50,
            WealthOk = true,
            WealthNeeded = 71,
            ZoneTooLow = zoneTooLow,
            Higher = allowed
                ? new[] { new ClassFacts { Estate = "UC", Demand = 40, Required = 10, DemandOk = true, LandNow = 60, LandNeeded = 40, LandOk = true,
                    FitPer100 = 100, WealthOk = true, WealthNeeded = 71, HalfKept = halfKept, HalfLimit = half } }
                : new ClassFacts[0],
        };

        private static LotListView Empty(LotMissing missing, bool business, params ClassFacts[] classes) =>
            LotCheckText.Build(LotCheck.ForEmptyLot(new EmptyLotFacts { Missing = missing, Classes = classes }), English(), business);

        [Fact]
        public void ARoadMissingGivesTheRoadFix()
        {
            LotListView view = Empty(LotMissing.Road, false, Class("LC"));
            Assert.Equal("Connect a street to the front of this lot.", view.Advice);
            Assert.Equal("Why nothing is built here", view.Title);
        }

        [Fact]
        public void AFloodGivesTheDryLandFix()
        {
            LotListView view = Empty(LotMissing.DryLand, false, Class("LC"));
            Assert.StartsWith("Water covers this lot.", view.Advice);
        }

        [Fact]
        public void AMissingPowerNamesThePowerOnly()
        {
            LotListView view = Empty(LotMissing.Power, false, Class("LC"));
            Assert.Equal("Add Energy first. Until then, nothing is built in the whole city.", view.Advice);
        }

        [Fact]
        public void AMissingPowerAndWaterNamesBoth()
        {
            LotListView view = Empty(LotMissing.Power | LotMissing.Water, false, Class("LC"));
            Assert.Equal("Add Energy, Water first. Until then, nothing is built in the whole city.", view.Advice);
        }

        [Fact]
        public void AnEmptyLotWithNoClassAllowedAsksForOne()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForEmptyLot(new EmptyLotFacts { Missing = LotMissing.None }), English());
            Assert.Equal("Allow at least one class in this zone.", view.Advice);
            Assert.Equal("At least one class allowed in this zone", view.Lines[2].Text);
        }

        [Fact]
        public void ADemandThatFailsSaysToWaitForIt()
        {
            LotListView view = Empty(LotMissing.None, false, Class("LC", demand: false));
            Assert.Equal("Do not zone more low income now. Wait until its demand goes up.", view.Advice);
            Assert.Equal("Demand of low income: -10 now, 10 needed", view.Lines[2].Text);
        }

        [Fact]
        public void ATooLargeLotAsksForASmallerOne()
        {
            LotListView view = Empty(LotMissing.None, false, Class("LC", demand: false, tooLarge: true));
            Assert.Equal("This lot is too big for the demand. Make it smaller, or lower its minimum floors.", view.Advice);
        }

        [Fact]
        public void ALandBelowTheMinimumAsksForValueOrALowerClass()
        {
            LotListView view = Empty(LotMissing.None, false, Class("LC", land: false));
            Assert.Equal("Raise the land value with parks and services nearby, or allow a lower class.", view.Advice);
        }

        [Fact]
        public void ZeroOfHundredTooCheapAsksForLandOrLowerClass()
        {
            LotListView view = Empty(LotMissing.None, false, Class("LC", fit: 0, side: -1));
            Assert.Equal("The land here is too cheap for low income. Raise its value, or allow a lower class.", view.Advice);
        }

        [Fact]
        public void ZeroOfHundredTooDearAsksForAHigherClass()
        {
            LotListView view = Empty(LotMissing.None, false, Class("LC", fit: 0, side: 1));
            Assert.Equal("The land here is too expensive for low income. Allow a higher class, or raise the maximum floors.", view.Advice);
        }

        [Fact]
        public void AllMetGivesTheReadyText()
        {
            LotListView view = Empty(LotMissing.None, false, Class("LC"));
            Assert.Equal("Everything is ready. The game builds a few lots each time: wait.", view.Advice);
            Assert.All(view.Lines, line => Assert.True(line.Met));
            Assert.All(view.Lines, line => Assert.False(line.Gray));
        }

        [Fact]
        public void LinesAfterTheFirstFailingAreGrayAndOnlyTheFirstHasAdvice()
        {
            LotListView view = Empty(LotMissing.Road, false, Class("LC", demand: false));
            Assert.False(view.Lines[0].Met);
            Assert.False(view.Lines[0].Gray);
            Assert.True(view.Lines.Skip(1).All(line => line.Gray));
            Assert.Equal(1, view.Lines.Count(line => !line.Met && !line.Gray));
        }

        [Fact]
        public void BusinessEmptyLotsGetTheNote()
        {
            LotListView view = Empty(LotMissing.None, true, Class("BR"));
            Assert.Equal("For shops, offices and industry, this list covers empty lots only.", view.Note);
        }

        [Fact]
        public void HomesGetNoNote()
        {
            LotListView view = Empty(LotMissing.None, false, Class("LC"));
            Assert.Null(view.Note);
        }

        [Fact]
        public void AnUpgradeWithTheWaitToGoWaits()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForUpgrade(Upgrade(months: 1)), English());
            Assert.Equal("Nothing to do: wait.", view.Advice);
            Assert.Equal("Why this building does not move up", view.Title);
            Assert.Equal("3 months since the last work: 2 left", view.Lines[2].Text);
        }

        [Fact]
        public void AnUpgradeWithTheWaitMetShowsTheMetLine()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForUpgrade(Upgrade(months: 5)), English());
            Assert.Equal("3 months since the last work", view.Lines[2].Text);
        }

        [Fact]
        public void AnUpgradeHalfByDemandAsksForDemandWait()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForUpgrade(Upgrade(halfKept: false, half: HalfLimit.Demand)), English());
            Assert.Equal("Wait until the demand of high income goes up.", view.Advice);
        }

        [Fact]
        public void AnUpgradeHalfByZoneAsksForFloors()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForUpgrade(Upgrade(halfKept: false, half: HalfLimit.Zone)), English());
            Assert.Equal("Raise the maximum floors of the zone.", view.Advice);
        }

        [Fact]
        public void AnUpgradeHalfByLandAsksForTheLandOfHomes()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForUpgrade(Upgrade(halfKept: false, half: HalfLimit.Land)), English());
            Assert.Equal("Raise the land value with parks and services nearby.", view.Advice);
        }

        [Fact]
        public void AZoneTooLowShowsTheZoneLineNotMetAndTheFloorsFix()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForUpgrade(Upgrade(zoneTooLow: true)), English());
            LotListLine line = view.Lines.First(l => l.Text == "The zone allows fewer floors than this building has");
            Assert.False(line.Met);
            Assert.Equal("Raise the maximum floors of the zone.", view.Advice);
        }

        [Fact]
        public void AHomeWithNoHigherClassHasNoList()
        {
            LotCheckResult result = LotCheck.ForUpgrade(new UpgradeFacts { HasHigherClass = false });
            Assert.Null(LotCheckText.Build(result, English()));
        }

        [Fact]
        public void AnUpgradeWithoutAllowedClassAsksForIt()
        {
            LotListView view = LotCheckText.Build(LotCheck.ForUpgrade(Upgrade(allowed: false)), English());
            Assert.Equal("Allow high income in this zone.", view.Advice);
        }

        [Fact]
        public void EveryKeyOfTheListExistsInEveryLanguage()
        {
            string[] keys =
            {
                LotCheckKeys.TitleEmpty, LotCheckKeys.TitleUp, LotCheckKeys.Access, LotCheckKeys.Utilities, LotCheckKeys.Demand,
                LotCheckKeys.LandMin, LotCheckKeys.LandFit, LotCheckKeys.Wait, LotCheckKeys.WaitOk, LotCheckKeys.Wealth,
                LotCheckKeys.Allowed, LotCheckKeys.AllowedAny, LotCheckKeys.Half, LotCheckKeys.LandZone, LotCheckKeys.NoteBusiness,
                LotCheckKeys.Ok, LotCheckKeys.FixUtilities, LotCheckKeys.FixDemand, LotCheckKeys.FixDemandWait, LotCheckKeys.FixSmaller,
                LotCheckKeys.FixAllow, LotCheckKeys.FixAllowAny, LotCheckKeys.FixWait, LotCheckKeys.FixFloors, LotCheckKeys.FixRoad,
                LotCheckKeys.FixFlood, LotCheckKeys.FixLand, LotCheckKeys.FixLandHome, LotCheckKeys.FixLandCheap, LotCheckKeys.FixLandDear,
                LotCheckKeys.Energy, LotCheckKeys.Water, LotCheckKeys.Contract, LotCheckKeys.ZoneShow, LotCheckKeys.ZoneEmptyFirst,
                LotCheckKeys.ZoneAreas, LotCheckKeys.ZoneEmptyCause, LotCheckKeys.CauseAccess, LotCheckKeys.CauseUtilities,
                LotCheckKeys.CauseDemand, LotCheckKeys.CauseLand, LotCheckKeys.CauseTurn,
                WealthKeys.HomeNameLow, WealthKeys.HomeNameMiddle, WealthKeys.HomeNameHigh,
            };
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in keys)
                {
                    Assert.True(texts.ContainsKey(key), $"{file} lacks {key}");
                }
            }
        }

        [Fact]
        public void NewTextsKeepTheLineLimit()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (KeyValuePair<string, string> pair in texts.Where(p => p.Key.StartsWith("cityadvisor.lotCheck.") || p.Key.StartsWith("cityadvisor.zone.")))
                {
                    Assert.True(pair.Value.Length <= 158, $"{file} {pair.Key} is longer than 158 characters");
                }
            }
        }

        [Fact]
        public void ClassNamesAreTheGameNamesOrTheCode()
        {
            TextFormatter f = English();
            Assert.Equal("low income", LotCheckText.ClassName("LC", f));
            Assert.Equal("XX", LotCheckText.ClassName("XX", f));
        }
    }
}
