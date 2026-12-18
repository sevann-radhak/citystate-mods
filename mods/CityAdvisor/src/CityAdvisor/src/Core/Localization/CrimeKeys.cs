using CityAdvisor.src.Core.Outcomes;
using System.Collections.Generic;
using System.Linq;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>
    /// Keys of the crime cards (areas with low security). The texts of one card share its arguments: {0} buildings,
    /// {1} security of the worst one, {2} the main cause, {3} the numbered steps, {4} security after, {5} areas (the card that
    /// groups the rest), {6} the note. Every value lives in Loc/&lt;Language&gt;.json.
    /// </summary>
    public static class CrimeKeys
    {
        private const string Prefix = "cityadvisor.crime.";

        public const string Title = Prefix + "title";
        public const string TitleOne = Title + HealthKeys.OneSuffix;
        public const string TitleMany = Title + ".many";
        public const string Cause = Prefix + "cause";
        public const string Fix = Prefix + "fix";
        public const string Note = Prefix + "note";
        public const string Cut = Prefix + "cut";
        public const string StepNone = Prefix + "step.none";
        public const string NoteDense = Prefix + "note.dense";
        public const string NotePoliceOk = Prefix + "note.policeOk";
        public const string WhyNewHomes = Prefix + "why.newHomes";
        public const string WhySchools = Prefix + "why.schools";
        public const string WhyPolice = Prefix + "why.police";
        public const string WhyLowClass = Prefix + "why.lowClass";
        public const string WhyDense = Prefix + "why.dense";
        public const string OneBuilding = Prefix + "oneBuilding";

        /// <summary>The text of a step.</summary>
        public static string Step(CrimeAction action)
        {
            return action switch
            {
                CrimeAction.Wait => Prefix + "step.wait",
                CrimeAction.SchoolRoom => Prefix + "step.schoolRoom",
                CrimeAction.SchoolBudget => Prefix + "step.schoolBudget",
                CrimeAction.NewElementary => Prefix + "step.newElementary",
                CrimeAction.NewHighSchool => Prefix + "step.newHighSchool",
                CrimeAction.PoliceBudget => Prefix + "step.policeBudget",
                CrimeAction.PoliceRoom => Prefix + "step.policeRoom",
                CrimeAction.NewPolice => Prefix + "step.newPolice",
                CrimeAction.SwitchOnPolice => Prefix + "step.switchOnPolice",
                CrimeAction.PoliceFunding => Prefix + "step.policeFunding",
                CrimeAction.EducationFunding => Prefix + "step.educationFunding",
                CrimeAction.UniversityBudget => Prefix + "step.universityBudget",
                _ => Prefix + "step.middleClass",
            };
        }

        /// <summary>The text of a budget step with the monthly cost of the raise (a third argument). Same as Step for the others.</summary>
        public static string StepWithCost(CrimeAction action)
        {
            return action switch
            {
                CrimeAction.SchoolBudget => Prefix + "step.schoolBudgetCost",
                CrimeAction.PoliceBudget => Prefix + "step.policeBudgetCost",
                CrimeAction.PoliceFunding => Prefix + "step.policeFundingCost",
                CrimeAction.EducationFunding => Prefix + "step.educationFundingCost",
                CrimeAction.UniversityBudget => Prefix + "step.universityBudgetCost",
                _ => Step(action),
            };
        }

        /// <summary>The main cause that goes with the first step.</summary>
        public static string Why(CrimeAction? first)
        {
            return first switch
            {
                CrimeAction.Wait => WhyNewHomes,
                CrimeAction.SchoolRoom or CrimeAction.SchoolBudget or CrimeAction.NewElementary or CrimeAction.NewHighSchool
                    or CrimeAction.EducationFunding or CrimeAction.UniversityBudget => WhySchools,
                CrimeAction.PoliceBudget or CrimeAction.PoliceRoom or CrimeAction.NewPolice or CrimeAction.SwitchOnPolice or CrimeAction.PoliceFunding => WhyPolice,
                CrimeAction.MiddleClass => WhyLowClass,
                _ => WhyDense,
            };
        }

        /// <summary>1.3.0: switch on one police station first (the best one); with the others that are off near here after it.</summary>
        public const string StepSwitchOnPoliceOne = Prefix + "step.switchOnPoliceOne";
        public const string StepSwitchOnPoliceOneMore = Prefix + "step.switchOnPoliceOneMore";
        public const string StepSwitchOnPoliceOneMoreNegative = Prefix + "step.switchOnPoliceOneMore.negative";

        /// <summary>Every key of this class, for the localization tests.</summary>
        public static IEnumerable<string> Keys
        {
            get
            {
                List<string> keys = new()
                {
                    Title, TitleOne, TitleMany, Cause, Fix, Note, Cut, StepNone, NoteDense, NotePoliceOk,
                    WhyNewHomes, WhySchools, WhyPolice, WhyLowClass, WhyDense, OneBuilding,
                    StepSwitchOnPoliceOne, StepSwitchOnPoliceOneMore, StepSwitchOnPoliceOneMoreNegative,
                };
                foreach (CrimeAction action in (CrimeAction[])System.Enum.GetValues(typeof(CrimeAction)))
                {
                    keys.Add(Step(action));
                    keys.Add(StepWithCost(action));
                }
                keys = keys.Distinct().ToList();
                return keys;
            }
        }
    }
}
