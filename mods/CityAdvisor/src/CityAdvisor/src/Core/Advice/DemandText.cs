using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Advising
{
    /// <summary>
    /// The demand in plain words (1.3.0, C4): the sentence of each class, its direction and its destination, as texts with
    /// arguments. The cards resolve them through <see cref="AdviceTexts"/>; the City tab through <see cref="Resolve"/>.
    /// </summary>
    public static class DemandText
    {
        /// <summary>The state sentence of a class, then its direction and destination: "About 40 residents too many. Rising."</summary>
        public static TextRef Sentence(DemandSnapshot snapshot, DemandLine line)
        {
            TextRef state = State(line);
            var extra = new List<TextRef>();
            int direction = DemandMath.Direction(line);
            if (direction > 0)
            {
                extra.Add(new TextRef(TextKeys.DemandRising));
            }
            else if (direction < 0)
            {
                extra.Add(new TextRef(TextKeys.DemandFalling));
            }

            float? toward = DemandMath.Toward(snapshot, line);
            if (toward.HasValue)
            {
                int target = Rounding.Whole(toward.Value);
                extra.Add(target >= 1 ? new TextRef(TextKeys.DemandToward, target)
                    : target <= -1 ? new TextRef(TextKeys.DemandTowardSurplus, -target)
                    : new TextRef(TextKeys.DemandTowardBalance));
            }

            if (extra.Count == 0)
            {
                return state;
            }

            TextRef suffix = extra.Count == 1 ? extra[0] : new TextRef(TextKeys.DemandJoined, extra[0], extra[1]);
            return new TextRef(TextKeys.DemandJoined, state, suffix);
        }

        /// <summary>The state sentence alone. Homes and businesses have their own texts; the numbers are whole people.</summary>
        public static TextRef State(DemandLine line)
        {
            bool home = DemandSnapshot.IsHome(line.Class);
            switch (DemandMath.StateOf(line))
            {
                case DemandState.Risk:
                    string riskKey = !home ? TextKeys.DemandJobsRisk
                        : line.Class == TaxClass.LowIncome ? TextKeys.DemandHomesRisk : TextKeys.DemandHomesRiskDown;
                    return new TextRef(riskKey, DemandMath.RiskPeople(line));
                case DemandState.Surplus:
                    return new TextRef(home ? TextKeys.DemandHomesSurplus : TextKeys.DemandJobsSurplus, Rounding.Whole(-line.Demand));
                case DemandState.Max:
                    return new TextRef(home ? TextKeys.DemandHomesMax : TextKeys.DemandJobsMax);
                case DemandState.Need:
                    return new TextRef(home ? TextKeys.DemandHomesNeed : TextKeys.DemandJobsNeed, Rounding.Whole(line.Demand));
                default:
                    return new TextRef(TextKeys.DemandBalance);
            }
        }

        /// <summary>The name of a tax class, as a text reference (its city.tax.* key).</summary>
        public static TextRef ClassName(TaxClass taxClass) => new TextRef(ClassKey(taxClass));

        /// <summary>The key of the name of a tax class.</summary>
        public static string ClassKey(TaxClass taxClass)
        {
            switch (taxClass)
            {
                case TaxClass.LowIncome: return TextKeys.CityTaxLowIncome;
                case TaxClass.MiddleIncome: return TextKeys.CityTaxMiddleIncome;
                case TaxClass.HighIncome: return TextKeys.CityTaxHighIncome;
                case TaxClass.BasicRetail: return TextKeys.CityTaxBasicRetail;
                case TaxClass.AdvancedRetail: return TextKeys.CityTaxAdvancedRetail;
                case TaxClass.BasicOffice: return TextKeys.CityTaxBasicOffice;
                case TaxClass.AdvancedOffice: return TextKeys.CityTaxAdvancedOffice;
                case TaxClass.BasicIndustry: return TextKeys.CityTaxBasicIndustry;
                default: return TextKeys.CityTaxAdvancedIndustry;
            }
        }

        /// <summary>The text of a reference with its nested references resolved. Used where no card resolves it (the City tab).</summary>
        public static string Resolve(TextFormatter text, TextRef reference)
        {
            object[] args = (reference.Args ?? new object[0])
                .Select(a => a is TextRef nested ? (object)Resolve(text, nested) : a)
                .ToArray();
            return text.Get(reference.Key, args);
        }
    }
}
