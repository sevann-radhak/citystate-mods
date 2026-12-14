using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// The only class that reads game objects (lots, budget, network loads).
    /// It copies them into plain snapshots, so the rest of the mod never touches game types.
    /// </summary>
    public sealed class GameReader
    {
        // Service types each kind of lot needs. Residential lots need six, businesses only police and fire.
        private static readonly ServiceType[] ResidentialNeeds =
        {
            ServiceType.Elementary,
            ServiceType.HighSchool,
            ServiceType.University,
            ServiceType.Hospital,
            ServiceType.Police,
            ServiceType.Fire,
        };

        private static readonly ServiceType[] BusinessNeeds = { ServiceType.Police, ServiceType.Fire };

        public CityState ReadCity()
        {
            MainInterface ui = MainInterface._;
            return new CityState
            {
                IsBankrupt = Budget._ != null && Budget._.IsBankrupt(),
                HasFireBuildings = HasBuiltFireStation(),
                Population = World._ != null ? World._.population : (int?)null,
                MonthlyCashFlow = Budget._ != null ? (float)Budget._.monthlyCashFlow : (float?)null,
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

        /// <summary>
        /// Copies the service needs of every residential and business lot that is built or upgrading.
        /// Lots without any need are skipped. Read once per scan, together with the buildings.
        /// </summary>
        public IReadOnlyList<LotNeedSnapshot> ReadLotNeeds()
        {
            List<LotNeedSnapshot> result = new();
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return result;
            }

            for (int i = 0; i < lots.Length; i++)
            {
                LotUnit lu = lots[i];
                if (lu == null || lu.rci == RCI.S)
                {
                    continue;
                }

                if (lu.data.state is not LotState.Built and not LotState.Upgrading)
                {
                    continue;
                }

                bool residential = lu.rci == RCI.R;
                bool business = lu.rci is RCI.C or RCI.I or RCI.O;
                if (!residential && !business)
                {
                    continue;
                }

                List<ServiceNeed> needs = new();
                foreach (ServiceType type in residential ? ResidentialNeeds : BusinessNeeds)
                {
                    ServiceNeed need = NeedOf(lots, lu, type);
                    if (need != null)
                    {
                        needs.Add(need);
                    }
                }

                if (needs.Count > 0)
                {
                    result.Add(new LotNeedSnapshot(i, residential, lu.data.center.x, lu.data.center.y, lu.data.center.z, needs));
                }
            }
            return result;
        }

        /// <summary>The need of one lot for one service type. Null when the lot has no demand for it.</summary>
        private static ServiceNeed NeedOf(LotUnit[] lots, LotUnit lu, ServiceType type)
        {
            float users = LotManager.GetServiceUsage(lu.data, type);
            CoverageService? service = ServiceTypes.CoverageOf(type);
            if (users <= 0f || !service.HasValue)
            {
                return null;
            }

            int assigned = AssignedLot(lots, lu, type);
            float distance = -1f;
            if (assigned >= 0)
            {
                float dx = lu.data.center.x - lots[assigned].data.center.x;
                float dz = lu.data.center.z - lots[assigned].data.center.z;
                distance = (float)System.Math.Sqrt((dx * dx) + (dz * dz));
            }
            return new ServiceNeed(service.Value, users, assigned, distance);
        }

        /// <summary>
        /// Lot index of the building that serves the lot for this type. -1 when there is none, the index is
        /// out of range, the lot is empty, or the lot is not a building of this type.
        /// </summary>
        private static int AssignedLot(LotUnit[] lots, LotUnit lu, ServiceType type)
        {
            int[] subscriptions = lu.data.serviceSubTo;
            int index = (int)type;
            if (subscriptions == null || index < 0 || index >= subscriptions.Length)
            {
                return -1;
            }

            int candidate = subscriptions[index];
            if (candidate < 0 || candidate >= lots.Length)
            {
                return -1;
            }

            LotUnit building = lots[candidate];
            return building != null && building.serviceType == type ? candidate : -1;
        }

        /// <summary>True when a fire station is built. Fire is not in Early Access, so the city may have none.</summary>
        private static bool HasBuiltFireStation()
        {
            LotUnit[] lots = LotManager.lots;
            if (lots == null)
            {
                return false;
            }

            for (int i = 0; i < lots.Length; i++)
            {
                LotUnit lu = lots[i];
                if (lu != null && lu.serviceType == ServiceType.Fire && lu.data.state == LotState.Built)
                {
                    return true;
                }
            }
            return false;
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
                Service = ServiceTypes.CoverageOf(lu.serviceType),
                Kind = ServiceTypes.KindOf(lu.serviceType),
                NativeType = string.IsNullOrEmpty(TypeNameOf(lu)) ? -1 : (int)lu.serviceType,
                IsBuilt = built,
                IsOpen = built && lu.data.booleans[6],
                IsConstructing = lu.data.state == LotState.Constructing,
                IsUpgrading = lu.data.state == LotState.Upgrading,
                IsVacant = lu.data.state == LotState.Vacant,
                Users = utility ? 0f : lu.data.residents,
                Capacity = utility ? 0f : (float)lu.GetServiceCapacity(),
                ExpectedCapacity = utility ? 0f : lu.GetServiceExpectedCapacity(),
                Workers = lu.data.workers,
                Jobs = lu.data.jobs,
                FundingPercent = Budget._ != null ? Budget._.GetGlobalFunding(lu.estate) : 100f,
                DesignYield = lu.realtime.layoutYield,
                MonthlyCost = MonthlyCostOf(lu, utility),
                Floors = lu.data.floorsReal,
                MaxFloors = EstateUtils.ServiceMaxFloors(lu.data.service),
                RoadlessPasses = lu.roadlessPasses,
                FloodChecks = lu.floodChecks,
                X = lu.data.center.x,
                Y = lu.data.center.y,
                Z = lu.data.center.z,
            };
        }

        /// <summary>The game's monthly cost of the service: wages and funding. Utilities count jobs. Zero when unknown.</summary>
        private static float MonthlyCostOf(LotUnit lu, bool utility)
        {
            try
            {
                return lu.data.GetServiceCost(utility ? lu.data.jobs : lu.data.workers);
            }
            catch (System.Exception)
            {
                return 0f;
            }
        }

        /// <summary>The game's own name for the building. Empty when the game has none (the UI names parks).</summary>
        private static string TypeNameOf(LotUnit lu)
        {
            string key = EstateUtils.GetEstateLocKey(lu);
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            string text = Loc._?.Text(key);
            return string.IsNullOrEmpty(text) || text == "'" + key + "'" ? lu.serviceType.ToString() : text;
        }

        /// <summary>Maps a game lot to a category. Unknown service types fall back to their estate type.</summary>
        private static Category? CategoryOf(LotUnit lu)
        {
            return lu.serviceType switch
            {
                ServiceType.Elementary or ServiceType.HighSchool or ServiceType.University => (Category?)Category.Education,
                ServiceType.Hospital => (Category?)Category.Health,
                ServiceType.Police or ServiceType.Prison or ServiceType.Fire => (Category?)Category.Security,
                ServiceType.Gas => (Category?)Category.Energy,
                ServiceType.Pump => (Category?)Category.Water,
                ServiceType.Landfill or ServiceType.Recycling => (Category?)Category.Waste,
                ServiceType.Park => (Category?)Category.Parks,
                ServiceType.Depot => (Category?)Category.Transport,
                _ => lu.estate switch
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
                },
            };
        }
    }
}
