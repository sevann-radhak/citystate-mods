using System;
using System.Collections.Generic;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>
    /// Smoke, flames, light and dark walls of one burning building. Smoke comes from the roof, flames come from the walls and the
    /// roof. The number of outlets follows the intensity of the fire.
    /// </summary>
    internal sealed class FireEffects
    {
        private const float WallShift = 1.5f; // metres: the places of one wall are this far apart along it
        private const int SmallOutlets = 4; // one of them is open: a small fire has a low intensity
        private const float DarkestWall = 0.75f;
        private const float SideMetres = 6f; // walls that are this much farther than the nearest one get water too
        private const float WaterHeight = 32f;

        private readonly LotUnit lot;
        private readonly FireSmoke smoke; // null: this version of the game has no smoke for us
        private readonly Bounds building;
        private readonly List<Place> places = new List<Place>();
        private FireSmoke.Outlet[] open = Array.Empty<FireSmoke.Outlet>(); // one entry for each place: null when closed
        private int smokeCount; // places that are smoke
        private readonly List<Vector3> walls = new List<Vector3>();
        private int shown; // places that burn now
        private FireGlow glow;

        /// <summary>Metres from the ground to the top of the building. 0 when the game gave no size.</summary>
        internal float Height => Mathf.Max(0f, building.max.y - lot.data.height);

        /// <summary>The light of this fire, null while it has none. The owner, <see cref="FireRunner"/>, chooses when it shines.</summary>
        internal FireGlow Glow => glow;

        internal FireEffects(LotUnit lot, FireSmoke smoke, FireLevel level, int stationLot)
        {
            this.lot = lot;
            this.smoke = smoke;
            if (!VPIGBuildingManager.TryGetBuildingBounds(lot, out building)) return;
            FindRoofAndWalls(lot.data.grid, out List<Vector3> roof);
            if (roof.Count == 0) return;
            if (walls.Count == 0) walls.AddRange(roof);

            float ground = lot.data.height, height = building.max.y - ground;
            // The places are the same after a load: the plan and the walls depend only on the lot, its building and its station.
            IReadOnlyList<FlamePlace> plan = FlamePlan.Plan(level, roof.Count, height, lot.data.lotIndex);
            List<Vector3>[] sides = WallsBySide(stationLot);
            int[] sideCount = new int[sides.Length];
            int roofCount = 0;
            bool[] used = EffectsRules.UsedPlaces(Settings.Current.effectsQuality, plan);
            for (int i = 0; i < plan.Count; i++)
            {
                // A place that is left out takes its turn too: the others stay where they are with every quality.
                FlamePlace flame = plan[i];
                if (flame.OnRoof)
                {
                    Vector3 top = roof[roofCount % roof.Count];
                    top.y = building.max.y - 1f;
                    roofCount++;
                    if (!used[i]) continue;
                    places.Add(flame.Flames ? Place.OfFlame(top, PlumeOfSize(flame.FlameSize)) : Place.OfSmoke(top, smokeCount++));
                    continue;
                }

                // The n-th place of a side: a wall of the side, and the next place of the same wall shifted along it.
                List<Vector3> list = sides[Math.Min(flame.Side, sides.Length - 1)];
                int n = level == FireLevel.Small ? 0 : sideCount[Math.Min(flame.Side, sides.Length - 1)]++; // a small fire: all at one window
                Vector3 wall = list[n % list.Count];
                Vector3 along = Vector3.Cross(Vector3.up, wall - building.center).normalized;
                Vector3 at = wall + along * (((n / list.Count) % 3 - 1) * WallShift);
                at.y = ground + height * (float)flame.HeightShare;
                if (!used[i]) continue;
                places.Add(flame.Flames ? Place.OfFlame(at, PlumeOfSize(flame.FlameSize)) : Place.OfSmoke(at, smokeCount++));
            }
            open = new FireSmoke.Outlet[places.Count];
        }

        // The walls by side: the walls that face the station (largest dot product first) are side 0, the others side 1.
        // Without a second half, side 1 is side 0.
        private List<Vector3>[] WallsBySide(int stationLot)
        {
            LotUnit station = City.Lot(stationLot);
            Vector3 toStation = station == null ? Vector3.forward : station.data.center - building.center;
            toStation.y = 0f;
            var dots = new float[walls.Count];
            var order = new List<int>(walls.Count);
            for (int i = 0; i < walls.Count; i++)
            {
                dots[i] = Vector3.Dot(walls[i] - building.center, toStation);
                order.Add(i);
            }
            // Ties by the index: the same order every time.
            order.Sort((a, b) => dots[a] != dots[b] ? dots[b].CompareTo(dots[a]) : a.CompareTo(b));

            int firstHalf = (order.Count + 1) / 2;
            var first = new List<Vector3>(firstHalf);
            var second = new List<Vector3>(order.Count - firstHalf);
            for (int k = 0; k < order.Count; k++)
            {
                (k < firstHalf ? first : second).Add(walls[order[k]]);
            }
            if (second.Count == 0) second = first;
            return new[] { first, second };
        }

        // The flame of a place by its size: 1.5 is the fire floor of a moderate fire, 5 the roof of a large fire.
        private static FireSmoke.Plume PlumeOfSize(double size)
        {
            if (size < FlamePlan.WindowSize) return FireSmoke.Plume.FlamesSmall;
            return size > FlamePlan.WindowSize ? FireSmoke.Plume.FlamesLarge : FireSmoke.Plume.Flames;
        }

        /// <summary>How dark the walls are: 0 = normal.</summary>
        internal float Soot => places.Count <= SmallOutlets ? 0f : DarkestWall * shown / places.Count;

        /// <summary>
        /// The outlets of the fire now: how many burn, and the look of each open smoke outlet at this moment. Called each frame.
        /// </summary>
        internal void Show(ActiveFire fire)
        {
            var facts = new SmokeFacts(fire.Elapsed, fire.Limit, fire.Level == FireLevel.Small, fire.NoCover == NoCover.None && fire.WillBeSaved ? fire.Arrival : double.NaN,
                fire.Phase == FirePhase.Saved, fire.Phase == FirePhase.Lost);
            Set(fire.Intensity, facts);
        }

        /// <summary>Opens or closes outlets for an intensity from 0 to 1, with the look of the smoke of now. The smoke of a closed outlet fades.</summary>
        internal void Show(double intensity) => Set(intensity, null);

        /// <summary>The fire is put out: no flames and no light any more, and steam from every smoke place.</summary>
        internal void Steam()
        {
            if (glow != null)
            {
                UnityEngine.Object.Destroy(glow.gameObject);
                glow = null;
            }
            if (smoke == null) return;
            for (int i = 0; i < places.Count; i++)
            {
                Place place = places[i];
                if (open[i] != null && (!place.Smoke || open[i].Plume != FireSmoke.Plume.Steam))
                {
                    smoke.Close(open[i]);
                    open[i] = null;
                }
                if (place.Smoke && open[i] == null) open[i] = smoke.Open(place.At, FireSmoke.Plume.Steam);
            }
        }

        /// <summary>Closes all outlets and nothing else: the end of the steam. The walls keep the colour that they have.</summary>
        internal void CloseOutlets()
        {
            for (int i = 0; i < open.Length; i++)
            {
                if (open[i] == null) continue;
                smoke.Close(open[i]);
                open[i] = null;
            }
        }

        // Without facts (the fire is removed) the outlets that open have the thick smoke; a closed one fades either way.
        private void Set(double intensity, SmokeFacts? facts)
        {
            int wanted = (int)Math.Ceiling(intensity * places.Count);
            if (wanted != shown)
            {
                shown = wanted;
                if (smoke != null)
                {
                    for (int i = 0; i < places.Count; i++)
                    {
                        if (i < wanted)
                        {
                            if (open[i] == null) open[i] = smoke.Open(places[i].At, PlumeOf(i, facts));
                        }
                        else if (open[i] != null)
                        {
                            smoke.Close(open[i]);
                            open[i] = null;
                        }
                    }
                    if (places.Count > SmallOutlets) Light((float)shown / places.Count);
                }
                VPIGBuildingManager.UpdateLotColor(lot);
            }
            // Also when the number of outlets stays: the look of the smoke changes with time.
            if (smoke != null && facts.HasValue) Looks(facts.Value);
        }

        // The look of each open smoke outlet now. A changed look closes the outlet and opens a new one at the same place.
        private void Looks(SmokeFacts facts)
        {
            for (int i = 0; i < shown; i++)
            {
                Place place = places[i];
                FireSmoke.Outlet outlet = open[i];
                if (!place.Smoke || outlet == null) continue;
                FireSmoke.Plume plume = PlumeOf(i, facts);
                if (outlet.Plume == plume) continue;
                smoke.Close(outlet);
                open[i] = smoke.Open(place.At, plume);
            }
        }

        private FireSmoke.Plume PlumeOf(int place, SmokeFacts? facts)
        {
            Place p = places[place];
            if (!p.Smoke) return p.Flame;
            if (!facts.HasValue) return FireSmoke.Plume.Smoke;
            switch (SmokeStage.Look(p.SmokeNumber, smokeCount, facts.Value))
            {
                case SmokeLook.Thin: return FireSmoke.Plume.Thin;
                case SmokeLook.Steam: return FireSmoke.Plume.Steam;
                default: return FireSmoke.Plume.Smoke;
            }
        }

        /// <summary>A place on a wall for the water of a truck: on the side of the truck, as high as its water comes. Two trucks get different places.</summary>
        internal bool TryGetTarget(Vector3 truck, int number, out Vector3 target)
        {
            target = default;
            if (walls.Count == 0) return false;
            float nearest = float.PositiveInfinity;
            foreach (Vector3 wall in walls) nearest = Mathf.Min(nearest, Flat(wall, truck));
            int count = 0;
            foreach (Vector3 wall in walls)
            {
                if (Flat(wall, truck) <= nearest + SideMetres) count++;
            }
            // Every second place first, then the ones between: two trucks share a place only when there are more trucks than places.
            int turn = number % count, firstHalf = (count + 1) / 2;
            int chosen = turn < firstHalf ? turn * 2 : (turn - firstHalf) * 2 + 1;
            foreach (Vector3 wall in walls)
            {
                if (Flat(wall, truck) > nearest + SideMetres || chosen-- > 0) continue;
                target = wall;
                break;
            }
            float ground = lot.data.height, height = building.max.y - ground;
            target.y = ground + Mathf.Min(height * (0.65f + 0.2f * (number % 2)), WaterHeight);
            return true;
        }

        private static float Flat(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        private void Light(float intensity)
        {
            if (glow == null) glow = FireGlow.Create(smoke.transform, building, lot.data.height);
            glow.Intensity = intensity;
            if (intensity <= 0f) UnityEngine.Object.Destroy(glow.gameObject);
        }

        // The highest tiles of the building, and the middle of each side between such a tile and a free tile.
        private void FindRoofAndWalls(LotTile[,] tiles, out List<Vector3> roof)
        {
            roof = new List<Vector3>();
            int top = 0;
            foreach (LotTile tile in tiles)
            {
                if (IsBuilding(tile)) top = Math.Max(top, tile.level);
            }
            for (int i = tiles.GetLowerBound(0); i <= tiles.GetUpperBound(0); i++)
            {
                for (int j = tiles.GetLowerBound(1); j <= tiles.GetUpperBound(1); j++)
                {
                    if (!IsBuilding(tiles[i, j]) || tiles[i, j].level < top) continue;
                    Vector3 tile = tiles[i, j].position;
                    roof.Add(tile);
                    AddWall(walls, tile, tiles, i - 1, j);
                    AddWall(walls, tile, tiles, i + 1, j);
                    AddWall(walls, tile, tiles, i, j - 1);
                    AddWall(walls, tile, tiles, i, j + 1);
                }
            }
        }

        private static void AddWall(List<Vector3> walls, Vector3 tile, LotTile[,] tiles, int i, int j)
        {
            if (i < tiles.GetLowerBound(0) || i > tiles.GetUpperBound(0) || j < tiles.GetLowerBound(1) || j > tiles.GetUpperBound(1)) return;
            LotTile next = tiles[i, j];
            if (next.exists && !IsBuilding(next)) walls.Add((tile + next.position) / 2f);
        }

        private static bool IsBuilding(LotTile tile) => City.IsBuilding(tile);

        // One place of the fire: a smoke place (its look changes) or a flame place.
        private readonly struct Place
        {
            private Place(Vector3 at, bool smoke, int smokeNumber, FireSmoke.Plume flame)
            {
                At = at;
                Smoke = smoke;
                SmokeNumber = smokeNumber;
                Flame = flame;
            }

            internal static Place OfSmoke(Vector3 at, int number) => new Place(at, true, number, FireSmoke.Plume.Smoke);

            internal static Place OfFlame(Vector3 at, FireSmoke.Plume flame) => new Place(at, false, 0, flame);

            internal Vector3 At { get; }

            /// <summary>True for smoke: its look is chosen each frame.</summary>
            internal bool Smoke { get; }

            /// <summary>Number of this smoke place among the smoke places, from 0.</summary>
            internal int SmokeNumber { get; }

            /// <summary>The plume of a flame place.</summary>
            internal FireSmoke.Plume Flame { get; }
        }
    }
}
