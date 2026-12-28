using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The save of a real landmark: its lot, the version 3 file and the old versions.</summary>
    public class LandmarkSaveTests
    {
        private static LandmarkLot Lot()
        {
            return new LandmarkLot { Index = 7, X = 120.5f, Z = -33f, Kind = "shops", MinFloors = 2, MaxFloors = 6, Low = true, High = false, Closed = false };
        }

        private static double VersionOf(string text)
        {
            return (double)((Dictionary<string, object>)Json.Parse(text))["version"];
        }

        [Fact]
        public void A_lot_survives_a_round_trip_and_the_file_is_version_3()
        {
            var state = new RewardsState { Path = "commerce" };
            state.Wonders.Add(new WonderRecord { Id = "market", StartMonth = 10, Lot = Lot() });
            string text = RewardsSave.Write(state);
            Assert.Equal(3.0, VersionOf(text));

            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error), error);
            LandmarkLot lot = back.Wonders[0].Lot;
            Assert.NotNull(lot);
            Assert.Equal(7, lot.Index);
            Assert.Equal(120.5f, lot.X);
            Assert.Equal(-33f, lot.Z);
            Assert.Equal("shops", lot.Kind);
            Assert.Equal(2, lot.MinFloors);
            Assert.Equal(6, lot.MaxFloors);
            Assert.True(lot.Low);
            Assert.False(lot.High);
            Assert.False(lot.Closed);
        }

        [Fact]
        public void A_record_without_a_lot_is_still_version_2_and_no_record_is_version_1()
        {
            var state = new RewardsState();
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = -1 });
            Assert.Equal(2.0, VersionOf(RewardsSave.Write(state)));
            Assert.Equal(1.0, VersionOf(RewardsSave.Write(new RewardsState())));
        }

        [Theory]
        [InlineData("\"index\":-1")]
        [InlineData("\"minFloors\":256")]
        [InlineData("\"kind\":\"\"")]
        [InlineData("\"minFloors\":5,\"maxFloors\":2")]
        public void A_bad_lot_value_refuses_the_file_with_the_id_and_keeps_the_text(string bad)
        {
            string text = "{\"format\":\"city-rewards\",\"version\":3,\"wonders\":[{\"id\":\"factory\",\"startMonth\":-1,\"lot\":{" +
                "\"index\":3,\"x\":1,\"z\":2,\"kind\":\"industry\",\"minFloors\":1,\"maxFloors\":4,\"low\":true,\"high\":false,\"closed\":false}}]}";
            text = text.Replace("\"index\":3", bad.Contains("index") ? bad : "\"index\":3");
            text = text.Replace("\"minFloors\":1,\"maxFloors\":4", bad.Contains("Floors") || bad.Contains("kind") ? bad : "\"minFloors\":1,\"maxFloors\":4");
            text = text.Replace("\"kind\":\"industry\"", bad.Contains("kind") ? bad : "\"kind\":\"industry\"");

            RewardsState state;
            string error;
            Assert.False(RewardsSave.TryRead(text, out state, out error));
            Assert.Contains("factory", error);
            Assert.Equal(text, state.Unreadable);
        }

        [Fact]
        public void A_version_1_and_2_file_reads_without_a_lot()
        {
            string text = "{\"format\":\"city-rewards\",\"version\":2,\"wonders\":[{\"id\":\"obelisk\",\"startMonth\":-1}]}";
            RewardsState state;
            string error;
            Assert.True(RewardsSave.TryRead(text, out state, out error), error);
            Assert.Null(state.Wonders[0].Lot);
        }

        [Fact]
        public void Release_brings_a_version_3_state_back_to_version_2_or_1()
        {
            var state = new RewardsState();
            state.Wonders.Add(new WonderRecord { Id = "market", StartMonth = 0, Lot = Lot() });
            Assert.Equal(3.0, VersionOf(RewardsSave.Write(state)));
            LandmarkRules.Release(state, "market");
            Assert.Equal(1.0, VersionOf(RewardsSave.Write(state)));
        }
    }
}
