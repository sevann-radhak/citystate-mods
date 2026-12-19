using CityAdvisor.src.Core.Outcomes;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace CityAdvisor.src.Game
{
    /// <summary>Reads the wealth values of one home (P1, P2, P9). Main thread only. Reads only.</summary>
    public static class HomeWealthReader
    {
        private const int LowAllowed = 3;      // LotData.booleans[3]: low income homes are allowed on the lot
        private const int MiddleAllowed = 4;   // LotData.booleans[4]: middle income homes are allowed on the lot

        /// <summary>
        /// The values of a built (or upgrading) home with residents, or null. Throws on a missing game member: call it inside try/catch.
        /// toAbandon: see <see cref="AbandonSet"/>. An error in the abandon values leaves them at 0 and its text in abandonError (the
        /// first one stays); the wealth values do not need them.
        /// </summary>
        public static HomeWealthInput Read(LotUnit[] lots, int index, LotUnit lu, HashSet<LotUnit> toAbandon, ref string abandonError)
        {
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

            bool[] b = lu.data.booleans;
            bool lowerAllowed = homeClass == HomeClass.Middle ? b != null && b.Length > LowAllowed && b[LowAllowed]
                : homeClass == HomeClass.High && b != null && b.Length > MiddleAllowed && b[MiddleAllowed];

            // The working members and those with a job, as LotUtils.UpdateResidentialProductivity counts them.
            int workers = 0, employed = 0;
            LotHousehold[] hs = lu.data.households;
            if (hs != null)
            {
                for (int k = 0; k < hs.Length; k++)
                {
                    int w = hs[k].GetWorkingMembers(hs[k].members);
                    workers += w;
                    int job = hs[k].workLotIndex;
                    if (w > 0 && job >= 0 && job < lots.Length && lots[job] != null)
                    {
                        employed += w;
                    }
                }
            }

            (int Flood, int Roadless, int NoRoute, int LowLand, bool Listed) abandon = default;
            try
            {
                abandon = ReadAbandon(lu, toAbandon);
            }
            catch (Exception e)
            {
                abandonError ??= e.GetType().Name + ": " + e.Message;
            }

            return new HomeWealthInput
            {
                LotIndex = index,
                Class = homeClass,
                Residents = lu.data.residents,
                Occupants = lu.data.Occupants(),
                Productivity = lu.realtime.productivity,
                TaxScore = lu.realtime.tax,
                PropertyRent = lu.realtime.propertyRent,
                HomeValue = lu.realtime.homeValue,
                HealthcareCost = lu.realtime.healthcareCost,
                Health = lu.data.health,
                CommuteSeconds = lu.realtime.commuteSeconds,
                GameWealth = lu.realtime.wealth,
                LandValue = lu.realtime.landValue,
                LandAffordable = lu.realtime.landAffordable,
                BuildingAffordable = lu.realtime.buildingAffordable,
                BuildingScore = lu.realtime.buildingScore,
                Livability = lu.realtime.livability,
                Floors = lu.data.floorsReal,
                Garage = lu.RequireUndergroundParking(),
                Workers = workers,
                Employed = employed,
                LowerClassAllowed = lowerAllowed,
                X = lu.data.center.x,
                Y = lu.data.center.y,
                Z = lu.data.center.z,
                FloodChecks = abandon.Flood,
                RoadlessPasses = abandon.Roadless,
                NoRoutePasses = abandon.NoRoute,
                LowLandValuePasses = abandon.LowLand,
                InAbandonList = abandon.Listed,
            };
        }

        /// <summary>The game's abandon counters of one lot (P3). Its own method: a missing member throws here, not in Read.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (int Flood, int Roadless, int NoRoute, int LowLand, bool Listed) ReadAbandon(LotUnit lu, HashSet<LotUnit> toAbandon)
        {
            return (lu.floodChecks, lu.lostRoadAccess ? lu.roadlessPasses : 0, lu.noRoutePasses, lu.lowLandValuePasses,
                toAbandon != null && toAbandon.Contains(lu));
        }

        /// <summary>The lots the game chose to abandon or move down in its last pass (Economy.toAbandon). Null on any error.</summary>
        public static HashSet<LotUnit> AbandonSet()
        {
            try
            {
                return ReadAbandonSet();
            }
            catch (Exception)
            {
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static HashSet<LotUnit> ReadAbandonSet()
        {
            var set = new HashSet<LotUnit>();
            if (Economy.toAbandon != null)
            {
                foreach (var item in Economy.toAbandon)
                {
                    if (item.Item1 != null)
                    {
                        set.Add(item.Item1);
                    }
                }
            }
            return set;
        }

        /// <summary>The same for one lot by index, for the selected home. Null on any error or when it is not a home with residents.</summary>
        public static HomeWealthInput ReadOne(int index)
        {
            try
            {
                LotUnit[] lots = LotManager.lots;
                string ignored = null;
                return index >= 0 && lots != null && index < lots.Length ? Read(lots, index, lots[index], AbandonSet(), ref ignored) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
