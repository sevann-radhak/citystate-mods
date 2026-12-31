using System.Collections.Generic;

namespace CityAdvisor.src.Core.Localization
{
    /// <summary>Keys of the plan steps of a goal of the next star (GoalCoach). Every value lives in Loc/&lt;Language&gt;.json.</summary>
    public static class CoachKeys
    {
        private const string Prefix = "cityadvisor.coach.";

        // {0} the loss per month, {1} the balance after
        public const string TaxCost = Prefix + "tax.cost";

        // {0} points that can be lowered now, {1} the cost of one point per month
        public const string TaxPoints = Prefix + "tax.points";

        // {0} monthly cost of the oversized buildings
        public const string TaxSources = Prefix + "tax.sources";

        // {0} months that the cash and the automatic loan last after the cut
        public const string TaxMonths = Prefix + "tax.months";

        // {0} monthly debt payment, {1} the payment rate in percent, {2} monthly interest of the debt
        public const string TaxDebtPay = Prefix + "tax.debtPay";

        // {0} wealth that each point less adds to a home
        public const string TaxWealth = Prefix + "tax.wealth";

        // {0} homes ready, {1} their average wealth, {2} the wealth they need
        public const string ClassReady = Prefix + "class.ready";
        public const string ClassReadyOne = Prefix + "class.readyOne";
        public const string ClassProductivity = Prefix + "class.productivity";
        public const string ClassHealth = Prefix + "class.health";
        public const string ClassCommute = Prefix + "class.commute";
        public const string ClassTax = Prefix + "class.tax";

        // {0} points that the housing takes, {1} the cause (ClassHousingLand or ClassHousingBuilding)
        public const string ClassHousing = Prefix + "class.housing";
        public const string ClassHousingLand = Prefix + "class.housingLand";
        public const string ClassHousingBuilding = Prefix + "class.housingBuilding";

        // The upper-class goal: lower the middle-income tax, with the productivity ranges of the game (M §2.6)
        public const string ClassUpperTax = Prefix + "class.upperTax";
        public const string ClassUpperTaxCost = Prefix + "class.upperTaxCost";
        public const string EduFull = Prefix + "edu.full";
        public const string EduUniversity = Prefix + "edu.university";
        /// <summary>1.3.2 F1: the city has no elementary school yet.</summary>
        public const string EduElementary = Prefix + "edu.elementary";
        /// <summary>1.3.2 F10: the first hospital of a city without one (the health goal 50).</summary>
        public const string DoFirstHospital = Prefix + "do.firstHospital";
        /// <summary>1.3.2 F10: the city has no hospital: health stays very low.</summary>
        public const string HealthNoHospital = Prefix + "health.noHospital";
        /// <summary>1.3.2 F1: the city has no high school: it is 30 % of the education level.</summary>
        public const string EduHighSchool = Prefix + "edu.highSchool";
        public const string DoElementary = Prefix + "do.elementary";
        public const string DoHighSchool = Prefix + "do.highSchool";
        public const string EffectHighSchool = Prefix + "effect.highSchool";
        public const string EduQuality = Prefix + "edu.quality";
        public const string EduSlow = Prefix + "edu.slow";
        public const string SchoolsMix = Prefix + "schools.mix";
        public const string DebtMonths = Prefix + "debt.months";
        public const string DebtRate = Prefix + "debt.rate";
        public const string HealthCause = Prefix + "health.cause";
        public const string Part = Prefix + "part";
        public const string Jobs = Prefix + "jobs";
        public const string Settling = Prefix + "settling";
        public const string Pop = Prefix + "pop";

        // The step when the demand is below 1 (no more jobs or residents wanted): 1.3.0, B4
        public const string JobsNone = Prefix + "jobs.none";
        public const string JobsNoneTax = Prefix + "jobs.noneTax";
        // B8: the unemployment is not known yet (the game warms up): no number, no plan on it.
        public const string JobsNoData = Prefix + "jobs.noData";
        public const string PopNone = Prefix + "pop.none";


