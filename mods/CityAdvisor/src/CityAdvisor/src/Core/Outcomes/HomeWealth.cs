using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.Outcomes
{
    /// <summary>The income class of a home. Same order as the game's LC, MC, UC.</summary>
    public enum HomeClass { Low, Middle, High }

    /// <summary>The five rows of the wealth of a home, in the order of the game formula (M §2.2).</summary>
    public enum WealthRow { Jobs, Health, Housing, Taxes, Commute }

    /// <summary>The values of one home, copied from the game in one moment (no game types). Read by Game/HomeWealthReader.</summary>
    public sealed record HomeWealthInput
    {
        public int LotIndex { get; init; }
        public HomeClass Class { get; init; }
        public int Residents { get; init; }

        /// <summary>LotData.Occupants(): what the game compares with the demand.</summary>
        public int Occupants { get; init; }

        /// <summary>realtime.productivity (P).</summary>
        public float Productivity { get; init; }

        /// <summary>realtime.tax (T). Not clamped: it can be below 0.</summary>
        public float TaxScore { get; init; }

        /// <summary>realtime.propertyRent (PR).</summary>
        public float PropertyRent { get; init; }

        /// <summary>realtime.homeValue (HV).</summary>
        public float HomeValue { get; init; }

        /// <summary>realtime.healthcareCost (H), as the game computed it with the wealth.</summary>
        public float HealthcareCost { get; init; }

        /// <summary>data.health (S), 0 to 100.</summary>
        public int Health { get; init; }

        /// <summary>realtime.commuteSeconds (CS).</summary>
        public float CommuteSeconds { get; init; }

        /// <summary>realtime.wealth: the game's own result.</summary>
        public float GameWealth { get; init; }

        // ---- Detail for the causes (P1) ----
        public float LandValue { get; init; }
        public float LandAffordable { get; init; }
        public float BuildingAffordable { get; init; }
        public float BuildingScore { get; init; }
        public float Livability { get; init; }
        public int Floors { get; init; }
        public bool Garage { get; init; }

        /// <summary>Working members of all households (the divisor of P). 0: nobody can work.</summary>
        public int Workers { get; init; }

        /// <summary>Working members with a job.</summary>
        public int Employed { get; init; }

        /// <summary>The class below is allowed on the lot (booleans[3] for a middle home, [4] for a high home). False for a low home.</summary>
        public bool LowerClassAllowed { get; init; }

        // ---- Map and abandon (P3, view spec V0) ----
        public float X { get; init; }
        public float Y { get; init; }
        public float Z { get; init; }

        /// <summary>lu.floodChecks: passes with water on the lot. The game abandons at 5 (M §6.1).</summary>
        public int FloodChecks { get; init; }

        /// <summary>lu.roadlessPasses, only when lu.lostRoadAccess is true; else 0.</summary>
        public int RoadlessPasses { get; init; }

        /// <summary>lu.noRoutePasses: passes where most households found no route to work.</summary>
        public int NoRoutePasses { get; init; }

        /// <summary>lu.lowLandValuePasses: passes with LandValueIsTooLow.</summary>
        public int LowLandValuePasses { get; init; }

        /// <summary>True when the lot is in Economy.toAbandon of the last pass.</summary>
        public bool InAbandonList { get; init; }
    }

    /// <summary>One row: its points (with sign), the most it can give, and the points it can still win.</summary>
    public readonly struct WealthPart
    {
        public WealthPart(WealthRow row, float points, float best)
        {
            Row = row;
            Points = points;
            Best = best;
            Margin = Math.Max(0f, best - points);
        }

        public WealthRow Row { get; }
        public float Points { get; }
        public float Best { get; }
        public float Margin { get; }
    }

    /// <summary>What lowers the jobs row.</summary>
    public enum JobsCause { None, NoWorkers, Unemployed, LowJobProductivity }

    /// <summary>What lowers the housing row.</summary>
    public enum HousingCause { None, Land, BuildingFloors, BuildingGarage, BuildingShape, BuildingLivability }

    /// <summary>The causes of the rows, in wealth points lost (0 or more).</summary>
    public sealed record WealthCauses
    {
        public JobsCause Jobs { get; init; }

        /// <summary>Share of the workers with a job, 0 to 1. 0 without workers.</summary>
        public float EmployedShare { get; init; }

        /// <summary>Mean productivity of the jobs of the employed residents (P / EmployedShare). 0 without jobs.</summary>
        public float JobProductivity { get; init; }

        /// <summary>Points lost because workers have no job: 42 × (1 − EmployedShare).</summary>
        public float UnemployedPoints { get; init; }

        /// <summary>Points lost because the jobs are weak: 0.42 × (100 − JobProductivity) × EmployedShare.</summary>
        public float WeakJobsPoints { get; init; }

        public HousingCause Housing { get; init; }
        public float LandPoints { get; init; }
        public float FloorsPoints { get; init; }
        public float GaragePoints { get; init; }
        public float ShapePoints { get; init; }
        public float LivabilityPoints { get; init; }

        /// <summary>True when the building affordability is 0 (the game clamps it): the shape part is then a guess.</summary>
        public bool ShapeIsGuess { get; init; }
    }

    /// <summary>
    /// The game's wealth of a home in five rows (LotUtils.GetResidentialIncomeData, checked 2026-12-19 and again in game 2.1).
    /// Jobs 0.42 P; Health −min(0.7 H, 0.42 P); Housing 0.3 PR + 0.1 (HV − 50); Taxes 0.7 P (T − 60) / 100;
    /// Commute −clamp01((CS − 400) / 1600) × 30. Wealth = max(0, sum). Pure.
    /// </summary>
    public static class HomeWealth
    {
        /// <summary>The highest value of the housing row per class, with building score 100 and the best land value (S2).</summary>
        public const float HousingBestLow = 24.17f;
        public const float HousingBestMiddle = 26.5f;
        public const float HousingBestHigh = 39.5f;

        public static float JobsPoints(float p) => 0.42f * p;

        public static float HealthPoints(float p, float healthcareCost) => -Math.Min(0.7f * healthcareCost, 0.42f * p);

        public static float HousingPoints(float propertyRent, float homeValue) => (propertyRent * 0.3f) + ((homeValue - 50f) * 0.1f);

        public static float TaxPoints(float p, float taxScore) => 0.7f * p * (taxScore - 60f) / 100f;

        public static float CommutePoints(float commuteSeconds) => -Clamp01((commuteSeconds - 400f) / 1600f) * 30f;

        /// <summary>The five rows, in the order of WealthRow.</summary>
        public static IReadOnlyList<WealthPart> Parts(HomeWealthInput h)
        {
            float p = h.Productivity;
            return new[]
            {
                new WealthPart(WealthRow.Jobs, JobsPoints(p), 42f),
                new WealthPart(WealthRow.Health, HealthPoints(p, h.HealthcareCost), 0f),
                new WealthPart(WealthRow.Housing, HousingPoints(h.PropertyRent, h.HomeValue), HousingBest(h.Class)),
                new WealthPart(WealthRow.Taxes, TaxPoints(p, h.TaxScore), TaxPoints(p, 100f)),
                new WealthPart(WealthRow.Commute, CommutePoints(h.CommuteSeconds), 0f),
            };
        }

        /// <summary>The wealth the mod computes: max(0, sum of the rows). Must equal realtime.wealth (P9).</summary>
        public static float Wealth(HomeWealthInput h)
        {
            float sum = 0f;
            foreach (WealthPart part in Parts(h))
            {
                sum += part.Points;
            }
            return Math.Max(0f, sum);
        }

        /// <summary>The row with the most points to win. Ties: the first in WealthRow order. Null when no row can win 0.5 points or more.</summary>
        public static WealthRow? MainBrake(HomeWealthInput h)
        {
            WealthPart? best = null;
            foreach (WealthPart part in Parts(h))
            {
                // A tie (within 0.001) keeps the first row: float sums of equal values can differ in the last bit.
                if (part.Margin >= 0.5f && (best == null || part.Margin > best.Value.Margin + 0.001f))
                {
                    best = part;
                }
            }
            return best?.Row;
        }

        public static float HousingBest(HomeClass c) => c switch
        {
            HomeClass.Low => HousingBestLow,
            HomeClass.Middle => HousingBestMiddle,
            _ => HousingBestHigh,
        };

        /// <summary>
        /// The game's class shares of a wealth (Economy.GetWealthClassShares). The informal share counts from 5 000 residents.
        /// 2.7.1: game 2.1 gives the full high share from wealth 90 (70 + 20); before it was 100 (70 + 30).
        /// </summary>
        public static (float Informal, float Low, float Middle, float High) Shares(float wealth, int population)
        {
            float high = Clamp01((wealth - 70f) / 20f);
            float middle = Clamp01((wealth - 40f) / 30f) - high;
            float informal = population < 5000 ? 0f : Clamp01((10f - wealth) / 10f);
            return (informal, 1f - informal - middle - high, middle, high);
        }

        /// <summary>
        /// The game's healthcare cost from its parts (the shares come from the wealth before health). Only for tests and for the
        /// P9 check of the field; the rows use HomeWealthInput.HealthcareCost.
        /// </summary>
        public static float HealthcareCostOf(float p, float taxScore, float propertyRent, float homeValue, int health, int population)
        {
            float before = ((p * 0.6f) + (p * (taxScore - 60f) / 100f)) * 0.7f + HousingPoints(propertyRent, homeValue);
            var s = Shares(before, population);
            return (1f - (health / 100f)) * (((s.Informal + s.Low) * 20f) + (s.Middle * 10f));
        }

        /// <summary>Wealth from which the home can move up, in whole points (potential ≥ 1). Null for a high home.</summary>
        public static int? UpAt(HomeClass c) => c switch { HomeClass.Low => 41, HomeClass.Middle => 71, _ => (int?)null };

        /// <summary>Wealth below which the residents "can no longer afford" the class (strictly below). Null for a low home.</summary>
        public static float? DownBelow(HomeClass c) => c switch { HomeClass.Middle => 40f, HomeClass.High => 70f, _ => (float?)null };

        /// <summary>
        /// Design 2.3 self-test: the class ranges of the game (Economy.GetEstateWealthRange) against UpAt and DownBelow. A home moves
        /// up from the whole point after the maximum of its class, and it is below its class under the minimum. Null on a NaN.
        /// </summary>
        public static bool? RangesMatch(float lowMax, float middleMin, float middleMax, float highMin)
        {
            if (float.IsNaN(lowMax + middleMin + middleMax + highMin))
            {
                return null;
            }

            return (int)lowMax + 1 == UpAt(HomeClass.Low) && (int)middleMax + 1 == UpAt(HomeClass.Middle)
                && middleMin == DownBelow(HomeClass.Middle) && highMin == DownBelow(HomeClass.High);
        }

        /// <summary>True when the game's potential is 1 or more: (int)wealth − (int)max ≥ 1 (Economy.GetLotWealthPotential).</summary>
        public static bool ReadyToMoveUp(HomeClass c, float wealth) => UpAt(c) is int up && (int)wealth >= up;

        /// <summary>Points missing to move up (0 when ready). Null for a high home.</summary>
        public static float? PointsToMoveUp(HomeClass c, float wealth) => UpAt(c) is int up ? Math.Max(0f, up - wealth) : (float?)null;

        /// <summary>Points above the floor of the class (negative: below it). Null for a low home.</summary>
        public static float? PointsAboveFloor(HomeClass c, float wealth) => DownBelow(c) is float floor ? wealth - floor : (float?)null;

        /// <summary>Share (0 to 1) of the residents the wealth justifies in the home's own class (P2 link). Uses Shares.</summary>
        public static float OwnClassShare(HomeClass c, float wealth, int population)
        {
            var s = Shares(wealth, population);
            return c switch { HomeClass.Low => s.Low, HomeClass.Middle => s.Middle, _ => s.High };
        }

        // A cause counts from this many points; a tie (within 0.001) keeps the first cause.
        private const float CauseMin = 0.5f;
        private const float CauseTie = 0.001f;

        /// <summary>
        /// Why the jobs row and the housing row are not at their best, in wealth points (S3). The shape of the building is not kept by
        /// the game: it is what is left of buildingAffordable after the floors and the garage (LotUnit.UpdateLotStats).
        /// The homeValue term is not a cause.
        /// </summary>
        public static WealthCauses Causes(HomeWealthInput h)
        {
            // Jobs
            float employedShare = h.Workers > 0 ? h.Employed / (float)h.Workers : 0f;
            float jobProductivity = employedShare > 0f ? h.Productivity / employedShare : 0f;
            float unemployed = 42f * (1f - employedShare);
            float weakJobs = 0.42f * (100f - jobProductivity) * employedShare;
            JobsCause jobs = JobsCause.None;
            if (h.Workers <= 0)
            {
                jobs = JobsCause.NoWorkers;
            }
            else if (Math.Max(unemployed, weakJobs) >= CauseMin)
            {
                jobs = weakJobs > unemployed + CauseTie ? JobsCause.LowJobProductivity : JobsCause.Unemployed;
            }

            // Housing: the weights of the building and the land in propertyRent, and of the two building scores in the building.
            float building, land, affordable, livable, garage;
            switch (h.Class)
            {
                case HomeClass.Low: building = 0.4f; land = 0.5f; affordable = 1f; livable = 0f; garage = 45f; break;
                case HomeClass.Middle: building = 0.325f; land = 0.425f; affordable = 0.5f; livable = 0.5f; garage = 30f; break;
                default: building = 0.4f; land = 0f; affordable = 0f; livable = 1f; garage = 15f; break;
            }
            float floorsPart = 0.4f * Clamp(100f - (h.Floors * 2.5f), 0f, 100f);
            float garageLoss = h.Garage ? garage : 0f;
            float shapePart = Clamp(h.BuildingAffordable + garageLoss - floorsPart, 0f, 60f);
            float perAffordable = 0.3f * building * affordable;
            float landPoints = 0.3f * land * (100f - h.LandAffordable);
            float floorsPoints = perAffordable * (40f - floorsPart);
            float garagePoints = perAffordable * garageLoss;
            float shapePoints = perAffordable * (60f - shapePart);
            float livabilityPoints = 0.3f * building * livable * (100f - Clamp(h.Livability, 0f, 100f));

            HousingCause housing = HousingCause.None;
            float most = 0f;
            void Consider(HousingCause cause, float points)
            {
                if (points >= CauseMin && (housing == HousingCause.None || points > most + CauseTie))
                {
                    housing = cause;
                    most = points;
                }
            }
            Consider(HousingCause.Land, landPoints);
            Consider(HousingCause.BuildingFloors, floorsPoints);
            Consider(HousingCause.BuildingGarage, garagePoints);
            Consider(HousingCause.BuildingShape, shapePoints);
            Consider(HousingCause.BuildingLivability, livabilityPoints);

            return new WealthCauses
            {
                Jobs = jobs,
                EmployedShare = employedShare,
                JobProductivity = jobProductivity,
                UnemployedPoints = unemployed,
                WeakJobsPoints = weakJobs,
                Housing = housing,
                LandPoints = landPoints,
                FloorsPoints = floorsPoints,
                GaragePoints = garagePoints,
                ShapePoints = shapePoints,
                LivabilityPoints = livabilityPoints,
                ShapeIsGuess = h.BuildingAffordable <= 0f,
            };
        }

        private static float Clamp(float x, float min, float max) => x < min ? min : x > max ? max : x;

        internal static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    }
}
