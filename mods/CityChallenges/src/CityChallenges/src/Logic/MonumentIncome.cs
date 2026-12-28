using System;
using CityChallenges.Core;

namespace CityChallenges.Logic
{
    /// <summary>
    /// The monthly income of the monuments: each complete monument that is present in the city
    /// pays its share of the tax income. Pure code: no game types. The game side gives the presence of each monument.
    /// </summary>
    public static class MonumentIncome
    {
        /// <summary>The most the monuments pay together, in percent of the tax income. The limit is for this income alone.</summary>
        public const double LimitPercent = 2;

        /// <summary>
        /// The sum of the shares, in percent, of all monument records that are complete and present this month.
        /// Unknown and absent give nothing. Zero when the state is not usable, there is no catalog, or the month is not known.
        /// </summary>
        public static double Percent(RewardsState state, WonderCatalog catalog, int month, Func<string, WonderPresence> presenceOf,
            Func<string, LandmarkOpen> openOf = null)
        {
            if (state == null || !state.Usable || catalog == null || month < 0 || presenceOf == null) return 0;

            double shares = 0;
            foreach (WonderRecord record in state.Wonders)
            {
                WonderDefinition definition = catalog.Find(record.Id);
                if (definition == null || definition.IsLandmark || !WonderRules.Complete(definition, record, month)) continue;
                if (presenceOf(record.Id) != WonderPresence.Present) continue;
                shares += definition.IncomeShare;
            }

            // M2: of the landmarks only one counts, the highest share (its path does not matter). Rules M1 are in Provider.
            string landmark = LandmarkRules.Provider(state, catalog, month, presenceOf, openOf, null);
            if (landmark != null) shares += catalog.Find(landmark).IncomeShare;

            // The shares are hundredths of a percent.
            return shares / 100.0;
        }

        /// <summary>
        /// The money of the month: the percent, at most <see cref="LimitPercent"/>, of the tax income. Zero for a tax income
        /// that is unknown, zero or negative.
        /// </summary>
        public static double Amount(double percent, double taxIncome)
        {
            return Math.Min(PathsMonth.Clean(percent), LimitPercent) / 100.0 * PathsMonth.Clean(taxIncome);
        }

    }
}
