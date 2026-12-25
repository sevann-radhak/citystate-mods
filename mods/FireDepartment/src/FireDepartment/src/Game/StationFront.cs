using System.Collections.Generic;
using FireDepartment.Core;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FireDepartment.Game
{
    /// <summary>The street side of our own station building: which blocks are garages, and the open way before each one.</summary>
    internal static class StationFront
    {
        /// <summary>A prop closer than this to the middle of a garage, to the side, is in the way of a parked truck.</summary>
        private const float SideReach = 2.2f;

        /// <summary>True for a fire station that shows our own building. The style ID alone does not say it: a style that failed shows another building.</summary>
        internal static bool IsBrick(LotUnit lot) =>
            lot.data.service == StationIds.FireService && StationContent.BrickIndex >= 0 && lot.data.set[0] == StationContent.BrickIndex;

        // The game places the building and its car park first and chooses the styles after that: the fourth style of a service is 0 until then.
        private static bool GetsBrick(LotUnit lot) =>
            IsBrick(lot) || (StationContent.BrickIndex >= 0 && Settings.Current.brickStation && lot.data.set[3] == 0);

        /// <summary>
        /// True for a lot where the open way is kept: our own building, no underground car park, and no tile painted by the player.
        /// What the player painted always wins.
        /// </summary>
        internal static bool Applies(LotUnit lot)
        {
            if (!StationIds.IsFireLot(lot.data.service, lot.data.estate) || !StationContent.StylesAreOurs || !GetsBrick(lot)) return false;
            if (lot.RequireUndergroundParking()) return false;
            LotTile[,] grid = lot.data.grid;
            for (int x = 0; x < grid.GetLength(0); x++)
            {
                for (int z = 0; z < grid.GetLength(1); z++)
                {
                    if (grid[x, z].userSet) return false;
                }
            }
            return true;
        }

        /// <summary>The first building tile from the street in this column (the lowest z), -1 when there is none.</summary>
        internal static int FrontOf(LotTile[,] grid, int x)
        {
            for (int z = 0; z < grid.GetLength(1); z++)
            {
                if (grid[x, z].exists && grid[x, z].type == (byte)TileType.Building) return z;
            }
            return -1;
        }

        // ---------- free way before the garages: car park, then props ----------

        /// <summary>
        /// The car park is planned after the way: the tiles before the building of each kept column may not be car park.
        /// Called for each draft of the building and for the plan, with the grid of that draft. <paramref name="version"/>: the draft.
        /// </summary>
        internal static void KeepWayFreeOfCarPark(LotUnit lot, NativeArray<byte> tiles, int version)
        {
            if (!Applies(lot)) return;
            LotTile[,] grid = lot.data.grid;
            int zSize = lot.data.zSize; // the index of the game: draft, column, row
            int offset = version * lot.data.xSize * zSize;
            foreach (int x in KeptColumns(grid))
            {
                int front = FrontOf(grid, x);
                for (int z = 0; z < front; z++)
                {
                    tiles[offset + x * zSize + z] = (byte)(tiles[offset + x * zSize + z] & ~1); // not a place for a car
                }
            }
        }

        /// <summary>
        /// The kept columns get the way of the trucks: the tiles before their building that the car park left, and that can be paved, are walk.
        /// The entrance is known now and stays as it is, like a column where car park is left.
        /// </summary>
        internal static void KeepWayFreeOfParking(LotParking parking, LotUnit lot)
        {
            if (!Applies(lot)) return;
            LotTile[,] grid = lot.data.grid;
            bool changed = false;
            foreach (int x in KeptColumns(grid))
            {
                if (x == lot.data.entranceX.Item1) continue;
                int front = FrontOf(grid, x);
                if (CarParkBefore(grid, x, front)) continue;
                for (int z = 0; z < front; z++)
                {
                    LotTile tile = grid[x, z];
                    if (!tile.exists || !lot.CanPave(tile, building: false)) continue;
                    lot.SetTileType(tile, TileType.WalkingAccess, userSet: false, overrideUser: false, level: 0);
                    changed = true;
                }
            }
            if (changed) Traverse.Create(parking).Method("UpdateBitwise", lot).GetValue(); // the walk shapes, as the game does at the end
        }

        private static bool CarParkBefore(LotTile[,] grid, int x, int front)
        {
            for (int z = 0; z < front; z++)
            {
                if (grid[x, z].exists && (grid[x, z].type == (byte)TileType.ParkingSlot || grid[x, z].type == (byte)TileType.ParkingAccess)) return true;
            }
            return false;
        }

        // The entrance is not known when the car park is planned. Both steps ask without it, so that they get the same columns.
        private static List<int> KeptColumns(LotTile[,] grid)
        {
            var building = new bool[grid.GetLength(0)];
            for (int x = 0; x < building.Length; x++) building[x] = FrontOf(grid, x) >= 0;
            return FrontPlan.Columns(building, grid.GetLength(0), -1);
        }

        /// <summary>True when a prop at this place stands in the way of a garage of the lot. Also on a lot that the player painted.</summary>
        internal static bool BlocksAnyGarage(LotUnit lot, Vector3 at)
        {
            if (!IsBrick(lot)) return false;
            foreach (Bay bay in Bays(lot))
            {
                if (InWayOf(lot, bay, at)) return true;
            }
            return false;
        }

        private static bool InWayOf(LotUnit lot, Bay bay, Vector3 at)
        {
            Vector3 towardStreet = Flat(-lot.data.moveZ);
            Vector3 side = Flat(lot.data.moveX);
            Vector3 middle = lot.data.grid[bay.X, bay.Z].position;
            if (Mathf.Abs(Vector3.Dot(at - middle, side)) > SideReach) return false;

            SplineComputer road = RoadManager._.GetRoad(lot.data.accessAllRoadsIndex);
            if (road == null) return false;
            Vector3 wall = middle + towardStreet * (LotManager._.cellSize / 2f);
            float middleOfRoad = Vector3.Dot(road.Project(wall).position - wall, towardStreet);
            float depth = Vector3.Dot(at - wall, towardStreet);
            return depth >= 0f && depth <= middleOfRoad;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.normalized;
        }

        /// <summary>The garages of this lot, in the order of <see cref="BayPlan.Make"/>.</summary>
        internal static List<Bay> Bays(LotUnit lot)
        {
            LotTile[,] grid = lot.data.grid;
            var tiles = new BayTile[grid.GetLength(0), grid.GetLength(1)];
            for (int x = 0; x < tiles.GetLength(0); x++)
            {
                for (int z = 0; z < tiles.GetLength(1); z++)
                {
                    LotTile tile = grid[x, z];
                    if (tile.exists) tiles[x, z] = new BayTile(BayPlan.UseOf(tile.type), tile.shape[0], tile.rotation[0], tile.buildingEntrance);
                }
            }
            return BayPlan.Make(tiles, lot.RequireUndergroundParking() ? lot.data.entranceX.Item1 : BayPlan.NoRamp);
        }

        /// <summary>The row of a block on the ground: a garage, or the row that the game chose.</summary>
        internal static byte RowOf(LotUnit lot, BlockData block, byte row)
        {
            foreach (Bay bay in Bays(lot))
            {
                if (bay.X == block.x && bay.Z == block.z) return (byte)bay.Row;
            }
            return row;
        }

        // ---------- street lamps ----------

        /// <summary>The garages of the city with their station. <see cref="StationFleet"/> fills it.</summary>
        internal static readonly List<(LotUnit Station, Bay Bay)> LampFree = new List<(LotUnit, Bay)>();

        /// <summary>True when a lamp of the street of a station would stand before one of its garages: it is not drawn.</summary>
        internal static bool HidesRoadLamp(SplineComputer road, Vector3 at)
        {
            foreach ((LotUnit station, Bay bay) in LampFree)
            {
                if (station.data.accessAllRoadsIndex == road.allRoadsIndex && InWayOf(station, bay, at)) return true;
            }
            return false;
        }

        // ---------- fence ----------

        /// <summary>
        /// The game puts a fence between a walk and the street, with a gap only at the door. Each piece of the fence before a garage gets
        /// a new one with only its left and right side. <paramref name="first"/>: the first piece of the fence in the list of the lot.
        /// </summary>
        internal static void OpenFence(LotUnit lot, int first)
        {
            foreach (Bay bay in Bays(lot))
            {
                for (int z = bay.Z - 1; z >= 0; z--)
                {
                    LotTile tile = lot.data.grid[bay.X, z];
                    int piece = lot.propAtlas.FindIndex(first, prop => IsAt(prop.transform.position, tile.position));
                    if (piece < 0) continue;
                    Object.Destroy(lot.propAtlas[piece]);
                    lot.propAtlas.RemoveAt(piece);
                    AddSides(lot, tile, HasFence(lot, bay.X - 1, z), HasFence(lot, bay.X + 1, z));
                }
            }
        }

        private static void AddSides(LotUnit lot, LotTile tile, bool left, bool right)
        {
            if (!left && !right) return;
            // The fence has the shapes and rotations of the blocks: one side is an I, two opposite sides are an H.
            int shape = left && right ? BlockSlots.H : BlockSlots.I;
            float turn = left ? 90f : 270f;
            Set fence = Assets._.GetParkingFence(lot.estate, Vector2Int.zero); // all services have the same one
            GameObject piece = Object.Instantiate(fence.GetSubSet(0, shape), new Vector3(tile.position.x, lot.data.height, tile.position.z),
                lot.data.lotRotation * Quaternion.Euler(0f, turn, 0f), lot.propParent.transform);
            lot.propAtlas.Add(piece);
        }

        // The rule of the game: a fence stands at the edge of the lot and at each tile that is no walk, car park or building.
        private static bool HasFence(LotUnit lot, int x, int z)
        {
            LotTile tile = lot.GetTileAt(x, z);
            return !tile.exists || tile.type == (byte)TileType.Free || tile.type == (byte)TileType.Prop || tile.type == (byte)TileType.Tree;
        }

        private static bool IsAt(Vector3 a, Vector3 b) => Mathf.Abs(a.x - b.x) < 0.5f && Mathf.Abs(a.z - b.z) < 0.5f;
    }
}
