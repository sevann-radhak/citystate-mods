using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.8.0: fire trucks of another mod (OutsideFleet, route, totals), the follow that ends at the station,
    /// the click release, lot events and the slow-line hold. Simulated slots, no game.</summary>
    public class V180Tests
    {
        private static Dictionary<string, object> Truck(int id, int station, string state = "driving", float speed = 10f,
            int destination = 5, string name = "Truck", float x = 1f, float z = 1f)
        {
            return new Dictionary<string, object>
            {
                ["id"] = id, ["station"] = station, ["x"] = x, ["y"] = 0f, ["z"] = z, ["heading"] = 90f,
                ["state"] = state, ["speed"] = speed, ["destination"] = destination, ["name"] = name,
            };
        }

        private static OutsideFleet Fleet(params (string Mod, Func<int, IList<IDictionary<string, object>>> Read)[] mods)
        {
            var d = new Dictionary<string, Func<int, IList<IDictionary<string, object>>>>();
            foreach (var m in mods)
            {
                d[m.Mod] = m.Read;
            }
            return new OutsideFleet(name => name == OutsideFleet.FleetSlot ? d : null);
        }

        private static IList<IDictionary<string, object>> List(params IDictionary<string, object>[] items) => items.ToList();

        // ---------- OutsideFleet ----------

        [Fact]
        public void WithoutTheSlotOrWithTheWrongTypeNothingIsRead()
        {
            Assert.Empty(new OutsideFleet(name => null).Read(new[] { 1 }, FleetKind.Fire));
            Assert.Empty(new OutsideFleet(name => "wrong").Read(new[] { 1 }, FleetKind.Fire));
            Assert.Empty(new OutsideFleet(name => new Dictionary<string, Func<int, IList<IDictionary<string, object>>>>()).Read(new[] { 1 }, FleetKind.Fire));
            Assert.Empty(Fleet(("m", s => null)).Read(null, FleetKind.Fire));
            Assert.False(new OutsideFleet(name => null).Published);
        }

        [Fact]
        public void ANullListCountsAsEmptyAndAFullTruckKeepsItsFields()
        {
            OutsideFleet f = Fleet(("fire", s => null), ("fire2", s => List(Truck(7, s, "returning", 20f, 9, "Engine 2"))));
            var vehicles = f.Read(new[] { 3 }, FleetKind.Fire);
            VehicleSnapshot v = Assert.Single(vehicles);
            Assert.Equal(FleetKind.Fire, v.Kind);
            Assert.Equal(3, v.OwnerLot);
            Assert.Equal("fire2", v.Outside.ModId);
            Assert.Equal(7, v.Outside.Id);
            Assert.Equal("Engine 2", v.Outside.Name);
            Assert.Equal(9, v.Outside.Destination);
            Assert.True(v.Outside.Returning);
            Assert.True(v.IsOutside);
        }

        [Fact]
        public void BadEntriesAreSkippedOneByOne()
        {
            var missingId = Truck(1, 3); missingId.Remove("id");
            var textX = Truck(2, 3); textX["x"] = "12";
            var nan = Truck(3, 3, x: float.NaN);
            OutsideFleet f = Fleet(("fire", s => List(missingId, textX, nan, Truck(4, 3))));
            VehicleSnapshot v = Assert.Single(f.Read(new[] { 3 }, FleetKind.Fire));
            Assert.Equal(4, v.Outside.Id);
        }

        [Theory]
        [InlineData("driving", 10f, VehicleState.Moving, false)]
        [InlineData("driving", 0f, VehicleState.Waiting, false)]
        [InlineData("onsite", 0f, VehicleState.OnScene, false)]
        [InlineData("returning", 10f, VehicleState.Moving, true)]
        [InlineData("returning", 0f, VehicleState.Waiting, true)]
        [InlineData("station", 0f, VehicleState.Parked, false)]
        [InlineData("something new", 10f, VehicleState.Moving, false)]
        public void EveryStateOfTheTableMapsToItsVehicleState(string state, float speed, VehicleState expected, bool returning)
        {
            OutsideFleet f = Fleet(("fire", s => List(Truck(1, s, state, speed))));
            VehicleSnapshot v = Assert.Single(f.Read(new[] { 3 }, FleetKind.Fire));
            Assert.Equal(expected, v.State);
            Assert.Equal(returning, v.Outside.Returning);
        }

        [Fact]
        public void ANewDestinationKeepsTheSameAgentIndexAndTwoModsNeverShareOne()
        {
            int fire = 5;
            OutsideFleet f = Fleet(
                ("a", s => List(Truck(1, s, destination: fire))),
                ("b", s => List(Truck(1, s, destination: 6))));
            var reads = f.Read(new[] { 3 }, FleetKind.Fire);
            Assert.Equal(2, reads.Count);
            int first = reads[0].AgentIndex;
            Assert.NotEqual(reads[0].AgentIndex, reads[1].AgentIndex);
            Assert.Equal(OutsideFleet.FirstIndex, Math.Min(reads[0].AgentIndex, reads[1].AgentIndex));

            // The same truck takes another fire: same number.
            fire = 9;
            VehicleSnapshot again = f.Read(new[] { 3 }, FleetKind.Fire)[0];
            Assert.Equal(first, again.AgentIndex);
            Assert.Equal(9, again.Outside.Destination);
        }

        [Fact]
        public void AFailingModIsLoggedOnceAndTheOtherModStillShows()
        {
            var logged = new List<string>();
            var d = new Dictionary<string, Func<int, IList<IDictionary<string, object>>>>
            {
                ["bad"] = s => throw new InvalidOperationException("boom"),
                ["good"] = s => List(Truck(1, s)),
            };
            var f = new OutsideFleet(name => name == OutsideFleet.FleetSlot ? d : null, logged.Add);
            Assert.Single(f.Read(new[] { 3 }, FleetKind.Fire));
            Assert.Single(f.Read(new[] { 3 }, FleetKind.Fire));
            Assert.Single(logged);
            Assert.Contains("bad", logged[0]);
        }

        [Fact]
        public void AModKeepsItsLastTrucksForThreeFailuresThenShowsNone()
        {
            int calls = 0;
            OutsideFleet f = Fleet(("m", s =>
            {
                calls++;
                if (calls == 1) return List(Truck(1, s));
                throw new InvalidOperationException("late");
            }));
            Assert.Single(f.Read(new[] { 3 }, FleetKind.Fire));
            Assert.Single(f.Read(new[] { 3 }, FleetKind.Fire));   // failure 1: kept
            Assert.Single(f.Read(new[] { 3 }, FleetKind.Fire));   // failure 2: kept
            Assert.Single(f.Read(new[] { 3 }, FleetKind.Fire));   // failure 3: kept
            Assert.Empty(f.Read(new[] { 3 }, FleetKind.Fire));    // failure 4: none
        }

        [Fact]
        public void ResetStartsTheNumbersAgainButNotTheCounter()
        {
            OutsideFleet f = Fleet(("m", s => List(Truck(1, s))));
            int before = f.Read(new[] { 3 }, FleetKind.Fire)[0].AgentIndex;
            f.Reset();
            int after = f.Read(new[] { 3 }, FleetKind.Fire)[0].AgentIndex;
            Assert.NotEqual(before, after);
            Assert.True(after > before);
        }

        [Fact]
        public void TheRouteNeedsWholePointsAndAtLeastTwo()
        {
            var routes = new Dictionary<string, Func<int, int, float[]>>
            {
                ["m"] = (lot, id) => new float[] { 0, 0, 0, 1, 0, 1, 2, 0, 2 },   // 9 numbers: 3 points
            };
            var fleet = Fleet(("m", s => List(Truck(1, s))));
            var fleetWithRoute = new OutsideFleet(name => name == OutsideFleet.FleetSlot
                ? new Dictionary<string, Func<int, IList<IDictionary<string, object>>>> { ["m"] = s => List(Truck(1, s)) }
                : name == OutsideFleet.RouteSlot ? routes : null);
            VehicleSnapshot v = Assert.Single(fleetWithRoute.Read(new[] { 3 }, FleetKind.Fire));
            Assert.Equal(3, fleetWithRoute.RouteOf(v).Count);

            routes["m"] = (lot, id) => new float[] { 0, 0, 0, 1, 0, 1, 2, 0 };   // 8 numbers
            Assert.Empty(fleetWithRoute.RouteOf(v));

            routes["m"] = (lot, id) => new float[] { 0, 0, 0, 1, 0, 1 };        // 2 points: 6 numbers, kept
            Assert.Equal(2, fleetWithRoute.RouteOf(v).Count);

            routes["m"] = (lot, id) => new float[] { 0, 0, 0, float.NaN, 0, 1 };
            Assert.Empty(fleetWithRoute.RouteOf(v));
            Assert.NotNull(fleet);
        }

        [Fact]
        public void TotalsAddUpWithoutFunctionsOrNegativeValues()
        {
            Assert.Equal(0, new OutsideFleet(name => null).TotalOf(3));
            var totals = new Dictionary<string, Func<int, int>>
            {
                ["a"] = s => 4,
                ["b"] = s => -2,
                ["c"] = s => throw new InvalidOperationException("x"),
            };
            var f = new OutsideFleet(name => name == OutsideFleet.TotalSlot ? totals : null);
            Assert.Equal(4, f.TotalOf(3));
            Assert.True(f.HasTotals);
        }

        [Fact]
        public void BigNumbersAreNotMixedUpAndANumberOutOfRangeSkipsOnlyItsTruck()
        {
            var tooBig = Truck(1, 3); tooBig["id"] = 2147483648d;
            var asLong = Truck(1, 3); asLong["id"] = 2000000001L;
            OutsideFleet f = Fleet(("m", s => List(tooBig, Truck(16777216, s), Truck(16777217, s), Truck(int.MaxValue, s), asLong)));
            Assert.Equal(new[] { 16777216, 16777217, int.MaxValue, 2000000001 }, f.Read(new[] { 3 }, FleetKind.Fire).Select(v => v.Outside.Id));
        }

        [Fact]
        public void MoreThan24TrucksAreAllRead()
        {
            OutsideFleet f = Fleet(("m", s => List(Enumerable.Range(1, 40).Select(i => Truck(i, s)).ToArray())));
            Assert.Equal(40, f.Read(new[] { 3 }, FleetKind.Fire).Count);
        }

        [Fact]
        public void TheDefaultSlotIsTheOneOfTheAppDomain()
        {
            var d = new Dictionary<string, Func<int, IList<IDictionary<string, object>>>> { ["m"] = s => List(Truck(1, s)) };
            AppDomain.CurrentDomain.SetData(OutsideFleet.FleetSlot, d);
            try
            {
                Assert.Single(new OutsideFleet().Read(new[] { 3 }, FleetKind.Fire));
            }
            finally
            {
                AppDomain.CurrentDomain.SetData(OutsideFleet.FleetSlot, null);
            }
        }

        [Fact]
        public void ATruckThatTakesAnotherFireOnTheWayBackIsStillFollowed()
        {
            string state = "returning";
            int destination = 3;
            OutsideFleet f = Fleet(("m", s => List(Truck(1, s, state, 10f, destination))));
            var follow = new VehicleFollow();
            follow.Click(f.Read(new[] { 3 }, FleetKind.Fire)[0]);
            follow.ToggleFollow();
            state = "driving";
            destination = 9;
            follow.Update(f.Read(new[] { 3 }, FleetKind.Fire));
            Assert.True(follow.Following);
            Assert.Equal(9, follow.Last.Outside.Destination);
            Assert.False(follow.Last.Outside.Returning);
        }

        [Fact]
        public void TheRowOfAStationNeverSaysFewerTrucksThanAreOut()
        {
            var texts = new FleetTexts(English());
            Assert.Equal("Vehicles: 6 in total, 2 out", texts.OutsideRow(6, 2, true));
            Assert.Equal("Vehicles: 2 in total, 2 out", texts.OutsideRow(0, 2, true));
            Assert.Equal("Vehicles out: 2", texts.OutsideRow(0, 2, false));
        }

        // ---------- follow that ends at the station ----------

        [Fact]
        public void AReturningVehicleThatVanishesIsReturnedAndADrivingOneIsGone()
        {
            var returning = new VehicleSnapshot(1_000_000_000, FleetKind.Fire, 3, 1f, 0f, 1f, 0f, VehicleState.Moving, 10f,
                outside: new OutsideVehicle("m", 1, "T", 3, true));
            var follow = new VehicleFollow();
            follow.Click(returning);
            follow.Update(new[] { returning });
            follow.Update(Array.Empty<VehicleSnapshot>());
            Assert.Equal(FollowEnd.Returned, follow.Ended);
            Assert.True(follow.IsGone);
            Assert.False(follow.CanFollow);

            var driving = new VehicleSnapshot(1_000_000_000, FleetKind.Fire, 3, 1f, 0f, 1f, 0f, VehicleState.Moving, 10f,
                outside: new OutsideVehicle("m", 1, "T", 3, false));
            var follow2 = new VehicleFollow();
            follow2.Click(driving);
            follow2.Update(Array.Empty<VehicleSnapshot>());
            Assert.Equal(FollowEnd.Gone, follow2.Ended);
        }

        private static VehicleSnapshot FireTruck(bool returning, VehicleState state = VehicleState.Moving) =>
            new(1_000_000_000, FleetKind.Fire, 3, 1f, 0f, 1f, 0f, state, 10f, outside: new OutsideVehicle("m", 1, "Engine", 3, returning));

        /// <summary>Test 3.8: the station of a followed truck is demolished: the truck is not "back at the station".</summary>
        [Theory]
        [InlineData(true, true, FollowEnd.Returned)]
        [InlineData(true, false, FollowEnd.Gone)]
        [InlineData(false, true, FollowEnd.Gone)]
        [InlineData(false, false, FollowEnd.Gone)]
        public void ATruckIsBackOnlyWhenItsStationStillHasTrucks(bool returning, bool station, FollowEnd expected)
        {
            var follow = new VehicleFollow();
            follow.Click(FireTruck(returning));
            follow.ToggleFollow();
            follow.Update(new[] { FireTruck(returning) }, _ => false);   // Still in the read: the station is not asked
            Assert.True(follow.Following);

            int asked = -1;
            follow.Update(Array.Empty<VehicleSnapshot>(), lot => { asked = lot; return station; });
            Assert.Equal(expected, follow.Ended);
            Assert.False(follow.Following);
            Assert.Equal(returning ? 3 : -1, asked);
        }

        [Fact]
        public void TheCardOfATruckThatIsGoneShowsNoOldStateSpeedOrDestination()
        {
            TextFormatter text = English();
            var names = new FleetTexts(text);
            VehicleCardModel Card(FollowEnd ended) => VehicleCardModel.Of(
                new VehicleCardInput { Vehicle = FireTruck(true), OwnerName = "Station #1", DestinationMeters = 100f, Ended = ended }, names, text);

            VehicleCardModel now = Card(FollowEnd.None);
            Assert.Equal(3, now.Rows.Count);   // Station, status, destination (the speed is on the state line)
            Assert.NotNull(now.Speed);
            Assert.True(now.ShowsRouteButtons);

            VehicleCardModel gone = Card(FollowEnd.Gone);
            Assert.Equal(string.Empty, gone.Chip);
            Assert.Equal("Station #1", Assert.Single(gone.Rows).Value);
            Assert.False(gone.ShowsRouteButtons);

            VehicleCardModel back = Card(FollowEnd.Returned);
            Assert.Equal(ChipKind.Parked, back.ChipKind);
            Assert.NotEqual(string.Empty, back.Chip);
            Assert.Single(back.Rows);
        }

        /// <summary>A row of the vehicle list whose vehicle just left the city: no camera move to the map centre, no empty card.</summary>
        [Fact]
        public void ASnapshotThatWasNotFoundDoesNotExist()
        {
            VehicleSnapshot none = new[] { FireTruck(true) }.FirstOrDefault(v => v.AgentIndex == 7 && v.Exists);
            Assert.False(none.Exists);
            Assert.Equal(-1, none.AgentIndex);
            var follow = new VehicleFollow();
            Assert.False(follow.Click(none));
            Assert.False(follow.HasVehicle);

            var first = new VehicleSnapshot(0, FleetKind.Bus, 3, 1f, 0f, 1f, 0f, VehicleState.Moving, 10f);
            Assert.True(first.Exists);   // The game's first vehicle has index 0
            Assert.Equal(0, first.AgentIndex);
            Assert.True(follow.Click(first));
        }

        // ---------- click release ----------

        [Fact]
        public void AMoveOf41MetresStopsTheFollowOnce()
        {
            var r = new FollowRelease();
            r.Clicked(10f, 0f, 0f);
            Assert.True(r.ShouldStop(10.2f, 41f, 0f));
            Assert.False(r.ShouldStop(10.3f, 41f, 0f));
        }

        [Fact]
        public void ASmallMoveAfterOneSecondContinuesTheFollow()
        {
            var r = new FollowRelease();
            r.Clicked(10f, 0f, 0f);
            Assert.False(r.ShouldStop(11f, 10f, 0f));
            Assert.False(r.Waiting);
        }

        [Fact]
        public void ASecondClickStartsTheWaitAgainAndNoClickMeansNoStop()
        {
            var r = new FollowRelease();
            Assert.False(r.ShouldStop(0f, 100f, 0f));
            r.Clicked(0f, 0f, 0f);
            r.Clicked(0.8f, 0f, 0f);
            Assert.False(r.ShouldStop(1.5f, 0f, 0f));   // 0.7 s after the second click: still waiting
            Assert.True(r.Waiting);
            Assert.False(r.ShouldStop(1.9f, 0f, 0f));   // 1.1 s after the second click: the wait ends
            Assert.False(r.Waiting);
        }

        /// <summary>The frames of a click, as the mod gives them: the mouse goes down, stays down and goes up.</summary>
        [Fact]
        public void AButtonThatHidesAfterItsClickStopsTheFollow()
        {
            var r = new FollowRelease();
            r.Frame(0f, false, false, 0f, 0f);
            Assert.False(r.HoldsCamera);

            r.Frame(0.1f, true, true, 1f, 0f);      // Down on the message
            Assert.True(r.HoldsCamera);
            Assert.False(r.ShouldStop(0.1f, 1f, 0f));

            r.Frame(0.2f, false, false, 500f, 0f);  // Up: its code moved the camera and hid the message in this frame
            Assert.True(r.HoldsCamera);
            Assert.True(r.ShouldStop(0.2f, 500f, 0f));
            Assert.False(r.HoldsCamera);
        }

        [Fact]
        public void APressAndReleaseInOneFrameStopsTheFollowToo()
        {
            var r = new FollowRelease();
            r.Frame(0f, false, false, 0f, 0f);
            r.Frame(0.1f, true, false, 500f, 0f);
            Assert.True(r.ShouldStop(0.1f, 500f, 0f));
        }

        [Fact]
        public void ACameraThatGlidesToTheFireStopsTheFollow()
        {
            var r = new FollowRelease();
            r.Frame(0f, true, true, 0f, 0f);
            r.Frame(0.1f, false, false, 5f, 0f);
            Assert.False(r.ShouldStop(0.1f, 5f, 0f));
            r.Frame(0.3f, false, false, 14f, 0f);
            Assert.False(r.ShouldStop(0.3f, 14f, 0f));
            Assert.True(r.HoldsCamera);
            r.Frame(0.5f, false, false, 60f, 0f);
            Assert.True(r.ShouldStop(0.5f, 60f, 0f));
        }

        /// <summary>Measured in the game: a fire icon 43 m from the followed bus, that stays on the map after the click.</summary>
        [Theory]
        [InlineData(64f)]   // The camera move measured without a follow
        [InlineData(43f)]   // From the bus in the middle of the screen
        [InlineData(20f)]   // The panel is open: the middle of the screen is between the bus and the fire
        public void AFireNearTheFollowedBusStopsTheFollow(float move)
        {
            var r = new FollowRelease();
            r.Frame(0f, false, false, 0f, 0f);
            r.Aimed(0.5f, 0f);
            r.Frame(0.1f, true, true, 0.5f, 0f);
            Assert.False(r.ShouldStop(0.1f, 0.5f, 0f));
            r.Frame(0.2f, false, false, move, 0f);   // The start is the frame before the release, not the point after the jump
            Assert.True(r.ShouldStop(0.2f, move, 0f));
        }

        [Fact]
        public void TheCameraOnItsWayToTheVehicleIsNotAMoveOfOtherCode()
        {
            var r = new FollowRelease();
            r.Frame(0f, false, false, 0f, 0f);
            r.Aimed(60f, 0f);                        // The follow starts, or the game runs fast: the camera is behind
            r.Frame(0.1f, true, true, 10f, 0f);
            r.Frame(0.2f, false, false, 30f, 0f);
            Assert.False(r.ShouldStop(0.2f, 30f, 0f));
            Assert.False(r.ShouldStop(0.4f, 60f, 0f));
            Assert.True(r.ShouldStop(0.5f, 60f, 20f));
        }

        [Fact]
        public void AButtonThatDoesNotMoveTheCameraKeepsTheFollowAfterOneSecond()
        {
            var r = new FollowRelease();
            r.Frame(0f, true, true, 0f, 0f);
            r.Frame(5f, false, true, 0f, 0f);       // Held for long: the camera waits
            Assert.True(r.HoldsCamera);
            r.Frame(5.1f, false, false, 0f, 0f);
            Assert.False(r.ShouldStop(5.1f, 0f, 0f));
            r.Frame(6.2f, false, false, 0f, 0f);
            Assert.False(r.ShouldStop(6.2f, 0f, 0f));
            Assert.False(r.HoldsCamera);
        }

        [Fact]
        public void WithoutAPressOnAButtonNothingIsHeldAndClearForgetsThePress()
        {
            var r = new FollowRelease();
            r.Frame(0f, false, true, 0f, 0f);
            r.Frame(0.1f, false, false, 500f, 0f);
            Assert.False(r.HoldsCamera);
            Assert.False(r.ShouldStop(0.1f, 500f, 0f));

            r.Frame(0.2f, true, true, 500f, 0f);
            r.Clear();
            r.Frame(0.3f, false, false, 0f, 0f);
            Assert.False(r.HoldsCamera);
        }

        // ---------- fire stations with few buildings (test 1.5) ----------

        private static BuildingReport Service(int lot, ServiceKind kind, float users, float cost, bool subscribers = true)
        {
            var b = new BuildingSnapshot
            {
                LotIndex = lot, Category = Category.Security, Kind = kind, Service = kind == ServiceKind.Fire ? CoverageService.Fire : CoverageService.Police,
                TypeName = kind.ToString(), IsBuilt = true, IsOpen = true, Users = users, Capacity = 420f, ExpectedCapacity = 420f, HasSubscribers = subscribers,
                Workers = 14f, Jobs = 14f, FundingPercent = 100f, BuildingBudget = 100f, Floors = 1, MaxFloors = 1, MonthlyCost = cost,
            };
            return new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { b }, new CityState()).Buildings.Single();
        }

        [Fact]
        public void AFireStationIsNeverExpensiveForItsUse()
        {
            Assert.False(CostInsight.IsExpensiveForUse(Service(1, ServiceKind.Fire, 10f, 1212f), 500f));
            Assert.True(CostInsight.IsExpensiveForUse(Service(1, ServiceKind.Police, 10f, 1212f), 500f));
        }

        [Fact]
        public void AFireStationWithFewBuildingsKeepsTheAlertButHasItsOwnWords()
        {
            TextFormatter text = English();
            var texts = new ProblemTexts(text);
            foreach (ServiceKind kind in new[] { ServiceKind.Fire, ServiceKind.Police })
            {
                bool fire = kind == ServiceKind.Fire;
                CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { Service(1, kind, 10f, 1212f).Snapshot }, new CityState());
                BuildingReport b = report.Buildings.Single();
                ProblemGroup group = Assert.Single(report.Problems);
                Assert.Equal(ProblemId.Expenses, b.Diagnosis.Problem);   // Still counted: the mod compares its count with the game's
                Assert.Equal(!fire, texts.Title(group).Contains("wasted money"));
                Assert.Equal(!fire, texts.Fix(group).Contains("budget"));
                Assert.Equal(!fire, texts.Fix(b).Contains("budget"));
                Assert.Equal(!fire, texts.Status(b) == "Oversized");
                Assert.Equal(TextKeys.ConsequenceExpenses + (fire ? ".fire" : string.Empty), ProblemKeys.Consequence(group));
            }
        }

        [Fact]
        public void TheCardOfALargeFireStationDoesNotAskForALowerBudget()
        {
            foreach (ServiceKind kind in new[] { ServiceKind.Fire, ServiceKind.Police })
            {
                bool fire = kind == ServiceKind.Fire;
                BuildingSnapshot b = Service(1, kind, 10f, 1212f, subscribers: false).Snapshot;   // No game alert: the balance card shows
                var state = new CityState { Population = 100000, HasFireBuildings = fire };
                var numbers = new Dictionary<CoverageService, ServiceNumbers>
                {
                    [b.Service.Value] = new ServiceNumbers { CapacityPerWorker = 30f, WorkersPerBlock = 1f, CostPerWorker = 2f, CostPerLot = 100f },
                };
                CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { b }, state);
                Advice card = Assert.Single(new ServicesAdvisor().Evaluate(new CitySnapshot(report, state, numbers)), a => a.Id.Contains("oversupply"));
                Assert.Equal(fire ? AdviceKeys.OversupplyFix + ".fire" : AdviceKeys.OversupplyFixSave, card.FixKey);
            }
        }

        [Fact]
        public void TheTaxPlanDoesNotCountFireStationsAsMoneyToFind()
        {
            var finance = new FinanceSnapshot { MonthlyCashFlow = 1000, Balance = 50000, ModeledGdp = 2000000, Taxes = new[] { new TaxLine(TaxClass.LowIncome, 15f, 30000f) } };
            var goal = new MilestoneGoalView { LabelKey = "ms_taxes10", Target = 10f, AtMost = true, Value = 15f, Unit = "%" };
            foreach (ServiceKind kind in new[] { ServiceKind.Fire, ServiceKind.Police })
            {
                bool police = kind == ServiceKind.Police;
                CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new[] { Service(1, kind, 10f, 1212f).Snapshot }, new CityState());
                var input = new CoachInputs(finance, null, null, report);
                Assert.Equal(police, GoalCoach.Plan(goal, input).Any(s => s.Key == CoachKeys.TaxSources));
                Assert.Equal(police, GoalCoach.Actions(goal, input).Any(a => a.Do.Key == CoachKeys.DoCutWasteTen));
            }
        }

        // ---------- lot events ----------

        private static TextFormatter English()
        {
            return new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
        }

        private static LotEvents Lots(params (string Mod, Func<int, IDictionary<string, object>> Read)[] mods)
        {
            var d = new Dictionary<string, Func<int, IDictionary<string, object>>>();
            foreach (var m in mods)
            {
                d[m.Mod] = m.Read;
            }
            return new LotEvents(name => name == LotEvents.Slot ? d : null);
        }

        private static IDictionary<string, object> Lot(string state, int months = 0, float landValue = 0f, string text = "")
        {
            return new Dictionary<string, object> { ["state"] = state, ["months"] = months, ["landValue"] = landValue, ["text"] = text };
        }

        [Fact]
        public void BurningWinsHeldDamagedAndTheLandValueAddsUp()
        {
            LotEvents e = Lots(
                ("a", s => Lot("damaged", 4, 3f)),
                ("b", s => Lot("burning", 0, 5f)),
                ("c", s => Lot("held", 2, 4f)));
            LotEvent ev = e.Of(1);
            Assert.Equal(LotEventKind.Burning, ev.Kind);
            Assert.Equal(12f, ev.LandValue, 3);
        }

        [Fact]
        public void EmptyStateWithTinyLandValueGivesNothingAndACleanStateNull()
        {
            Assert.Null(Lots(("a", s => Lot("", 0, 0.4f))).Of(1));
            Assert.NotNull(Lots(("a", s => Lot("", 0, 10f))).Of(1));
            Assert.Null(Lots(("a", s => null)).Of(1));
            Assert.Null(new LotEvents(name => null).Of(1));
        }

        [Fact]
        public void TheLinesAndTheHeldAdviceOfALotEvent()
        {
            TextFormatter text = English();
            var held = new LotEvent(LotEventKind.Held, 1, 10f, "");
            IReadOnlyList<string> lines = LotEventText.Lines(held, text);
            Assert.Equal(2, lines.Count);
            Assert.Equal(text.Get(MonthKeys.Of(TextKeys.LotEventHeld, 1), 1), lines[0]);
            Assert.Equal(text.Get(TextKeys.LotEventLandValue, 10), lines[1]);

            LotListView view = LotEventText.Into(null, held, text);
            Assert.Equal(text.Get(TextKeys.LotEventHeldFix), view.Advice);
            Assert.Equal(text.Get(TextKeys.LotEventTitle), view.Title);

            LotListView burning = LotEventText.Into(null, new LotEvent(LotEventKind.Burning, 0, 0f, ""), text);
            Assert.Null(burning.Advice);
            Assert.Null(LotEventText.Into(null, null, text));
        }

        [Fact]
        public void ALotThatOnlyLosesValueDoesNotSayThereIsAFireOnIt()
        {
            TextFormatter text = English();
            LotEvent e = Lots(("a", s => Lot("", 0, 3f, "No crew arrives in time."))).Of(1);
            LotListView view = LotEventText.Into(null, e, text);
            Assert.Equal(text.Get(TextKeys.LotEventValueTitle), view.Title);   // 1.8.1: a short title, and one line only
            Assert.Equal(new[] { text.Get(TextKeys.LotEventLandValue, 3) }, view.Event);
            Assert.NotEqual(text.Get(TextKeys.LotEventTitle), view.Title);
            Assert.Null(LotEventText.Into(null, new LotEvent(LotEventKind.Other, 0, 0f, ""), text));
        }

        [Fact]
        public void AHeldLotReplacesTheAdviceOf172AndKeepsTheList()
        {
            TextFormatter text = English();
            var list = new LotListView { Title = "t", Lines = new List<LotListLine> { new() { Text = "a", Met = true } }, Advice = "old" };
            LotListView view = LotEventText.Into(list, new LotEvent(LotEventKind.Held, 4, 0f, ""), text);
            Assert.Equal("t", view.Title);
            Assert.Single(view.Lines);
            Assert.Equal(text.Get(TextKeys.LotEventHeldFix), view.Advice);
        }

        [Fact]
        public void AFailingModIsIgnoredAfterThreeFailuresUntilReset()
        {
            int calls = 0;
            LotEvents e = Lots(("bad", s => { calls++; throw new InvalidOperationException("x"); }));
            for (int i = 0; i < 3; i++)
            {
                Assert.Null(e.Of(1));
            }
            Assert.False(e.IsHeld(1));
            int before = calls;
            Assert.Null(e.Of(1));
            Assert.Equal(before, calls);   // no more calls
            e.Reset();
            Assert.Null(e.Of(1));
            Assert.True(calls > before);
        }

        // ---------- slow line hold ----------

        private static TransitLine SlowLine(float speed) => new()
        {
            Id = 5, Number = 2, Points = new[] { new MapPoint(0f, 0f, 0f), new MapPoint(1000f, 0f, 0f) },
            Stats = new TransitLineStats { LineId = 5, Users = 100, Assigned = 4, Optimal = 4, Stops = 2, LengthMeters = 1000f, Speed = speed },
        };

        private static RoadSnapshot Road() => new()
        {
            Index = 1, Start = new MapPoint(0f, 0f, 0f), Mid = new MapPoint(1500f, 0f, 0f), End = new MapPoint(3000f, 0f, 0f),
            LengthMeters = 3000f, CarLanes = 2, Flow = 0.6f, Volume = 1f,
        };

        private static TransitAdviceResult Scan(float speed, double seconds, TransitAdviceState state)
        {
            return TransitAdvisor.Evaluate(new TransitAdviceInput
            {
                Roads = new[] { Road() }, Lines = new[] { SlowLine(speed) }, CongestionPasses = 20,
                GameSeconds = seconds, State = state,
            });
        }

        private static bool LineCard(TransitAdviceResult r) => r.Cards.Any(c => c.Id.StartsWith("transit|Bus|5|", StringComparison.Ordinal));

        [Fact]
        public void ASlowSpellShorterThanThreeMinutesMakesNoCardAndALongOneDoes()
        {
            TransitAdviceResult fine = Scan(0.9f, 0, TransitAdviceState.Empty);
            TransitAdviceResult slow = Scan(0.5f, 10, fine.State);
            Assert.False(LineCard(slow));
            TransitAdviceResult later = Scan(0.5f, 100, slow.State);
            Assert.False(LineCard(later));
            TransitAdviceResult held = Scan(0.5f, 200, later.State);
            Assert.True(LineCard(held));
        }

        [Fact]
        public void ANormalSpeedAgainClearsTheSlowTime()
        {
            TransitAdviceResult fine = Scan(0.9f, 0, TransitAdviceState.Empty);
            TransitAdviceResult slow = Scan(0.5f, 10, fine.State);
            TransitAdviceResult back = Scan(0.95f, 100, slow.State);
            TransitAdviceResult again = Scan(0.5f, 200, back.State);
            Assert.False(LineCard(again));   // the 3 minutes start again at 200 s
        }

        [Theory]
        [InlineData(105.0, false)]   // 95 s: a fire
        [InlineData(189.0, false)]
        [InlineData(190.0, true)]
        public void TheHoldIsExactly180Seconds(double at, bool card)
        {
            TransitAdviceResult slow = Scan(0.5f, 10, Scan(0.9f, 0, TransitAdviceState.Empty).State);
            Assert.Equal(card, LineCard(Scan(0.5f, at, slow.State)));
        }

        [Fact]
        public void ALineAlreadySlowAtTheFirstReadShowsAtOnceAndABetterSpeedTakesItsCardAway()
        {
            TransitAdviceResult first = Scan(0.5f, 1000, TransitAdviceState.Empty);
            Assert.True(LineCard(first));
            Assert.False(LineCard(Scan(0.9f, 1010, first.State)));
        }

        [Fact]
        public void APauseAddsNoTime()
        {
            TransitAdviceResult r = Scan(0.5f, 10, Scan(0.9f, 0, TransitAdviceState.Empty).State);
            for (int i = 0; i < 50; i++)
            {
                r = Scan(0.5f, 10, r.State);
            }
            Assert.False(LineCard(r));
        }

        [Fact]
        public void ALineThatMovesAroundTheLimitKeepsItsTime()
        {
            TransitAdviceResult r = Scan(0.9f, 0, TransitAdviceState.Empty);
            r = Scan(0.78f, 10, r.State);
            r = Scan(0.82f, 100, r.State);   // Above the limit, below the margin: no card now, the time goes on
            Assert.False(LineCard(r));
            r = Scan(0.78f, 200, r.State);
            Assert.Equal(Severity.Info, r.Cards.Single(c => c.Id == "transit|Bus|5|slow").Severity);
        }

        [Fact]
        public void ALineSlowForLongThatGetsVerySlowStaysAtInfoUntilTheNewLevelHolds()
        {
            TransitAdviceResult r = Scan(0.9f, 0, TransitAdviceState.Empty);
            r = Scan(0.7f, 10, r.State);
            r = Scan(0.5f, 200, r.State);
            Assert.Equal(Severity.Info, r.Cards.Single(c => c.Id == "transit|Bus|5|slow").Severity);
            r = Scan(0.5f, 380, r.State);
            Assert.Equal(Severity.Warning, r.Cards.Single(c => c.Id == "transit|Bus|5|slow").Severity);
        }

        [Fact]
        public void WithoutTheGameClockTheOldRuleStillApplies()
        {
            // GameSeconds not set (NaN): the card shows at once, as before 1.8.0.
            var r = TransitAdvisor.Evaluate(new TransitAdviceInput
            {
                Roads = new[] { Road() }, Lines = new[] { SlowLine(0.5f) }, CongestionPasses = 20,
            });
            Assert.True(LineCard(r));
        }

        /// <summary>The game build of 2026-12-24 has no cost per rider any more: the mod divides the monthly cost of the line.</summary>
        [Theory]
        [InlineData(1000f, 40, 25f)]
        [InlineData(1000f, 0, 0f)]   // No riders: no such number
        [InlineData(0f, 40, 0f)]
        public void TheCostPerRiderIsTheCostOfTheLineBetweenItsRiders(float total, int users, float expected)
        {
            Assert.Equal(expected, new TransitLineStats { TotalCost = total, Users = users }.CostPerCommuter, 3);
        }
    }
}
