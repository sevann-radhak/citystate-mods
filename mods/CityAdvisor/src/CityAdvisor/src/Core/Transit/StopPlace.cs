using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>One kerb point where one or more lines stop. The map hover card of a stop reads it.</summary>
    public sealed record StopPlace(float X, float Y, float Z, IReadOnlyList<TransitLine> Lines);

    /// <summary>Groups the stops of the lines into places. Pure logic, no game types.</summary>
    public static class StopPlaces
    {
        /// <summary>Stops of several lines at the same kerb point are one place.</summary>
        public const float CellMeters = 3f;

        /// <summary>
        /// One place per kerb point, at the first stop seen there. Lines are in the order of the input, once each.
        /// Empty input: empty list.
        /// </summary>
        public static IReadOnlyList<StopPlace> Of(IEnumerable<TransitLine> lines)
        {
            List<StopPlace> result = new();
            if (lines == null)
            {
                return result;
            }

            // A stop within 3 m (on both axes) of a place joins it: a grid would split two stops that lie across a cell edge.
            // The scan is quadratic in the places, once per scan; a city has a few hundred.
            List<(float X, float Y, float Z, List<TransitLine> Lines)> places = new();
            foreach (TransitLine line in lines)
            {
                foreach (MapPoint stop in line.Stops)
                {
                    List<TransitLine> served = null;
                    foreach ((float x, float y, float z, List<TransitLine> lineList) in places)
                    {
                        if (Math.Abs(x - stop.X) <= CellMeters && Math.Abs(z - stop.Z) <= CellMeters)
                        {
                            served = lineList;
                            break;
                        }
                    }
                    if (served == null)
                    {
                        served = new List<TransitLine>();
                        places.Add((stop.X, stop.Y, stop.Z, served));
                    }
                    if (!served.Contains(line))
                    {
                        served.Add(line);
                    }
                }
            }

            foreach ((float x, float y, float z, List<TransitLine> served) in places)
            {
                result.Add(new StopPlace(x, y, z, served));
            }
            return result;
        }
    }
}
