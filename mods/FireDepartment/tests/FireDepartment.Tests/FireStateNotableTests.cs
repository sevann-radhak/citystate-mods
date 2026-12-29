using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireStateNotableTests
    {
        private const int CityMonth = 20;
        private const int CityDay = 1;

        // A file without the "notable" list and without the "landmark" field.
        private const string OlderFile = "{\"format\":1,\"month\":7,\"day\":12,\"buildings\":500,\"clock\":10," +
            "\"history\":{\"months\":[],\"events\":[{\"month\":5,\"outcome\":1,\"reason\":0,\"x\":1,\"z\":2,\"kind\":1}],\"fires\":[],\"held\":[]}}";

        [Fact]
        public void Notable_round_trip_keeps_the_landmark_flag()
        {
            var state = new FireState();
            state.History.AddEvent(new FireEvent(14, FireOutcome.Lost, NoCover.NoStation, 1f, 2f, BuildingKind.Factory));
            state.History.AddEvent(new FireEvent(15, FireOutcome.Saved, NoCover.None, 3f, 4f, BuildingKind.Office, true));

            FireState back = FireState.FromJson(state.ToJson(CityMonth, CityDay), CityMonth, CityDay, out string problem);

            Assert.Equal(string.Empty, problem);
            Assert.Equal(2, back.History.Notable.Count);
            Assert.Equal(15, back.History.Notable[0].Month);
            Assert.True(back.History.Notable[0].Landmark);
            Assert.Equal(14, back.History.Notable[1].Month);
            Assert.False(back.History.Notable[1].Landmark);
            Assert.Equal(BuildingKind.Factory, back.History.Notable[1].Kind);
        }

        [Fact]
        public void Only_lost_and_landmark_fires_are_saved_as_notable()
        {
            var state = new FireState();
            state.History.AddEvent(new FireEvent(14, FireOutcome.Saved, NoCover.None, 1f, 2f, BuildingKind.Home));

            FireState back = FireState.FromJson(state.ToJson(CityMonth, CityDay), CityMonth, CityDay, out _);

            Assert.Empty(back.History.Notable);
            Assert.Single(back.History.Events);
        }

        [Fact]
        public void Notable_is_at_most_30_after_a_round_trip()
        {
            var state = new FireState();
            for (int month = 1; month <= 35; month++)
            {
                state.History.AddEvent(new FireEvent(month, FireOutcome.Lost, NoCover.None, 1f, 2f, BuildingKind.Home));
            }

            FireState back = FireState.FromJson(state.ToJson(CityMonth, CityDay), CityMonth, CityDay, out _);

            Assert.Equal(30, back.History.Notable.Count);
            Assert.Equal(35, back.History.Notable[0].Month);
        }

        [Fact]
        public void An_older_file_without_notable_loads_with_an_empty_list()
        {
            FireState state = FireState.FromJson(OlderFile, 7, 12, out string problem);

            Assert.Equal(string.Empty, problem);
            Assert.Empty(state.History.Notable);
            Assert.Single(state.History.Events);
            Assert.False(state.History.Events[0].Landmark);
        }

        [Fact]
        public void Format_is_still_1()
        {
            Assert.Equal(1, FireState.Format);
        }
    }
}
