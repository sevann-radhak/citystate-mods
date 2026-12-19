using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// The home classes that will lose homes soon (P2): one card per class with a date. What happens now is not here: it is the card of
    /// the demand or of the homes at risk.
    /// </summary>
    public sealed class ClassOutlookAdvisor : IAdvisor
    {
        /// <summary>The start of the id of every card of this advisor.</summary>
        public const string IdPrefix = "demand|outlook|";

        public IReadOnlyList<Advice> Evaluate(CitySnapshot city)
        {
            var cards = new List<Advice>();
            foreach (ClassLine line in city?.Report?.Classes ?? Array.Empty<ClassLine>())
            {
                bool abandon = line.State == ClassState.AbandonRisk;
                float? days = abandon ? line.DaysToAbandon : line.State == ClassState.DowngradeRisk ? line.DaysToDowngrade : null;
                if (!(days > 0f))
                {
                    continue;
                }

                cards.Add(new Advice
                {
                    Id = IdPrefix + line.Class,
                    Domain = AdviceDomain.Services,
                    Severity = Severity.Warning,
                    TitleKey = abandon ? WealthKeys.ClassCardTitleAbandon : WealthKeys.ClassCardTitleDown,
                    CauseKey = WealthKeys.ClassCardCause,
                    FixKey = WealthText.FixKey(line.Class),
                    ConsequenceKey = WealthKeys.ClassCardConsequence,
                    Args = new object[] { DemandText.ClassName(WealthText.TaxOf(line.Class)) },
                    CauseArgs = new object[] { line.Population, Rounding.Whole(line.Supported), new DecimalArg(Math.Abs(line.DailyStep)) },
                    ConsequenceArgs = new object[] { WealthText.Duration(days.Value) },
                    AnyCategory = true,
                    Impact = Impact.Social,
                }.WithHomes((line.FirstToFall ?? Array.Empty<HomeWealthInput>()).Select(h => new HomeLink(h, null)).ToList()));
            }
            return cards;
        }
    }
}
