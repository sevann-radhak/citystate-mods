using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>Maps each <see cref="ProblemId"/> and <see cref="Category"/> to its text keys.</summary>
    public static class ProblemKeys
    {
        private const string Prefix = "cityadvisor.";

        /// <summary>Short label of a building's status, e.g. "Over capacity".</summary>
        public static string Status(ProblemId problem)
        {
            return Prefix + "status." + SharedName(problem);
        }

        /// <summary>Title of a problem card. Building titles take the count and the category name.</summary>
        public static string Title(ProblemId problem)
        {
            return IsNetwork(problem) ? Prefix + "problem.network.title" : Prefix + "problem." + SharedName(problem) + ".title";
        }

        /// <summary>Cause line. Takes the numbers from <see cref="Diagnosis.Args"/>.</summary>
        public static string Cause(ProblemId problem)
        {
            return Build("cause", problem);
        }

        /// <summary>1.3.2 F3: the cause of a network below 100 % load: "almost full". Its own key, not a cause of the game's overload.</summary>
        public const string NetworkFullCause = Prefix + "cause.networkFull";

        /// <summary>
        /// 1.3.2 F3: the cause line of a network problem. An overloaded network below 100 % load is "almost full", because the
        /// city only stops building at 100 %. Waste uses the near-limit line there. At 100 % or more, the game's own line.
        /// </summary>
        public static string NetworkCause(ProblemId problem, Category category, float load)
        {
            if (problem != ProblemId.NetworkOverloaded || load >= 1f)
            {
                return Cause(problem);
            }

            return category == Category.Waste ? Cause(ProblemId.NetworkNearLimit) : NetworkFullCause;
        }

        /// <summary>1.3.2 F2: the fix of a full network when a building can expand more cheaply than a new one (Args: see FromGroup).</summary>
        public const string NetworkExpand = Prefix + "fix.networkExpand";

        /// <summary>Every key of this class that is not built from a problem, for the localization tests.</summary>
        public static readonly string[] Keys = { NetworkFullCause, NetworkExpand };

        /// <summary>Fix line for a building problem. Over capacity has two variants; see TextKeys.</summary>
        public static string Fix(ProblemId problem)
        {
            return Build("fix", problem);
        }

        /// <summary>Fix line for a utility network, by its category.</summary>
        public static string NetworkFix(Category category)
        {
            return category switch
            {
                Category.Energy => Prefix + "fix.networkEnergy",
                Category.Water => Prefix + "fix.networkWater",
                _ => Prefix + "fix.networkWaste",
            };
        }

        /// <summary>
        /// The "If you do nothing" line of a building problem (1.3.0, C2). Null when the game gives no fact for it
        /// (the waste network, the bus fleet "tight" level, and the others).
        /// </summary>
        public static string Consequence(ProblemId problem, Category category)
        {
            switch (problem)
            {
                case ProblemId.Full:
                case ProblemId.OverCapacity:
                    return category switch
                    {
                        Category.Education => TextKeys.ConsequenceFullEducation,
                        Category.Health => TextKeys.ConsequenceFullHealth,
                        Category.Security => TextKeys.ConsequenceFullSecurity,
                        _ => TextKeys.ConsequenceFull,
                    };
                case ProblemId.NearlyFull:
                case ProblemId.FillingSoon:
                case ProblemId.GettingFull:
                    return TextKeys.ConsequenceFillingSoon;
                case ProblemId.FewWorkers:
                    return TextKeys.ConsequenceFewWorkers;
                case ProblemId.NoWorkers:
                    return TextKeys.ConsequenceNoWorkers;
                case ProblemId.NetworkOverloaded:
                    return category == Category.Waste ? null : TextKeys.ConsequenceNetwork;
                case ProblemId.Expenses:
                case ProblemId.NetworkExpenses:
                    return TextKeys.ConsequenceExpenses;
                case ProblemId.BusFleetShort:
                    return TextKeys.ConsequenceBusFleetShort;
                default:
                    return null;
            }
        }

        /// <summary>1.7.1: the consequence of a problem group. A full fire station has its own line: nothing about crime.</summary>
        public static string Consequence(ProblemGroup group)
        {
            return !group.IsFire ? Consequence(group.Problem, group.Category)
                : group.Problem is ProblemId.Full or ProblemId.OverCapacity ? FireKeys.Of(TextKeys.ConsequenceFull, true)
                : FireKeys.Of(Consequence(group.Problem, group.Category), true);
        }

        /// <summary>Key of a category name, e.g. cityadvisor.category.education.</summary>
        public static string CategoryName(Category category)
        {
            return TextKeys.CategoryPrefix + category.Key();
        }

        public static bool IsNetwork(ProblemId problem)
        {
            return problem is ProblemId.NetworkOverloaded or ProblemId.NetworkNearLimit or ProblemId.NetworkWatch;
        }

        /// <summary>
        /// Status and title are the same for every cause of an abandoned building and for both closing risks: only the cause
        /// and the fix lines differ.
        /// </summary>
        private static string SharedName(ProblemId problem)
        {
            switch (problem)
            {
                case ProblemId.AbandonedPower:
                case ProblemId.AbandonedWater:
                case ProblemId.AbandonedRoad:
                case ProblemId.AbandonedTransport:
                case ProblemId.AbandonedLowDemand:
                case ProblemId.AbandonedLowLandValue:
                case ProblemId.AbandonedFlood:
                    return "abandoned";
                case ProblemId.FloodRisk:
                case ProblemId.NoRoadRisk:
                    return "closingRisk";
                default:
                    return problem == ProblemId.None ? "ok" : Camel(problem.ToString());
            }
        }

        private static string Build(string group, ProblemId problem)
        {
            string name = problem == ProblemId.None ? "ok" : Camel(problem.ToString());
            return Prefix + group + "." + name;
        }

        private static string Camel(string pascal)
        {
            return char.ToLowerInvariant(pascal[0]) + pascal[1..];
        }
    }
}
