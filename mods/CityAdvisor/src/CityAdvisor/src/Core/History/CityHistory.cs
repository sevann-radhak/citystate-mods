using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Results;
using CityAdvisor.src.Core.Yearly;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.History
{
    /// <summary>
    /// The four histories of a city that are saved together, and the month of their last sample. Pure logic. The month matters after a load:
    /// the game keeps the file of a mod that is switched off, so the last sample can be many months old.
    /// </summary>
    public sealed class CityHistory
    {
        /// <summary>Months between two samples that still make a trend: one month missed. After more, the old samples are not "last month".</summary>
        public const int MaxStep = 2;

        public CityHistory(UsageHistory usage, CityTrendHistory trends, NetworkHistory networks, FollowUpTracker followUps)
        {
            Usage = usage;
            Trends = trends;
            Networks = networks;
            FollowUps = followUps;
        }

        public UsageHistory Usage { get; }

        public CityTrendHistory Trends { get; }

        public NetworkHistory Networks { get; }

        public FollowUpTracker FollowUps { get; }

        /// <summary>2.5.0: the events of the city and the yearly paper. A hole in the samples does not remove them.</summary>
        public EventWatch Watch { get; } = new();

        public YearArchive Papers { get; } = new();

        /// <summary>The game month of the last sample. Null when none, or not known.</summary>
        public int? LastMonth { get; private set; }

        public void Clear()
        {
            Usage.Clear();
            Trends.Clear();
            Networks.Clear();
            FollowUps.Clear();
            Watch.Clear();
            Papers.Clear();
            LastMonth = null;
        }

        /// <summary>
        /// Adds the samples of a game month. False when that month has its sample already. After a hole of more than
        /// <see cref="MaxStep"/> months, or a month before the last one, the samples start over: a trend over it would be false.
        /// </summary>
        public bool RecordMonth(int month, IEnumerable<BuildingSnapshot> buildings, CityState city)
        {
            if (LastMonth == month)
            {
                return false;
            }

            if (LastMonth.HasValue && (month < LastMonth.Value || month - LastMonth.Value > MaxStep))
            {
                Usage.Clear();
                Trends.Clear();
                Networks.Clear();
            }

            LastMonth = month >= 0 ? month : (int?)null;
            Usage.RecordMonth(buildings);
            Networks.RecordMonth(city);
            // One sample of the city a month: the game keeps no history of residents or money.
            FinanceSnapshot money = city.Overview?.Finance;
            if (city.Population.HasValue && money != null)
            {
                Trends.Record(new CitySample(city.Population.Value, money.TaxRevenue, money.ServiceCosts, money.MonthlyCashFlow, money.Balance)
                {
                    Month = month >= 0 ? month : (int?)null,
                });
            }
            return true;
        }

        /// <summary>The file with the histories now. A value that would not pass the check of a load is left out.</summary>
        public HistoryFile ToFile()
        {
            HistoryFile file = new() { lastMonth = LastMonth };
            foreach (int lot in Usage.Lots)
            {
                List<UsageSample> samples = HistoryValidation.CleanSamples(Usage.SamplesOf(lot), UsageHistory.MaxSamples);
                if (samples == null || !(Usage.CategoryOf(lot) is Category category))
                {
                    continue;
                }
                (int X, int Z)? position = Usage.PositionOf(lot);
                file.lots.Add(new HistoryLot
                {
                    lot = lot, category = (int)category, hasPosition = position.HasValue, x = position?.X ?? 0, z = position?.Z ?? 0, samples = Saved(samples),
                });
            }
            foreach (Category network in new[] { Category.Energy, Category.Water, Category.Waste })
            {
                List<UsageSample> samples = HistoryValidation.CleanSamples(Networks.SamplesOf(network), UsageHistory.MaxSamples);
                if (samples != null)
                {
                    file.networks.Add(new HistoryNetwork { category = (int)network, samples = Saved(samples) });
                }
            }
            file.city.AddRange(Trends.Samples
                .Where(s => HistoryValidation.IsValidCity(s.Population, s.TaxRevenue, s.ServiceCosts, s.CashFlow, s.Balance))
                .Select(s => new CityHistorySample { population = s.Population, tax = s.TaxRevenue, costs = s.ServiceCosts, flow = s.CashFlow, balance = s.Balance, month = s.Month, levels = s.Levels?.ToList() }));
            YearlyFile.Save(file, Watch, Papers);
            file.followUps.AddRange(FollowUps.Items
                .Select(f => new HistoryFollowUp
                {
                    kind = (int)f.Kind, key = f.Key, startMonth = f.StartMonth, before = f.Before, beforeAux = f.BeforeAux, after = f.After,
                    state = (int)f.State, readMonth = f.ReadMonth, dismissed = f.Dismissed, starGoal = f.StarGoal,
                })
                .Where(IsValid));
            return file;
        }

        /// <summary>Replaces the histories with the ones of a file. Every value is checked first (R-07); what is not valid is left out.</summary>
        public void Restore(HistoryFile file)
        {
            Clear();
            LastMonth = file.lastMonth;
            foreach (HistoryLot l in file.lots)
            {
                Usage.Restore(l.lot, (Category)l.category, Read(l.samples), l.hasPosition ? (l.x, l.z) : ((int, int)?)null);
            }
            foreach (HistoryNetwork n in file.networks)
            {
                Networks.Restore((Category)n.category, Read(n.samples));
            }
            Trends.Restore(file.city
                .Where(c => HistoryValidation.IsValidCity(c.population, c.tax, c.costs, c.flow, c.balance))
                .Select(c => new CitySample(c.population, c.tax, c.costs, c.flow, c.balance) { Month = c.month, Levels = YearlyFile.LevelsOf(c.levels) }));
            YearlyFile.Restore(file, Watch, Papers);
            FollowUps.Restore(file.version, file.followUps.Where(IsValid)
                .Select(f => new FollowUp((FollowUpKind)f.kind, f.key, f.startMonth, f.before, f.beforeAux, f.after, (FollowUpState)f.state)
                {
                    ReadMonth = f.readMonth,
                    Dismissed = f.dismissed,
                    StarGoal = f.starGoal,
                }));
        }

        private static bool IsValid(HistoryFollowUp f) =>
            HistoryValidation.IsValidFollowUp(f.kind, f.key, f.startMonth, f.before, f.beforeAux, f.after, f.state, f.readMonth);

        private static List<HistorySample> Saved(IEnumerable<UsageSample> samples) =>
            samples.Select(s => new HistorySample { users = s.Users, capacity = s.Capacity }).ToList();

        private static IEnumerable<UsageSample> Read(IEnumerable<HistorySample> samples) => samples.Select(s => new UsageSample(s.users, s.capacity));
    }
}
