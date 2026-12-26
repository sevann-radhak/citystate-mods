using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireStateBrickStationsTests
    {
        private const int CityMonth = 7;
        private const int CityDay = 12;

        // A file that has no brick stations: the fields of version 1.4.0 with one building and one active fire.
        private const string Plain = "{\"format\":1,\"month\":7,\"day\":12,\"buildings\":500,\"clock\":12.5,"
            + "\"damages\":[{\"lot\":3,\"built\":2,\"month\":6,\"share\":0.4}],"
            + "\"active\":[{\"lot\":9,\"x\":1.5,\"z\":-2,\"builtMonth\":4,\"station\":2,\"arrival\":70.5,\"control\":56,"
            + "\"limit\":106,\"willBeSaved\":false,\"noCover\":0,\"elapsed\":70.5,\"phase\":1}]}";

        private static string WithBricks(string bricks)
        {
            return Plain.Substring(0, Plain.Length - 1) + ",\"brickStations\":[" + bricks + "]}";
        }

        [Fact]
        public void Brick_stations_round_trip_in_their_order()
        {
            var state = new FireState();
            state.MergeBrickStations(new[] { new BrickStation(5, 2), new BrickStation(17, 8) });

            string json = state.ToJson(CityMonth, CityDay);
            FireState back = FireState.FromJson(json, CityMonth, CityDay, out string problem);

            Assert.Equal(string.Empty, problem);
            Assert.Equal(1, FireState.Format);
            Assert.Contains("\"format\":1", json);
            Assert.Equal(2, back.BrickStations.Count);
            Assert.Equal(5, back.BrickStations[0].Lot);
            Assert.Equal(2, back.BrickStations[0].BuiltMonth);
            Assert.Equal(17, back.BrickStations[1].Lot);
            Assert.Equal(8, back.BrickStations[1].BuiltMonth);
            Assert.Equal(json, back.ToJson(CityMonth, CityDay));
        }

        [Fact]
        public void Empty_list_is_not_written()
        {
            var state = new FireState();

            string json = state.ToJson(CityMonth, CityDay);

            Assert.DoesNotContain("brickStations", json);
        }

        [Fact]
        public void File_without_the_field_reads_with_an_empty_list()
        {
            FireState state = FireState.FromJson(Plain, CityMonth, CityDay, out string problem);

            Assert.Equal(string.Empty, problem);
            Assert.Empty(state.BrickStations);
            Assert.Equal(500, state.Buildings);
            Assert.Single(state.Active);
            Assert.Single(state.Damages.Lots);
        }

        [Fact]
        public void Broken_entries_are_skipped()
        {
            string text = WithBricks("\"text\",{\"lot\":-1,\"built\":3},{\"built\":3},{\"lot\":\"x\",\"built\":2},"
                + "{\"lot\":4},{\"lot\":4.5,\"built\":2},{\"lot\":6,\"built\":-2},[1,2],{\"lot\":5,\"built\":6}");

            FireState state = FireState.FromJson(text, CityMonth, CityDay, out string problem);

            Assert.Equal(string.Empty, problem);
            Assert.Single(state.BrickStations);
            Assert.Equal(5, state.BrickStations[0].Lot);
            Assert.Equal(6, state.BrickStations[0].BuiltMonth);
        }

        [Fact]
        public void Brick_stations_are_kept_for_another_date()
        {
            string text = WithBricks("{\"lot\":5,\"built\":6}").Replace("\"month\":7,\"day\":12", "\"month\":8,\"day\":1");

            FireState state = FireState.FromJson(text, CityMonth, CityDay, out string problem);

            Assert.NotEqual(string.Empty, problem);
            Assert.Empty(state.Active);
            Assert.Single(state.BrickStations);
        }

        [Fact]
        public void Merge_keeps_the_older_records_and_adds_only_new_pairs()
        {
            var state = new FireState();
            state.MergeBrickStations(new[] { new BrickStation(1, 2), new BrickStation(3, 4) });

            state.MergeBrickStations(new[] { new BrickStation(1, 2), new BrickStation(3, 9), new BrickStation(-1, 0), new BrickStation(3, 4) });

            Assert.Equal(3, state.BrickStations.Count);
            Assert.Equal(new[] { 1, 3, 3 }, state.BrickStations.Select(b => b.Lot).ToArray());
            Assert.Equal(new[] { 2, 4, 9 }, state.BrickStations.Select(b => b.BuiltMonth).ToArray());
        }

        [Fact]
        public void Text_with_brick_stations_reads_like_text_without_them_for_the_1_4_0_fields()
        {
            // The reader of 1.4.0 reads the same keys and ignores the others: the rest of the state is the same.
            FireState without = FireState.FromJson(Plain, CityMonth, CityDay, out _);
            FireState with = FireState.FromJson(WithBricks("{\"lot\":5,\"built\":6}"), CityMonth, CityDay, out string problem);
            with.BrickStations.Clear();

            Assert.Equal(string.Empty, problem);
            Assert.Equal(without.ToJson(CityMonth, CityDay), with.ToJson(CityMonth, CityDay));
        }
    }
}
