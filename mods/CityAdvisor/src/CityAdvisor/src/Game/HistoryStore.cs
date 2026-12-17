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
        public int version = 3;
        public List<HistoryLot> lots = new();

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

        public static void Save(string folder, UsageHistory history, CityTrendHistory trends = null)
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
            File.WriteAllText(Path.Combine(folder, FileName), JsonUtility.ToJson(file));
        }

        /// <summary>Restores the history. A missing or damaged file leaves the history empty.</summary>
        public static void Load(string folder, UsageHistory history, CityTrendHistory trends = null)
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
            if (trends != null && file.city != null)
            {
                trends.Restore(file.city.Where(c => c != null).Select(c => new CitySample(c.population, c.tax, c.costs, c.flow, c.balance)));
            }
            if (file.lots == null)
            {
                return;
            }

            foreach (HistoryLot entry in file.lots)
            {
                if (entry?.samples == null)
                {
                    continue;
                }

                List<UsageSample> samples = new();
                foreach (HistorySample s in entry.samples)
                {
                    samples.Add(new UsageSample(s.users, s.capacity));
                }
                history.Restore(entry.lot, (Category)entry.category, samples);
            }
        }
    }
}
