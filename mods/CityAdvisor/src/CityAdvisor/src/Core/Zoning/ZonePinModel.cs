using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>One zone number on the map (2.6.0 C): place 1 to 5 on its street side.</summary>
    public sealed record ZonePin(string Label, float X, float Y, float Z);

    /// <summary>The zone numbers of the open class's answer. Only a list of places has numbers. Pure.</summary>
    public static class ZonePinModel
    {
        public static IReadOnlyList<ZonePin> Of(ZoneAnswer answer)
        {
            if (answer == null || answer.State != ZoneAnswerState.Places || answer.Places == null)
            {
                return new List<ZonePin>();
            }
            return answer.Places.Take(ZoneAnswer.MaxPlaces)
                .Select((p, i) => new ZonePin((i + 1).ToString(), (float)p.Side.At.X, p.Side.Y, (float)p.Side.At.Z))
                .ToList();
        }
    }
}
