using System;
using System.Collections.Generic;
using ServiceFinder.src.Core.Coverage;

namespace ServiceFinder.src.Core.Localization
{
    /// <summary>
    /// Texts of the "Plan" proposal of a coverage card: why the site, the distance gain, what to build and the cost.
    /// Numbers are whole numbers. Pure logic, so the tests cover it.
    /// </summary>
    public sealed class PlanTexts
    {
        private readonly TextFormatter text;
        private readonly Func<CoverageService, string> nameOf;

        public PlanTexts(TextFormatter text, Func<CoverageService, string> nameOf)
        {
            this.text = text ?? throw new ArgumentNullException(nameof(text));
            this.nameOf = nameOf;
        }

        public string ShowButton => text.Get(CoverageKeys.PlanShow);

        public string HideButton => text.Get(CoverageKeys.PlanHide);

        public string NoSite => text.Get(CoverageKeys.PlanNone);

        /// <summary>
        /// The proposal lines: title, why, distance, what to build, cost and a tip.
        /// <paramref name="money"/> is the game's money text of the monthly cost.
        /// </summary>
        public IReadOnlyList<string> Lines(CoverageService service, SitePlan site, BuildingAdvice advice, string money)
        {
            string name = ServiceName(service);
            int pct = Whole(site.CoveredShare * 100f);
            var lines = new List<string>
            {
                text.Get(CoverageKeys.PlanTitle, name),
                text.Get(CoverageKeys.PlanWhy, site.CoveredLots, site.TotalGapLots, name, pct),
                text.Get(CoverageKeys.PlanDistance, Whole(site.AvgDistanceBefore), Whole(site.AvgDistanceAfter)),
            };

            if (advice.Buildings > 1)
            {
                lines.Add(text.Get(CoverageKeys.PlanSplit, advice.Buildings, advice.NeededPeoplePerBuilding, advice.BlocksPerBuilding));
            }
            else
            {
                lines.Add(text.Get(CoverageKeys.PlanBuild, advice.NeededPeople, advice.Workers, advice.Blocks));
            }

            lines.Add(text.Get(CoverageKeys.PlanCost, money ?? string.Empty, Whole(advice.ShareOfServiceSpend * 100f)));
            return lines;
        }

        private string ServiceName(CoverageService service)
        {
            string name = nameOf != null ? nameOf(service) : null;
            return string.IsNullOrEmpty(name) ? service.ToString() : name;
        }

        private static int Whole(float value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
