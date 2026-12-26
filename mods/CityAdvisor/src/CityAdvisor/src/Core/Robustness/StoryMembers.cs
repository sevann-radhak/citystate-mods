using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Robustness
{
    /// <summary>
    /// The game members that the home story reads. Its own list, as the story is read by its own reader (Game/HomeStoryReader).
    /// The helpers of GameMembers are private, so the members are written out here.
    /// </summary>
    public static class StoryMembers
    {
        /// <summary>Every member that the story reads, or that its later part (the "now" line) will read.</summary>
        public static readonly IReadOnlyList<GameMember> All = Of(
            Fields("LotHousehold", "members", "workLotIndex", "homeLotIndex", "homeHouseholdIndex", "workPathIndex", "commute",
                "transitUse", "allAgentsIndex"),
            Methods("LotHousehold", "GetWorkingMembers"),
            Fields("LotData", "households", "residents", "serviceSubTo"),
            Fields("LotUnit", "data", "realtime"),
            Properties("LotUnit", "rci", "estate", "serviceType"),
            Methods("LotUnit", "GetServiceCapacity"),
            Fields("LotRealtime", "serviceUsers"),
            Fields("LotManager", "_", "lots"),
            Methods("LotManager", "TryGetAgentHousehold"),
            Methods("Namology", "GetAgentName"),
            Fields("Census", "_", "households"),
            Fields("TrafficManager", "allPaths", "allAgents"),
            Methods("TrafficManager", "GetPathTravelTime"),
            Fields("TrafficAgent", "state", "pathIndex", "goingToWork", "activity", "householdType", "commute", "homeLotIndex", "householdIndex"),
            Fields("Activities", "_", "rules"),
            Fields("ActivityRule", "goingKey", "atKey"));

        private static List<GameMember> Of(params IEnumerable<GameMember>[] parts)
        {
            return parts.SelectMany(p => p).ToList();
        }

        private static IEnumerable<GameMember> Fields(string type, params string[] names)
        {
            return names.Select(n => new GameMember(type, MemberKind.Field, n));
        }

        private static IEnumerable<GameMember> Properties(string type, params string[] names)
        {
            return names.Select(n => new GameMember(type, MemberKind.Property, n));
        }

        private static IEnumerable<GameMember> Methods(string type, params string[] names)
        {
            return names.Select(n => new GameMember(type, MemberKind.Method, n));
        }
    }
}
