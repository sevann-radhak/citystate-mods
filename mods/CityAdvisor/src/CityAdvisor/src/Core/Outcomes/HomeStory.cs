using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>Whether the household works, has no job, or is not counted: no job and no worker counted by the game.</summary>
    public enum StoryWork { NotCounted, NoJob, Works }

    /// <summary>The kind of place where the household works.</summary>
    public enum StoryPlace { Shop, Office, Industry, Education, Hospital, Police, Fire, PublicService }

    /// <summary>How the household goes to work. Unknown when there is no job or the game gives no mode.</summary>
    public enum StoryTrip { Unknown, Car, Walk, Bus, Rail, Ferry, CableCar, FerryOrCable, OtherLine }

    /// <summary>The school of the building: none, unknown, ok or full.</summary>
    public enum StorySchool { Unknown, None, Ok, Full }

    /// <summary>The row or state that holds the household back.</summary>
    public enum StoryBrake { None, NoJob, Ready, Jobs, Health, Housing, Taxes, Commute }

    /// <summary>The values of one household, copied from the game in one moment. No game types.</summary>
    public sealed record HomeStoryInput
    {
        /// <summary>The building of the household.</summary>
        public int LotIndex { get; init; }

        /// <summary>The index of the household in the building's list.</summary>
        public int HouseholdIndex { get; init; }

        /// <summary>The place of the household in the player's list, from 0.</summary>
        public int Position { get; init; }

        /// <summary>The total of households in the player's list.</summary>
        public int Count { get; init; }

        /// <summary>The name of the game.</summary>
        public string Name { get; init; }

        /// <summary>The class of the building.</summary>
        public HomeClass Class { get; init; }

        /// <summary>The people of the household.</summary>
        public int Members { get; init; }

        /// <summary>The people of the household who work.</summary>
        public int WorkingMembers { get; init; }

        /// <summary>The lot of the job. -1 without a job.</summary>
        public int WorkLot { get; init; } = -1;

        /// <summary>The place of the job. Null without a job.</summary>
        public StoryPlace? Place { get; init; }

        /// <summary>The way to the job. Unknown without a job.</summary>
        public StoryTrip Trip { get; init; }

        /// <summary>The game's index of the path to the job (LotHousehold.workPathIndex), to ask a ferry mod about the trip. -1: none.</summary>
        public int WorkPath { get; init; } = -1;

        /// <summary>The real trip in seconds. Null when the game gives none.</summary>
        public float? TripSeconds { get; init; }

        /// <summary>The trip in seconds without traffic. Null when the game gives none.</summary>
        public float? FreeSeconds { get; init; }

        /// <summary>The primary school lot. -1 when there is none.</summary>
        public int PrimaryLot { get; init; } = -1;

        /// <summary>The high school lot. -1 when there is none.</summary>
        public int HighSchoolLot { get; init; } = -1;

        /// <summary>The use of the primary school in %. Null when unknown.</summary>
        public float? PrimaryUsage { get; init; }

        /// <summary>The use of the high school in %. Null when unknown.</summary>
        public float? HighSchoolUsage { get; init; }

        /// <summary>The agent index of the household (allAgentsIndex), or -1.</summary>
        public int AgentIndex { get; init; } = -1;
    }

    /// <summary>The rules that turn the values of a household into its story. Pure: no game calls.</summary>
    public static class HomeStory
    {
        /// <summary>The longest trip in seconds that is read. The game uses 10 000 s for a line without buses.</summary>
        private const float MaxSeconds = 7200f;

        /// <summary>The indices of the members that are not zero, in order.</summary>
        public static IReadOnlyList<int> Slots(IReadOnlyList<int> members)
        {
            var slots = new List<int>();
            if (members == null)
            {
                return slots;
            }

            for (int i = 0; i < members.Count; i++)
            {
                if (members[i] != 0)
                {
                    slots.Add(i);
                }
            }
            return slots;
        }

        /// <summary>The position inside the list, between 0 and count - 1. -1 when the list is empty.</summary>
        public static int ClampPosition(int position, int count)
        {
            if (count <= 0)
            {
                return -1;
            }
            return Math.Min(Math.Max(position, 0), count - 1);
        }

        /// <summary>The job decides: the game also gives jobs to households that it counts with 0 workers. Without a job, 0 workers is not a brake.</summary>
        public static StoryWork WorkOf(int workingMembers, bool hasJob)
        {
            if (hasJob)
            {
                return StoryWork.Works;
            }
            return workingMembers > 0 ? StoryWork.NoJob : StoryWork.NotCounted;
        }

        /// <summary>The kind of place from the building's estate and service names (the game's enum names).</summary>
        public static StoryPlace PlaceOf(string estate, string service)
        {
            switch (service)
            {
                case "Elementary":
                case "HighSchool":
                case "University":
                case "PrivateElementary":
                case "PrivateHighSchool":
                    return StoryPlace.Education;
                case "Hospital": return StoryPlace.Hospital;
                case "Police": return StoryPlace.Police;
                case "Fire": return StoryPlace.Fire;
            }

            if (!string.IsNullOrEmpty(service) && service != "None")
            {
                return StoryPlace.PublicService;
            }

            switch (estate)
            {
                case "BR":
                case "AR":
                    return StoryPlace.Shop;
                case "BO":
                case "AO":
                    return StoryPlace.Office;
                case "BI":
                case "AI":
                    return StoryPlace.Industry;
                default:
                    return StoryPlace.PublicService;
            }
        }

        /// <summary>The way to the job. Transit first: a bus rider also has commute 1.</summary>
        public static StoryTrip TripOf(bool hasJob, int commute, int transitUse)
        {
            if (!hasJob)
            {
                return StoryTrip.Unknown;
            }
            if (transitUse == 2)
            {
                return StoryTrip.Rail;
            }
            if (transitUse == 1)
            {
                return StoryTrip.Bus;
            }
            if (commute == 1)
            {
                return StoryTrip.Walk;
            }
            if (commute == 0)
            {
                return StoryTrip.Car;
            }
            return StoryTrip.Unknown;
        }

        /// <summary>A time in seconds that can be read: finite, above 0, and not above 7200 s. Else null.</summary>
        private static float? ValidSeconds(float? seconds)
        {
            if (seconds == null || float.IsNaN(seconds.Value) || float.IsInfinity(seconds.Value))
            {
                return null;
            }
            if (seconds.Value <= 0f || seconds.Value > MaxSeconds)
            {
                return null;
            }
            return seconds;
        }

        /// <summary>Whole minutes, at least 1. Null when the time cannot be read.</summary>
        public static int? Minutes(float? seconds)
        {
            float? valid = ValidSeconds(seconds);
            if (valid == null)
            {
                return null;
            }
            return Math.Max(1, (int)Math.Round(valid.Value / 60f, MidpointRounding.AwayFromZero));
        }

        /// <summary>Minutes of traffic: only for a car, with both times valid. Null when it is under 1 minute.</summary>
        public static int? JamMinutes(StoryTrip trip, float? seconds, float? free)
        {
            if (trip != StoryTrip.Car)
            {
                return null;
            }

            float? real = ValidSeconds(seconds);
            float? clear = ValidSeconds(free);
            if (real == null || clear == null)
            {
                return null;
            }

            int jam = (int)Math.Round((real.Value - clear.Value) / 60f, MidpointRounding.AwayFromZero);
            if (jam < 1)
            {
                return null;
            }

            // The road always takes some time, so the traffic is never the whole trip: rounding must not say so.
            int? total = Minutes(seconds);
            if (total != null)
            {
                jam = Math.Min(jam, total.Value - 1);
            }
            return jam < 1 ? (int?)null : jam;
        }

        /// <summary>The school of the building. A use above 100 % is full; 100 % is still ok.</summary>
        public static StorySchool SchoolOf(int lot, float? usage)
        {
            if (lot < 0)
            {
                return StorySchool.None;
            }
            if (usage == null || float.IsNaN(usage.Value))
            {
                return StorySchool.Unknown;
            }
            return usage.Value > 100f ? StorySchool.Full : StorySchool.Ok;
        }

        /// <summary>
        /// What holds the household back. Without a job, the job. Else the main row of the wealth (HomeWealth.MainBrake),
        /// or Ready when the household can already move up. The same answer as the wealth view.
        /// </summary>
        public static StoryBrake BrakeOf(StoryWork work, HomeWealthInput home)
        {
            if (work == StoryWork.NoJob)
            {
                return StoryBrake.NoJob;
            }
            if (home == null)
            {
                return StoryBrake.None;
            }
            if (HomeWealth.ReadyToMoveUp(home.Class, home.GameWealth))
            {
                return StoryBrake.Ready;
            }

            WealthRow? row = HomeWealth.MainBrake(home);
            if (row == null)
            {
                return StoryBrake.None;
            }

            switch (row.Value)
            {
                case WealthRow.Jobs: return StoryBrake.Jobs;
                case WealthRow.Health: return StoryBrake.Health;
                case WealthRow.Housing: return StoryBrake.Housing;
                case WealthRow.Taxes: return StoryBrake.Taxes;
                default: return StoryBrake.Commute;
            }
        }

        /// <summary>
        /// The text key of the "now" line. Copies the decision of the game's agent view (CensusAgent.ShowAgentData).
        /// goingToWork with the traveler parked means it is at home and will leave later.
        /// </summary>
        public static string NowKeyOf(string state, int pathIndex, bool goingToWork, bool hasActivity, string goingKey, string atKey)
        {
            if (state == "WaitingAtStop")
            {
                return "agent_waiting_bus";
            }
            if (state == "Parked" || (state == "Local" && pathIndex > 0))
            {
                if (goingToWork)
                {
                    return "agent_at_home";
                }
                return hasActivity ? atKey : "agent_at_work";
            }
            if (goingToWork && hasActivity)
            {
                return goingKey;
            }
            return goingToWork ? "agent_going_to_work" : "agent_going_home";
        }
    }
}
