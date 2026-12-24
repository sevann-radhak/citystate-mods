using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.7.1: a fire station is told apart from the police by the game's service type, with its own numbers and words.</summary>
    public class V171FireTests
    {
        private static readonly ServiceNumbers Numbers = new() { CapacityPerWorker = 30f, WorkersPerBlock = 10f, CostPerWorker = 2f, CostPerLot = 100f };

        private static BuildingSnapshot Station(int lot, ServiceKind kind, float users, float capacity, float cost = 0f, bool open = true)
        {
            return new BuildingSnapshot
            {
                LotIndex = lot, Category = Category.Security, Kind = kind,
                Service = kind == ServiceKind.Fire ? CoverageService.Fire : kind == ServiceKind.Police ? CoverageService.Police : (CoverageService?)null,
                TypeName = kind.ToString(), IsBuilt = true, IsOpen = open, Users = users, Capacity = capacity, ExpectedCapacity = capacity,
                Workers = 14f, Jobs = 14f, FundingPercent = 100f, Floors = 1, MaxFloors = 1, MonthlyCost = cost,
            };
        }

        private static CityReport Report(params BuildingSnapshot[] buildings) => new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, new CityState());

        private static List<Advice> Cards(params BuildingSnapshot[] buildings)
        {
            var state = new CityState { Population = 100000, HasFireBuildings = buildings.Any(ServiceKinds.IsFire) };
            var numbers = Enum.GetValues(typeof(CoverageService)).Cast<CoverageService>().ToDictionary(s => s, _ => Numbers);
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, state);
            return new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, numbers)).ToList();
        }

        private static ProblemTexts Texts(string file = "English.json", string language = "English")
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)));
            formatter.SetLanguage(language);
            return new ProblemTexts(formatter);
        }

        [Fact]
        public void OnlyTheServiceTypeMakesAFireStation()
        {
            Assert.True(ServiceKinds.IsFire(Station(1, ServiceKind.Fire, 1f, 1f)));
            Assert.False(ServiceKinds.IsFire(Station(1, ServiceKind.Police, 1f, 1f)));
            Assert.False(ServiceKinds.IsFire(Station(1, ServiceKind.Prison, 1f, 1f)));
            Assert.False(ServiceKinds.IsFire(null));
        }

        [Fact]
        public void TheSecurityCardKeepsTwoSums()
        {
            CategorySummary s = Report(Station(1, ServiceKind.Police, 50f, 100f), Station(2, ServiceKind.Fire, 700f, 420f), Station(3, ServiceKind.Fire, 9f, 9f, open: false))
                .Categories.Single(c => c.Category == Category.Security);
            Assert.Equal(3, s.Count);
            Assert.Equal(50f, s.Users);
            Assert.Equal(100f, s.Capacity);
            Assert.Equal(2, s.FireCount);
            Assert.Equal(700f, s.FireUsers);
            Assert.Equal(420f, s.FireCapacity);
            Assert.Equal(700f / 420f, s.FireUsage, 3);
        }

        [Fact]
        public void ACityWithoutFireStationsHasNoFireNumbersCardsOrWords()
        {
            var police = new[] { Station(1, ServiceKind.Police, 250f, 100f), Station(2, ServiceKind.Police, 90f, 100f) };
            CategorySummary s = Report(police).Categories.Single(c => c.Category == Category.Security);
            Assert.Equal(0, s.FireCount);
            Assert.Equal(0f, s.FireUsage);
            Assert.Equal(340f, s.Users);
            List<Advice> cards = Cards(police);
            Assert.NotEmpty(cards);
            Assert.DoesNotContain(cards, ServicesAdvisor.IsFireCard);
            Assert.DoesNotContain(cards.SelectMany(c => new[] { c.TitleKey, c.CauseKey, c.FixKey, c.NoteKey, c.ConsequenceKey }), k => k != null && k.EndsWith(".fire", StringComparison.Ordinal));
        }

        [Fact]
        public void AFullFireStationAndAFullPoliceStationHaveTwoCards()
        {
            List<Advice> cards = Cards(Station(1, ServiceKind.Police, 250f, 100f), Station(2, ServiceKind.Fire, 700f, 420f)).Where(c => c.Group != null).ToList();
            Advice fire = Assert.Single(cards, ServicesAdvisor.IsFireCard);
            Advice police = Assert.Single(cards, c => !ServicesAdvisor.IsFireCard(c));
            Assert.Equal(ProblemGroup.FireKind, fire.Group.Kind);
            Assert.Equal(string.Empty, police.Group.Kind);   // The id of the police card does not change
            Assert.NotEqual(fire.Id, police.Id);
            Assert.Equal(Impact.Social, fire.Impact);
            Assert.Equal(Impact.Danger, police.Impact);
            Assert.Equal(TextKeys.ConsequenceFull + ".fire", fire.ConsequenceKey);
            Assert.Equal(TextKeys.ConsequenceFull + ".security", police.ConsequenceKey);
        }

        [Fact]
        public void TheCauseCountsBuildings()
        {
            BuildingReport[] b = Report(Station(1, ServiceKind.Fire, 700f, 420f), Station(2, ServiceKind.Police, 700f, 420f)).Buildings.OrderBy(x => x.Snapshot.LotIndex).ToArray();
            Assert.Contains("buildings", Texts().Cause(b[0]));
            Assert.DoesNotContain("users", Texts().Cause(b[0]));
            Assert.Contains("users", Texts().Cause(b[1]));
        }

        [Fact]
        public void AFireCardDoesNotHideTheLowSecurityAlert()
        {
            var counts = new int[Enum.GetValues(typeof(GameAlert)).Cast<int>().Max() + 1];
            counts[(int)GameAlert.Security] = 5;
            Advice[] fire = Cards(Station(1, ServiceKind.Fire, 700f, 420f)).Where(c => c.Group != null).ToArray();
            Assert.Single(fire);
            Assert.Contains(ServicesAdvisor.GameAlertAdvice(counts, fire), a => a.Category == Category.Security);
            Advice[] police = Cards(Station(1, ServiceKind.Police, 700f, 420f)).Where(c => c.Group != null).ToArray();
            Assert.DoesNotContain(ServicesAdvisor.GameAlertAdvice(counts, police), a => a.Category == Category.Security);
        }

        [Fact]
        public void TheCostIsComparedWithTheSameType()
        {
            IReadOnlyList<BuildingReport> all = Report(
                Station(1, ServiceKind.Police, 10f, 100f, 1000f), Station(2, ServiceKind.Police, 10f, 100f, 1200f), Station(3, ServiceKind.Police, 10f, 100f, 1400f),
                Station(4, ServiceKind.Fire, 10f, 100f, 100f), Station(5, ServiceKind.Fire, 10f, 100f, 200f), Station(6, ServiceKind.Fire, 10f, 100f, 300f)).Buildings;
            Assert.Equal(1200f, CostInsight.MedianCostFor(all, all.First(b => !ServiceKinds.IsFire(b.Snapshot))));
            Assert.Equal(200f, CostInsight.MedianCostFor(all, all.First(b => ServiceKinds.IsFire(b.Snapshot))));
        }

        [Fact]
        public void FireIsDangerOnlyForFloodAndRoad()
        {
            Assert.Equal(Impact.Social, ImpactRules.OfFire(ProblemId.OverCapacity));
            Assert.Equal(Impact.Danger, ImpactRules.OfFire(ProblemId.Flooded));
            Assert.Equal(Impact.Danger, ImpactRules.OfFire(ProblemId.NoRoad));
            Assert.Equal(Impact.Social, ImpactRules.Of(CoverageService.Fire));
            Assert.Equal(Impact.Danger, ImpactRules.Of(CoverageService.Police));
        }

        [Fact]
        public void TheFireFormExistsOnlyForTheListedKeys()
        {
            Assert.Null(FireKeys.Of(null, true));
            Assert.Equal(TextKeys.CostValue, FireKeys.Of(TextKeys.CostValue, false));
            Assert.Equal(TextKeys.CostValue + ".fire", FireKeys.Of(TextKeys.CostValue, true));
            Assert.Equal(AdviceKeys.FixBuild, FireKeys.Of(AdviceKeys.FixBuild, true));   // No number of users: one form
            Assert.Equal(25, FireKeys.Keys.Count());   // 1.8.0: + the title, status, consequence and map name of "many free places"; - oversupply.fixSave
        }

        [Fact]
        public void EveryLanguageUsesOnlyThePlaceholdersOfTheBaseText()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> t = LocFiles.Load(file);
                foreach (string key in FireKeys.Keys)
                {
                    string baseText = t[key.Substring(0, key.Length - ".fire".Length)];
                    Assert.Empty(Holes(t[key]).Except(Holes(baseText).Concat(key.StartsWith(AdviceKeys.NoServiceCause, StringComparison.Ordinal) ? new[] { "{1}" } : new string[0])));
                }
            }
        }

        private static IEnumerable<string> Holes(string text) => Regex.Matches(text, @"\{\d+\}").Cast<Match>().Select(m => m.Value).Distinct();
    }
}
