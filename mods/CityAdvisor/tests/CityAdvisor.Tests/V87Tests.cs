using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>
    /// SPEC v8.5 (installed as v8.7): vehicle states, the vehicle card, fleet size by staff, the panel selection,
    /// the network need, the "networks first" card, the replace advice and an empty new city.
    /// </summary>
    public class V87Tests
    {
        private static TextFormatter English() => new(new TestData.DictionarySource(LocFiles.Load("English.json")));

        private static VehicleSnapshot V(FleetKind kind, VehicleState state, float speed = 8f, int line = -1, int path = 5) =>
            new(7, kind, 260, 100f, 2f, 100f, 0f, state, speed, line, path);

        // ---- 1b: state map ----

        [Theory]
        [InlineData(AgentStateCode.Parked, 3, 0f, VehicleState.Parked)]
        [InlineData(AgentStateCode.Empty, 3, 0f, VehicleState.Parked)]
        [InlineData(AgentStateCode.Outdated, 3, 5f, VehicleState.Parked)]
        [InlineData(AgentStateCode.Local, -1, 0f, VehicleState.Parked)]
        [InlineData(AgentStateCode.Local, 4, 6f, VehicleState.Moving)]
        [InlineData(AgentStateCode.Active, 4, 6f, VehicleState.Moving)]
        [InlineData(AgentStateCode.Active, 4, 0f, VehicleState.Waiting)]
        [InlineData(AgentStateCode.AtRedLight, 4, 0f, VehicleState.Waiting)]
        [InlineData(AgentStateCode.RoadsidePause, 4, 0f, VehicleState.Waiting)]
        [InlineData(AgentStateCode.WaitingAtStop, 4, 0f, VehicleState.AtStop)]
        [InlineData(AgentStateCode.AtTransitStop, 4, 0f, VehicleState.AtStop)]
        [InlineData(AgentStateCode.RidingTransit, 4, 3f, VehicleState.Moving)]
        public void TheStateAloneDecidesParked(AgentStateCode state, int path, float speed, VehicleState expected)
        {
            Assert.Equal(expected, VehicleStates.Map(state, path, speed));
        }

        [Fact]
        public void TheCodesHaveTheGameNumbers()
        {
            // AgentState in the game: Empty 0, Active 1, AtRedLight 2, Parked 3, Outdated 4, Local 5,
            // WaitingAtStop 6, RidingTransit 7, AtTransitStop 8, RoadsidePause 9.
            Assert.Equal(VehicleState.Parked, VehicleStates.Map((byte)3, 4, 9f));
            Assert.Equal(VehicleState.Moving, VehicleStates.Map((byte)1, 4, 9f));
            Assert.Equal(VehicleState.AtStop, VehicleStates.Map((byte)8, 4, 0f));
        }

        [Fact]
        public void AnActiveVehicleNeverCountsAsParked()
        {
            // The v8.5 report: "0 on the road, 2 parked" while both moved. Speed 0 in traffic stays on the road.
            foreach (AgentStateCode s in new[] { AgentStateCode.Active, AgentStateCode.AtRedLight, AgentStateCode.WaitingAtStop,
                AgentStateCode.AtTransitStop, AgentStateCode.RoadsidePause })
            {
                foreach (float speed in new[] { 0f, 0.05f, 12f })
                {
                    Assert.NotEqual(VehicleState.Parked, VehicleStates.Map(s, 3, speed));
                }
            }

            var trucks = new[]
            {
                V(FleetKind.Garbage, VehicleStates.Map(AgentStateCode.Active, 2, 0f)),
                V(FleetKind.Garbage, VehicleStates.Map(AgentStateCode.Active, 2, 9f)) ,
            };
            var unique = new[] { trucks[0], new VehicleSnapshot(8, FleetKind.Garbage, 260, 1f, 1f, 1f, 0f, trucks[1].State, 9f) };
            FleetCount count = FleetSummary.Of(unique).OfLot(260).Value;
            Assert.Equal(2, count.OnRoad);
            Assert.Equal(0, count.Parked);
        }

        // ---- 1: fleet size by staff and bus line numbers ----

        [Theory]
        [InlineData(0f, 10, 0)]
        [InlineData(5f, 10, 1)]
        [InlineData(25f, 10, 2)]
        [InlineData(24f, 12, 2)]
        [InlineData(8f, 8, 1)]
        [InlineData(39f, 20, 1)]
        [InlineData(40f, 20, 2)]
        [InlineData(10f, 0, 0)]
        public void FleetSizeIsWorkersOverWorkersPerVehicle(float workers, int perVehicle, int expected)
        {
            Assert.Equal(expected, FleetCapacity.Vehicles(workers, perVehicle));
        }

        [Fact]
        public void TheDefaultsAreTheGameNumbers()
        {
            Assert.Equal(10, FleetCapacity.DefaultWorkersPerVehicle(FleetKind.Ambulance));
            Assert.Equal(12, FleetCapacity.DefaultWorkersPerVehicle(FleetKind.Police));
            Assert.Equal(8, FleetCapacity.DefaultWorkersPerVehicle(FleetKind.Garbage));
            Assert.Equal(20, FleetCapacity.DefaultWorkersPerVehicle(FleetKind.SchoolBus));
            Assert.Null(FleetCapacity.DefaultWorkersPerVehicle(FleetKind.Bus));
        }

        [Fact]
        public void LineNumbersComeFromTheLine()
        {
            Assert.Equal(8, BusLineNumbers.PerBus(30, 4));
            Assert.Null(BusLineNumbers.PerBus(30, 0));
            Assert.Equal(73, BusLineNumbers.SpeedPercent(0.734f));
            Assert.Equal(100, BusLineNumbers.SpeedPercent(1.4f));
            Assert.Equal(0.75f, BusLineNumbers.BarFill(3, 4), 3);
            Assert.Equal(1f, BusLineNumbers.BarFill(2, 0), 3);
            Assert.Equal(0f, BusLineNumbers.BarFill(0, 0), 3);
        }

        // ---- 1c: the vehicle card ----

        [Fact]
        public void TheBusCardShowsTheLineNumbers()
        {
            TextFormatter text = English();
            var stats = new TransitLineStats { LineId = 12, Users = 90, Assigned = 3, Optimal = 4, Speed = 0.6f };
            VehicleCardModel card = VehicleCardModel.Of(new VehicleCardInput
            {
                Vehicle = V(FleetKind.Bus, VehicleState.Moving, line: 12),
                OwnerName = "Depot #1",
                LineNumber = 2,
                LineStats = stats,
                DestinationMeters = 412.4f,
            }, new FleetTexts(text), text);

            Assert.Equal("Bus · Line 2", card.Title);
            Assert.Equal("On the road", card.Chip);
            Dictionary<string, string> rows = card.Rows.ToDictionary(r => r.Label, r => r.Value);
            Assert.Equal("Line 2", rows["Line"]);
            Assert.Equal("90", rows["Line riders"]);
            Assert.Equal("≈ 30 per bus (line average)", rows["Riders per bus"]);
            Assert.Equal("60%", rows["Line speed"]);
            Assert.True(rows.ContainsKey("Line balance"));
            Assert.Equal("410 m away", rows["Destination"]);
            Assert.Equal(0.75f, card.BarFill.Value, 3);
            Assert.Equal("Buses on the line 3/4", card.BarLabel);
            Assert.True(card.HasDestination);
        }

        [Fact]
        public void ABusOnNoLineGoesBackToItsDepot()
        {
            TextFormatter text = English();
            VehicleCardModel moving = VehicleCardModel.Of(new VehicleCardInput { Vehicle = V(FleetKind.Bus, VehicleState.Moving), OwnerName = "Depot #1" },
                new FleetTexts(text), text);
            Assert.Contains(moving.Rows, r => r.Value == "Returning to the depot");
            Assert.Null(moving.BarFill);

            VehicleCardModel parked = VehicleCardModel.Of(new VehicleCardInput { Vehicle = V(FleetKind.Bus, VehicleState.Parked, 0f), OwnerName = "Depot #1" },
                new FleetTexts(text), text);
            Assert.DoesNotContain(parked.Rows, r => r.Value == "Returning to the depot");
            Assert.Equal("Parked", parked.Chip);
        }

        [Fact]
        public void TheGarbageCardShowsNoLoad()
        {
            TextFormatter text = English();
            VehicleCardModel card = VehicleCardModel.Of(new VehicleCardInput
            {
                Vehicle = V(FleetKind.Garbage, VehicleState.Waiting, 0f),
                OwnerName = "Landfill #1",
                DestinationMeters = 80f,
                TrashPiles = 3,
                WasteLoad = 0.42f,
                OnDutyText = "On duty (game)",
            }, new FleetTexts(text), text);

            Assert.Equal("Stopped in traffic", card.Chip);
            Assert.Equal(new[] { "Owner", "Status", "Destination", "Trash piles in the city", "Waste network load" },
                card.Rows.Select(r => r.Label).ToArray());
            Assert.NotNull(card.Speed);   // The speed is on the state line, not a row
            Assert.Equal("On duty (game)", card.Rows[1].Value);
            Assert.Equal("42%", card.Rows[4].Value);
            Assert.DoesNotContain(card.Rows, r => r.Label.IndexOf("load", StringComparison.OrdinalIgnoreCase) >= 0 && r.Label != "Waste network load");
        }

        [Fact]
        public void WithoutARouteThereIsNoDestinationRow()
        {
            TextFormatter text = English();
            VehicleCardModel card = VehicleCardModel.Of(new VehicleCardInput { Vehicle = V(FleetKind.Ambulance, VehicleState.Moving), OwnerName = "Hospital #1" },
                new FleetTexts(text), text);
            Assert.False(card.HasDestination);
            Assert.DoesNotContain(card.Rows, r => r.Label == "Destination");
            Assert.Equal(new[] { "Owner" }, card.Rows.Select(r => r.Label).ToArray());
            Assert.NotNull(card.Speed);
        }

        // ---- 2: the panel selection ----

        private static Category? CategoryOf(int lot) => lot switch
        {
            10 => Category.Education,
            20 => Category.Health,
            _ => null,
        };

        [Fact]
        public void AFilterChangeClearsTheSelection()
        {
            var s = new PanelSelection();
            s.ChooseBuilding(10);
            s.FilterChanged();
            Assert.True(s.IsEmpty);
            s.ChooseProblem("buildings|x");
            s.FilterChanged();
            Assert.True(s.IsEmpty);
        }

        [Fact]
        public void TheLastClickWins()
        {
            var s = new PanelSelection();
            s.ChooseProblem("p1");
            Assert.Equal(SelectionKind.Problem, s.Kind);
            Assert.Equal(-1, s.Lot);
            s.ChooseBuilding(20);
            Assert.Equal(SelectionKind.Building, s.Kind);
            Assert.Null(s.ProblemId);
            s.ChooseProblem("p2");
            Assert.Equal("p2", s.ProblemId);
            Assert.Equal(-1, s.Lot);
            s.ChooseBuilding(-1);
            Assert.True(s.IsEmpty);
        }

        [Fact]
        public void ABuildingOfAnotherCategoryIsNeverKept()
        {
            var s = new PanelSelection();
            s.ChooseBuilding(20);   // Health
            Assert.True(s.Validate(new[] { Category.Education }, CategoryOf, new string[0]));
            Assert.True(s.IsEmpty);

            s.ChooseBuilding(10);   // Education
            Assert.False(s.Validate(new[] { Category.Education }, CategoryOf, new string[0]));
            Assert.False(s.Validate(new Category[0], CategoryOf, new string[0]));   // All categories
            Assert.Equal(10, s.Lot);

            s.ChooseBuilding(99);   // Gone
            Assert.True(s.Validate(new Category[0], CategoryOf, new string[0]));
        }

        [Fact]
        public void AProblemThatLeftTheListIsCleared()
        {
            var s = new PanelSelection();
            s.ChooseProblem("p1");
            Assert.False(s.Validate(new Category[0], CategoryOf, new[] { "p1", "p2" }));
            Assert.True(s.Validate(new Category[0], CategoryOf, new[] { "p2" }));
            Assert.True(s.IsEmpty);
        }

        // ---- 5: network need, networks first, replace, empty city ----

        [Theory]
        [InlineData(80f, 100f, null)]
        [InlineData(89f, 100f, null)]
        [InlineData(95f, 100f, 9.25f)]
        [InlineData(120f, 100f, 38f)]
        [InlineData(10f, 0f, 11.5f)]
        [InlineData(0f, 100f, null)]
        public void TheNetworkNeedIsUseTimesMarginMinusCapacity(float use, float capacity, float? expected)
        {
            float? needed = NetworkNeed.Needed(use, capacity);
            Assert.Equal(expected.HasValue, needed.HasValue);
            if (expected.HasValue)
            {
                Assert.Equal(expected.Value, needed.Value, 2);
            }
        }

        private static readonly ServiceNumbers Numbers = new()
        {
            CapacityPerWorker = 5f, WorkersPerBlock = 10f, CostPerWorker = 2f, CostPerLot = 100f,
        };

        private static List<Advice> Advise(CityState state, BuildingSnapshot[] buildings, LotNeedSnapshot[] lots)
        {
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, state, lots);
            var services = Enum.GetValues(typeof(CoverageService)).Cast<CoverageService>().ToDictionary(s => s, _ => Numbers);
            return new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, services)).ToList();
        }

        private static BuildingSnapshot Utility(int lot, Category category) => new()
        {
            LotIndex = lot, Category = category, TypeName = "Utility", IsBuilt = true, IsOpen = true,
            Users = 10f, Capacity = 100f, ExpectedCapacity = 100f, Workers = 5f, Jobs = 5f, FundingPercent = 100f, Floors = 1, MaxFloors = 1,
        };

        [Fact]
        public void ANewCityWithHomesIsToldToBuildTheNetworksFirst()
        {
            var state = new CityState { Population = 0, ResidentialLots = 4 };
            Advice card = Advise(state, new BuildingSnapshot[0], new LotNeedSnapshot[0]).Single(a => a.Id == "services|networksFirst");
            Assert.Equal(Severity.Info, card.Severity);
            Assert.False(card.IsProblem);
            string title = new AdviceTexts(English(), new ProblemTexts(English()), s => s.ToString()).Cause(card);
            Assert.Contains("Water", title);
            Assert.Contains("Waste", title);
        }

        [Fact]
        public void NoNetworksCardWithoutHomesOrWithEveryNetwork()
        {
            Assert.DoesNotContain(Advise(new CityState { Population = 0 }, new BuildingSnapshot[0], new LotNeedSnapshot[0]),
                a => a.Id == "services|networksFirst");
            BuildingSnapshot[] all = { Utility(1, Category.Water), Utility(2, Category.Energy), Utility(3, Category.Waste) };
            Assert.DoesNotContain(Advise(new CityState { Population = 50, ResidentialLots = 4 }, all, new LotNeedSnapshot[0]),
                a => a.Id == "services|networksFirst");
        }

        [Fact]
        public void AnEmptyNewCityGivesNoProblemAndNoError()
        {
            var state = new CityState { Population = 0, PowerLoad = 0f, WaterLoad = 0f, WasteLoad = 0f };
            List<Advice> cards = Advise(state, new BuildingSnapshot[0], new LotNeedSnapshot[0]);
            Assert.DoesNotContain(cards, a => a.IsProblem);

            var nullPopulation = new CityState();
            Assert.DoesNotContain(Advise(nullPopulation, new BuildingSnapshot[0], new LotNeedSnapshot[0]), a => a.IsProblem);
        }

        [Fact]
        public void SchoolsWaitForTheirStage()
        {
            // 2 000 residents (far from the 3 500 mark: 1.3.2 F8 says 80 % and up is "get ready") and homes without a school:
            // "not needed yet" (information), never a problem.
            LotNeedSnapshot[] lots = Enumerable.Range(0, 5)
                .Select(i => new LotNeedSnapshot(i, true, i * 10f, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 20f, -1, -1f) }))
                .ToArray();
            List<Advice> cards = Advise(new CityState { Population = 2000 }, new BuildingSnapshot[0], lots);
            Advice school = cards.Single(a => a.Service == CoverageService.Elementary);
            Assert.Equal(Severity.Info, school.Severity);
            Assert.Equal(AdviceKeys.NotNeededTitle, school.TitleKey);
        }

        [Fact]
        public void ANetworkCardCarriesTheCapacityToAdd()
        {
            var use = new Dictionary<Category, (float, float)> { [Category.Water] = (95f, 100f) };
            var state = new CityState { Population = 5000, WaterLoad = 0.95f, NetworkUse = use };
            Advice card = Advise(state, new[] { Utility(1, Category.Water) }, new LotNeedSnapshot[0])
                .FirstOrDefault(a => a.Group != null && a.Group.IsNetwork && a.Category == Category.Water);
            Assert.NotNull(card);
            Assert.Equal(AdviceKeys.NoteNetworkNeed, card.NoteKey);
            string note = new AdviceTexts(English(), new ProblemTexts(English()), s => s.ToString()).Note(card);
            // 1.3.2 F3: the note is in percent of the capacity: 95 x 1.15 - 100 = 9.25, which is 9.25 % of 100, rounded up to 10.
            Assert.Contains("about 10%", note);
        }

        [Fact]
        public void ASmallFullBuildingBesideTheSiteIsReplaced()
        {
            // A one-block school (50 places) with 200 users; the homes are next to it.
            var school = new BuildingSnapshot
            {
                LotIndex = 900, Category = Category.Education, Service = CoverageService.Elementary, TypeName = "School",
                IsBuilt = true, IsOpen = true, X = 0f, Users = 200f, Capacity = 50f, ExpectedCapacity = 50f,
                Workers = 10f, Jobs = 10f, FundingPercent = 100f, Floors = 1, MaxFloors = 1,
            };
            LotNeedSnapshot[] lots = Enumerable.Range(0, 20)
                .Select(i => new LotNeedSnapshot(i, true, i * 10f, 0f, 0f, new[] { new ServiceNeed(CoverageService.Elementary, 10f, 900, 100f) }))
                .ToArray();
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { school }, new CityState(), lots);
            CapacityBalance balance = CapacityBalance.Of(CoverageService.Elementary, report.Buildings, report.LotNeeds, Numbers);
            ServiceDecision decision = ServicePlanner.Decide(balance, report.LotNeeds, Numbers, 0f);
            Assert.Equal(ServiceAction.Replace, decision.Action);
            if (decision.Action == ServiceAction.Replace)
            {
                Assert.Equal(900, decision.Target.Snapshot.LotIndex);
                Assert.True(decision.Building.Blocks * Numbers.BlockCapacity >= 2f * school.ExpectedCapacity);
            }
            else
            {
                // The forecast may find no safe size: then no replace is proposed either.
                Assert.NotEqual(ServiceAction.Build, decision.Action);
            }
        }

        [Fact]
        public void ABigBuildingIsNotReplaced()
        {
            var big = new BuildingSnapshot
            {
                LotIndex = 901, Category = Category.Education, Service = CoverageService.Elementary, IsBuilt = true, IsOpen = true,
                Users = 400f, Capacity = 150f, ExpectedCapacity = 150f, Floors = 3, MaxFloors = 3,
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { big }, new CityState());
            CapacityBalance balance = CapacityBalance.Of(CoverageService.Elementary, report.Buildings, report.LotNeeds, Numbers);
            Assert.Null(ServicePlanner.ReplaceTarget(balance, new SitePlan(0f, 0f, 0f, 0, 0f, 0, 0f, 0f, 0f), 1000f));
        }
    }
}
