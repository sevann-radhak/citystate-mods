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
        private const float WallFlameShift = 3f; // metres: the wall flames of a scene are farther apart, so they do not run into one sheet
        private const int SmallOutlets = 4; // one of them is open: a small fire has a low intensity
        private const float DarkestWall = 0.75f;
        private const float SideMetres = 6f; // walls that are this much farther than the nearest one get water too
        private const float WaterHeight = 32f;
        private const int BurstSlots = 4; // the small bursts that are open at one time: a flame and sparks each
        private const double BurstSeconds = 2.0; // game seconds a small burst stays open: longer than a flame lives

        private readonly LotUnit lot;
        private readonly FireSmoke smoke; // null: this version of the game has no smoke for us
        private readonly Bounds building;
        private readonly List<Place> places = new List<Place>();
        private FireSmoke.Outlet[] open = Array.Empty<FireSmoke.Outlet>(); // one entry for each place: null when closed
        private int smokeCount; // places that are smoke
        private readonly List<Vector3> walls = new List<Vector3>();
        private int shown; // places that burn now
        private FireGlow glow;
        private FireScene scene; // null: the picture of 1.7 (Classic)
        private int openSmoke, openFlames; // scene only: how many smoke places and flame places are open
        private List<Vector3>[] sideWalls = Array.Empty<List<Vector3>>(); // the walls of each side, for the explosions
        private ExplosionRun run; // the explosions of this fire; null: none
        private readonly FireSmoke.Outlet[] bursts = new FireSmoke.Outlet[BurstSlots]; // small bursts now, null when free
        private readonly double[] burstEnds = new double[BurstSlots]; // game seconds since the start when each burst closes
        private double flashFrom = double.NaN; // game seconds since the start of the last explosion; NaN: none yet

        /// <summary>Metres from the ground to the top of the building. 0 when the game gave no size.</summary>
        internal float Height => Mathf.Max(0f, building.max.y - lot.data.height);

        /// <summary>The light of this fire, null while it has none. The owner, <see cref="FireRunner"/>, chooses when it shines.</summary>
        internal FireGlow Glow => glow;

        /// <summary>Kind of picture of this fire. Classic is the picture of 1.7.</summary>
        internal FireCharacter Character => scene == null ? FireCharacter.Classic : scene.Character;

        /// <summary>The middle of the burning building.</summary>
        internal Vector3 Center => building.center;

        /// <summary>False when no place of the fire is drawn: no building bounds, or no roof.</summary>
        internal bool HasPlaces => places.Count > 0;

        internal FireEffects(LotUnit lot, FireSmoke smoke, ActiveFire fire)
        {
            this.lot = lot;
            this.smoke = smoke;
            if (!VPIGBuildingManager.TryGetBuildingBounds(lot, out building)) return;
            FindRoofAndWalls(lot.data.grid, out List<Vector3> roof);
            if (roof.Count == 0) return;
            if (walls.Count == 0) walls.AddRange(roof);

            float ground = lot.data.height, height = building.max.y - ground;
            List<Vector3>[] sides = WallsBySide(fire.StationLot);
            sideWalls = sides;
            bool scenic = false;
            SceneFacts facts = default;
            try
            {
                // The picture is the same after a load: it depends only on the lot, its building, the fire and its station.
                facts = new SceneFacts(City.KindOf(lot), City.IsHeavyIndustry(lot), fire.Level, roof.Count, height,
                    fire.LotIndex, fire.BuiltMonth, fire.Limit);
                FireScene made = FireScene.Of(facts);
                if (made.Character != FireCharacter.Classic)
                {
                    PlaceScene(made, roof, sides, fire.Level);
                    scene = made;
                    scenic = true;
                }
            }
            catch (Exception ex)
            {
                ModLog.Warning("Fire picture: the picture of 1.7 is used: " + ex.Message);
                places.Clear();
                smokeCount = 0;
                scene = null;
            }
            if (!scenic) PlaceClassic(roof, sides, fire.Level);
            else MakeRun(facts, fire);
            open = new FireSmoke.Outlet[places.Count];
        }

        // The picture of 1.7: the plan of FlamePlan, from the highest roof tiles and the walls of each side.
        private void PlaceClassic(List<Vector3> roof, List<Vector3>[] sides, FireLevel level)
        {
            float ground = lot.data.height, height = building.max.y - ground;
            // The places are the same after a load: the plan and the walls depend only on the lot, its building and its station.
            IReadOnlyList<FlamePlace> plan = FlamePlan.Plan(level, roof.Count, height, lot.data.lotIndex);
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
                    places.Add(flame.Flames ? Place.OfFlame(top, PlumeOfSize(flame.FlameSize), 0) : Place.OfSmoke(top, smokeCount++, 0, PlaceLook.Smoke));
                    continue;
                }

                int side = Math.Min(flame.Side, sides.Length - 1);
                int n = level == FireLevel.Small ? 0 : sideCount[side]++; // a small fire: all at one window
                Vector3 at = WallPlace(sides[side], n, flame.HeightShare, ground, height, WallShift);
                if (!used[i]) continue;
                places.Add(flame.Flames ? Place.OfFlame(at, PlumeOfSize(flame.FlameSize), 0) : Place.OfSmoke(at, smokeCount++, 0, PlaceLook.Smoke));
            }
        }

        // The picture of a scene: its places in their order, the roof from the corner of the fire, the walls by side.
        private void PlaceScene(FireScene made, List<Vector3> roof, List<Vector3>[] sides, FireLevel level)
        {
            float ground = lot.data.height, height = building.max.y - ground;
            List<Vector3> corners = RoofFromCorner(roof, made.RoofCorner);
            bool[] used = made.Used(Settings.Current.effectsQuality);
            IReadOnlyList<ScenePlace> all = made.Places;
            int[] sideCount = new int[sides.Length];
            int roofCount = 0, smokeOrder = 0, flameOrder = 0;
            for (int i = 0; i < all.Count; i++)
            {
                ScenePlace scenePlace = all[i];
                // The counters count the places that are left out too, so the others stay where they are.
                int order = scenePlace.IsSmoke ? smokeOrder++ : flameOrder++;
                Vector3 at;
                if (scenePlace.OnRoof)
                {
                    at = corners[roofCount % corners.Count];
                    at.y = building.max.y - 1f;
                    roofCount++;
                }
                else
                {
                    int side = Math.Min(scenePlace.Side, sides.Length - 1);
                    int n = level == FireLevel.Small ? 0 : sideCount[side]++;
                    float shift = scenePlace.Look == PlaceLook.WallFlame ? WallFlameShift : WallShift;
                    at = WallPlace(sides[side], n, scenePlace.HeightShare, ground, height, shift);
                }
                if (!used[i]) continue;
                if (scenePlace.IsSmoke)
                {
                    places.Add(Place.OfSmoke(at, smokeCount++, order, scenePlace.Look));
                }
                else if (PlaceLooks.TryFlame(scenePlace.Look, made.SizeStep, Settings.Current.effectsQuality, out FireSmoke.Plume plume))
                {
                    places.Add(Place.OfFlame(at, plume, order));
                }
            }
        }

        // The explosions of a scene that are shown (see Explosions.LargestShown). A failure leaves this fire without explosions.
        private void MakeRun(SceneFacts facts, ActiveFire fire)
        {
            try
            {
                double crew = fire.NoCover == NoCover.None ? fire.Arrival : double.NaN;
                var shownPlan = new List<Explosion>();
                foreach (Explosion e in ExplosionPlan.Of(facts, scene.Character, crew, fire.Drill))
                {
                    if (e.Size <= Explosions.LargestShown) shownPlan.Add(e);
                }
                run = new ExplosionRun(shownPlan, fire.Elapsed);
            }
            catch (Exception ex)
            {
                ModLog.Warning("Explosions: none at this fire: " + ex.Message);
                run = null;
            }
        }

        /// <summary>
        /// True when the next explosion of this fire goes off now. Only while the fire burns or the crew is there. The explosion is
        /// shown by <see cref="Burst"/>.
        /// </summary>
        /// <param name="fire">The fire.</param>
        /// <param name="now">Real seconds of the play clock.</param>
        /// <param name="on">True when explosions are on in the options.</param>
        /// <param name="gate">The gate of the city.</param>
        /// <param name="explosion">The explosion, when the result is true.</param>
        internal bool TryExplosion(ActiveFire fire, double now, bool on, ExplosionGate gate, out Explosion explosion)
        {
            explosion = default;
            if (run == null) return false;
            return run.TryNext(fire.Elapsed, now, fire.Phase != FirePhase.Burning, on, gate, out explosion);
        }

        /// <summary>Stops the explosions of this fire, after an error. The fire goes on.</summary>
        internal void StopExplosions() => run = null;

        /// <summary>
        /// Shows an explosion. A small one is a burst: one large flame, and sparks when the quality has them; nothing when the four
        /// burst places are in use. A medium or large one has the fireball, the cloud and, when large, the dust. The light of the fire
        /// starts. Returns the place of the explosion.
        /// </summary>
        /// <param name="explosion">The explosion.</param>
        /// <param name="elapsed">Game seconds since the fire started.</param>
        internal Vector3 Burst(Explosion explosion, double elapsed)
        {
            flashFrom = elapsed;
            Vector3 at = ExplosionPlace(explosion);
            if (smoke == null) return at;
            if (explosion.Size != ExplosionSize.Small)
            {
                smoke.Blast(explosion.Size, at, lot.data.height, Mathf.Max(building.extents.x, building.extents.z), Settings.Current.effectsQuality);
                return at;
            }
            OpenBurst(at, FireSmoke.Plume.FlamesLarge, elapsed);
            if (Settings.Current.effectsQuality != EffectsQuality.Low
                && PlaceLooks.TryFlame(PlaceLook.Sparks, 0, Settings.Current.effectsQuality, out FireSmoke.Plume sparks))
            {
                OpenBurst(at, sparks, elapsed);
            }
            return at;
        }

        private void OpenBurst(Vector3 at, FireSmoke.Plume plume, double elapsed)
        {
            for (int i = 0; i < bursts.Length; i++)
            {
                if (bursts[i] != null) continue;
                bursts[i] = smoke.Open(at, plume);
                burstEnds[i] = elapsed + BurstSeconds;
                return;
            }
        }

        // The bursts that are over at this time are closed. Infinity closes all of them.
        private void CloseBursts(double elapsed)
        {
            for (int i = 0; i < bursts.Length; i++)
            {
                if (bursts[i] == null || elapsed < burstEnds[i]) continue;
                smoke.Close(bursts[i]);
                bursts[i] = null;
            }
        }

        // Where an explosion is: the middle of the roof, or a wall of its side at its height.
        private Vector3 ExplosionPlace(Explosion explosion)
        {
            if (explosion.OnRoof) return new Vector3(building.center.x, building.max.y - 1f, building.center.z);
            float ground = lot.data.height, height = building.max.y - ground;
            int side = Math.Min(explosion.Side, sideWalls.Length - 1);
            return WallPlace(sideWalls[side], 0, explosion.HeightShare, ground, height, WallShift);
        }

        // The place on a wall: the n-th wall of the side, and the next place of the same wall shifted along it, at the height share.
        private Vector3 WallPlace(List<Vector3> list, int n, double heightShare, float ground, float height, float shift)
        {
            Vector3 wall = list[n % list.Count];
            Vector3 along = Vector3.Cross(Vector3.up, wall - building.center).normalized;
            Vector3 at = wall + along * (((n / list.Count) % 3 - 1) * shift);
            at.y = ground + height * (float)heightShare;
            return at;
        }

        // The roof tiles, the nearest to the corner of the fire first. Equal distances keep their order.
        private List<Vector3> RoofFromCorner(List<Vector3> roof, int corner)
        {
            float x = (corner & 1) == 0 ? building.min.x : building.max.x;
            float z = (corner & 2) == 0 ? building.min.z : building.max.z;
            var order = new List<int>(roof.Count);
            for (int i = 0; i < roof.Count; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                float da = SquareFlat(roof[a], x, z), db = SquareFlat(roof[b], x, z);
                return da != db ? da.CompareTo(db) : a.CompareTo(b);
            });
            var sorted = new List<Vector3>(roof.Count);
            foreach (int i in order) sorted.Add(roof[i]);
            return sorted;
        }

        private static float SquareFlat(Vector3 tile, float x, float z) => (tile.x - x) * (tile.x - x) + (tile.z - z) * (tile.z - z);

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
            CloseBursts(fire.Elapsed);
            if (glow != null) glow.Boost = (float)ExplosionRules.Flash(fire.Elapsed - flashFrom);
        }

        /// <summary>Opens or closes outlets for an intensity from 0 to 1, with the look of the smoke of now. The smoke of a closed outlet fades.</summary>
        internal void Show(double intensity) => Set(intensity, null);

        /// <summary>The fire is put out: no flames and no light any more, and steam from every smoke place.</summary>
        internal void Steam()
        {
            CloseBursts(double.PositiveInfinity);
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
            CloseBursts(double.PositiveInfinity);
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
            int wanted = 0, wantedSmoke = 0, wantedFlames = 0;
            if (scene == null) wanted = (int)Math.Ceiling(intensity * places.Count);
            else scene.OpenCounts(intensity, out wantedSmoke, out wantedFlames);

            bool moved = scene == null ? wanted != shown : wantedSmoke != openSmoke || wantedFlames != openFlames;
            if (moved)
            {
                openSmoke = wantedSmoke;
                openFlames = wantedFlames;
                if (scene == null) shown = wanted;
                else
                {
                    shown = 0;
                    for (int i = 0; i < places.Count; i++) if (IsOpen(i, wanted)) shown++;
                }
                if (smoke != null)
                {
                    for (int i = 0; i < places.Count; i++)
                    {
                        if (IsOpen(i, wanted))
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

        // Classic: the first places of the plan. A scene: smoke and flames by their own order, as the scene counts them.
        private bool IsOpen(int index, int wanted)
        {
            if (scene == null) return index < wanted;
            Place p = places[index];
            return p.Smoke ? p.Order < openSmoke : p.Order < openFlames;
        }

        // The look of each open smoke outlet now. A changed look closes the outlet and opens a new one at the same place.
        private void Looks(SmokeFacts facts)
        {
            for (int i = 0; i < places.Count; i++)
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

        private FireSmoke.Plume PlumeOf(int index, SmokeFacts? facts)
        {
            Place p = places[index];
            if (!p.Smoke) return p.Flame;
            if (!facts.HasValue) return FireSmoke.Plume.Smoke;
            SmokeFacts now = facts.Value;
            SmokeLook stage = SmokeStage.Look(p.SmokeNumber, smokeCount, now);
            // A smoulder is black once its flames have come, and a lost building is always black.
            bool black = now.Lost || FireScene.SmoulderIsBlack(now.Elapsed, now.Limit, now.Arrival);
            return PlaceLooks.Smoke(p.Look, stage, black);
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
            private Place(Vector3 at, bool smoke, int smokeNumber, FireSmoke.Plume flame, int order, PlaceLook look)
            {
                At = at;
                Smoke = smoke;
                SmokeNumber = smokeNumber;
                Flame = flame;
                Order = order;
                Look = look;
            }

            internal static Place OfSmoke(Vector3 at, int number, int order, PlaceLook look) => new Place(at, true, number, FireSmoke.Plume.Smoke, order, look);

            internal static Place OfFlame(Vector3 at, FireSmoke.Plume flame, int order) => new Place(at, false, 0, flame, order, PlaceLook.Smoke);

            internal Vector3 At { get; }

            /// <summary>True for smoke: its look is chosen each frame.</summary>
            internal bool Smoke { get; }

            /// <summary>Number of this smoke place among the smoke places, from 0.</summary>
            internal int SmokeNumber { get; }

            /// <summary>The plume of a flame place.</summary>
            internal FireSmoke.Plume Flame { get; }

            /// <summary>Its number among all places of its kind in the scene (smoke or flame), from 0, the left out ones too. Scene only.</summary>
            internal int Order { get; }

            /// <summary>The look of a smoke place. For a flame place: not used.</summary>
            internal PlaceLook Look { get; }
        }
    }
}
