using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Transit
{
    /// <summary>
    /// 1.4.2 B6: who can take a line, as the game decides it (TrafficManager.PathfindByBus): a household tries the bus only when it
    /// has a stop within the walking reach (Manhattan) of its home and another stop of the same line within reach of its job, on
    /// another road. A line that no one can ride stays empty for ever, whatever the wait. Pure logic.
    /// </summary>
    public static class BusTrips
    {
        /// <summary>Two stops closer than this (both axes) are one place when the road of a stop is not known.</summary>
        public const float SamePlaceMeters = 3f;

        /// <summary>The working members whose home and job each have a stop of the line in reach, on two roads.</summary>
        public static int ReadyWorkers(TransitLine line, IReadOnlyList<CommuteFlow> flows, float reach)
        {
            if (line == null || flows == null || line.Stops == null || line.Stops.Count < 2)
            {
                return 0;
            }

            IReadOnlyList<MapPoint> stops = line.Stops;
            bool roadsKnown = line.StopRoads != null && line.StopRoads.Count == stops.Count;
            List<int> home = new();
            List<int> work = new();
            int ready = 0;
            foreach (CommuteFlow f in flows)
            {
                if (f.Workers <= 0)
                {
                    continue;
                }
                Near(stops, f.HomeX, f.HomeZ, reach, home);
                if (home.Count == 0)
                {
                    continue;
                }
                Near(stops, f.WorkX, f.WorkZ, reach, work);
                if (work.Count > 0 && AnyPair(home, work, stops, roadsKnown ? line.StopRoads : null))
                {
                    ready += f.Workers;
                }
            }
            return ready;
        }

        /// <summary>The ready workers of each line, by line id. Null without trips (the game data was not read).</summary>
        public static IReadOnlyDictionary<int, int> ByLine(IReadOnlyList<TransitLine> lines, IReadOnlyList<CommuteFlow> flows, float reach)
        {
            if (lines == null || flows == null)
            {
                return null;
            }
            Dictionary<int, int> result = new();
            foreach (TransitLine line in lines)
            {
                result[line.Id] = ReadyWorkers(line, flows, reach);
            }
            return result;
        }

        private static void Near(IReadOnlyList<MapPoint> stops, float x, float z, float reach, List<int> found)
        {
            found.Clear();
            for (int i = 0; i < stops.Count; i++)
            {
                if (TransitGeometry.Manhattan(x, z, stops[i].X, stops[i].Z) <= reach)
                {
                    found.Add(i);
                }
            }
        }

        private static bool AnyPair(List<int> home, List<int> work, IReadOnlyList<MapPoint> stops, IReadOnlyList<int> roads)
        {
            foreach (int h in home)
            {
                foreach (int w in work)
                {
                    if (h == w)
                    {
                        continue;
                    }
                    if (roads != null ? roads[h] != roads[w]
                        : Math.Abs(stops[h].X - stops[w].X) > SamePlaceMeters || Math.Abs(stops[h].Z - stops[w].Z) > SamePlaceMeters)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
