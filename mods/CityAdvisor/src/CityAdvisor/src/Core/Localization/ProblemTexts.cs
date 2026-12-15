using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Rules;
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

        public ProblemTexts(TextFormatter text)
        {
            this.text = text;
        }

        /// <summary>Usage chip of a building, e.g. "102 %", or "No service" when closed.</summary>
        public string Chip(BuildingReport report)
        {
            return report.IsOpen
                ? Rounding.Whole(report.Usage * 100f) + " %"
                : text.Get(TextKeys.ValueNoService);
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

        /// <summary>Cause line of a building. Empty when there is no problem.</summary>
        public string Cause(Diagnosis diagnosis)
        {
            return diagnosis.Problem == ProblemId.None ? string.Empty : text.Get(ProblemKeys.Cause(diagnosis.Problem), diagnosis.Args.ToArray());
        }

        /// <summary>Fix line of a building. Empty when no action is needed.</summary>
        public string Fix(Diagnosis diagnosis)
        {
            return diagnosis.Problem switch
            {
                ProblemId.None or ProblemId.UnderConstruction or ProblemId.Upgrading or ProblemId.Vacant => string.Empty,
                ProblemId.OverCapacity => OverCapacityFix(diagnosis),
                _ => text.Get(ProblemKeys.Fix(diagnosis.Problem)),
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
            return group.IsNetwork
                ? text.Get(ProblemKeys.Title(group.Problem), category, Rounding.Whole(group.NetworkLoad * 100f))
                : text.Get(ProblemKeys.Title(group.Problem), group.Buildings.Count, category);
        }

        /// <summary>Cause line of a problem card. Sums the group for over capacity and networks.</summary>
        public string Cause(ProblemGroup group)
        {
            if (group.IsNetwork)
            {
                return text.Get(ProblemKeys.Cause(group.Problem));
            }

            if (group.Problem is ProblemId.BusFleetShort or ProblemId.BusFleetTight)
            {
                // Totals of the group: buses the lines need, buses of the depots, and the load.
                return text.Get(ProblemKeys.Cause(group.Problem),
                    Rounding.Whole(group.TotalUsers), Rounding.Whole(group.TotalCapacity), Rounding.Whole(group.NetworkLoad * 100f));
            }

            if (group.Problem == ProblemId.OverCapacity && group.TotalCapacity > 0f)
            {
                return text.Get(ProblemKeys.Cause(group.Problem),
                    Rounding.Whole(group.TotalUsers),
                    Rounding.Whole(group.TotalCapacity),
                    Rounding.Whole(group.TotalUsers / group.TotalCapacity * 100f));
            }

            string first = Cause(group.Buildings[0].Diagnosis);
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
            return group.Problem is ProblemId.BusFleetShort or ProblemId.BusFleetTight || group.Buildings.Count == 0
                ? text.Get(ProblemKeys.Fix(group.Problem))
                : Fix(group.Buildings[0].Diagnosis);
        }

        private string OverCapacityFix(Diagnosis diagnosis)
        {
            string fix = text.Get(diagnosis.CanExpand ? TextKeys.FixOverCapacityExpand : TextKeys.FixOverCapacityMax);
            if (diagnosis.FundingPercent < Thresholds.FullFunding)
            {
                fix += " " + text.Get(TextKeys.FixFundingSuffix, Rounding.Whole(diagnosis.FundingPercent));
            }
            return fix;
        }
    }
}
