using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CityAdvisor.Tests
{
    /// <summary>Turns cards into plain, stable lines (ids, keys, arguments, plan numbers) so two runs can be compared exactly.</summary>
    internal static class CardDump
    {
        public static List<string> Lines(CityReport report, IReadOnlyList<Advice> cards)
        {
            var lines = new List<string>();
            foreach (CategorySummary c in report.Categories)
            {
                lines.Add(F("cat|{0}|{1}|n{2}|u{3}|c{4}|cost{5}|full{6}|risk{7}|alerts{8}", c.Category, c.Level, c.Count, c.Users, c.Capacity, c.Cost, c.FullNow, c.AtRisk, c.GameAlerts));
            }
            foreach (Advice a in cards)
            {
                var sb = new StringBuilder();
                sb.Append(a.Id).Append('|').Append(a.Severity).Append('|').Append(a.Category).Append('|').Append(a.Service).Append('|').Append(a.Impact).Append('|').Append(a.Homes);
                sb.Append("|k:").Append(a.TitleKey).Append(',').Append(a.CauseKey).Append(',').Append(a.FixKey).Append(',').Append(a.NoteKey);
                sb.Append("|c:").Append(a.ConsequenceKey);
                sb.Append("|args:").Append(Fmt(a.Args));
                sb.Append("|t:").Append(Fmt(a.Target));
                sb.Append("|places:").Append(a.Places.Count).Append('/').Append(a.PlaceLevels.Count);
                sb.Append("|goal:").Append(a.CityGoal);
                sb.Append("|spend:").Append(Fmt(a.Spend));
                if (a.Plan != null)
                {
                    AdvicePlan p = a.Plan;
                    sb.Append("|plan:").Append(F("{0},{1},{2},{3},{4},{5},{6},{7},{8}", p.Site.X, p.Site.Y, p.Site.Z, p.Site.CoveredLots, p.Site.CoveredDemand, p.Site.TotalGapLots, p.Site.TotalGapDemand, p.Site.AvgDistanceBefore, p.Site.AvgDistanceAfter));
                    sb.Append(F(",b{0}/{1}/{2}/{3}/{4}", p.Building.People, p.Building.Workers, p.Building.Blocks, p.Building.MonthlyCost, p.Building.ShareOfServiceSpend));
                    sb.Append(",lots").Append(p.Lots.Count).Append('#').Append(p.Lots.Sum(l => (long)l.LotIndex));
                    sb.Append(",unserved").Append(p.ForUnserved).Append(",flow").Append(Fmt(p.CashFlow)).Append(",pay").Append(Fmt(p.Payment));
                    if (p.Relief != null)
                    {
                        sb.Append(F(",relief{0}/{1}/{2}/{3}/{4}", p.Relief.Blocks, p.Relief.Places, p.Relief.Moves.Count, p.Relief.NewUsers, p.Relief.UsersMoved));
                    }
                }
                lines.Add(sb.ToString());
            }
            return lines;
        }

        private static string F(string format, params object[] args) => string.Format(CultureInfo.InvariantCulture, format, args);

        private static string Fmt(object o)
        {
            switch (o)
            {
                case null: return "null";
                case string s: return s;
                case float f: return f.ToString("R", CultureInfo.InvariantCulture);
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                case BuildingReport b: return "B#" + b.Snapshot.LotIndex;
                case TextRef t: return "T(" + t.Key + (t.Args.Length > 0 ? ";" + Fmt(t.Args) : string.Empty) + ")";
                case StepLine l: return Fmt(l.Text) + (l.End != null ? "=>" + Fmt(l.End) : string.Empty);
                case NumberedSteps n: return "S" + Fmt(n.Lines);
                case Enum e: return e.ToString();
                case IEnumerable seq: return "[" + string.Join(",", seq.Cast<object>().Select(Fmt)) + "]";
                default: return o.ToString();
            }
        }
    }
}
