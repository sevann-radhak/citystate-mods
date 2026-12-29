using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using CityChallenges.Core;
using CityChallenges.Logic;

namespace CityChallenges.Game
{
    /// <summary>
    /// Reads the city of the game into a CitySample. This is the only place that reads city data.
    /// Each metric has its own method with its own try/catch, so a member that a game update removed breaks one metric only.
    /// A broken metric is left out of the values. A value that does not exist yet is sent as its fail value (see ValueRules).
    /// </summary>
    internal static class CityReader
    {
        /// <summary>The game's statistics snapshot has 69 values. Shorter means no statistics values.</summary>
        private const int SnapshotLength = 69;

        private const int GdpPerCapitaIndex = 39;

        /// <summary>Metrics that already wrote a failure line for this city.</summary>
        private static readonly HashSet<string> LoggedMetrics = new HashSet<string>();

        /// <summary>Clears the "already logged" state. Call it when a city starts and when a scene unloads.</summary>
        internal static void ForgetCity()
        {
            LoggedMetrics.Clear();
        }

        /// <summary>Called when the city is ready: clears the log state and writes the game version once.</summary>
        internal static void StartCity()
        {
            ForgetCity();
            World world = World._;
            if (world != null)
            {
                ModLog.Info("City Challenges: city ready, game version " + world.version + ".");
            }
        }

        /// <summary>
        /// Reads the city for this month and logs the whole sample.
        /// Returns null when the city is not ready, or the game is still warming up, or the sample cannot be built.
        /// The result keeps the metrics whose value does not exist yet (their fail values are in the sample).
        /// </summary>
        /// <param name="lowriseHasGold">True when the lowrise challenge already has gold. Then the floor scan does not run.</param>
        /// <param name="log">False for a display-only read: the sample is not written to the log.</param>
        internal static MonthReading ReadMonth(bool lowriseHasGold, bool log = true)
        {
            World world = World._;
            if (world == null || World.cityWarmingUp) return null;

            bool? cheated = ReadCheated();
            if (cheated == null) return null;

            Reading populationReading = ReadPopulation();
            int population = populationReading.State == ReadingState.Number ? (int)populationReading.Value : 0;
            bool scanFloors = GameReadRules.ShouldScanFloors(population, lowriseHasGold);

            var values = new Dictionary<string, double>();
            var nothingYet = new List<string>();
            var text = new StringBuilder();
            foreach (string metric in Metric.All)
            {
                Reading reading = metric == Metric.Population ? populationReading : ReadMetric(metric, scanFloors);
                LiveValue live = ValueRules.Apply(metric, reading, population);
                if (live.HasValue) values[metric] = live.Value;
                if (live.NothingYet) nothingYet.Add(metric);

                if (text.Length > 0) text.Append(", ");
                text.Append(metric).Append('=');
                if (!live.HasValue) text.Append('-');
                else
                {
                    text.Append(live.Value.ToString("0.###", CultureInfo.InvariantCulture));
                    if (live.NothingYet) text.Append(" (nothing yet)");
                }
            }

            // City Transit (1.6): the ferry metrics only when its slot exists and has counted. Its own try inside.
            TransitReader.AddValues(values);
            if (values.ContainsKey(Metric.FerryRiders)) text.Append(", ferryRiders=").Append(values[Metric.FerryRiders].ToString("0.###", CultureInfo.InvariantCulture));

            var sample = new CitySample(world.totalMonths, population, values, cheated.Value, false);
            if (log)
            {
                ModLog.Info("City Challenges sample: month " + sample.TotalMonths + " (year " + sample.Year + "), population "
                    + population + ", with help " + (cheated.Value ? "yes" : "no") + ". " + text);
            }
            return new MonthReading(sample, nothingYet);
        }

        /// <summary>Metric dispatch. Each reader has its own try/catch.</summary>
        private static Reading ReadMetric(string metric, bool scanFloors)
        {
            switch (metric)
            {
                case Metric.Stars: return ReadStars();
                case Metric.CashFlow: return ReadCashFlow();
                case Metric.Debt: return ReadDebt();
                case Metric.Reserves: return ReadReserves();
                case Metric.Health: return ReadHealth();
                case Metric.Education: return ReadEducation();
                case Metric.Unemployment: return ReadUnemployment();
                case Metric.QualityOfLife: return ReadQualityOfLife();
                case Metric.CleanAir: return ReadCleanAir();
                case Metric.BestParkScore: return ReadBestParkScore();
                case Metric.CarShare: return ReadCarShare();
                case Metric.TrafficFlow: return ReadTrafficFlow();
                case Metric.GdpRank: return ReadGdpRank();
                case Metric.HdiRank: return ReadHdiRank();
                case Metric.GdpPerCapita: return ReadGdpPerCapita();
                case Metric.MiddleUpperShare: return ReadMiddleUpperShare();
                case Metric.MaxFloors: return ReadMaxFloors(scanFloors);
                case Metric.ResidentialTaxMax: return ReadResidentialTaxMax();
                default: return Broken(metric, "the mod has no reader for it");
            }
        }

        // ---- Helpers: failure lines (once per metric per city), finite checks, snapshot access ----

