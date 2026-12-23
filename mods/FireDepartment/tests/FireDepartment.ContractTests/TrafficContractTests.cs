using System;
using Xunit;
using Xunit.Abstractions;

namespace FireDepartment.ContractTests
{
    /// <summary>
    /// Contract checks for the traffic and route code of Fire Department (Traffic.cs, RouteFinder.cs, Patches.cs) and the lot and
    /// estate members of the city code. Each member is checked against the installed game, like the other contract checks.
    /// </summary>
    public class TrafficContractTests
    {
        private const string Void = "System.Void";
        private const string Int = "System.Int32";
        private const string Single = "System.Single";
        private const string Byte = "System.Byte";
        private const string Bool = "System.Boolean";
        private const string Color = "UnityEngine.Color";
        private const string Vector2Int = "UnityEngine.Vector2Int";
        private const string Vector4 = "UnityEngine.Vector4";
        private const string Float3 = "Unity.Mathematics.float3";

        private readonly ITestOutputHelper output;

        public TrafficContractTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        /// <summary>Runs the checks when the game is there; otherwise passes with a message.</summary>
        private void WithGame(string feature, Action<MemberCheck> checks)
        {
            if (GameAssembly.Get() == null)
            {
                output.WriteLine(GameAssembly.SkipMessage());
                return;
            }
            var check = new MemberCheck(feature);
            checks(check);
            check.Verify();
        }

        // ---------- Traffic: the cars of the game (Traffic.cs) ----------

        [Fact]
        public void Traffic_AgentsNodesAndRulesAreStaticArrays()
        {
            WithGame("Traffic (Traffic.cs): the cars, the nodes and the rules of the junctions", c =>
            {
                c.Field("TrafficManager", "allAgents", "Unity.Collections.NativeArray<TrafficAgent>", isStatic: true, isPublic: true);
                c.Field("TrafficManager", "allNodes", "TrafficNode[]", isStatic: true, isPublic: true);
                c.Field("TrafficManager", "nodeRules", "Unity.Collections.NativeArray<NodeRule>", isStatic: true, isPublic: true);
                c.Field("TrafficManager", "signals", "Unity.Collections.NativeArray<Signal>", isStatic: true, isPublic: true);
                c.Field("TrafficManager", "mergeRequests", "Unity.Collections.NativeArray<MergeRequest>", isStatic: true, isPublic: true);
                c.Field("TrafficManager", "gameTick", Int, isStatic: true, isPublic: true);
                c.Field("TrafficManager", "boxCenters", "Unity.Collections.NativeArray<Unity.Mathematics.float3>", isStatic: true, isPublic: true);
                c.Field("TrafficManager", "boxExtents", "Unity.Collections.NativeArray<Unity.Mathematics.float3>", isStatic: true, isPublic: true);
            });
        }

        [Fact]
        public void Traffic_IndexAndEdgeAndLightMethodsExist()
        {
            WithGame("Traffic (Traffic.cs, RouteFinder.cs): the index of a node, the road edges and the light of a junction", c =>
            {
                c.Method("TrafficManager", "GetAllNodesIndex", isStatic: true, isPublic: true, returnType: Int, Int, Int);
                c.Method("TrafficManager", "IsRoadEdge", isStatic: true, isPublic: true, returnType: Bool, Vector2Int, Vector2Int);
                c.Method("TrafficManager", "LightCode", isStatic: true, isPublic: true, returnType: Byte, "Signal", Byte, Bool, Int, "System.Int32&");
            });
        }

        [Fact]
        public void Traffic_GetTrafficDataIsAnInstanceMethod()
        {
            WithGame("Traffic (Traffic.cs): the traffic data of the game, read once a frame", c =>
            {
                c.Method("TrafficManager", "GetTrafficData", isStatic: false, isPublic: true,
                    returnType: "Unity.Collections.NativeParallelMultiHashMap<System.Int32, System.Int32>");
            });
        }

