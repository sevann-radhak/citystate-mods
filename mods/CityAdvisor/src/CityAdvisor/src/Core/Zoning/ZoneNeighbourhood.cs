using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Coverage;

namespace CityAdvisor.src.Core.Zoning
{
    /// <summary>A home for the neighbours of a side. Pure: the glue fills it from the game's values.</summary>
    public sealed class ZoneHome
    {
        public ZonePoint At;

        /// <summary>People who live in the home.</summary>
        public int Residents;

        /// <summary>Average commute of the home. 0 or less: not counted.</summary>
        public float CommuteSeconds;

        /// <summary>Workers minus employed people of the home.</summary>
        public int Unemployed;

        /// <summary>Users of the elementary school service of the home (its need), and whether it has none.</summary>
        public float ElementaryUsers;
        public bool ElementaryUncovered;

        /// <summary>Users of the hospital service of the home (its need), and whether it has none.</summary>
        public float HospitalUsers;
        public bool HospitalUncovered;
    }

    /// <summary>
    /// The neighbours of a point, from the homes of the city (2.6.0 A2). Built once for each analysis and used for every side.
    /// Distances: 150 m for the homes near, 400 m for the unemployed, 600 m for the residents.
    /// </summary>
    public sealed class ZoneNeighbourhood
    {
        public const double NearMeters = 150;
        public const double JobsMeters = 400;
        public const double PeopleMeters = 600;

        /// <summary>Fewer homes near than this: the shares and the commute are null.</summary>
        public const int MinHomes = 3;

        private readonly IReadOnlyList<ZoneHome> homes;
        private readonly PointGrid near;
        private readonly PointGrid far;

        public ZoneNeighbourhood(IReadOnlyList<ZoneHome> homes)
        {
            this.homes = homes ?? Array.Empty<ZoneHome>();
            var xs = new List<float>(this.homes.Count);
            var zs = new List<float>(this.homes.Count);
            foreach (ZoneHome h in this.homes)
            {
                xs.Add((float)h.At.X);
                zs.Add((float)h.At.Z);
            }
            // A grid cell as large as the radius: the 3 x 3 cells around a place hold every point within that radius.
            near = new PointGrid(xs, zs, (float)NearMeters);
            far = new PointGrid(xs, zs, (float)PeopleMeters);
        }

        public ZoneNeighbours Of(ZonePoint at)
        {
            var r = new ZoneNeighbours();
            float fx = (float)at.X, fz = (float)at.Z;

            int nearCount = 0;
            bool homesNear = false;
            double commuteSum = 0, commuteWeight = 0;
            double elemAll = 0, elemUncovered = 0, hospAll = 0, hospUncovered = 0;
            int found = near.Collect(fx, fz, false);
            for (int k = 0; k < found; k++)
            {
                ZoneHome h = homes[near.Found[k]];
                if (at.DistanceTo(h.At) > NearMeters)
                {
                    continue;
                }
                nearCount++;
                if (h.Residents > 0)
                {
                    homesNear = true;
                    if (h.CommuteSeconds > 0)
                    {
                        commuteSum += h.CommuteSeconds * h.Residents;
                        commuteWeight += h.Residents;
                    }
                }
                elemAll += h.ElementaryUsers;
                if (h.ElementaryUncovered)
                {
                    elemUncovered += h.ElementaryUsers;
                }
                hospAll += h.HospitalUsers;
                if (h.HospitalUncovered)
                {
                    hospUncovered += h.HospitalUsers;
                }
            }
            r.HomesNear = homesNear;
            if (nearCount >= MinHomes)
            {
                r.CommuteSeconds = commuteWeight > 0 ? (float?)(commuteSum / commuteWeight) : null;
                r.NoElementary = elemAll > 0 ? (float)(elemUncovered / elemAll) : 0f;
                r.NoHospital = hospAll > 0 ? (float)(hospUncovered / hospAll) : 0f;
            }

            int jobs = 0, people = 0;
            found = far.Collect(fx, fz, false);
            for (int k = 0; k < found; k++)
            {
                ZoneHome h = homes[far.Found[k]];
                double d = at.DistanceTo(h.At);
                if (d <= PeopleMeters)
                {
                    people += Math.Max(0, h.Residents);
                    if (d <= JobsMeters)
                    {
                        jobs += Math.Max(0, h.Unemployed);
                    }
                }
            }
            r.Unemployed = jobs;
            r.Residents = people;
            return r;
        }
    }
}
