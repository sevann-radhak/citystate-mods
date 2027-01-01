using CityAdvisor.src.Core.Domain;
using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>One alert icon of the game: its kind, the built lot it sits on (-1 when none was found within 30 m) and its position.</summary>
    public sealed record AlertSpot(GameAlert Alert, int LotIndex, float X, float Y, float Z)
    {
        /// <summary>The kind of the lot (home, shop, office...). Building when no lot was found.</summary>
        public PlaceKind Kind { get; init; }
    }

    /// <summary>Jobs of one business sector: 0 to 5 = basic retail, offices, industry, advanced retail, offices, industry.</summary>
    public sealed record SectorJobs(int Sector, float Demand, float TaxRate, int Jobs, float? GameInvestment = null, float? RateWithLand = null);   // 2.7.0 G5

    /// <summary>The labour market, read from the game: the unemployed, the free jobs in businesses and what the sectors ask for.</summary>
    public sealed record JobsSnapshot
    {
        public int Workforce { get; init; }

        public int Jobless { get; init; }

        /// <summary>Jobless share of the workforce, in percent.</summary>
        public float Rate { get; init; }

        /// <summary>The unemployment the game shows and uses for the growth (Economy.unemployment), in percent. Softened below 8 000 residents.</summary>
        public float ShownRate { get; init; }

        /// <summary>B8: false while the game warms up (ShownRate is then 0 and not a value).</summary>
        public bool ShownRateKnown { get; init; } = true;

        /// <summary>Sum of the free jobs (jobs less workers) of the built commercial, industrial and office lots.</summary>
        public int FreeBusinessJobs { get; init; }

        public IReadOnlyList<SectorJobs> Sectors { get; init; } = Array.Empty<SectorJobs>();

        /// <summary>Demand of the three home classes together.</summary>
        public int ResidentialDemand { get; init; }

        /// <summary>People of the three income classes: the weights of the business job target.</summary>
        public int LC { get; init; }

        public int MC { get; init; }

        public int UC { get; init; }
    }

    /// <summary>The numbers behind the alert of a lot: land value, parking, jobs.</summary>
    public sealed record AlertLot
    {
        public int LotIndex { get; init; }

        public float LandValue { get; init; }

        /// <summary>The land value its height needs (Economy.LandValueNeeded).</summary>
        public float Needed { get; init; }

        public float Security { get; init; }

        public float Air { get; init; }

        public float Road { get; init; }

        public float Parking { get; init; }

        /// <summary>Share of its people that go by car, percent.</summary>
        public float CarShare { get; init; }

        public int Jobs { get; init; }

        public int Workers { get; init; }

        /// <summary>1.4.0 R9: months since the building was built (World.totalMonths - builtMonth). Null when not read.</summary>
        public int? AgeMonths { get; init; }

        /// <summary>
        /// 2.7.0 H: the game lets a parking be drawn on this lot: not a house of 1 floor (residential, under 2 floors) and no underground
        /// garage. False when it could not be read.
        /// </summary>
        public bool CanDraw { get; init; }
    }
}
