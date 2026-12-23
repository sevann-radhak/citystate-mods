using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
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
            int first = 0;
            OutsideFleet f = Fleet(
                ("a", s => List(Truck(1, s, destination: 5))),
                ("b", s => List(Truck(1, s, destination: 6))));
            var reads = f.Read(new[] { 3 }, FleetKind.Fire);
            Assert.Equal(2, reads.Count);
            first = reads[0].AgentIndex;
            Assert.NotEqual(reads[0].AgentIndex, reads[1].AgentIndex);
            Assert.Equal(OutsideFleet.FirstIndex, Math.Min(reads[0].AgentIndex, reads[1].AgentIndex));

            // The same truck takes another fire: same number.
            OutsideFleet g = Fleet(("a", s => List(Truck(1, s, destination: 9))));
            Assert.Equal(first, g.Read(new[] { 3 }, FleetKind.Fire)[0].AgentIndex);
            Assert.Equal(first, g.Read(new[] { 3 }, FleetKind.Fire)[0].AgentIndex);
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
    }
}
