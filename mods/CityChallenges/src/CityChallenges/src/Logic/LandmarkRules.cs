using System;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>Whether a real landmark is open, with staff. Unknown when the game could not read it.</summary>
    public enum LandmarkOpen { Unknown, Open, Closed }

    /// <summary>A place for a real building: the first tile, the size in tiles and the scale of the model (rule R3).</summary>
    public struct LandmarkSpot
    {
        public int X, Z, Width, Depth;
        public float Scale;
    }

    /// <summary>
    /// The rules of the landmarks of 1.5: which cards show, who gives the path point,
    /// and where a real building fits. Pure code: no game types.
    /// </summary>
    public static class LandmarkRules
    {
        /// <summary>The smallest scale of a model on its real building (R3).</summary>
        public const float SmallestScale = 0.75f;

        /// <summary>The size of one tile of the game's lots, in metres.</summary>
        public const float TileMetres = 6f;

        /// <summary>
        /// R1: a card shows for everything that is not a landmark, for every landmark with a record, and for a landmark
        /// without a record only when its path is the active one.
        /// </summary>
        public static bool Shown(WonderDefinition def, RewardsState state)
        {
            if (def == null) throw new ArgumentNullException("def");
            if (state == null) throw new ArgumentNullException("state");
            if (!def.IsLandmark) return true;
            if (WonderRules.Find(state, def.Id) != null) return true;
            return state.Path == def.Path;
        }

        /// <summary>
        /// The id of the landmark that gives the benefit, or null. Candidates: a record that is complete and present, and
        /// for a real landmark also open. With a path, only the landmarks of that path, the highest point first.
        /// Without a path, the highest income share. A tie gives the first of the file.
        /// </summary>
        public static string Provider(RewardsState state, WonderCatalog catalog, int month, Func<string, WonderPresence> presenceOf,
            Func<string, LandmarkOpen> openOf, string path)
        {
            if (state == null || catalog == null || presenceOf == null || month < 0) return null;

            WonderDefinition best = null;
            foreach (WonderDefinition def in catalog.Wonders)
            {
                if (!def.IsLandmark) continue;
                if (path != null && def.Path != path) continue;
                WonderRecord record = WonderRules.Find(state, def.Id);
                if (record == null || !WonderRules.Complete(def, record, month)) continue;
                if (presenceOf(def.Id) != WonderPresence.Present) continue;
                if (def.IsReal && (openOf == null || openOf(def.Id) != LandmarkOpen.Open)) continue;

                if (best == null || Better(def, best, path)) best = def;
            }
            return best == null ? null : best.Id;
        }

        private static bool Better(WonderDefinition candidate, WonderDefinition current, string path)
        {
            if (path != null) return candidate.PathPoint > current.PathPoint;
            return candidate.IncomeShare > current.IncomeShare;
        }

        /// <summary>R6: the point of the active path. One point at most, never a sum. 0 without a path or a provider.</summary>
        public static int Point(RewardsState state, WonderCatalog catalog, int month, Func<string, WonderPresence> presenceOf,
            Func<string, LandmarkOpen> openOf)
        {
            if (state == null || state.Path == null) return 0;
            string id = Provider(state, catalog, month, presenceOf, openOf, state.Path);
            if (id == null) return 0;
            return catalog.Find(id).PathPoint;
        }

        /// <summary>
        /// The smallest ground in whole tiles of 6 m for a model of the given size at the smallest scale.
        /// For example 48 x 36 gives 36 x 30, and 36 x 36 gives 30 x 30.
        /// </summary>
        public static void Needed(float width, float depth, out int x, out int z)
        {
            x = Tiles(width * SmallestScale);
            z = Tiles(depth * SmallestScale);
        }

        private static int Tiles(float metres)
        {
            return (int)Math.Ceiling(metres / TileMetres - 0.0001f) * (int)TileMetres;
        }

        /// <summary>
        /// Rule R3: the best full rectangle of tiles for a model. The highest scale (at most 1) wins, then the most tiles,
        /// then the nearest to the street (low Z), then low X. Below the smallest scale nothing fits: Scale is 0.
        /// </summary>
        public static LandmarkSpot Fit(bool[,] full, float width, float depth)
        {
            return Fit(full, width, depth, SmallestScale);
        }

        /// <summary>As <see cref="Fit(bool[,], float, float)"/> with the smallest scale given: 0.75 when the building is new, 0.60 after a load.</summary>
        public static LandmarkSpot Fit(bool[,] full, float width, float depth, float smallestScale)
        {
            if (full == null) throw new ArgumentNullException("full");
            var best = new LandmarkSpot();
            int sizeX = full.GetLength(0), sizeZ = full.GetLength(1);
            for (int x = 0; x < sizeX; x++)
            {
                for (int z = 0; z < sizeZ; z++)
                {
                    int limit = sizeZ - z;
                    for (int w = 1; x + w <= sizeX; w++)
                    {
                        int d = 0;
                        while (d < limit && full[x + w - 1, z + d]) d++;
                        limit = d;
                        if (limit == 0) break;
                        float scale = Math.Min(1f, Math.Min(w * TileMetres / width, limit * TileMetres / depth));
                        if (scale < smallestScale - 0.0001f) continue;
                        int more = w * limit - best.Width * best.Depth;
                        if (scale > best.Scale || (scale == best.Scale && (more > 0 || (more == 0 && z < best.Z))))
                        {
                            best = new LandmarkSpot { X = x, Z = z, Width = w, Depth = limit, Scale = scale };
                        }
                    }
                }
            }
            return best;
        }

        /// <summary>The highest ground above the lot that a model may use: 0.85 m above the height of the lot.</summary>
        public const double GroundAboveMax = 0.85;

        /// <summary>The lowest ground that a model may use: 1.0 m below the height of the lot.</summary>
        public const double GroundBelowMin = -1.0;

        /// <summary>
        /// Which tiles a model may stand on. Building tiles (type 0) are usable. Parking (type 1) and its access (type 2) are not.
        /// Any other tile is usable only when its ground is between 1.0 m below and 0.85 m above the height of the lot.
        /// A tile that does not exist is not usable.
        /// </summary>
        public static bool Usable(bool exists, int tileType, double groundAbove)
        {
            if (!exists) return false;
            if (tileType == 0) return true;
            if (tileType == 1 || tileType == 2) return false;
            return groundAbove >= GroundBelowMin && groundAbove <= GroundAboveMax;
        }

        /// <summary>
        /// How far the model goes up, so that no grass comes through its floor: the highest ground minus 0.25 m, from 0 to 0.6 m.
        /// The floor of the models is at 0.30, the top of the base at 0.25.
        /// </summary>
        public static double Lift(double highestGround)
        {
            double lift = highestGround - 0.25;
            if (double.IsNaN(lift) || lift < 0) return 0;
            return lift > 0.6 ? 0.6 : lift;
        }

        /// <summary>R8: takes the record of a landmark out of the city and returns its lot. Null when there is none.
        /// The id stays in AskedWonders.</summary>
        public static LandmarkLot Release(RewardsState state, string id)
        {
            if (state == null) throw new ArgumentNullException("state");
            WonderRecord record = WonderRules.Find(state, id);
            if (record == null) return null;
            state.Wonders.Remove(record);
            return record.Lot;
        }
    }
}