        // The "Do this" list of a goal plan (GoalCoach.Actions)
        public const string CostFree = Prefix + "cost.free";
        public const string CostMonthly = Prefix + "cost.monthly";
        public const string CostOnce = Prefix + "cost.once";
        public const string CostTaxes = Prefix + "cost.taxes";
        public const string CostTaxesPerPoint = Prefix + "cost.taxesPerPoint";
        public const string CostMonthlyPerPoint = Prefix + "cost.monthlyPerPoint";
        public const string CostProps = Prefix + "cost.props";
        public const string DoCutWaste = Prefix + "do.cutWaste";
        public const string DoCutWasteTen = Prefix + "do.cutWasteTen";
        public const string EffectCutWaste = Prefix + "effect.cutWaste";
        public const string EffectCutWasteTen = Prefix + "effect.cutWasteTen";
        public const string DoDebtRateDown = Prefix + "do.debtRateDown";
        public const string EffectDebtRateDown = Prefix + "effect.debtRateDown";
        public const string EffectDebtRateStop = Prefix + "effect.debtRateStop";
        public const string DoTaxTo = Prefix + "do.taxTo";
        public const string EffectGoalDone = Prefix + "effect.goalDone";
        public const string DoTaxPoints = Prefix + "do.taxPoints";
        public const string EffectWealthPerPoint = Prefix + "effect.wealthPerPoint";
        public const string DoEducation = Prefix + "do.education";
        public const string DoHealthCard = Prefix + "do.healthCard";
        public const string DoCommute = Prefix + "do.commute";
        public const string DoTaxOne = Prefix + "do.taxOne";
        public const string EffectWealth = Prefix + "effect.wealth";
        public const string DoExpandSchools = Prefix + "do.expandSchools";
        public const string DoNewSchool = Prefix + "do.newSchool";
        public const string EffectSchoolQuality = Prefix + "effect.schoolQuality";
        public const string DoUniversity = Prefix + "do.university";
        public const string EffectUniversity = Prefix + "effect.university";
        public const string DoMixHomes = Prefix + "do.mixHomes";
        public const string DoDebtRateUp = Prefix + "do.debtRateUp";
        public const string EffectDebtSooner = Prefix + "effect.debtSooner";
        public const string EffectDebtSoonerZero = Prefix + "effect.debtSoonerZero";
        public const string DoHospital = Prefix + "do.hospital";
        public const string DoHospitalFund = Prefix + "do.hospitalFund";
        public const string DoNature = Prefix + "do.nature";
        public const string DoPollution = Prefix + "do.pollution";
        public const string EffectHealth = Prefix + "effect.health";
        public const string DoShops = Prefix + "do.shops";

        /// <summary>1.4.2 S1: basic retail is over-built and people want homes.</summary>
        public const string DoHomesNearShops = Prefix + "do.homesNearShops";

        /// <summary>1.4.2 S1: basic retail is over-built, advanced retail has demand.</summary>
        public const string DoShopsAdvanced = Prefix + "do.shopsAdvanced";
        public const string DoTraffic = Prefix + "do.traffic";
        public const string DoUtility = Prefix + "do.utility";
        public const string DoCrimeCard = Prefix + "do.crimeCard";
        public const string DoHomesForJobs = Prefix + "do.homesForJobs";
        public const string DoJobs = Prefix + "do.jobs";
        public const string DoHomes = Prefix + "do.homes";
        public const string EffectPart = Prefix + "effect.part";
        public const string EffectPartJobs = Prefix + "effect.partJobs";

        /// <summary>1.4.2 T2: a part that is not the weakest one: its score only.</summary>
        public const string EffectPartScore = Prefix + "effect.partScore";

        /// <summary>1.4.2 T2: the jobs variant of EffectPartScore.</summary>
        public const string EffectPartScoreJobs = Prefix + "effect.partScoreJobs";

        /// <summary>1.5.0 P2a: {0} the residential class, {1} the goal rate: a class that nobody pays goes there for nothing.</summary>
        public const string DoTaxClassFree = Prefix + "do.taxClassFree";

        /// <summary>1.5.0 P2b: {0} the residential class, {1} the goal rate: one step per class, its cost is the income it loses.</summary>
        public const string DoTaxClassTo = Prefix + "do.taxClassTo";

        /// <summary>1.5.0 P1: the homes of the middle class at risk of abandonment come first on the middle goal (a step, no numbers).</summary>
        public const string ClassProtectMiddle = Prefix + "class.protectMiddle";

