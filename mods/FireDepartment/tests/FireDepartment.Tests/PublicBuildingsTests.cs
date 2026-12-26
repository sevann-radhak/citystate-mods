using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class PublicBuildingsTests
    {
        private const int CityMonth = 7;
        private const int CityDay = 12;

        private static readonly double[] Rolls = { 0.0, 0.05, 0.2, 0.5, 0.8, 0.95, 0.999 };

        // Vehicle type ids of a fire, in order, for comparing two kinds.
        private static List<string> VehicleIds(BuildingKind kind, int floors, int engines, int ladders)
        {
            return Vehicles.For(new FireCall(kind, floors, engines, ladders)).Select(v => v.Id).ToList();
        }

        [Fact]
        public void Public_kind_is_4_and_comes_after_the_private_kinds()
        {
            Assert.Equal(4, (int)BuildingKind.Public);
            Assert.True((int)BuildingKind.Public > (int)BuildingKind.Factory);
        }

        [Fact]
        public void Only_the_public_kind_is_public()
        {
            Assert.True(PublicBuildings.IsPublic(BuildingKind.Public));
            Assert.False(PublicBuildings.IsPublic(BuildingKind.Home));
            Assert.False(PublicBuildings.IsPublic(BuildingKind.Shop));
            Assert.False(PublicBuildings.IsPublic(BuildingKind.Office));
            Assert.False(PublicBuildings.IsPublic(BuildingKind.Factory));
        }

        [Theory]
        [InlineData(BuildingKind.Public, false)]
        [InlineData(BuildingKind.Home, true)]
        [InlineData(BuildingKind.Shop, true)]
        [InlineData(BuildingKind.Office, true)]
        [InlineData(BuildingKind.Factory, true)]
        public void Only_a_public_building_can_not_be_lost(BuildingKind kind, bool expected)
        {
            Assert.Equal(expected, PublicBuildings.CanBeLost(kind));
        }

        [Theory]
        [InlineData(FireOutcome.Lost, FireOutcome.Damaged)]
        [InlineData(FireOutcome.Damaged, FireOutcome.Damaged)]
        [InlineData(FireOutcome.Saved, FireOutcome.Saved)]
        public void Public_building_is_never_lost(FireOutcome given, FireOutcome expected)
        {
            Assert.Equal(expected, PublicBuildings.Outcome(BuildingKind.Public, given));
        }

        [Theory]
        [InlineData(BuildingKind.Home)]
        [InlineData(BuildingKind.Shop)]
        [InlineData(BuildingKind.Office)]
        [InlineData(BuildingKind.Factory)]
        public void Private_building_outcome_is_unchanged(BuildingKind kind)
        {
            Assert.Equal(FireOutcome.Lost, PublicBuildings.Outcome(kind, FireOutcome.Lost));
            Assert.Equal(FireOutcome.Damaged, PublicBuildings.Outcome(kind, FireOutcome.Damaged));
            Assert.Equal(FireOutcome.Saved, PublicBuildings.Outcome(kind, FireOutcome.Saved));
        }

        [Fact]
        public void Public_building_is_never_a_spread_target()
        {
            Assert.False(PublicBuildings.IsSpreadTarget(BuildingKind.Public));
        }

        [Theory]
        [InlineData(BuildingKind.Home)]
        [InlineData(BuildingKind.Shop)]
        [InlineData(BuildingKind.Office)]
        [InlineData(BuildingKind.Factory)]
        public void Private_building_is_a_spread_target(BuildingKind kind)
        {
            Assert.True(PublicBuildings.IsSpreadTarget(kind));
        }

        [Fact]
        public void Public_building_has_the_weight_of_a_home()
        {
            Assert.Equal(FireRules.Weight(BuildingKind.Home), FireRules.Weight(BuildingKind.Public));
            Assert.Equal(1.0, FireRules.Weight(BuildingKind.Public));
        }

        [Fact]
        public void Risk_weight_of_a_public_building_is_one_for_every_input()
        {
            double[] estateShares = { double.NaN, -1.0, 0.0, 0.5, 1.0, 2.0 };
            double[] educations = { double.NaN, -20.0, 0.0, 50.0, 100.0, 150.0 };
            foreach (double estateShare in estateShares)
            {
                foreach (double education in educations)
                {
                    foreach (bool muchTrash in new[] { false, true })
                    {
                        Assert.Equal(1.0, Risk.Weight(BuildingKind.Public, estateShare, education, muchTrash));
                    }
                }
            }
        }

        [Fact]
        public void Fire_level_of_a_public_building_is_drawn_like_an_office()
        {
            foreach (int floors in new[] { 1, 4, 8, 12, 20 })
            {
                foreach (double roll in Rolls)
                {
                    Assert.Equal(
                        FireLevels.DrawSerious(BuildingKind.Office, floors, roll),
                        FireLevels.DrawSerious(BuildingKind.Public, floors, roll));
                }
            }
        }

        [Theory]
        [InlineData(0.1)]
        [InlineData(0.5)]
        [InlineData(0.9)]
        public void Drawn_fire_level_of_a_public_building_matches_an_office(double value)
        {
            var publicDice = new FixedDice(value);
            var officeDice = new FixedDice(value);
            Assert.Equal(
                FireLevels.Draw(BuildingKind.Office, 6, officeDice),
                FireLevels.Draw(BuildingKind.Public, 6, publicDice));
            Assert.Equal(2, publicDice.Calls);
        }

        [Fact]
        public void Spread_chance_of_a_public_building_is_that_of_other_buildings()
        {
            Assert.Equal(Spread.Chance(BuildingKind.Office), Spread.Chance(BuildingKind.Public));
            Assert.Equal(Spread.Chance(BuildingKind.Home), Spread.Chance(BuildingKind.Public));
            Assert.NotEqual(Spread.Chance(BuildingKind.Factory), Spread.Chance(BuildingKind.Public));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 0)]
        [InlineData(0, 1)]
        [InlineData(2, 1)]
        [InlineData(3, 2)]
        public void Vehicles_of_a_public_fire_are_those_of_an_office(int engines, int ladders)
        {
            Assert.Equal(
                VehicleIds(BuildingKind.Office, 5, engines, ladders),
                VehicleIds(BuildingKind.Public, 5, engines, ladders));
        }

        [Fact]
        public void A_saved_lost_public_event_reads_back_as_damaged()
        {
            string json = "{\"format\":1,\"month\":7,\"day\":12,\"history\":{\"events\":[{\"month\":5,\"outcome\":1,\"reason\":0,\"x\":1.5,\"z\":-2.5,\"kind\":4}]}}";
            FireState state = FireState.FromJson(json, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);
            Assert.Equal(BuildingKind.Public, state.History.Events[0].Kind);
            Assert.Equal(FireOutcome.Damaged, state.History.Events[0].Outcome);
        }

        [Fact]
        public void A_saved_lost_private_event_stays_lost()
        {
            string json = "{\"format\":1,\"month\":7,\"day\":12,\"history\":{\"events\":[{\"month\":5,\"outcome\":1,\"reason\":0,\"x\":1.5,\"z\":-2.5,\"kind\":3}]}}";
            FireState state = FireState.FromJson(json, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);
            Assert.Equal(BuildingKind.Factory, state.History.Events[0].Kind);
            Assert.Equal(FireOutcome.Lost, state.History.Events[0].Outcome);
        }

        [Fact]
        public void Public_kind_is_read_back_from_a_saved_file()
        {
            string json = "{\"format\":1,\"month\":7,\"day\":12,\"history\":{\"events\":[{\"month\":5,\"outcome\":2,\"reason\":0,\"x\":1.5,\"z\":-2.5,\"kind\":4}]}}";
            FireState state = FireState.FromJson(json, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);
            Assert.Equal(BuildingKind.Public, state.History.Events[0].Kind);
            Assert.Equal(FireOutcome.Damaged, state.History.Events[0].Outcome);
        }

        [Fact]
        public void Save_round_trip_keeps_a_public_event()
        {
            var state = new FireState();
            state.Buildings = 1200;
            state.History.AddEvent(new FireEvent(6, FireOutcome.Damaged, NoCover.StationClosed, 3.0f, -4.5f, BuildingKind.Public));
            state.History.AddEvent(new FireEvent(5, FireOutcome.Lost, NoCover.None, 1.0f, 2.0f, BuildingKind.Factory));

            string json = state.ToJson(CityMonth, CityDay);
            Assert.Contains("\"kind\":4", json);

            FireState back = FireState.FromJson(json, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);
            // The newest event is first: the factory was added last.
            Assert.Equal(BuildingKind.Factory, back.History.Events[0].Kind);
            Assert.Equal(BuildingKind.Public, back.History.Events[1].Kind);
            Assert.Equal(FireOutcome.Damaged, back.History.Events[1].Outcome);
            Assert.Equal(NoCover.StationClosed, back.History.Events[1].Reason);
            Assert.Equal(json, back.ToJson(CityMonth, CityDay));
        }
    }
}
