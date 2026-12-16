using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>Texts of the advice cards, built from their keys and arguments. Pure logic, so the tests cover it.</summary>
    public sealed class AdviceTexts
    {
        private const int MaxNames = 3;   // Longer lists of buildings end with "…"

        private readonly TextFormatter text;
        private readonly ProblemTexts problems;
        private readonly Func<CoverageService, string> nameOf;
        private readonly Func<float, string> money;

        /// <param name="text">Formatter with the current language.</param>
        /// <param name="problems">Texts of the building problems, and the building names.</param>
        /// <param name="nameOf">The game's name of a service, e.g. "Elementary School".</param>
        /// <param name="money">The game's money text of a value. Null: the whole number with grouping.</param>
        public AdviceTexts(TextFormatter text, ProblemTexts problems, Func<CoverageService, string> nameOf, Func<float, string> money = null)
        {
            this.money = money ?? (v => Rounding.Whole(v).ToString("N0", text.Culture));
            this.text = text ?? throw new ArgumentNullException(nameof(text));
            this.problems = problems ?? throw new ArgumentNullException(nameof(problems));
            this.nameOf = nameOf;
        }

        public string Title(Advice advice)
        {
            return advice.Group != null ? problems.Title(advice.Group) : Get(advice.TitleKey, advice);
        }

        public string Cause(Advice advice)
        {
            return advice.Group != null ? problems.Cause(advice.Group) : Get(advice.CauseKey, advice);
        }

        public string Fix(Advice advice)
        {
            return advice.Group != null ? problems.Fix(advice.Group) : Get(advice.FixKey, advice);
        }

        /// <summary>The line that comes before the fix. Empty when there is none.</summary>
        public string Note(Advice advice)
        {
            return advice.NoteKey == null ? string.Empty : Get(advice.NoteKey, advice);
        }

        private string Get(string key, Advice advice)
        {
            return text.Get(key, advice.Args.Select(Name).ToArray());
        }

        private object Name(object arg)
        {
            return arg switch
            {
                CoverageService service => ServiceName(service),
                MoneyArg amount => money(amount.Value),
                TextRef reference => text.Get(reference.Key, (reference.Args ?? new object[0]).Select(Name).ToArray()),
                IReadOnlyList<TextRef> references => string.Join(" · ", references.Select(Name)),
                BuildingReport building => problems.BuildingName(building),
                IReadOnlyList<BuildingReport> buildings => string.Join(", ", buildings.Take(MaxNames).Select(problems.BuildingName))
                    + (buildings.Count > MaxNames ? ", …" : string.Empty),
                _ => arg,
            };
        }

        private string ServiceName(CoverageService service)
        {
            string name = nameOf?.Invoke(service);
            return string.IsNullOrEmpty(name) ? service.ToString() : name;
        }
    }
}
