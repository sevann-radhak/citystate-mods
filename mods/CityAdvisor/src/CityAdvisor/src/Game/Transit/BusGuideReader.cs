using System;
using CityAdvisor.src.Core.Transit;
using UnityEngine;

namespace CityAdvisor.src.Game.Transit
{
    /// <summary>
    /// 2.3.0 §4.2: reads what the bus guide needs from the game. It only reads. A failure gives false or null, so that a changed game
    /// turns the guide into its plain text and nothing else. Each read is a lambda: a member the game no longer has fails when the lambda
    /// runs, inside the try, and not when the caller is compiled.
    /// </summary>
    public static class BusGuideReader
    {
        private static T Safe<T>(Func<T> read, T fallback = default)
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        /// <summary>True when the game's lane editor is open in its lanes mode.</summary>
        public static bool LaneEditorOn() => Safe(() =>
        {
            RoadEditor editor = ToolManager._ != null ? ToolManager._.roadEditor : null;
            return editor != null && editor.enabled && editor.mode == RoadEditor.Mode.Lanes;
        });

        /// <summary>True when the game's bus line list is open.</summary>
        public static bool BusListOn() => Safe(() => ToolManager._ != null && ToolManager._.transitStats != null && ToolManager._.transitStats.enabled);

        /// <summary>Where the tip of the game's stop icon is, from the kerb place of the stop.</summary>
        public static Vector3 StopIconOffset() => Safe(() => TransitTool._.busStopOtherPinPrefab.Offset);

        /// <summary>
        /// True when the lanes of the link are connected in the game. Exit: a bus lane that arrives at the exit end links to the next street.
        /// Entry: the lane the bus arrives on links to a bus lane of the street. The car lanes are linked already, so only bus lanes count.
        /// Reads TrafficNode.connections, which changes on the click, also in pause.
        /// </summary>
        public static bool Connected(LaneLink lanes, bool exit) => lanes != null && Safe(() =>
        {
            TrafficNode[] nodes = TrafficManager.allNodes;
            if (!exit)
            {
                return AnyLink(nodes, (lanes.FromRoad * 20) + lanes.FromSlot,
                    c => c.x == lanes.ToRoad && c.y / 10 == lanes.ToSlot / 10 && IsBusLane(nodes, (c.x * 20) + c.y));
            }
            int first = (lanes.FromRoad * 20) + (lanes.FromSlot / 10 * 10);
            for (int n = first; n < first + 10; n++)
            {
                if (IsBusLane(nodes, n) && nodes[n].Arrives && AnyLink(nodes, n, c => c.x == lanes.ToRoad))
                {
                    return true;
                }
            }
            return false;
        });

        private static bool IsBusLane(TrafficNode[] nodes, int n) => n >= 0 && n < nodes.Length && nodes[n].exists && nodes[n].commute == 2;

        private static bool AnyLink(TrafficNode[] nodes, int n, Func<Vector2Int, bool> to)
        {
            if (n < 0 || n >= nodes.Length || !nodes[n].exists || nodes[n].connections == null)
            {
                return false;
            }
            foreach (Vector2Int c in nodes[n].connections)
            {
                if (to(c))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The game's own list of the route of a line (a new list each time a stop moves), or null. Never changed here.</summary>
        public static Vector2Int[] RouteOf(int lineId) => Safe(() =>
        {
            Vector2Int[][] paths = TrafficManager.allPaths;
            return paths != null && lineId >= 0 && lineId < paths.Length ? paths[lineId] : null;
        });

        /// <summary>True when the route of the line passes the road.</summary>
        public static bool RouteUses(int lineId, int road)
        {
            Vector2Int[] route = RouteOf(lineId);
            return route != null && Array.Exists(route, step => step.x == road);
        }
    }
}
