using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>The Problems tab in sections: the problems of the city, the problems of the public services, then what to watch.</summary>
    public static class ProblemSections
    {
        /// <summary>Splits cards (already in panel order). Watch cards of any kind go to the last list; the order is kept.</summary>
        public static (IReadOnlyList<Advice> City, IReadOnlyList<Advice> Services, IReadOnlyList<Advice> Watch) Split(IEnumerable<Advice> cards)
        {
            List<Advice> list = cards.ToList();
            return (
                list.Where(a => a.IsProblem && a.IsCityProblem).ToList(),
                list.Where(a => a.IsProblem && !a.IsCityProblem).ToList(),
                list.Where(a => !a.IsProblem).ToList());
        }

        /// <summary>The Problems list when the money is short: cards that cannot be paid go last in their section (stable order).</summary>
        public static IReadOnlyList<Advice> MoneyLast(IReadOnlyList<Advice> list)
        {
            return list.Where(a => !a.IsUnaffordable).Concat(list.Where(a => a.IsUnaffordable)).ToList();
        }

        /// <summary>The card that gets the "First" chip: the first of the city, then of the services, that can be paid.</summary>
        public static Advice First(IReadOnlyList<Advice> city, IReadOnlyList<Advice> services)
        {
            return city.FirstOrDefault(a => !a.IsUnaffordable) ?? services.FirstOrDefault(a => !a.IsUnaffordable);
        }
    }

    /// <summary>The numbers of the panel header: cards, as in the Problems tab, not buildings.</summary>
    public static class ProblemCounts
    {
        /// <summary>Problems (Critical and Warning cards) of the whole city and of the public services, no filter.</summary>
        public sealed record Totals(int City, bool CityCritical, int Services, bool ServicesCritical);

        public static Totals Split(IEnumerable<Advice> all)
        {
            int city = 0, services = 0;
            bool cityCritical = false, servicesCritical = false;
            foreach (Advice a in all)
            {
                if (!a.IsProblem)
                {
                    continue;
                }

                bool critical = a.Severity == Severity.Critical;
                if (a.IsCityProblem)
                {
                    city++;
                    cityCritical |= critical;
                }
                else
                {
                    services++;
                    servicesCritical |= critical;
                }
            }
            return new Totals(city, cityCritical, services, servicesCritical);
        }

        public static (int Total, int Critical, int Warning, int Watch) Of(IEnumerable<Advice> cards, ViewFilter view)
        {
            List<Advice> shown = cards.Where(view.PassesAdvice).ToList();
            int critical = shown.Count(a => a.Severity == Severity.Critical);
            int warning = shown.Count(a => a.Severity == Severity.Warning);
            int watch = shown.Count(a => a.Severity == Severity.Watch);
            return (critical + warning, critical, warning, watch);
        }
    }
}
