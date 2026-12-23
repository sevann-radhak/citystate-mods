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
        private const int MinOutlets = 9;
        private const int MaxOutlets = 24;
        private const int SmallOutlets = 4; // one of them is open: a small fire has a low intensity
        private const float DarkestWall = 0.75f;
        private const float SideMetres = 6f; // walls that are this much farther than the nearest one get water too
        private const float WaterHeight = 32f;

        private readonly LotUnit lot;
        private readonly FireSmoke smoke; // null: this version of the game has no smoke for us
        private readonly Bounds building;
        private readonly List<(Vector3 Place, FireSmoke.Plume Plume)> places = new List<(Vector3, FireSmoke.Plume)>();
        private readonly Stack<FireSmoke.Outlet> open = new Stack<FireSmoke.Outlet>();
        private readonly List<Vector3> walls = new List<Vector3>();
        private int shown; // places that burn now
        private FireGlow glow;

        internal FireEffects(LotUnit lot, FireSmoke smoke, FireLevel level)
        {
            this.lot = lot;
            this.smoke = smoke;
            if (!VPIGBuildingManager.TryGetBuildingBounds(lot, out building)) return;
            FindRoofAndWalls(lot.data.grid, out List<Vector3> roof);
            if (roof.Count == 0) return;
            if (walls.Count == 0) walls.AddRange(roof);

            var random = new System.Random(lot.data.lotIndex); // the same places after a load
            float ground = lot.data.height, height = building.max.y - ground;
            int count = Mathf.Clamp(6 + roof.Count, MinOutlets, MaxOutlets);
            bool small = level == FireLevel.Small;
            if (small) count = SmallOutlets;
            else if (level > FireLevel.Moderate) count = Mathf.RoundToInt(count * (level == FireLevel.Large ? 1.25f : 1.5f));
            for (int i = 0; i < count; i++)
            {
                bool isSmoke = small || i % 3 == 0; // a small fire has no flames outside
                bool onRoof = isSmoke || i % 3 == 1;
                List<Vector3> from = onRoof ? roof : walls;
                Vector3 place = from[random.Next(from.Count)];
                place.y = onRoof ? building.max.y - 1f : ground + height * (0.25f + 0.65f * (float)random.NextDouble());
                places.Add((place, isSmoke ? FireSmoke.Plume.Smoke : FireSmoke.Plume.Flames));
            }
        }

        /// <summary>How dark the walls are: 0 = normal.</summary>
        internal float Soot => places.Count <= SmallOutlets ? 0f : DarkestWall * shown / places.Count;

        /// <summary>Opens or closes outlets for an intensity from 0 to 1. The smoke of a closed outlet fades.</summary>
        internal void Show(double intensity)
        {
            int wanted = (int)Math.Ceiling(intensity * places.Count);
            if (wanted == shown) return;
            shown = wanted;
            if (smoke != null)
            {
                while (open.Count < wanted) open.Push(smoke.Open(places[open.Count].Place, places[open.Count].Plume));
                while (open.Count > wanted) smoke.Close(open.Pop());
                if (places.Count > SmallOutlets) Light((float)shown / places.Count);
            }
            VPIGBuildingManager.UpdateLotColor(lot);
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
    }
}
