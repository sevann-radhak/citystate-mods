using CityAdvisor.src.Core.Outcomes;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// Reads the values of one household for the "story" view (1.1 of the 2.2.0 plan). Main thread only. Reads only: no game field
    /// is assigned. The one side effect is in GetPathTravelTime, which stores its result in allPathTimes; the game calls the same
    /// method with the same arguments, so the game's own numbers do not change. Block 3 confirms it in the game.
    /// Nothing calls this reader yet.
    /// </summary>
    public static class HomeStoryReader
    {
        /// <summary>The household the player has selected in the census panel, or 0 when there is none or on any error.</summary>
        public static int SelectedInGame()
        {
            try
            {
                return ReadSelected();
            }
            catch (Exception)
            {
                return 0;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int ReadSelected()
        {
            Census census = Census._;
            if (census == null || census.households == null)
            {
                return 0;
            }
            return census.households.value;
        }

        /// <summary>
        /// The values of the household at <paramref name="position"/> in the list of the building, or null. The position is clamped
        /// to the list. Null on any error (a missing game member included).
        /// </summary>
        public static HomeStoryInput Read(int lotIndex, int position)
        {
            try
            {
                return ReadCore(lotIndex, position);
            }
            catch (Exception)
            {
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static HomeStoryInput ReadCore(int lotIndex, int position)
        {
            LotUnit[] lots = LotManager.lots;
            if (lots == null || lotIndex < 0 || lotIndex >= lots.Length)
            {
                return null;
            }

            LotUnit lu = lots[lotIndex];
            if (lu == null || lu.data == null || lu.rci != RCI.R || lu.data.residents <= 0)
            {
                return null;
            }

            HomeClass homeClass;
            switch (lu.estate)
            {
                case EstateType.LC: homeClass = HomeClass.Low; break;
                case EstateType.MC: homeClass = HomeClass.Middle; break;
                case EstateType.UC: homeClass = HomeClass.High; break;
                default: return null;
            }

            LotHousehold[] hs = lu.data.households;
            if (hs == null)
            {
                return null;
            }

            // The same list that the census shows: the households with members, in order.
            var members = new List<int>(hs.Length);
            for (int i = 0; i < hs.Length; i++)
            {
                members.Add(hs[i].members);
            }

            IReadOnlyList<int> slots = HomeStory.Slots(members);
            if (slots.Count == 0)
            {
                return null;
            }

            int pos = HomeStory.ClampPosition(position, slots.Count);
            int hhIndex = slots[pos];
            LotHousehold hh = hs[hhIndex];

            string name = Namology.GetAgentName(hh.homeHouseholdIndex, hh.homeLotIndex);

            // Work: the job lot must exist, with its data.
            int jobLot = hh.workLotIndex;
            bool hasJob = jobLot >= 0 && jobLot < lots.Length && lots[jobLot] != null && lots[jobLot].data != null;
            LotUnit work = hasJob ? lots[jobLot] : null;
            int workers = hh.GetWorkingMembers(hh.members);

            StoryPlace? place = hasJob ? HomeStory.PlaceOf(work.estate.ToString(), work.serviceType.ToString()) : (StoryPlace?)null;

            // Time: only with a job, and a route with two points or more.
            float? tripSeconds = null;
            float? freeSeconds = null;
            if (hasJob)
            {
                var paths = TrafficManager.allPaths;
                int path = hh.workPathIndex;
                if (paths != null && path >= 0 && path < paths.Length && paths[path] != null && paths[path].Length >= 2)
                {
                    float free;
                    float seconds = TrafficManager.GetPathTravelTime(path, lu, work, out free);
                    tripSeconds = seconds;
                    freeSeconds = free;
                }
            }

            StoryTrip trip = HomeStory.TripOf(hasJob, (int)hh.commute, (int)hh.transitUse);

            // Schools: the building's subscriptions. A lot that no longer exists counts as -1.
            int[] subs = lu.data.serviceSubTo;
            int primaryLot = SchoolLot(lots, subs, (int)ServiceType.Elementary);
            int highLot = SchoolLot(lots, subs, (int)ServiceType.HighSchool);

            return new HomeStoryInput
            {
                LotIndex = lotIndex,
                HouseholdIndex = hhIndex,
                Position = pos,
                Count = slots.Count,
                Name = name,
                Class = homeClass,
                Members = hh.members,
                WorkingMembers = workers,
                WorkLot = hasJob ? jobLot : -1,
                Place = place,
                Trip = trip,
                WorkPath = hasJob ? hh.workPathIndex : -1,
                TripSeconds = tripSeconds,
                FreeSeconds = freeSeconds,
                PrimaryLot = primaryLot,
                HighSchoolLot = highLot,
                PrimaryUsage = UsageOf(lots, primaryLot),
                HighSchoolUsage = UsageOf(lots, highLot),
                AgentIndex = hh.allAgentsIndex,
            };
        }

        /// <summary>The lot of a school subscription, or -1 when it is missing or no longer exists.</summary>
        private static int SchoolLot(LotUnit[] lots, int[] subs, int index)
        {
            if (subs == null || index < 0 || index >= subs.Length)
            {
                return -1;
            }

            int lot = subs[index];
            return lot >= 0 && lot < lots.Length && lots[lot] != null ? lot : -1;
        }

        /// <summary>The use of a school in %, or null when the lot is -1 or its capacity is not above 0.</summary>
        private static float? UsageOf(LotUnit[] lots, int lot)
        {
            if (lot < 0)
            {
                return null;
            }

            LotUnit school = lots[lot];
            float capacity = school.GetServiceCapacity();
            if (capacity <= 0f)
            {
                return null;
            }
            return school.realtime.serviceUsers * 100f / capacity;
        }
    }
}