        private static Reading Broken(string metric, string reason)
        {
            Report(metric, reason);
            return Reading.Broken();
        }

        private static Reading Thrown(string metric, Exception error)
        {
            Report(metric, "the read failed with " + error.GetType().Name);
            return Reading.Broken();
        }

        private static void Report(string metric, string reason)
        {
            if (!LoggedMetrics.Add(metric)) return;
            ModLog.Warning("City Challenges: " + metric + " is left out: " + reason + ".");
        }

        private static Reading Finite(string metric, double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return Broken(metric, "the value is not a number");
            return Reading.Number(value);
        }

        private static Reading Snapshot(string metric, int index)
        {
            StatsUI stats = StatsUI._;
            if (stats == null) return Broken(metric, "the statistics object is null");
            float[] snapshot = stats.currentSnapshot;
            if (snapshot == null || snapshot.Length < SnapshotLength) return Broken(metric, "the statistics snapshot is too short");
            return Finite(metric, snapshot[index]);
        }

        /// <summary>Cheated flag. Null when the statistics object is missing: the month is then skipped.</summary>
        private static bool? ReadCheated()
        {
            try
            {
                StatsUI stats = StatsUI._;
                if (stats == null)
                {
                    Report("withHelp", "the statistics object is null, so the month is skipped");
                    return null;
                }
                return stats.cheated;
            }
            catch (Exception error)
            {
                Report("withHelp", "the read failed with " + error.GetType().Name + ", so the month is skipped");
                return null;
            }
        }

        // ---- Population: the game value, or the residents of the residential lots when that is 0 ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadPopulation()
        {
            try
            {
                World world = World._;
                if (world == null) return Broken(Metric.Population, "the world object is null");
                int gameValue = world.population;
                int residents = gameValue > 0 ? 0 : ResidentsOfResidentialLots();
                return Finite(Metric.Population, ValueRules.Population(gameValue, residents));
            }
            catch (Exception error)
            {
                return Thrown(Metric.Population, error);
            }
        }

        private static int ResidentsOfResidentialLots()
        {
            LotUnit[] lots = LotManager.lots;
            if (lots == null) return 0;
            int sum = 0;
            foreach (LotUnit lu in lots)
            {
                if (lu == null || lu.data == null) continue;
                if (lu.rci != RCI.R) continue;
                sum += lu.data.residents;
            }
            return sum;
        }

