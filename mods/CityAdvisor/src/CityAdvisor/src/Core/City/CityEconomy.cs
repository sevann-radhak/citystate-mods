using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.City
{
    /// <summary>
    /// One income class of the homes (low, middle or high), weighted by residents: what moves it up (the game's wealth
    /// formula, LotUtils.GetResidentialIncomeData). Percent values are 0 to 100.
    /// </summary>
    public sealed record ClassStats(int Residents, int Lots, float AvgWealth, int ReadyToUpgrade, float AvgProductivity,
        float AvgHealthcareCost, float ShareCommuteOver400, float AvgTaxScore, float AvgCommutePenalty)
    {
        /// <summary>Average rent of the homes (realtime.propertyRent). Null when not read.</summary>
        public float? AvgPropertyRent { get; init; }

        /// <summary>Average affordability of the land and of the building (realtime.landAffordable, buildingAffordable): higher is cheaper.</summary>
        public float? AvgLandAffordable { get; init; }
        public float? AvgBuildingAffordable { get; init; }
    }

    /// <summary>A school: its lot, kind, social mix (0 to 100), usage (1 = full) and service quality (0 to 100).</summary>
    public sealed record SchoolStats(int Lot, ServiceKind Kind, float SocioEconomic, float Usage, float Quality);

    /// <summary>The numbers the goal plans need besides the finances and the pulse. Read once per scan.</summary>
    public sealed record CityEconomy(ClassStats Low, ClassStats Middle, ClassStats High, IReadOnlyList<SchoolStats> Schools,
        float Unemployment, float ResidentialDemand, float JobDemand)
    {
        /// <summary>Share of the residents (percent) whose home has no university: their education stops at 80.</summary>
        public float NoUniversityShare { get; init; }

        /// <summary>B8: false while the game warms up. Its unemployment is then 0 and not a value, so no plan uses it.</summary>
        public bool UnemploymentKnown { get; init; } = true;

        /// <summary>1.3.2 F1: the city has a built elementary school (true when unknown: no card then).</summary>
        public bool HasElementary { get; init; } = true;

        /// <summary>1.3.2 F1: the city has a built high school (true when unknown: no card then).</summary>
        public bool HasHighSchool { get; init; } = true;

        public static CityEconomy Empty { get; } = new(null, null, null, Array.Empty<SchoolStats>(), 0f, 0f, 0f);
    }
}