        /// <summary>1.5.0 P1: {0} where the city is heading, in percent (middle and high potential over the residents).</summary>
        public const string ClassHeading = Prefix + "class.heading";

        /// <summary>1.5.0 P1: {0} the share with all the steps, {1} the goal, in percent.</summary>
        public const string ClassAllSteps = Prefix + "class.allSteps";

        /// <summary>1.5.0 P1: {0} the share with all the steps, {1} the goal, {2} the points still missing.</summary>
        public const string ClassAllStepsShort = Prefix + "class.allStepsShort";

        /// <summary>1.5.0 P1: {0} wealth per home, {1} points of the goal. The singular key (".one") is for 1 point.</summary>
        public const string EffectWealthGoal = Prefix + "effect.wealthGoal";

        /// <summary>1.5.0 P1: {0} wealth per home; the goal gains less than 1 point.</summary>
        public const string EffectWealthGoalLess = Prefix + "effect.wealthGoalLess";

        /// <summary>1.5.0 P2c: {0} the business sector: +1 point of its tax.</summary>
        public const string DoFundingTax = Prefix + "do.fundingTax";

        /// <summary>1.5.0 P2c: {0} the gain a month, {1} the investment the sector loses (percent).</summary>
        public const string EffectFundingGain = Prefix + "effect.fundingGain";

        /// <summary>1.6.0 (design 2.3): {0} the gain a month. The investment rule is not the base game's: the loss is not shown, and the text says why.</summary>
        public const string EffectFundingUnknown = Prefix + "effect.fundingUnknown";

        /// <summary>Every key of this class, for the localization tests.</summary>
        public static IEnumerable<string> Keys => new[]
        {
            TaxPoints + HealthKeys.OneSuffix, ClassHealth + HealthKeys.OneSuffix, ClassCommute + HealthKeys.OneSuffix, ClassTax + HealthKeys.OneSuffix,
            ClassHousing + HealthKeys.OneSuffix, HealthCause + HealthKeys.OneSuffix, DoTaxPoints + HealthKeys.OneSuffix, EffectHealth + HealthKeys.OneSuffix,
            ClassUpperTaxCost, JobsNoneTax, JobsNoData, DoCutWasteTen, EffectCutWasteTen, EffectDebtRateStop, EffectDebtSoonerZero, EffectPartJobs,
            DoTaxClassFree, DoTaxClassTo, DoFundingTax, EffectFundingGain, EffectFundingUnknown,
            ClassProtectMiddle, ClassHeading, ClassAllSteps, ClassAllStepsShort, EffectWealthGoal + HealthKeys.OneSuffix, EffectWealthGoal, EffectWealthGoalLess,

            TaxCost, TaxPoints, TaxSources, TaxMonths, TaxDebtPay, TaxWealth,
 ClassReady, ClassReadyOne, ClassProductivity, ClassHealth, ClassCommute, ClassTax, ClassHousing, ClassHousingLand, ClassHousingBuilding, ClassUpperTax,
            CostFree, CostMonthly, CostOnce, CostTaxes, CostTaxesPerPoint, CostMonthlyPerPoint, CostProps, DoCutWaste, EffectCutWaste, DoDebtRateDown, EffectDebtRateDown, DoTaxTo, EffectGoalDone, DoTaxPoints, EffectWealthPerPoint, DoEducation, DoHealthCard, DoCommute, DoTaxOne, EffectWealth, DoExpandSchools, DoNewSchool, EffectSchoolQuality, DoUniversity, EffectUniversity, DoMixHomes, DoDebtRateUp, EffectDebtSooner, DoHospital, DoHospitalFund, DoNature, DoPollution, EffectHealth, DoShops, DoHomesNearShops, DoShopsAdvanced, DoTraffic, DoUtility, DoCrimeCard, DoHomesForJobs, DoJobs, DoHomes, EffectPart, EffectPartScore, EffectPartScoreJobs,
            EduFull, EduUniversity, EduQuality, EduSlow, EduElementary, EduHighSchool, DoElementary, DoHighSchool, EffectHighSchool, DoFirstHospital, HealthNoHospital, SchoolsMix, DebtMonths, DebtRate, HealthCause, Part, Jobs, Pop, JobsNone, PopNone, Settling,
        };
    }
}
