// 2.6.0 B3. NOT COMPILED AND NOT RUN here: the game names were read from Assembly-CSharp.dll metadata on 2026-12-30 (PC1).
// Open points, checked by measure 3 on PC2: the index of have and wanted (1 to 5 or 0 to 4, see Read).
using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Nature;

namespace CityAdvisor.src.Game
{
    public static class ParkReader
    {
        /// <summary>One pass over Parks._.parks. The error is the first problem found; the list is then empty.</summary>
        public static List<ParkFacts> Read(out string error)
        {
            error = null;
            var result = new List<ParkFacts>();
            try
            {
                int index = 0;
                foreach (Parks.Park park in Parks._.parks)
                {
                    ParkFacts f = ReadPark(park);
                    f.GameIndex = index++;   // B12: the number of the park is this index + 1
                    result.Add(f);
                }
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                result.Clear();
            }
            return result;
        }

        private static ParkFacts ReadPark(Parks.Park park)
        {
            var f = new ParkFacts
            {
                Cells = park.cells.Count,
                TreeShare = park.treeShare,
                PathPart = park.paths,
                Entrances = park.entrances,
                EntrancesWanted = park.entrancesWanted,
                DeadEnds = park.deadEnds,
                Visits = park.visits,
                VisitsWanted = park.visitsWanted,
                GameScore = park.score,
                GamePotential = park.potential,
                X = park.middle.x,
                Y = park.middle.y,
                Z = park.middle.z,
            };
            // Not confirmed: whether have and wanted start at index 0 or 1. A 6-value array is taken as 1 to 5 (index 0 unused).
            float[] have = park.have, wanted = park.wanted;
            int offset = have.Length >= 6 ? 1 : 0;
            for (int k = 1; k <= 5; k++)
            {
                int i = k - 1 + offset;
                f.Have[k] = i < have.Length ? have[i] : 0f;
                f.Wanted[k] = i < wanted.Length ? wanted[i] : 0f;
            }
            return f;
        }
    }
}
