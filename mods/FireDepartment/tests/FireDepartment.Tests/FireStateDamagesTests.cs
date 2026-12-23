using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireStateDamagesTests
    {
        private const int CityMonth = 7;
        private const int CityDay = 12;

        // A file of version 1.2.0: no damages list.
        private const string Version120 = "{\"format\":1,\"month\":7,\"day\":12,\"buildings\":500,\"clock\":10}";

        [Fact]
        public void Damages_round_trip()
        {
            var state = new FireState();
            state.Damages.Add(new DamagedLot(7, 40, 3, 0.5));

            string json = state.ToJson(CityMonth, CityDay);
            FireState back = FireState.FromJson(json, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);

            Assert.Single(back.Damages.Lots);
            DamagedLot d = back.Damages.Lots[0];
            Assert.Equal(7, d.Lot);
            Assert.Equal(40, d.BuiltMonth);
            Assert.Equal(3, d.Month);
            Assert.Equal(0.5, d.Share, 9);
            Assert.Equal(json, back.ToJson(CityMonth, CityDay));
        }

        [Fact]
        public void Damages_are_kept_when_the_date_is_another()
        {
            var state = new FireState();
            state.Damages.Add(new DamagedLot(7, 40, 3, 0.5));
            string json = state.ToJson(CityMonth, CityDay);

            FireState back = FireState.FromJson(json, 8, CityDay, out string problem);
            Assert.NotEqual(string.Empty, problem);
            Assert.Single(back.Damages.Lots);
        }

        [Fact]
        public void A_file_of_1_2_0_gives_an_empty_list()
        {
            FireState state = FireState.FromJson(Version120, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);
            Assert.Empty(state.Damages.Lots);
        }

        [Fact]
        public void Broken_entries_are_skipped_and_the_share_is_limited()
        {
            string text = "{\"format\":1,\"month\":7,\"day\":12,\"damages\":["
                + "5,"
                + "{\"lot\":-1,\"built\":1,\"month\":2,\"share\":0.5},"
                + "{\"lot\":4,\"built\":1,\"share\":0.5},"
                + "{\"lot\":6,\"built\":1,\"month\":2,\"share\":\"big\"},"
                + "{\"lot\":8,\"built\":3,\"month\":2,\"share\":2.5},"
                + "{\"lot\":9,\"built\":3,\"month\":2,\"share\":-0.3},"
                + "{\"lot\":10,\"month\":2,\"share\":0.5}"
                + "]}";

            FireState state = FireState.FromJson(text, CityMonth, CityDay, out _);

            Assert.Equal(2, state.Damages.Lots.Count);

            DamagedLot capped = state.Damages.Lots.Single(d => d.Lot == 8);
            Assert.Equal(3, capped.BuiltMonth);
            Assert.Equal(2, capped.Month);
            Assert.Equal(1.0, capped.Share, 9);

            DamagedLot noBuilt = state.Damages.Lots.Single(d => d.Lot == 10);
            Assert.Equal(0, noBuilt.BuiltMonth);
            Assert.Equal(0.5, noBuilt.Share, 9);
        }

        [Fact]
        public void Empty_list_gives_no_damages()
        {
            FireState state = FireState.FromJson("{\"format\":1,\"month\":7,\"day\":12,\"damages\":[]}", CityMonth, CityDay, out _);
            Assert.Empty(state.Damages.Lots);
        }
    }
}