        // ---- Money ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadStars()
        {
            try
            {
                StatsUI stats = StatsUI._;
                if (stats == null) return Broken(Metric.Stars, "the statistics object is null");
                return Finite(Metric.Stars, stats.milestoneStars);
            }
            catch (Exception error)
            {
                return Thrown(Metric.Stars, error);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadCashFlow()
        {
            try
            {
                Budget budget = Budget._;
                if (budget == null) return Broken(Metric.CashFlow, "the budget object is null");
                return Finite(Metric.CashFlow, budget.monthlyCashFlow);
            }
            catch (Exception error)
            {
                return Thrown(Metric.CashFlow, error);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadDebt()
        {
            try
            {
                Budget budget = Budget._;
                if (budget == null) return Broken(Metric.Debt, "the budget object is null");
                return Finite(Metric.Debt, budget.debtTotal);
            }
            catch (Exception error)
            {
                return Thrown(Metric.Debt, error);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadReserves()
        {
            try
            {
                Budget budget = Budget._;
                if (budget == null) return Broken(Metric.Reserves, "the budget object is null");
                return Finite(Metric.Reserves, budget.reservesTotal);
            }
            catch (Exception error)
            {
                return Thrown(Metric.Reserves, error);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadResidentialTaxMax()
        {
            try
            {
                World world = World._;
                if (world == null) return Broken(Metric.ResidentialTaxMax, "the world object is null");
                EstateManager estates = world.estateManager;
                if (estates == null) return Broken(Metric.ResidentialTaxMax, "the estate manager is null");
                Estate lc = estates.Get(EstateType.LC);
                Estate mc = estates.Get(EstateType.MC);
                Estate uc = estates.Get(EstateType.UC);
                if (lc == null || mc == null || uc == null) return Broken(Metric.ResidentialTaxMax, "an estate is null");
                double max = Math.Max(lc.taxRate, Math.Max(mc.taxRate, uc.taxRate));
                return Finite(Metric.ResidentialTaxMax, max);
            }
            catch (Exception error)
            {
                return Thrown(Metric.ResidentialTaxMax, error);
            }
        }

        // ---- Statistics snapshot of this month ----

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadHealth()
        {
            try { return Snapshot(Metric.Health, HistoryBuilder.HealthIndex); }
            catch (Exception error) { return Thrown(Metric.Health, error); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadEducation()
        {
            try { return Snapshot(Metric.Education, HistoryBuilder.EducationIndex); }
            catch (Exception error) { return Thrown(Metric.Education, error); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadUnemployment()
        {
            try { return Snapshot(Metric.Unemployment, HistoryBuilder.UnemploymentIndex); }
            catch (Exception error) { return Thrown(Metric.Unemployment, error); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadQualityOfLife()
        {
            try { return Snapshot(Metric.QualityOfLife, HistoryBuilder.QualityOfLifeIndex); }
            catch (Exception error) { return Thrown(Metric.QualityOfLife, error); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadCleanAir()
        {
            try { return Snapshot(Metric.CleanAir, HistoryBuilder.CleanAirIndex); }
            catch (Exception error) { return Thrown(Metric.CleanAir, error); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadCarShare()
        {
            try { return Snapshot(Metric.CarShare, HistoryBuilder.CarShareIndex); }
            catch (Exception error) { return Thrown(Metric.CarShare, error); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadTrafficFlow()
        {
            try { return Snapshot(Metric.TrafficFlow, HistoryBuilder.TrafficFlowIndex); }
            catch (Exception error) { return Thrown(Metric.TrafficFlow, error); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadGdpPerCapita()
        {
            try { return Snapshot(Metric.GdpPerCapita, GdpPerCapitaIndex); }
            catch (Exception error) { return Thrown(Metric.GdpPerCapita, error); }
        }

        /// <summary>The live middle and upper share: the game's own definition, from the estate populations.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadMiddleUpperShare()
        {
            try
            {
                World world = World._;
                if (world == null) return Broken(Metric.MiddleUpperShare, "the world object is null");
                if (world.population <= 0) return Reading.NothingYet();
                EstateManager estates = world.estateManager;
                if (estates == null) return Broken(Metric.MiddleUpperShare, "the estate manager is null");
                Estate mc = estates.Get(EstateType.MC);
                Estate uc = estates.Get(EstateType.UC);
                if (mc == null || uc == null) return Broken(Metric.MiddleUpperShare, "an estate is null");
                return Finite(Metric.MiddleUpperShare, GameReadRules.MiddleUpperShare(mc.population, uc.population, world.population));
            }
            catch (Exception error)
            {
                return Thrown(Metric.MiddleUpperShare, error);
            }
        }

        // ---- Parks, ranking ----

        /// <summary>Highest score among the parks of 10,000 square metres or more. No such park: nothing yet (the rule sends 0).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadBestParkScore()
        {
            try
            {
                Parks parks = Parks._;
                if (parks == null) return Broken(Metric.BestParkScore, "the parks object is null");
                List<Parks.Park> list = parks.parks;
                if (list == null) return Broken(Metric.BestParkScore, "the park list is null");

                bool found = false;
                float best = 0f;
                foreach (Parks.Park park in list)
                {
                    if (park == null || park.cells == null) continue;
                    if (!GameReadRules.IsBigPark(park.cells.Count)) continue;
                    if (!found || park.score > best)
                    {
                        best = park.score;
                        found = true;
                    }
                }
                if (!found) return Reading.NothingYet();
                return Finite(Metric.BestParkScore, best);
            }
            catch (Exception error)
            {
                return Thrown(Metric.BestParkScore, error);
            }
        }

        /// <summary>The GDP rank: position + 1. No ranking object yet: nothing yet.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadGdpRank()
        {
            try { return Rank(Metric.GdpRank, 0); }
            catch (Exception error) { return Thrown(Metric.GdpRank, error); }
        }

        /// <summary>The HDI rank: position + 1. No ranking object yet: nothing yet.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadHdiRank()
        {
            try { return Rank(Metric.HdiRank, 1); }
            catch (Exception error) { return Thrown(Metric.HdiRank, error); }
        }

        private static Reading Rank(string metric, int index)
        {
            GameRank ranking = GameRank._;
            if (ranking == null) return Reading.NothingYet();
            int[] position = ranking.cityPosition;
            if (position == null || position.Length <= index) return Broken(metric, "the ranking array is too short");
            return Finite(metric, position[index] + 1);
        }

        // ---- Floors ----

        /// <summary>
        /// The highest built floor count of the residential, commercial, office and industrial lots.
        /// Scanned only when the caller asks (see GameReadRules.ShouldScanFloors). Otherwise the value is 0.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Reading ReadMaxFloors(bool scanFloors)
        {
            try
            {
                if (!scanFloors) return Reading.Number(0);

                LotUnit[] lots = LotManager.lots;
                if (lots == null) return Broken(Metric.MaxFloors, "the lot array is null");

                Stopwatch watch = Stopwatch.StartNew();
                int highest = 0;
                foreach (LotUnit lu in lots)
                {
                    if (lu == null || lu.data == null) continue;
                    if (lu.data.state != LotState.Built) continue;
                    RCI rci = lu.rci;
                    if (rci != RCI.R && rci != RCI.C && rci != RCI.O && rci != RCI.I) continue;
                    int floors = lu.data.floorsReal;
                    if (floors > highest) highest = floors;
                }
                watch.Stop();

                ModLog.Info("City Challenges: floor scan of " + lots.Length + " lots took "
                    + watch.Elapsed.TotalMilliseconds.ToString("0.00", CultureInfo.InvariantCulture)
                    + " ms, highest " + highest + " floors.");
                return Finite(Metric.MaxFloors, highest);
            }
            catch (Exception error)
            {
                return Thrown(Metric.MaxFloors, error);
            }
        }
    }
}
