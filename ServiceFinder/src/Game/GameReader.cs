using ServiceFinder.src.Core.Domain;
using System.Collections.Generic;

namespace ServiceFinder.src.Game
{
    /// <summary>
    /// The only class that reads game objects (lots, budget, network loads).
    /// It copies them into plain snapshots, so the rest of the mod never touches game types.
    /// </summary>
    public sealed class GameReader
    {
        public CityState ReadCity()
        {
            MainInterface ui = MainInterface._;
            return new CityState
            {
                IsBankrupt = Budget._ != null && Budget._.IsBankrupt(),
                PowerLoad = ui != null ? ui.powerLoad : 0f,
                WaterLoad = ui != null ? ui.waterLoad : 0f,
                WasteLoad = ui != null ? ui.wasteLoad : 0f,
            };
        }

        /// <summary>Copies every service lot. Uses the same filter as the game's own building inspector.</summary>
        public IReadOnlyList<BuildingSnapshot> ReadBuildings()
        {
            List<BuildingSnapshot> result = new();
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return result;
            }

            for (int i = 0; i < lots.Length; i++)
            {
                LotUnit lu = lots[i];
                if (lu == null || lu.rci != RCI.S || lu.data.state == LotState.Provisional)
                {
                    continue;
                }

                Category? category = CategoryOf(lu);
                if (!category.HasValue)
                {
                    continue;
                }

                result.Add(Snapshot(i, lu, category.Value));
            }
            return result;
        }

        private static BuildingSnapshot Snapshot(int index, LotUnit lu, Category category)
        {
            bool utility = category.IsUtility();
            bool built = lu.data.state == LotState.Built;
            return new BuildingSnapshot
            {
                LotIndex = index,
                Category = category,
                TypeName = TypeNameOf(lu),
                IsBuilt = built,
                IsOpen = built && lu.data.booleans[6],
                IsConstructing = lu.data.state == LotState.Constructing,
                IsUpgrading = lu.data.state == LotState.Upgrading,
                IsVacant = lu.data.state == LotState.Vacant,
                Users = utility ? 0f : lu.data.residents,
                Capacity = utility ? 0f : (float)lu.GetServiceCapacity(),
                Workers = lu.data.workers,
                Jobs = lu.data.jobs,
                FundingPercent = Budget._ != null ? Budget._.GetGlobalFunding(lu.estate) : 100f,
                DesignYield = lu.realtime.layoutYield,
                Floors = lu.data.floorsReal,
                MaxFloors = EstateUtils.ServiceMaxFloors(lu.data.service),
                RoadlessPasses = lu.roadlessPasses,
                FloodChecks = lu.floodChecks,
                X = lu.data.center.x,
                Y = lu.data.center.y,
                Z = lu.data.center.z,
            };
        }

        /// <summary>The game's own name for the building. Empty when the game has none (the UI names parks).</summary>
        private static string TypeNameOf(LotUnit lu)
        {
            string key = EstateUtils.GetEstateLocKey(lu);
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            string text = Loc._ != null ? Loc._.Text(key) : null;
            return string.IsNullOrEmpty(text) || text == "'" + key + "'" ? lu.serviceType.ToString() : text;
        }

        /// <summary>Maps a game lot to a category. Unknown service types fall back to their estate type.</summary>
        private static Category? CategoryOf(LotUnit lu)
        {
            switch (lu.serviceType)
            {
                case ServiceType.Elementary:
                case ServiceType.HighSchool:
                case ServiceType.University: return Category.Education;
                case ServiceType.Hospital: return Category.Health;
                case ServiceType.Police:
                case ServiceType.Prison:
                case ServiceType.Fire: return Category.Security;
                case ServiceType.Gas: return Category.Energy;
                case ServiceType.Pump: return Category.Water;
                case ServiceType.Landfill:
                case ServiceType.Recycling: return Category.Waste;
                case ServiceType.Park: return Category.Parks;
                case ServiceType.Depot: return Category.Transport;
            }
            return lu.estate switch
            {
                EstateType.EDU => (Category?)Category.Education,
                EstateType.HOS => (Category?)Category.Health,
                EstateType.POL or EstateType.FIR => (Category?)Category.Security,
                EstateType.POW => (Category?)Category.Energy,
                EstateType.WAT => (Category?)Category.Water,
                EstateType.WAS => (Category?)Category.Waste,
                EstateType.LEI => (Category?)Category.Parks,
                EstateType.TRA => (Category?)Category.Transport,
                _ => null,
            };
        }
    }
}
