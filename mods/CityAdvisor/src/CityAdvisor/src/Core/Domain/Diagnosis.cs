using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Domain
{
    /// <summary>
    /// Result of the rules for one building: severity, problem and the numbers
    /// that the cause text needs. It holds no text.
    /// </summary>
    public sealed class Diagnosis
    {
        public Diagnosis(Severity severity, ProblemId problem, object[] args = null, bool canExpand = false, float fundingPercent = 100f)
        {
            Severity = severity;
            Problem = problem;
            Args = args ?? Array.Empty<object>();
            CanExpand = canExpand;
            FundingPercent = fundingPercent;
        }

        public Severity Severity { get; }

        public ProblemId Problem { get; }

        /// <summary>Numbers for the cause text, in the order the key expects.</summary>
        public IReadOnlyList<object> Args { get; }

        /// <summary>True when the building can still grow by one floor (used for the fix text).</summary>
        public bool CanExpand { get; }

        /// <summary>Budget funding, used for the funding hint in the fix text.</summary>
        public float FundingPercent { get; }

        /// <summary>Shown places that EXPAND adds (0: unknown).</summary>
        public float ExpandPlaces { get; init; }

        /// <summary>Price of EXPAND (0: unknown).</summary>
        public float ExpandPrice { get; init; }

        /// <summary>Jobs still empty (Jobs - Workers). The fix text says to fill them first.</summary>
        public int MissingWorkers { get; init; }

        /// <summary>EXPAND would leave the building with so few users that the game marks it as wasted money.</summary>
        public bool ExpandWaste { get; init; }

        /// <summary>Own cause key (null: by problem). Used when two problems meet in one building.</summary>
        public string CauseKey { get; init; }

        /// <summary>Own fix key (null: by problem).</summary>
        public string FixKey { get; init; }

        /// <summary>False when the cash cannot pay EXPAND.</summary>
        public bool CanAffordExpand { get; init; } = true;

        /// <summary>EXPAND would be paid with an automatic loan.</summary>
        public bool ExpandWithLoan { get; init; }

        /// <summary>About what EXPAND adds to the monthly cost (proportional to the places it adds). 0: unknown.</summary>
        public float ExpandMonthly { get; init; }

        /// <summary>About what raising the funding to 100 % adds to the monthly cost. 0: unknown or already 100 %.</summary>
        public float FundingMonthly { get; init; }

        /// <summary>What raising the building's own budget to 100 % adds to the monthly cost. 0: unknown or already 100 %.</summary>
        public float BudgetMonthly { get; init; }

        /// <summary>A building with no problem.</summary>
        public static Diagnosis Ok { get; } = new Diagnosis(Severity.Ok, ProblemId.None);

        public static Diagnosis Info(ProblemId problem)
        {
            return new Diagnosis(Severity.Info, problem);
        }

        public static Diagnosis Watch(ProblemId problem, params object[] args)
        {
            return new Diagnosis(Severity.Watch, problem, args);
        }

        public static Diagnosis Warning(ProblemId problem, params object[] args)
        {
            return new Diagnosis(Severity.Warning, problem, args);
        }

        public static Diagnosis Critical(ProblemId problem, params object[] args)
        {
            return new Diagnosis(Severity.Critical, problem, args);
        }
    }
}
