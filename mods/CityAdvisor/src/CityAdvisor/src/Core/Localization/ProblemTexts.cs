using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;
using System;
using System.Linq;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// Builds every problem text from keys and numbers. This is the only place that decides
    /// which key a problem uses. It is pure logic, so the unit tests cover it.
    /// </summary>
    public sealed class ProblemTexts
    {
        private readonly TextFormatter text;
        private readonly Func<float, string> money;

        /// <param name="text">Formatter with the current language.</param>
        /// <param name="money">The game's money text of a value. Null: the whole number with grouping.</param>
        public ProblemTexts(TextFormatter text, Func<float, string> money = null)
        {
            this.text = text;
            this.money = money ?? (v => Rounding.Whole(v).ToString("N0", text.Culture));
        }

        /// <summary>
        /// Usage chip of a building, e.g. "102 %", or "No service" when closed. A depot shows its buses: "7/7"
        /// (in use / buses), because a depot with all its buses out works well and "100 %" would look like a problem.
        /// </summary>
        public string Chip(BuildingReport report)
        {
            if (!report.IsOpen)
            {
                return text.Get(TextKeys.ValueNoService);
            }

            return report.Snapshot.IsFleet
                ? text.Get(TextKeys.ChipBuses, report.Snapshot.FleetInUse, report.Snapshot.FleetSize)
                : Rounding.Whole(report.Usage * 100f) + "%";
        }

        /// <summary>Name of a category, e.g. "Education".</summary>
        public string CategoryName(Category category)
        {
            return text.Get(ProblemKeys.CategoryName(category));
        }

        /// <summary>Name of a building, e.g. "Elementary School #7".</summary>
        public string BuildingName(BuildingReport report)
        {
            // Education levels: the mod's short names ("Primary", "Primaria"), the same as the filter chips, in the
            // mod's language. Other types: the game's name, shortened when it is a known long name.
            string type = report.Snapshot.Kind switch
            {
                ServiceKind.Elementary => text.Get(TextKeys.KindElementary),
                ServiceKind.HighSchool => text.Get(TextKeys.KindHighSchool),
                ServiceKind.University => text.Get(TextKeys.KindUniversity),
                _ => string.IsNullOrEmpty(report.Snapshot.TypeName)
                    ? text.Get(TextKeys.BuildingParkFallback)
                    : BuildingNames.Shorten(report.Snapshot.TypeName),
            };
            return text.Get(TextKeys.BuildingName, type, report.Ordinal);
        }

        /// <summary>Short status label of a building row.</summary>
        public string Status(Diagnosis diagnosis)
        {
            return text.Get(ProblemKeys.Status(diagnosis.Problem));
        }

        /// <summary>1.8.0: status label of a building, in the words of its service.</summary>
        public string Status(BuildingReport report)
        {
            return text.Get(FireKeys.Of(ProblemKeys.Status(report.Diagnosis.Problem), ServiceKinds.IsFire(report.Snapshot)));
        }

        /// <summary>1.7.1: cause line of a building, in the words of its service (a fire station serves buildings).</summary>
        public string Cause(BuildingReport report)
        {
            return Cause(report.Diagnosis, ServiceKinds.IsFire(report.Snapshot));
        }

        /// <summary>Cause line of a building. Empty when there is no problem.</summary>
        public string Cause(Diagnosis diagnosis, bool fire = false)
        {
            if (diagnosis.Problem == ProblemId.None)
            {
                return string.Empty;
            }

            string key = FireKeys.Of(diagnosis.CauseKey ?? ProblemKeys.Cause(diagnosis.Problem), fire);
            if (diagnosis.Args.Count > 0 && diagnosis.Args[0] is int months)
            {
                key = MonthKeys.Of(key, months);   // Only the text of a building that fills soon has a form for 1 month
            }
            string cause = text.Get(key, diagnosis.Args.ToArray());
            // A full depot: the buses that the other depots still have free (third number, set by the analyzer).
            if (diagnosis.Problem == ProblemId.DepotFull && diagnosis.Args.Count > 2 && diagnosis.Args[2] is int free && free > 0)
            {
                cause += " " + text.Get(TextKeys.CauseDepotFullFree, free);
            }
            return cause;
        }

        /// <summary>1.8.0: fix line of a building, in the words of its service: a fire station gets no "lower its budget".</summary>
        public string Fix(BuildingReport report)
        {
            return Fix(report.Diagnosis, ServiceKinds.IsFire(report.Snapshot));
        }

        /// <summary>Fix line of a building. Empty when no action is needed.</summary>
        public string Fix(Diagnosis diagnosis, bool fire = false)
        {
            if (diagnosis.FixKey != null)
            {
                return text.Get(diagnosis.FixKey);
            }

            return diagnosis.Problem switch
            {
                ProblemId.None or ProblemId.UnderConstruction or ProblemId.Upgrading or ProblemId.Vacant => string.Empty,
                ProblemId.DepotFull => string.Empty,   // Not a problem: other depots give buses. The fleet card has the real fix.
                ProblemId.LowBuildingBudget when diagnosis.BudgetMonthly > 0f =>
                    text.Get(TextKeys.FixLowBuildingBudgetCost, diagnosis.Args[0], money(diagnosis.BudgetMonthly)),
                ProblemId.NearlyFull => CapacityFix(diagnosis, ProblemKeys.Fix(ProblemId.NearlyFull), TextKeys.FixNearlyFullMax, early: true),
                ProblemId.Full => CapacityFix(diagnosis, ProblemKeys.Fix(ProblemId.Full), TextKeys.FixFullMax),
                ProblemId.OverCapacity => CapacityFix(diagnosis, TextKeys.FixOverCapacityExpand, TextKeys.FixOverCapacityMax),
                ProblemId.FillingSoon when diagnosis.Severity == Severity.Warning =>
                    CapacityFix(diagnosis, ProblemKeys.Fix(ProblemId.FillingSoon), TextKeys.FixFillingSoonMax, early: true),
                _ => text.Get(FireKeys.Of(ProblemKeys.Fix(diagnosis.Problem), fire)),
            };
        }

        /// <summary>Title of a problem card, e.g. "5 Education: over capacity" or "Energy grid at 120 %".</summary>
        public string Title(ProblemGroup group)
        {
            if (group.Problem is ProblemId.BusFleetShort or ProblemId.BusFleetTight)
            {
                return text.Get(ProblemKeys.Title(group.Problem), Rounding.Whole(group.NetworkLoad * 100f));
            }

            string category = text.Get(ProblemKeys.CategoryName(group.Category));
            string type = group.Kind.Length > 0 && group.Buildings.Count > 0 ? group.Buildings[0].Snapshot.TypeName : null;
            if (!string.IsNullOrEmpty(type))
            {
                category = type;   // 1.3.2: one card per school type, named by the game's type ("Secondary"), not "Education"
            }

            return group.IsNetwork
                ? text.Get(ProblemKeys.Title(group.Problem), category, Rounding.Whole(group.NetworkLoad * 100f))
                : text.Get(FireKeys.Of(ProblemKeys.Title(group.Problem), group.IsFire), group.Buildings.Count, category);
        }

        /// <summary>Cause line of a problem card. Sums the group for over capacity and networks.</summary>
        public string Cause(ProblemGroup group)
        {
            if (group.IsNetwork)
            {
                return text.Get(ProblemKeys.NetworkCause(group.Problem, group.Category, group.NetworkLoad));
            }

            if (group.Problem is ProblemId.BusFleetShort or ProblemId.BusFleetTight)
            {
                // Totals of the group: buses the lines need, buses of the depots, and the load.
                return text.Get(ProblemKeys.Cause(group.Problem),
                    Rounding.Whole(group.TotalUsers), Rounding.Whole(group.TotalCapacity), Rounding.Whole(group.NetworkLoad * 100f));
            }

            if (group.Problem == ProblemId.NetworkExpenses)
            {
                return text.Get(ProblemKeys.Cause(group.Problem), Rounding.Whole(group.NetworkLoad * 100f));
            }

            if (group.Problem is ProblemId.NearlyFull or ProblemId.Full or ProblemId.OverCapacity
                && group.Buildings.Count >= 2 && group.TotalCapacity > 0f)
            {
                // Several buildings: the total, and the fullest one (the numbers the game shows in its inspector).
                float ppu = group.Buildings[0].Snapshot.PeoplePerUnit;
                BuildingReport fullest = group.Buildings.OrderByDescending(b => b.Usage).First();
                return text.Get(FireKeys.Of(TextKeys.ProblemGroupFullest, group.IsFire),
                    Rounding.Whole(group.TotalUsers * ppu),
                    Rounding.Whole(group.TotalCapacity * ppu),
                    Rounding.Whole(group.TotalUsers / group.TotalCapacity * 100f),
                    BuildingName(fullest),
                    Rounding.Whole(fullest.Usage * 100f));
            }

            if (group.Problem == ProblemId.OverCapacity && group.TotalCapacity > 0f)
            {
                float ppu = group.Buildings.Count > 0 ? group.Buildings[0].Snapshot.PeoplePerUnit : 1f;
                return text.Get(FireKeys.Of(ProblemKeys.Cause(group.Problem), group.IsFire),
                    Rounding.Whole(group.TotalUsers * ppu),
                    Rounding.Whole(group.TotalCapacity * ppu),
                    Rounding.Whole(group.TotalUsers / group.TotalCapacity * 100f));
            }

            string first = Cause(group.Buildings[0]);
            int count = group.Buildings.Count;
            return count > 1 ? first + " " + text.Get(TextKeys.ProblemAffects, count) : first;
        }

        /// <summary>Fix line of a problem card.</summary>
        public string Fix(ProblemGroup group)
        {
            if (group.IsNetwork)
            {
                return text.Get(ProblemKeys.NetworkFix(group.Category));
            }
            if (group.Problem is ProblemId.BusFleetShort or ProblemId.BusFleetTight or ProblemId.NetworkExpenses || group.Buildings.Count == 0)
            {
                return text.Get(ProblemKeys.Fix(group.Problem));
            }

            if (!IsCapacityProblem(group.Problem))
            {
                float budgets = group.Buildings.Sum(b => b.Diagnosis.BudgetMonthly);
                if (group.Problem == ProblemId.LowBuildingBudget && group.Buildings.Count > 1 && budgets > 0f)
                {
                    return text.Get(TextKeys.FixLowBuildingBudgetGroup, group.Buildings.Count, money(budgets));
                }
                return Fix(group.Buildings[0]);
            }

            // The fix of a building that can still expand, and a note when some of the group are at maximum size.
            BuildingReport first = group.Buildings.FirstOrDefault(b => b.Snapshot.CanExpand && !b.Diagnosis.ExpandWaste)
                ?? group.Buildings.FirstOrDefault(b => b.Snapshot.CanExpand) ?? group.Buildings[0];
            string fix = Fix(first.Diagnosis);
            int atMax = group.Buildings.Count(b => !b.Snapshot.CanExpand);
            return atMax > 0 && atMax < group.Buildings.Count ? fix + " " + text.Get(TextKeys.FixMixedMax, atMax) : fix;
        }

        private static bool IsCapacityProblem(ProblemId problem)
        {
            return problem is ProblemId.NearlyFull or ProblemId.Full or ProblemId.OverCapacity or ProblemId.FillingSoon;
        }

        /// <summary>
        /// Fix of a capacity problem: EXPAND when the game allows it (with what it gives and costs), else a new building.
        /// A funding hint follows when the funding is below 100 %.
        /// </summary>
        private string CapacityFix(Diagnosis diagnosis, string expandKey, string maxKey, bool early = false)
        {
            // Staff first: the empty jobs come before any EXPAND (the game's EXPAND adds jobs, not workers).
            string fix = diagnosis.MissingWorkers > 0 ? text.Get(TextKeys.FixStaffFirst, diagnosis.MissingWorkers) + " " : string.Empty;
            if (diagnosis.ExpandWaste)
            {
                // The game would mark the building as wasted money after EXPAND: say so, skip the gain, loan and cash lines.
                fix += text.Get(TextKeys.FixExpandWaste);
                if (diagnosis.FundingPercent < Thresholds.FullFunding)
                {
                    fix += " " + text.Get(TextKeys.FixFundingSuffix, Rounding.Whole(diagnosis.FundingPercent), money(diagnosis.FundingMonthly));
                }
                return fix;
            }

            fix += text.Get(diagnosis.CanExpand ? expandKey : maxKey);
            if (diagnosis.CanExpand && diagnosis.ExpandPlaces > 0f)
            {
                fix += " " + text.Get(TextKeys.FixExpandGain, Rounding.Whole(diagnosis.ExpandPlaces), money(diagnosis.ExpandPrice), money(diagnosis.ExpandMonthly));
                if (diagnosis.ExpandWithLoan)
                {
                    fix += " " + text.Get(TextKeys.FixExpandLoan);
                }
            }
            if (early && diagnosis.CanExpand)
            {
                fix += " " + text.Get(TextKeys.FixExpandFinal);   // Practice 2: name the step that cannot be undone
            }
            if (diagnosis.CanExpand && !diagnosis.CanAffordExpand)
            {
                fix += " " + text.Get(TextKeys.FixExpandNoCash);
            }
            if (diagnosis.FundingPercent < Thresholds.FullFunding)
            {
                fix += " " + text.Get(TextKeys.FixFundingSuffix, Rounding.Whole(diagnosis.FundingPercent), money(diagnosis.FundingMonthly));
            }
            return fix;
        }
    }
}
