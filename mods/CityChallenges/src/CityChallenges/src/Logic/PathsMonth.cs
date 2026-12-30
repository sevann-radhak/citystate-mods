using System;
using System.Collections.Generic;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>One residential class as the game shows it. NaN means the game could not give the value.</summary>
    public sealed class ClassReading
    {
        public double Population { get; set; } = double.NaN;
        public double Demand { get; set; } = double.NaN;
        public double MaxDemand { get; set; } = double.NaN;
    }

    /// <summary>
    /// The game values of one month that the paths use. Every value is in the game's own units.
    /// A value the game could not give is NaN: a NaN or a negative value counts as zero in the benefits (P6).
    /// Classes are in the order LC, MC, UC.
    /// </summary>
    public sealed class PathReading
    {
        /// <summary>The city month that was just charged (the game's total months).</summary>
        public int TotalMonths { get; set; }

        public double Population { get; set; } = double.NaN;

        /// <summary>Budget.debtInterest: the interest of this month.</summary>
        public double DebtInterest { get; set; } = double.NaN;

        /// <summary>Budget.totalTaxRevenue: the tax income of this month (the base of the 3 % limit).</summary>
        public double TotalTaxRevenue { get; set; } = double.NaN;

        /// <summary>Estate taxIncome of BI and AI.</summary>
        public double TaxIndustry { get; set; } = double.NaN;

        /// <summary>Estate taxIncome of BR, AR, BO and AO.</summary>
        public double TaxCommerce { get; set; } = double.NaN;

        /// <summary>Estate taxIncome of MC.</summary>
        public double TaxMiddle { get; set; } = double.NaN;

        /// <summary>Estate expenses of EDU.</summary>
        public double ExpensesEducation { get; set; } = double.NaN;

        /// <summary>Estate expenses of TRA.</summary>
        public double ExpensesTraffic { get; set; } = double.NaN;

        /// <summary>The sum of the cost of each transit line before ticket sales.</summary>
        public double TransitCost { get; set; } = double.NaN;

        /// <summary>Economy.lastLCMigration and lastMCMigration: the people who moved in (or out) in the last check.</summary>
        public double LastLCMigration { get; set; } = double.NaN;
        public double LastMCMigration { get; set; } = double.NaN;

        /// <summary>LC, MC, UC in that order.</summary>
        public ClassReading[] Classes { get; set; } = { new ClassReading(), new ClassReading(), new ClassReading() };
    }

    /// <summary>What the paths do in one monthly event. The game pays the amounts and adds the festival demand.</summary>
    public sealed class PathsStep
    {
        public PathsStep()
        {
            Notices = new List<Notice>();
        }

        /// <summary>The path benefit to pay now (after the 3 % limit).</summary>
        public double PathPaid { get; set; }

        /// <summary>The interest return to pay now (after the 3 % limit).</summary>
        public double InterestPaid { get; set; }

        /// <summary>The income from monuments to pay now. It has its own limit (2 %), apart from the 3 % of the path money.</summary>
        public double MonumentsPaid { get; set; }

        /// <summary>The money to pay in one call: the path benefit, the interest return and the monument income.</summary>
        public double PaymentTotal
        {
            get { return PathPaid + InterestPaid + MonumentsPaid; }
        }

        /// <summary>The residential demand to add to LC, MC and UC (index 0, 1, 2). Null when there is no festival.</summary>
        public double[] FestivalDemand { get; set; }

        /// <summary>The notices of this month: the "choose your path" notice and the festival notice.</summary>
        public List<Notice> Notices { get; private set; }
    }

    /// <summary>
    /// The monthly rules of the city paths (P2, P5 to P8, P11 and P12). Pure code: no game types.
    /// The game calls <see cref="Run"/> once in each monthly event, after the medals, and then pays what it returns.
    /// </summary>
    public static class PathsMonth
    {
        private const int MonthsInYear = 12;
        private const double FirstPopulation = 1000;
        private const double LastPopulation = 200000;

        /// <summary>
        /// One monthly event.
        /// </summary>
        /// <param name="state">The path state of the city. Changed in place: the level, the paid month and the last amounts.</param>
        /// <param name="reading">The game values of this month. Null when they are not read (no path, or benefits off).</param>
        /// <param name="medalLevel">The mayor level from the medals. Below 0 when it is not known.</param>
        /// <param name="benefitsOn">The option "City benefits" (P9). Off: nothing is paid and no festival.</param>
        /// <param name="showNotices">The option "Show medal notices": the path notices follow it.</param>
        /// <param name="monumentPercent">The monument share of this month, in percent (<see cref="MonumentIncome.Percent"/>). Zero when none.</param>
        /// <param name="landmarkPoint">The point of the active path from its landmark (<see cref="LandmarkRules.Point"/>). Zero when none.</param>
        /// <param name="levelMonth">The game month of this call, given to a level that is reached now. Below 0: no month (see <see cref="PathsRules.RaiseLevel"/>).</param>
        public static PathsStep Run(RewardsState state, PathReading reading, int medalLevel, bool benefitsOn, bool showNotices,
            double monumentPercent = 0, int landmarkPoint = 0, int levelMonth = -1, int payMonth = -1)
        {
            if (state == null) throw new ArgumentNullException("state");
            var step = new PathsStep();
            if (!state.Usable) return step;

            // P12: the level is never lost.
            int level = PathsRules.EffectiveLevel(state, medalLevel);
            PathsRules.RaiseLevel(state, level, levelMonth);

            // P11: once for each city, while there is no path.
            if (PathsRules.Unlocked(level) && state.Path == null && !state.AskedPath && showNotices)
            {
                state.AskedPath = true;
                step.Notices.Add(new Notice(NoticeKind.ChoosePath, null, null, MedalLevel.None, 0, 0));
            }

            // With the option off this month pays nothing, so the "last month" amounts are zero.
            if (!benefitsOn) state.LastPath = state.LastInterest = state.LastFestival = state.LastMonuments = 0;

            // Nothing is paid when the option is off. The reading is made only with a path or a monument record.
            // 1.7: every month that was run gets a row, also one that pays nothing (zeros). payMonth is the game month.
            if (!benefitsOn)
            {
                PaymentHistory.RecordNothing(state, payMonth);
                return step;
            }
            if (reading == null)
            {
                // No path and no monument record: a monument that was demolished leaves no old amount in the window.
                state.LastMonuments = 0;
                PaymentHistory.RecordNothing(state, payMonth);
                return step;
            }

            // A month is paid once. A month that is not higher than the last paid one is skipped.
            if (reading.TotalMonths <= state.LastPaidMonth) return step;

            // The monuments are paid also without a path.
            step.MonumentsPaid = MonumentIncome.Amount(monumentPercent, reading.TotalTaxRevenue);
            state.LastMonuments = step.MonumentsPaid;

            // Without a path the monuments are the whole payment. A paid month is not paid again, so a path chosen later in
            // the same month adds nothing until the next month.
            if (state.Path == null)
            {
                if (monumentPercent > 0) state.LastPaidMonth = reading.TotalMonths;
                state.LastPath = state.LastInterest = state.LastFestival = 0;
                PaymentHistory.Record(state, reading.TotalMonths, 0, step.MonumentsPaid);
                return step;
            }

            int stepNumber = PathsRules.StepOf(level);
            // The landmark point adds to the path percent only when the path pays (PathPercent above 0).
            int point = PathsRules.PathPercent(state.Path, stepNumber) > 0 ? Math.Max(0, landmarkPoint) : 0;
            double pathRaw = (PathsRules.PathPercent(state.Path, stepNumber) + point) / 100.0 * Clean(BaseOf(state.Path, reading));
            double interestRaw = PathsRules.InterestPercent(stepNumber) / 100.0 * Clean(reading.DebtInterest);

            // P6: both money benefits together are at most 3 % of the tax income. Both are cut in the same proportion.
            double limit = PathsRules.LimitPercent / 100.0 * Clean(reading.TotalTaxRevenue);
            double total = pathRaw + interestRaw;
            if (total > limit)
            {
                double share = total > 0 ? limit / total : 0;
                pathRaw *= share;
                interestRaw *= share;
            }

            // P8: the festival, once a year, with a path and benefits on.
            double[] festival = reading.TotalMonths % MonthsInYear == 0 ? FestivalDemand(reading) : null;
            double festivalTotal = 0;
            if (festival != null)
            {
                foreach (double part in festival) festivalTotal += part;
                if (festivalTotal > 0)
                {
                    step.FestivalDemand = festival;
                    if (showNotices)
                        step.Notices.Add(new Notice(NoticeKind.Festival, null, null, MedalLevel.None,
                            reading.TotalMonths / MonthsInYear, 0));
                }
            }

            step.PathPaid = pathRaw;
            step.InterestPaid = interestRaw;
            state.LastPaidMonth = reading.TotalMonths;
            state.LastPath = pathRaw;
            state.LastInterest = interestRaw;
            state.LastFestival = festivalTotal;
            PaymentHistory.Record(state, reading.TotalMonths, pathRaw + interestRaw, step.MonumentsPaid);
            return step;
        }

        /// <summary>P4: the base of each path, in the game's money. Zero for an unknown path.</summary>
        public static double BaseOf(string path, PathReading reading)
        {
            switch (path)
            {
                case PathIds.Industry: return Clean(reading.TaxIndustry);
                case PathIds.Commerce: return Clean(reading.TaxCommerce);
                case PathIds.Middle: return Clean(reading.TaxMiddle);
                case PathIds.Education: return Clean(reading.ExpensesEducation);
                case PathIds.Traffic: return Clean(reading.ExpensesTraffic) + Clean(reading.TransitCost);
                default: return 0;
            }
        }

        /// <summary>
        /// P8: the residential demand of the festival, split over LC, MC and UC by population.
        /// Null when there is no festival: nobody moved in (the last migrations are 0 or less), or no people.
        /// No class gets more than its maxDemand minus its demand. Demand above the cap is not moved to another class.
        /// </summary>
        public static double[] FestivalDemand(PathReading reading)
        {
            double migration = reading.LastLCMigration + reading.LastMCMigration;
            if (double.IsNaN(migration) || double.IsInfinity(migration) || migration <= 0) return null;

            double people = 0;
            foreach (ClassReading c in reading.Classes) people += Clean(c.Population);
            if (people <= 0) return null;

            double total = PathsRules.FestivalDays * DailyBaseGrowth(reading.Population);
            var result = new double[reading.Classes.Length];
            for (int i = 0; i < reading.Classes.Length; i++)
            {
                ClassReading c = reading.Classes[i];
                double share = total * Clean(c.Population) / people;
                double room = Clean(c.MaxDemand - c.Demand);
                result[i] = Math.Min(share, room);
            }
            return result;
        }

        /// <summary>
        /// The game's daily base growth of residential demand: 3 for a small city, 9 for a big one.
        /// Smoothstep from 1,000 to 200,000 residents, the same curve as the game's economy.
        /// </summary>
        public static double DailyBaseGrowth(double population)
        {
            double t = Math.Max(0, Math.Min(1, (Clean(population) - FirstPopulation) / (LastPopulation - FirstPopulation)));
            double smooth = t * t * (3 - 2 * t);
            return 3 + (9 - 3) * smooth;
        }

        /// <summary>A value the benefits can use: a finite number of zero or more. Anything else is zero.</summary>
        public static double Clean(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0) return 0;
            return value;
        }
    }
}
