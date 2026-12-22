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
        };
    }
}
