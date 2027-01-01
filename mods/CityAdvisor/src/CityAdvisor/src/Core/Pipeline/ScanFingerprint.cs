using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Pipeline
{
    /// <summary>
    /// A hash of everything the building analysis and the advisors read (not the transit lines or the roads: the bus parts
    /// run at every scan). Two scans with the same fingerprint give the same report and the same advisor cards, so the host
    /// skips the analysis and reuses them (design 1.5, D). Numbers are rounded so that noise in the last decimals does not
    /// hide an unchanged city; every field that moves a card is in it. Pure.
    /// </summary>
    public static class ScanFingerprint
    {
        public static ulong Of(AnalysisInput input)
        {
            Fnv h = Fnv.Start();
            if (input == null)
            {
                return h.Value;
            }

            AddBuildings(ref h, input.Buildings);
            AddNeeds(ref h, input.LotNeeds);
            AddCity(ref h, input.City);
            AddServices(ref h, input.Services);
            AddZone(ref h, input.City, input.BusAdvice?.Roads);
            AddParks(ref h, input.City);
            return h.Value;
        }

        /// <summary>2.6.0 D: the park list is redrawn when a park changes: number, position, size, score, part or visit.</summary>
        private static void AddParks(ref Fnv h, CityState city)
        {
            h.Add(CityAdvisor.src.Core.Nature.ParkListModel.Signature(CityAdvisor.src.Core.Nature.ParkSummary.ListOf(city?.GameParks)));
            // 2.7.0 CA-6: what the gap ("a park is missing here") depends on, not the gap: its search is slow and this runs on the game's
            // thread. The residents of the homes are in AddCity.
            if (city?.GameParks != null)
            {
                foreach (CityAdvisor.src.Core.Nature.ParkFacts p in city.GameParks)
                {
                    h.Add((int)p.X);
                    h.Add((int)p.Z);
                    h.Add(p.Cells);
                }
            }
            if (city?.Homes != null)
            {
                foreach (CityAdvisor.src.Core.Outcomes.HomeHealthInput home in city.Homes)
                {
                    h.Add(home.ParksNature < CityAdvisor.src.Core.Nature.ParkGap.LowNature);
                }
            }
            // B11: the gap also depends on the park buildings (built ones, their centres).
            if (city?.Parks != null)
            {
                foreach (CityAdvisor.src.Core.Domain.ParkSnapshot b in city.Parks)
                {
                    if (b.IsBuilt)
                    {
                        h.Add((int)b.X);
                        h.Add((int)b.Z);
                        h.Add((int)b.Radius);
                    }
                }
            }
        }

        /// <summary>
        /// 1.6.0 §4.9.8: what chooses the streets of "Ver dónde". The streets are chosen after this, on the analysis thread, so their
        /// inputs are in the hash: the lots, the empty ones, the people without work and the roads.
        /// </summary>
        private static void AddZone(ref Fnv h, CityState city, IReadOnlyList<CityAdvisor.src.Core.Transit.RoadSnapshot> roads)
        {
            CityAdvisor.src.Core.Zoning.ZoneFacts zone = city?.Zone;
            if (zone == null)
            {
                h.Add(-5);
                return;
            }

            h.Add(zone.Sector);
            h.Add(zone.EmptyLots);
            foreach (CityAdvisor.src.Core.Zoning.ZoneCause cause in zone.Causes)
            {
                h.Add((int)cause);
            }
            h.Add(zone.Lots.Count);
            for (int i = 0; i < zone.Lots.Count; i++)
            {
                CityAdvisor.src.Core.Zoning.ZoneLot lot = zone.Lots[i];
                h.Add(unchecked((((int)lot.At.X * 73856093) ^ ((int)lot.At.Z * 19349663)) * 2) + (lot.Fits ? 1 : 0));
            }
            if (city.WealthHomes != null)
            {
                for (int i = 0; i < city.WealthHomes.Count; i++)
                {
                    h.Add(city.WealthHomes[i].Workers - city.WealthHomes[i].Employed);
                }
            }
            h.Add(roads?.Count ?? 0);
            for (int i = 0; roads != null && i < roads.Count; i++)
            {
                h.Add(roads[i].Index);
                h.Add((roads[i].IsHighway ? 1 : 0) | (roads[i].IsPedestrian ? 2 : 0));
            }
        }

        /// <summary>The fingerprint of one building: the panel uses it to see that the detail of a selected building did not change.</summary>
        public static ulong OfBuilding(BuildingSnapshot building)
        {
            Fnv h = Fnv.Start();
            AddBuildings(ref h, building == null ? null : new[] { building });
            return h.Value;
        }

        private static void AddBuildings(ref Fnv h, IReadOnlyList<BuildingSnapshot> buildings)
        {
            h.Add(buildings?.Count ?? 0);
            if (buildings == null)
            {
                return;
            }

            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingSnapshot b = buildings[i];
                h.Add(b.LotIndex);
                h.Add(b.Users, 10);
                h.Add(b.Capacity, 1);
                h.Add(b.ExpectedCapacity, 1);
                h.Add(b.Workers, 1);
                h.Add(b.Jobs, 1);
                h.Add(b.FundingPercent, 1);
                h.Add(b.MonthlyCost, 1);
                h.Add(b.Floors);
                h.Add((b.IsBuilt ? 1 : 0) | (b.IsOpen ? 2 : 0) | (b.IsConstructing ? 4 : 0) | (b.IsUpgrading ? 8 : 0) | (b.IsVacant ? 16 : 0)
                    | (b.HasSubscribers ? 32 : 0) | (b.CanAffordExpand ? 64 : 0) | (b.ExpandWithLoan ? 128 : 0));
                h.Add(b.GameCanExpand.HasValue ? (b.GameCanExpand.Value ? 2 : 1) : 0);
                h.Add(b.ExpandPrice, 1);
                h.Add(b.RoadlessPasses);
                h.Add(b.FloodChecks);
                h.Add(b.LostRoadAccess ? 1 : 0);
                h.Add(b.Status.HasValue ? (int)b.Status.Value + 1 : 0);
                h.Add(b.BuildingBudget, 1);
                h.Add(b.FailedPathfinds);
                h.Add(b.FleetInUse);
                h.Add(b.FleetSize);
                h.Add(b.IdleScans);
                h.Add(b.Trend.Known);
                h.Add(b.Trend.ChangePerMonth, 1000);
                h.Add(b.Trend.MonthsToFull ?? -1);
            }
        }

        private static void AddNeeds(ref Fnv h, IReadOnlyList<LotNeedSnapshot> lots)
        {
            h.Add(lots?.Count ?? 0);
            if (lots == null)
            {
                return;
            }

            for (int i = 0; i < lots.Count; i++)
            {
                LotNeedSnapshot lot = lots[i];
                h.Add(lot.LotIndex);
                h.Add(lot.ChoosesPrivate);   // 2.1.0: the private school line of a full school depends on it
                IReadOnlyList<ServiceNeed> needs = lot.Needs;
                for (int k = 0; k < needs.Count; k++)
                {
                    ServiceNeed n = needs[k];
                    h.Add((int)n.Service);
                    h.Add(n.Users, 1);
                    h.Add(n.AssignedLot);
                    h.Add(n.DistanceMeters, 0.1);
                }
            }
        }

        private static void AddCity(ref Fnv h, CityState city)
        {
            if (city == null)
            {
                h.Add(-1);
                return;
            }

            h.Add(city.IsBankrupt);
            h.Add(city.HasFireBuildings);
            h.Add((city.Population ?? -100000) / 100);
            h.Add((city.PopulationChange30 ?? -100000) / 10);
            h.Add(city.MonthlyCashFlow ?? float.NaN, 1);
            h.Add(city.PowerLoad, 100);
            h.Add(city.WaterLoad, 100);
            h.Add(city.WasteLoad, 100);
            h.Add(city.LinesBusesNeeded);
            h.Add(city.DepotBuses);
            h.Add(city.ResidentialLots);
            h.Add(city.Contract?.GetHashCode() ?? 0);

            if (city.NetworkMonths != null)
            {
                foreach (KeyValuePair<Category, int> pair in city.NetworkMonths)
                {
                    h.Add((int)pair.Key);
                    h.Add(pair.Value);
                }
            }

            if (city.GameAlerts != null)
            {
                for (int i = 0; i < city.GameAlerts.Count; i++)
                {
                    h.Add(city.GameAlerts[i]);
                }
            }

            if (city.NetworkUse != null)
            {
                foreach (KeyValuePair<Category, (float Consumption, float Capacity)> pair in city.NetworkUse)
                {
                    h.Add((int)pair.Key);
                    h.Add(pair.Value.Consumption, 1);
                    h.Add(pair.Value.Capacity, 1);
                }
            }

            if (city.Homes != null)
            {
                h.Add(city.Homes.Count);
                for (int i = 0; i < city.Homes.Count; i++)
                {
                    CityAdvisor.src.Core.Outcomes.HomeHealthInput home = city.Homes[i];
                    h.Add(home.LotIndex);
                    h.Add(home.Residents);
                    h.Add(home.HealthTarget, 1);
                    h.Add(home.HasHospital);
                    h.Add(home.HospitalQuality, 1);
                    h.Add(home.CommuteHospital, 1);
                    h.Add(home.ParksNature, 1);
                    h.Add(home.AirQuality, 1);
                    h.Add(home.Quietness, 1);
                }
            }

            // P1 to P3: the wealth of the homes and the game's abandon counters.
            h.Add(city.WealthHomes?.Count ?? -1);
            if (city.WealthHomes != null)
            {
                for (int i = 0; i < city.WealthHomes.Count; i++)
                {
                    CityAdvisor.src.Core.Outcomes.HomeWealthInput w = city.WealthHomes[i];
                    h.Add(w.LotIndex);
                    h.Add(w.GameWealth, 1);
                    h.Add(w.Occupants);
                    h.Add(w.FloodChecks);
                    h.Add(w.RoadlessPasses);
                    h.Add(w.NoRoutePasses);
                    h.Add(w.LowLandValuePasses);
                    h.Add(((int)w.Class << 2) | (w.InAbandonList ? 1 : 0) | (w.LowerClassAllowed ? 2 : 0));
                }
            }

            if (city.Crime != null)
            {
                h.Add(city.Crime.Count);
                for (int i = 0; i < city.Crime.Count; i++)
                {
                    CityAdvisor.src.Core.Outcomes.CrimeInput c = city.Crime[i];
                    h.Add(c.LotIndex);
                    h.Add(c.Occupants);
                    h.Add(c.Security, 1);
                    h.Add(c.Education, 1);
                    h.Add(c.EducationTarget, 1);
                    h.Add(c.PoliceLot);
                    h.Add(c.PoliceQuality, 1);
                    h.Add(c.PoliceUsage, 100);
                    h.Add(c.PoliceBudget, 1);
                    h.Add(c.PoliceFunding, 1);
                }
            }

            if (city.AlertSpots != null)
            {
                h.Add(city.AlertSpots.Count);
                for (int i = 0; i < city.AlertSpots.Count; i++)
                {
                    h.Add((int)city.AlertSpots[i].Alert);
                    h.Add(city.AlertSpots[i].LotIndex);
                    h.Add((int)city.AlertSpots[i].Kind);
                }
            }

            if (city.AlertLots != null)
            {
                h.Add(city.AlertLots.Count);
                for (int i = 0; i < city.AlertLots.Count; i++)
                {
                    CityAdvisor.src.Core.Outcomes.AlertLot a = city.AlertLots[i];
                    h.Add(a.LotIndex);
                    h.Add(a.LandValue, 1);
                    h.Add(a.Parking, 1);
                    h.Add(a.CanDraw ? 1 : 0);   // 2.7.0 H
                    h.Add(a.Security, 1);
                    h.Add(a.Air, 1);
                    h.Add(a.CarShare, 1);
                    h.Add(a.Jobs);
                    h.Add(a.Workers);
                }
            }

            if (city.Jobs != null)
            {
                h.Add(city.Jobs.Workforce);
                h.Add(city.Jobs.Jobless);
                h.Add(city.Jobs.ShownRate, 100);
                h.Add(city.Jobs.FreeBusinessJobs);
                h.Add(city.Jobs.ResidentialDemand);
                h.Add(city.Jobs.LC);
                h.Add(city.Jobs.MC);
                h.Add(city.Jobs.UC);
                if (city.Jobs.Sectors != null)
                {
                    foreach (CityAdvisor.src.Core.Outcomes.SectorJobs s in city.Jobs.Sectors)
                    {
                        h.Add(s.Demand, 10);
                        h.Add(s.TaxRate, 10);
                        h.Add(s.Jobs);
                    }
                }
            }

            if (city.Parks != null)
            {
                h.Add(city.Parks.Count);
                for (int i = 0; i < city.Parks.Count; i++)
                {
                    h.Add(city.Parks[i].LotIndex);
                    h.Add(city.Parks[i].Workers);
                }
            }

            AddOverview(ref h, city.Overview);
        }

        private static void AddOverview(ref Fnv h, CityAdvisor.src.Core.City.CityOverview overview)
        {
            if (overview == null)
            {
                h.Add(-2);
                return;
            }

            CityAdvisor.src.Core.City.FinanceSnapshot f = overview.Finance;
            if (f != null)
            {
                h.Add(f.Balance, 1);
                h.Add(f.MonthlyCashFlow, 1);
                h.Add(f.OtherModsIncome, 1);   // 2.7.0 rev 1: the other mods' money changes the deficit card
                h.Add(f.Provisional);
                h.Add(f.TaxRevenue, 1);
                h.Add(f.ServiceCosts, 1);
                h.Add(f.DebtTotal, 1);
                h.Add(f.DebtLimit, 1);
                h.Add(f.DebtPayment, 1);
                h.Add(f.DebtInterest, 1);
                h.Add(f.DebtRepaymentRate);
                h.Add(f.ManualStep, 1);
                h.Add(f.AutoLoan);
                h.Add(f.AutoLoanRoom, 1);
                h.Add(f.Reserves, 1);
                h.Add(f.InflationRate, 100);
                h.Add(f.IsBankrupt);
                h.Add(f.DebtTrend12 ?? float.NaN, 100);
                h.Add(f.Spending?.Count ?? 0);
                h.Add(f.Taxes?.Count ?? 0);
                if (f.Taxes != null)
                {
                    foreach (CityAdvisor.src.Core.City.TaxLine t in f.Taxes)
                    {
                        h.Add(t.Rate, 10);
                        h.Add(t.Income, 1);
                        h.Add(t.GameInvestment ?? -1f, 1000);   // Design 2.3: another investment rule changes the tax advice
                    }
                }
                h.Add(f.LandTax?.Rate ?? -1f, 10);      // 1.9.0 B: the land tax row
                h.Add(f.LandTax?.Income ?? -1.0, 1);
                h.Add(f.LandTax?.Tiles ?? -1);   // 2.7.0 G6: the tiles that pay the land tax
            }

            CityAdvisor.src.Core.City.MilestoneSnapshot m = overview.Milestones;
            if (m != null)
            {
                h.Add(m.Stars);
                h.Add(m.Cheated);
                if (m.Goals != null)
                {
                    foreach (CityAdvisor.src.Core.City.MilestoneGoalView g in m.Goals)
                    {
                        h.Add(g.LabelKey);
                        h.Add(g.Value ?? float.NaN, 10);
                        h.Add(g.Target, 10);
                        h.Add(g.Met);
                        h.Add(g.Change3 ?? float.NaN, 10);
                    }
                }
            }

            CityAdvisor.src.Core.City.PulseSnapshot p = overview.Pulse;
            if (p != null)
            {
                h.Add(p.Productivity, 10);
                h.Add(p.ProductivityChange12 ?? float.NaN, 10);
                h.Add(p.CarShare ?? float.NaN, 10);
                h.Add(p.BusShare ?? float.NaN, 10);
                foreach (float quality in p.QualityOfLife12)
                {
                    h.Add(quality, 10);   // 2.1.0: the quality of life of the charts
                }
                h.Add(p.WalkShare ?? float.NaN, 10);
                h.Add(p.Indicators?.Count ?? 0);
            }

            CityAdvisor.src.Core.City.CityEconomy e = overview.Economy;
            if (e != null)
            {
                AddClass(ref h, e.Low);
                AddClass(ref h, e.Middle);
                AddClass(ref h, e.High);
                h.Add(e.Schools?.Count ?? 0);
                h.Add(e.NoUniversityShare, 100);
                h.Add(e.HasElementary);   // 1.3.2 F1
                h.Add(e.HasHighSchool);
            }

            h.Add(overview.WarmingUp);
            h.Add(overview.Settling);
            CityAdvisor.src.Core.City.ClassPotentials cp = overview.Classes;
            if (cp != null)
            {
                h.Add(cp.Informal, 0.1);
                h.Add(cp.Low, 0.1);
                h.Add(cp.Middle, 0.1);
                h.Add(cp.High, 0.1);
                h.Add(cp.Population, 0.1);
            }

            CityAdvisor.src.Core.City.DemandSnapshot dm = overview.Demand;
            if (dm != null)
            {
                foreach (CityAdvisor.src.Core.City.DemandLine d in dm.Lines)
                {
                    h.Add(Rounding.Whole(d.Demand));
                    h.Add(Rounding.Whole(d.Max));
                    h.Add(Rounding.Whole(d.Min));
                    h.Add(Rounding.Whole(d.Forecast));
                    h.Add(d.Occupants);
                    h.Add(Rounding.Whole(d.TaxRate));
                }
            }
        }

        private static void AddClass(ref Fnv h, CityAdvisor.src.Core.City.ClassStats c)
        {
            if (c == null)
            {
                h.Add(-3);
                return;
            }

            h.Add(c.Residents);
            h.Add(c.Lots);
            h.Add(c.AvgWealth, 1);
            h.Add(c.ReadyToUpgrade);
            h.Add(c.AvgProductivity, 1);
            h.Add(c.AvgPropertyRent ?? -1f, 1);
            h.Add(c.AvgLandAffordable ?? -1f, 1);
            h.Add(c.AvgBuildingAffordable ?? -1f, 1);
        }

        private static void AddServices(ref Fnv h, IReadOnlyDictionary<CoverageService, CityAdvisor.src.Core.Planning.ServiceNumbers> services)
        {
            if (services == null)
            {
                h.Add(-4);
                return;
            }

            foreach (KeyValuePair<CoverageService, CityAdvisor.src.Core.Planning.ServiceNumbers> pair in services)
            {
                h.Add((int)pair.Key);
                h.Add(pair.Value.FundingPercent, 1);
                h.Add(pair.Value.WageIndex, 100);
                h.Add(pair.Value.CostPerWorker, 1);
                h.Add(pair.Value.CostPerLot, 1);
                h.Add(pair.Value.CapacityPerWorker, 100);
                h.Add(pair.Value.WorkersPerBlock, 100);
            }
        }
    }
}
