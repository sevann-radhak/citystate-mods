using System.Collections.Generic;

namespace CityAdvisor.src.Core.Results
{
    /// <summary>1.6.0 §3.4: localisation keys of the result cards ("antes → después"). Placeholders are in the comments.</summary>
    public static class ResultKeys
    {
        private const string P = "cityadvisor.result.";

        // Title of the card. {0} the name of the line, service or tax class
        public const string TitleBetter = P + "title.better";
        public const string TitleSame = P + "title.same";
        public const string TitleWorse = P + "title.worse";

        // 1.6.0 decision 5: title of a tax whose balance fell because the player followed the star's tax plan. {0} the class
        public const string TitlePlan = P + "title.plan";

        // 2.1.0: titles of a free-ticket line: its verdict is about the riders only, so the title says riders, not "better". {0} the line
        public const string TitleFreeMore = P + "title.freeMore";
        public const string TitleFreeMoreCost = P + "title.freeMoreCost";   // More riders and a lower balance
        public const string TitleFreeSame = P + "title.freeSame";
        public const string TitleFreeFewer = P + "title.freeFewer";

        // Body of a line. {0} line number, {1} speed before in %, {2} speed now in %
        public const string Line = P + "line";

        // Body of a service. {0} name of the building, {1} use before in %, {2} use now in %
        public const string Service = P + "service";

        // Body of a tax. {0} class, {1} rate before in %, {2} rate now in %, {3} balance before, {4} balance now
        public const string Tax = P + "tax";

        // Note of a tax with a star goal. {0} goal in %, {1} rate now in %
        public const string TaxGoal = P + "taxGoal";

        // Note when other big changes fell in the same months. No placeholders
        public const string Mixed = P + "mixed";

        // Next step of a line. No placeholders
        public const string NextLine = P + "next.line";

        /// <summary>2.1.0: the body of a free-ticket line: riders and balance before and after.</summary>
        public const string Free = P + "free";

        /// <summary>2.1.0: the next step of a free-ticket line that did not improve: what the tickets would bring.</summary>
        public const string NextFree = P + "next.free";

        // Next step of a service with no workers. {0} workers, {1} jobs
        public const string NextJobs = P + "next.jobs";

        // Next step of a service with workers. No placeholders
        public const string NextPlan = P + "next.plan";

        // Next step of a tax whose balance fell and there is no star goal. {0} rate before in %
        public const string NextTax = P + "next.tax";

        // Button that closes the card. No placeholders
        public const string Dismiss = P + "dismiss";

        public static IEnumerable<string> Keys => new[]
        {
            TitleBetter, TitleSame, TitleWorse, TitlePlan, Line, Service, Tax, TaxGoal, Mixed, NextLine, NextJobs, NextPlan, NextTax, Dismiss,
            Free, NextFree, TitleFreeMore, TitleFreeMoreCost, TitleFreeSame, TitleFreeFewer,
        };
    }
}