        [Fact]
        public void Traffic_TrafficAgentFieldsExist()
        {
            WithGame("Traffic (Traffic.cs): the fields of a car that a truck with a siren moves aside", c =>
            {
                c.Field("TrafficAgent", "random", Single, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "start", Vector2Int, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "destination", Vector2Int, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "speed", Single, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "maxSpeed", Single, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "percentTraveled", Single, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "vehicleLength", Single, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "offset", Single, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "nextOffset", Single, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "lanePosition", Float3, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "rotation", "UnityEngine.Quaternion", isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "agentTypeIndex", Int, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "distance", Single, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "commute", Byte, isStatic: false, isPublic: true);
                c.Field("TrafficAgent", "state", "AgentState", isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Traffic_NodeAndRuleAndMergeRequestFieldsExist()
        {
            WithGame("Traffic (Traffic.cs): the nodes, the junction rules and the requests that close a node", c =>
            {
                c.Field("TrafficNode", "exists", Bool, isStatic: false, isPublic: true);
                c.Field("TrafficNode", "commute", Byte, isStatic: false, isPublic: true);
                c.Property("TrafficNode", "Arrives", Bool, isStatic: false, isPublic: true);
                c.Field("NodeRule", "junction", Int, isStatic: false, isPublic: true);
                c.Field("NodeRule", "control", Byte, isStatic: false, isPublic: true);
                c.Field("NodeRule", "phase", Byte, isStatic: false, isPublic: true);
                c.Field("MergeRequest", "percent", Single, isStatic: false, isPublic: true);
                c.Field("MergeRequest", "untilTick", Int, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Traffic_AgentStateValuesAreTheSame()
        {
            WithGame("Traffic (Traffic.cs): the states of a car that a truck can pass", c =>
            {
                c.EnumValue("AgentState", "Active", 1);
                c.EnumValue("AgentState", "AtRedLight", 2);
                c.EnumValue("AgentState", "AtTransitStop", 8);
            });
        }

        // ---------- Routes (RouteFinder.cs): roads, junctions and road meshes ----------

        [Fact]
        public void Routes_RoadsIntersectionsAndMeshesExist()
        {
            WithGame("Routes (RouteFinder.cs): the roads and junctions of the city and the lanes of a road", c =>
            {
                c.Field("RoadManager", "allRoads", "SplineComputer[]", isStatic: true, isPublic: true);
                c.Field("RoadManager", "allIntersections", "RoadIntersection[]", isStatic: true, isPublic: true);
                c.Field("RoadIntersection", "splinesBranch", "System.Collections.Generic.List<UnityEngine.Vector2Int>", isStatic: false, isPublic: true);
                c.Field("SplineComputer", "roadData", "RoadData", isStatic: false, isPublic: true);
                c.Method("RoadData", "RoadMesh", isStatic: false, isPublic: true, returnType: "RoadMesh");
                c.Field("RoadMesh", "lanesOffset", "System.Single[]", isStatic: false, isPublic: true);
                c.Field("RoadMesh", "lanesCommute", "Commute[]", isStatic: false, isPublic: true);
                c.Property("RoadMesh", "OneWay", Bool, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void Routes_CommuteValuesAreTheSame()
        {
            WithGame("Routes (RouteFinder.cs): the commute of a lane that a truck can use (car and bus)", c =>
            {
                c.EnumValue("Commute", "Car", 0);
                c.EnumValue("Commute", "Bus", 2);
            });
        }

        // ---------- Patches (Patches.cs): the land value and the dark walls ----------

        [Fact]
        public void Patches_IsLaneClearExists()
        {
            WithGame("Patches: a car that leaves a lot waits for a fire truck", c =>
            {
                c.Method("TrafficManager", "IsLaneClear", false, true, Bool, Vector2Int, Vector2Int, Single, Single, Single, Int, Bool + "&");
            });
        }

        [Fact]
        public void Patches_LotUtilsRealtimeStatsExists()
        {
            WithGame("Patches: the realtime stats of a lot (land value after a fire)", c =>
            {
                c.Method("LotUtils", "UpdateRealtimeStats", isStatic: true, isPublic: true, returnType: Void, "LotUnit", Color);
            });
        }

        [Fact]
        public void Patches_WallRoofFieldExists()
        {
            WithGame("Patches: the roof colour of a building (dark walls while it burns)", c =>
            {
                c.Field("VPIGColorGPU", "roof", Vector4, isStatic: false, isPublic: true);
            });
        }

        // ---------- City (City.cs): lots, cell size, trash, education and estate ----------

        [Fact]
        public void City_LotManagerCellSizeExists()
        {
            WithGame("City: the cell size of the lot grid (distance to the nearest station)", c =>
            {
                c.Field("LotManager", "cellSize", Single, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void City_LotDataTrashAndEducationExist()
        {
            WithGame("City: the trash piles and the education of a lot (fire risk)", c =>
            {
                c.Field("LotData", "trashPileCount", "System.UInt16", isStatic: false, isPublic: true);
                c.Field("LotData", "education", Single, isStatic: false, isPublic: true);
            });
        }

        [Fact]
        public void City_BasicIndustryEstateExists()
        {
            WithGame("City: the basic industry estate (fire risk of heavy industry)", c =>
            {
                c.EnumValue("EstateType", "BI", 7);
            });
        }

        // ---------- Mod API (Trucks.cs): the traffic event ----------

        [Fact]
        public void ModApi_TrafficUpdatedEventExists()
        {
            WithGame("Mod API: the traffic update event that moves the cars for a truck with a siren", c =>
            {
                c.Event("SGModAPI", "TrafficUpdated", "System.Action", isStatic: true);
            });
        }
    }
}
