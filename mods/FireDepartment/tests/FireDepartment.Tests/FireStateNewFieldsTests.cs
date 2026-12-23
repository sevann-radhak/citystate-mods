using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireStateNewFieldsTests
    {
        private const int CityMonth = 7;
        private const int CityDay = 12;

        // A file of version 1.1.0: no crews, no level, no chain, no busy units, no scars, no pressure and no clock.
        private const string Version110 = "{\"format\":1,\"month\":7,\"day\":12,\"buildings\":500,"
            + "\"active\":[{\"lot\":9,\"x\":1.5,\"z\":-2,\"builtMonth\":4,\"station\":2,\"arrival\":70.5,\"control\":56,"
            + "\"limit\":106,\"willBeSaved\":false,\"noCover\":0,\"elapsed\":70.5,\"phase\":1}]}";

        private const string CrewText = "{\"station\":3,\"engines\":1,\"ladders\":0,\"departure\":0,\"arrival\":33}";

        private static ActiveFire BurningFire(int lot)
        {
            FireForecast forecast = FireRules.Forecast(1000.0, 117.5, 2, 25.0, NoCover.None);
            var fire = new ActiveFire(lot, 1.5f, -2f, 4, 2, forecast);
            fire.Advance(70.5);
            return fire;
        }

        // One active fire in a file of the current date, with extra fields of the fire.
        private static string OneFire(string fields)
        {
            return "{\"format\":1,\"month\":7,\"day\":12,\"active\":[{\"lot\":9,\"arrival\":33,\"control\":14,\"limit\":106,"
                + "\"willBeSaved\":true,\"noCover\":0,\"elapsed\":0,\"phase\":0," + fields + "}]}";
        }

        [Fact]
        public void Version_110_text_reads_without_a_problem_and_gets_one_engine_of_the_station()
        {
            FireState state = FireState.FromJson(Version110, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);

            Assert.Single(state.Active);
            ActiveFire fire = state.Active[0];
            Assert.Equal(FireLevel.Moderate, fire.Level);
            Assert.Equal(1, fire.Chain);
            Assert.False(fire.AllBusy);
            Assert.False(fire.SpreadChecked);

            Assert.Single(fire.Crews);
            Crew crew = fire.Crews[0];
            Assert.Equal(2, crew.Station);
            Assert.Equal(1, crew.Engines);
            Assert.Equal(0, crew.Ladders);
            Assert.Equal(0.0, crew.Departure, 9);
            Assert.Equal(70.5, crew.Arrival, 9);
        }

        [Fact]
        public void New_fields_round_trip()
        {
            var state = new FireState();
            state.Clock = 250.5;
            state.Pressure.Load(1.75);
            state.Scars.Add(new Scar(1.5f, -2f, 5));
            state.History.CountPutOut(5);
            state.Fleet.Send(2, true, 300.0);
            state.Fleet.Send(3, false, 200.0); // home before the clock: not saved

            var crews = new[] { new Crew(2, 2, 1, 0.0, 33.0), new Crew(3, 1, 0, 10.0, 40.0) };
            state.Active.Add(BurningFire(9).With(FireLevel.Large, 2, crews, true, true));

            string json = state.ToJson(CityMonth, CityDay);
            FireState back = FireState.FromJson(json, CityMonth, CityDay, out string problem);
            Assert.Equal(string.Empty, problem);

            Assert.Equal(250.5, back.Clock, 9);
            Assert.Equal(1.75, back.Pressure.Value, 9);
            Assert.Single(back.Scars.Places);
            Assert.Equal(5, back.Scars.Places[0].Month);
            Assert.Equal(1, back.History.Last12Months(5).PutOut);

            Assert.Single(back.Fleet.Busy);
            Assert.Equal(2, back.Fleet.Busy[0].Station);
            Assert.True(back.Fleet.Busy[0].Ladder);
            Assert.Equal(300.0, back.Fleet.Busy[0].Until, 9);

            ActiveFire fire = back.Active[0];
            Assert.Equal(FireLevel.Large, fire.Level);
            Assert.Equal(2, fire.Chain);
            Assert.True(fire.AllBusy);
            Assert.True(fire.SpreadChecked);
            Assert.Equal(2, fire.Crews.Count);
            Assert.Equal(2, fire.Crews[0].Station);
            Assert.Equal(2, fire.Crews[0].Engines);
            Assert.Equal(1, fire.Crews[0].Ladders);
            Assert.Equal(0.0, fire.Crews[0].Departure, 9);
            Assert.Equal(33.0, fire.Crews[0].Arrival, 9);
            Assert.Equal(3, fire.Crews[1].Station);
            Assert.Equal(10.0, fire.Crews[1].Departure, 9);
            Assert.Equal(40.0, fire.Crews[1].Arrival, 9);

            Assert.Equal(json, back.ToJson(CityMonth, CityDay));
        }

        [Fact]
        public void Level_99_is_limited_to_extreme()
        {
            FireState state = FireState.FromJson(OneFire("\"level\":99"), CityMonth, CityDay, out _);
            Assert.Equal(FireLevel.Extreme, state.Active[0].Level);
        }

        [Fact]
        public void Negative_level_is_limited_to_small()
        {
            FireState state = FireState.FromJson(OneFire("\"level\":-4"), CityMonth, CityDay, out _);
            Assert.Equal(FireLevel.Small, state.Active[0].Level);
        }

        [Fact]
        public void Chain_minus_5_is_limited_to_1()
        {
            FireState state = FireState.FromJson(OneFire("\"chain\":-5"), CityMonth, CityDay, out _);
            Assert.Equal(1, state.Active[0].Chain);
        }

        [Fact]
        public void Chain_99_is_limited_to_the_longest_chain()
        {
            FireState state = FireState.FromJson(OneFire("\"chain\":99"), CityMonth, CityDay, out _);
            Assert.Equal(Spread.MaxChain, state.Active[0].Chain);
        }

        [Fact]
        public void Ten_crews_keep_only_the_first_two()
        {
            string crews = string.Join(",", Enumerable.Repeat(CrewText, 10));
            FireState state = FireState.FromJson(OneFire("\"crews\":[" + crews + "]"), CityMonth, CityDay, out _);
            Assert.Equal(2, state.Active[0].Crews.Count);
        }

        [Fact]
        public void Text_for_pressure_takes_the_start_value()
        {
            FireState state = FireState.FromJson("{\"format\":1,\"month\":7,\"day\":12,\"pressure\":\"high\"}", CityMonth, CityDay, out _);
            Assert.Equal(1.0, state.Pressure.Value, 9);
        }

        [Fact]
        public void Negative_station_in_a_crew_drops_the_crew()
        {
            string crew = "{\"station\":-3,\"engines\":1,\"ladders\":0,\"departure\":0,\"arrival\":33}";
            FireState state = FireState.FromJson(OneFire("\"crews\":[" + crew + "]"), CityMonth, CityDay, out _);
            Assert.Empty(state.Active[0].Crews);
        }

        [Fact]
        public void Crew_with_wrong_numbers_is_limited()
        {
            string crew = "{\"station\":2,\"engines\":99,\"ladders\":-4,\"departure\":\"soon\",\"arrival\":33}";
            FireState state = FireState.FromJson(OneFire("\"crews\":[" + crew + "]"), CityMonth, CityDay, out _);

            Assert.Single(state.Active[0].Crews);
            Crew c = state.Active[0].Crews[0];
            Assert.Equal(3, c.Engines);
            Assert.Equal(0, c.Ladders);
            Assert.Equal(0.0, c.Departure, 9);
        }
    }
}
