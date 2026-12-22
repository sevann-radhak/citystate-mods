using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// Cards of the demand (1.3.0, C4): a class at risk of abandonment, a class to stop zoning, and homes at their maximum.
    /// Each title names its first class and how many more; the cause is the state sentence of each class, one per line, after its name. It reads only the
    /// demand snapshot (<see cref="CityOverview.Demand"/>). Without it, no card.
    /// </summary>
    public sealed class DemandAdvisor : IAdvisor
    {
        public IReadOnlyList<Advice> Evaluate(CitySnapshot city)
        {
            List<Advice> result = new();
            DemandSnapshot demand = city?.State?.Overview?.Demand;
            if (demand?.Lines == null)
            {
                return result;
            }

            List<DemandLine> lines = demand.Lines.Where(l => l.Max > 0f).ToList();   // G-03: the game has not set the caps yet (a new city)

            List<DemandLine> risk = lines.Where(l => DemandMath.StateOf(l) == DemandState.Risk).ToList();
            if (risk.Count > 0)
            {
                result.Add(WithHomes(AbandonCard(demand, risk, city.State.Overview.Finance), city));
            }

            List<DemandLine> surplus = lines.Where(l => DemandMath.StateOf(l) != DemandState.Risk && l.Demand <= l.Min / 2f).ToList();
            if (surplus.Count > 0)
            {
                result.Add(Card(demand, "surplus", Severity.Watch, Impact.Economy, surplus, TextKeys.DemandSurplusTitle,
                    TextKeys.DemandSurplusFix, null));
            }

            List<DemandLine> full = lines.Where(l => DemandSnapshot.IsHome(l.Class) && l.Demand >= l.Max).ToList();
            if (full.Count > 0)
            {
                result.Add(Card(demand, "max", Severity.Watch, Impact.Social, full, TextKeys.DemandMaxTitle, TextKeys.DemandMaxFix,
                    TextKeys.ConsequenceDemandMax));
            }
            return result;
        }

        /// <summary>The homes that the game abandons now for low demand (P3): the list of the card and its places.</summary>
        private static Advice WithHomes(Advice card, CitySnapshot city)
        {
            List<HomeLink> homes = city.State.WealthHomes == null || city.Report?.HomeRisks == null
                ? new List<HomeLink>()
                : city.Report.HomeRisks.Where(r => r.Cause == RiskCause.LowDemand).Select(r => new HomeLink(r.Home, null)).ToList();
            return homes.Count == 0 ? card : card.WithHomes(homes);
        }

        /// <summary>The card of the classes that the game can abandon, with one fix line per group at risk.</summary>
        private static Advice AbandonCard(DemandSnapshot demand, List<DemandLine> risk, FinanceSnapshot finance)
        {
            // G-04: one fix line per group at risk: low and middle income, high income, businesses.
            var fixes = new List<TextRef>();
            if (risk.Any(l => l.Class is TaxClass.LowIncome or TaxClass.MiddleIncome)) fixes.Add(new TextRef(TextKeys.DemandAbandonFixHomes));
            if (risk.Any(l => l.Class == TaxClass.HighIncome)) fixes.Add(new TextRef(TextKeys.DemandAbandonFixHigh));
            if (risk.Any(l => !DemandSnapshot.IsHome(l.Class))) fixes.Add(JobsFix(demand, risk, finance));
            return Card(demand, "abandon", Severity.Warning, Impact.Social, risk, TextKeys.DemandAbandonTitle, TextKeys.DemandFixLines,
                TextKeys.ConsequenceDemandAbandon, new LineList(fixes));
        }

        /// <summary>The fix of the businesses at risk: one point less of their dearest tax, with its jobs and its cost when they are known.</summary>
        private static TextRef JobsFix(DemandSnapshot demand, List<DemandLine> risk, FinanceSnapshot finance)
        {
            DemandLine top = risk.Where(l => !DemandSnapshot.IsHome(l.Class)).OrderByDescending(l => l.TaxRate).First();
            int jobs = Rounding.Whole(AlertMath.JobsPerTaxPoint(DemandMath.SectorOf(top.Class), top.TaxRate, demand.Of(TaxClass.LowIncome)?.Occupants ?? 0,
                demand.Of(TaxClass.MiddleIncome)?.Occupants ?? 0, demand.Of(TaxClass.HighIncome)?.Occupants ?? 0, top.GameInvestment));
            return jobs > 0 && finance != null
                ? new TextRef(TextKeys.DemandAbandonFixJobsTax, DemandText.ClassName(top.Class), jobs, new MoneyArg((float)FinanceMath.TaxPerPoint(finance, top.Class)))
                : new TextRef(TextKeys.DemandAbandonFixJobs);
        }

        /// <summary>
        /// One card. Args: {0} the title names (the first class, and "and N more"), {1} the cause lines (each starts with its
        /// class), {2} the fix lines (only the abandon card, whose fix key is demand.fixLines).
        /// </summary>
        private static Advice Card(DemandSnapshot demand, string name, Severity severity, Impact impact, List<DemandLine> lines, string titleKey,
            string fixKey, string consequence, LineList fixes = null)
        {
            // G-02: the title has the first class and "and N more"; each cause line starts with its class.
            TextRef first = DemandText.ClassName(lines[0].Class);
            object titleArg = lines.Count == 1 ? first : new TextRef(TextKeys.DemandNamesMore, first, lines.Count - 1);
            LineList sentences = new(lines.Select(l => new TextRef(TextKeys.DemandNamed, DemandText.ClassName(l.Class), DemandText.Sentence(demand, l))).ToList());
            return new Advice
            {
                Id = "demand|" + name,
                Domain = AdviceDomain.Services,
                Severity = severity,
                TitleKey = titleKey,
                CauseKey = TextKeys.DemandLines,
                FixKey = fixKey,
                ConsequenceKey = consequence,
                Args = fixes == null ? new object[] { titleArg, sentences } : new object[] { titleArg, sentences, fixes },
                AnyCategory = true,
                Impact = impact,
            };
        }
    }
}
