using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.6.0 C: the zone numbers of the map.</summary>
    public class V260ZonePinTests
    {
        [Fact]
        public void OnlyAListOfPlacesHasNumbers()
        {
            Assert.Empty(ZonePinModel.Of(null));
            Assert.Empty(ZonePinModel.Of(new ZoneAnswer { State = ZoneAnswerState.Reading }));
            Assert.Empty(ZonePinModel.Of(new ZoneAnswer { State = ZoneAnswerState.FixLots }));
        }

        [Fact]
        public void PlacesAreNumberedFromOneAndAtMostFive()
        {
            var places = new List<ZonePlace>();
            for (int i = 0; i < 7; i++)
            {
                places.Add(new ZonePlace { Side = new ZoneSide { StreetId = i, At = new ZonePoint(i, i + 1), Y = 2f } });
            }
            var answer = new ZoneAnswer { State = ZoneAnswerState.Places, Places = places };
            List<ZonePin> pins = ZonePinModel.Of(answer).ToList();
            Assert.Equal(5, pins.Count);
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, pins.Select(p => p.Label).ToArray());
            Assert.Equal(1f, pins[1].X);
            Assert.Equal(2f, pins[1].Z);
        }
    }
}
