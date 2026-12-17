using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CityAdvisor.src.Game
{
    /// <summary>Saved form of the usage history: one list of samples per lot.</summary>
    [Serializable]
    public sealed class HistoryFile
    {
        /// <summary>
        /// 4 (1.2.1): each lot also has its rounded position, and the network history is saved. Files of version 2 and 3 load
        /// as they are: a lot with no position accepts the first building that has its index; no network list means no forecast yet.
        /// </summary>
        public int version = 4;
        public List<HistoryLot> lots = new();

        /// <summary>Version 4: the monthly load of each utility network (users = load x 100, capacity = the critical mark x 100).</summary>
        public List<HistoryNetwork> networks = new();

        /// <summary>Version 3: one sample of the city per month (residents and money). A version 2 file has none: the list stays empty.</summary>
        public List<CityHistorySample> city = new();
    }

    [Serializable]
    public sealed class CityHistorySample
    {
        public int population;
        public double tax;
        public double costs;
        public double flow;
        public double balance;
    }

    [Serializable]
    public sealed class HistoryLot
    {
        public int lot;
        public int category;   // Category as int: a lot index reused by another category starts over
        public bool hasPosition;   // Version 4: x and z are the lot's rounded position. False in older files.
        public int x;
        public int z;
        public List<HistorySample> samples = new();
    }

    [Serializable]
    public sealed class HistoryNetwork
    {
        public int category;
        public List<HistorySample> samples = new();
    }

    [Serializable]
    public sealed class HistorySample
    {
        public float users;
        public float capacity;
    }

    /// <summary>Reads and writes history.json in the city's folder. Failures are reported by the caller.</summary>
    public static class HistoryStore
    {
        public const string FileName = "history.json";

        public static void Save(string folder, UsageHistory history, CityTrendHistory trends = null, NetworkHistory networks = null)
        {
            if (string.IsNullOrEmpty(folder) || history == null)
            {
                return;
            }

            HistoryFile file = new();
            foreach (int lot in history.Lots)
            {
                Category? category = history.CategoryOf(lot);
                HistoryLot entry = new() { lot = lot, category = (int)(category ?? Category.Education) };
                (int X, int Z)? position = history.PositionOf(lot);
                if (position.HasValue)
                {
                    entry.hasPosition = true;
                    entry.x = position.Value.X;
                    entry.z = position.Value.Z;
                }
                foreach (UsageSample s in history.SamplesOf(lot))
                {
                    entry.samples.Add(new HistorySample { users = s.Users, capacity = s.Capacity });
                }
                file.lots.Add(entry);
            }
            if (trends != null)
            {
                foreach (CitySample s in trends.Samples)
                {
                    file.city.Add(new CityHistorySample { population = s.Population, tax = s.TaxRevenue, costs = s.ServiceCosts, flow = s.CashFlow, balance = s.Balance });
                }
            }
            if (networks != null)
            {
                foreach (Category network in new[] { Category.Energy, Category.Water, Category.Waste })
                {
                    HistoryNetwork entry = new() { category = (int)network };
                    foreach (UsageSample s in networks.SamplesOf(network))
                    {
                        entry.samples.Add(new HistorySample { users = s.Users, capacity = s.Capacity });
                    }
                    if (entry.samples.Count > 0)
                    {
                        file.networks.Add(entry);
                    }
                }
            }
            File.WriteAllText(Path.Combine(folder, FileName), JsonUtility.ToJson(file));
        }

        /// <summary>
        /// Restores the history. A missing or damaged file leaves the history empty. Every value is checked (R-07): a number that
        /// is not finite or is negative, or a list longer than 10 000, is dropped, never used.
        /// </summary>
        public static void Load(string folder, UsageHistory history, CityTrendHistory trends = null, NetworkHistory networks = null)
        {
            if (string.IsNullOrEmpty(folder) || history == null)
            {
                return;
            }

            string path = Path.Combine(folder, FileName);
            if (!File.Exists(path))
            {
                return;
            }

            HistoryFile file = JsonUtility.FromJson<HistoryFile>(File.ReadAllText(path));
            if (file == null)
            {
                return;
            }

            // Older files (version 2 or less) have no "city" list: the old samples are kept and the trends start empty.
            if (trends != null && file.city != null && HistoryValidation.IsValidList(file.city.Count))
            {
                trends.Restore(file.city
                    .Where(c => c != null && HistoryValidation.IsValidCity(c.population, c.tax, c.costs, c.flow, c.balance))
                    .Select(c => new CitySample(c.population, c.tax, c.costs, c.flow, c.balance)));
            }

            if (networks != null && file.networks != null && HistoryValidation.IsValidList(file.networks.Count))
            {
                foreach (HistoryNetwork entry in file.networks)
                {
                    if (entry?.samples != null && HistoryValidation.IsValidList(entry.samples.Count) && HistoryValidation.IsValidCategory(entry.category))
                    {
                        networks.Restore((Category)entry.category, entry.samples.Where(s => s != null).Select(s => new UsageSample(s.users, s.capacity)));
                    }
                }
            }

            if (file.lots == null || !HistoryValidation.IsValidList(file.lots.Count))
            {
                return;
            }

            foreach (HistoryLot entry in file.lots)
            {
                if (entry?.samples == null || !HistoryValidation.IsValidList(entry.samples.Count) || !HistoryValidation.IsValidCategory(entry.category))
                {
                    continue;
                }

                List<UsageSample> samples = new();
                foreach (HistorySample s in entry.samples)
                {
                    if (s != null)
                    {
                        samples.Add(new UsageSample(s.users, s.capacity));
                    }
                }
                history.Restore(entry.lot, (Category)entry.category, samples, entry.hasPosition ? (entry.x, entry.z) : ((int, int)?)null);
            }
        }
    }
}
