using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// 1.7.1: a fire station serves buildings (1 for each home or business building), not people. The texts that count users have a
    /// second form for it: the same key with ".fire". The arguments are the same.
    /// </summary>
    public static class FireKeys
    {
        private const string Suffix = ".fire";

        private static readonly HashSet<string> WithFire = new()
        {
            "cityadvisor.cause.overCapacity",
            "cityadvisor.cause.full",
            "cityadvisor.cause.fewWorkers",
            "cityadvisor.cause.expenses",
            TextKeys.CauseExpensesStaff,
            TextKeys.ProblemGroupFullest,
            TextKeys.DetailUsers,
            TextKeys.CostValue,
            TextKeys.ConsequenceFewWorkers,
            TextKeys.ConsequenceFull,
            AdviceKeys.ShortageTitle,
            AdviceKeys.ShortageCause,
            AdviceKeys.NoServiceCause,
            AdviceKeys.OversupplyTitle,
            AdviceKeys.OversupplyCause,
            AdviceKeys.NoteRelief,
            CoverageKeys.PlanWhy,
            CoverageKeys.PlanWhyFull,
            CoverageKeys.PlanBuild,
            ProblemKeys.Fix(ProblemId.Expenses),   // 1.7.2: "cityadvisor.fix.expenses": the fire station's words for a budget
            AdviceKeys.OversupplyFix,              // 1.7.2
            ProblemKeys.Title(ProblemId.Expenses),    // 1.8.0: neutral words, not "wasted money"
            ProblemKeys.Status(ProblemId.Expenses),   // 1.8.0: not "Oversized": the tax plan lowers the budget of those
            TextKeys.ConsequenceExpenses,             // 1.8.0
            TextKeys.FocusNameExpenses,               // 1.8.0
        };

        /// <summary>The key to use: the fire form when the text is about a fire station and has one; else the key itself (null stays null).</summary>
        public static string Of(string key, bool fire) => fire && key != null && WithFire.Contains(key) ? key + Suffix : key;

        /// <summary>Every key that this class adds, for the localization tests.</summary>
        public static IEnumerable<string> Keys => WithFire.Select(k => k + Suffix);
    }
}
