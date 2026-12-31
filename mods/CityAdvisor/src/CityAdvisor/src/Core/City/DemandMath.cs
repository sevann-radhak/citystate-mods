using System;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Domain;

namespace CityAdvisor.src.Core.City
{
    /// <summary>The state of the demand of one class. The first state that applies, in this order (DESIGN 1.3.0, C4).</summary>
    public enum DemandState
    {
        /// <summary>Demand of -62 or less (2 people or more at risk): the game can abandon buildings of the class.</summary>
        Risk,

        /// <summary>Demand -1 or less (and not at risk): too many. Do not zone more.</summary>
        Surplus,

        /// <summary>Demand above -1 and below 1: in balance.</summary>
        Balance,

        /// <summary>Demand at its maximum or above it.</summary>
        Max,

        /// <summary>Demand 1 or more: people or jobs are missing.</summary>
        Need,
    }

    /// <summary>
    /// Rules of the demand in plain words (1.3.0, C4). Pure: no game types, no texts. The business destination uses the
    /// game's weights (<see cref="AlertMath.Weights"/>, Economy.ComputeAndAddBusinessDemand).
    /// </summary>
    public static class DemandMath
    {
        /// <summary>Demand below this: the game abandons buildings of the class (its rule: below -(occupants + 60)).</summary>
        public const float RiskLimit = -60f;

        /// <summary>G-10: the risk is shown from 2 people up; "fewer than 1 resident" means only empty buildings.</summary>
        public const int MinRiskPeople = 2;

        /// <summary>The game abandons buildings of the class with fewer people than this (its rule: demand below -(occupants + 60)).</summary>
        public static int RiskPeople(DemandLine line) => Rounding.Whole(-line.Demand + RiskLimit);

        /// <summary>A direction counts only when the forecast differs from the demand by more than this.</summary>
        public const float DirectionMargin = 1f;

        /// <summary>A business destination is shown when it differs from the demand by at least this.</summary>
        public const float TowardGap = 5f;

        /// <summary>The state of a class: risk, surplus, balance, max or need.</summary>
        public static DemandState StateOf(DemandLine line)
        {
            if (RiskPeople(line) >= MinRiskPeople)
            {
                return DemandState.Risk;
            }

            if (line.Demand <= -1f)
            {
                return DemandState.Surplus;
            }

            if (line.Demand < 1f)
            {
                return DemandState.Balance;
            }

            return line.Demand >= line.Max ? DemandState.Max : DemandState.Need;
        }

        /// <summary>Direction of a class: 1 rising, -1 falling, 0 steady (the forecast within the margin of the demand).</summary>
        public static int Direction(DemandLine line)
        {
            float change = line.Forecast - line.Demand;
            return change > DirectionMargin ? 1 : change < -DirectionMargin ? -1 : 0;
        }

        /// <summary>The sector row of <see cref="AlertMath.Weights"/>: BR, BO, BI, AR, AO, AI. -1 for a home class.</summary>
        /// <summary>2.6.0 C: the business class of a sector (0 to 5), the inverse of <see cref="SectorOf"/>. Null for any other number.</summary>
        public static TaxClass? ClassOfSector(int sector)
        {
            switch (sector)
            {
                case 0: return TaxClass.BasicRetail;
                case 1: return TaxClass.BasicOffice;
                case 2: return TaxClass.BasicIndustry;
                case 3: return TaxClass.AdvancedRetail;
                case 4: return TaxClass.AdvancedOffice;
                case 5: return TaxClass.AdvancedIndustry;
                default: return null;
            }
        }

        public static int SectorOf(TaxClass taxClass)
        {
            switch (taxClass)
            {
                case TaxClass.BasicRetail: return 0;
                case TaxClass.BasicOffice: return 1;
                case TaxClass.BasicIndustry: return 2;
                case TaxClass.AdvancedRetail: return 3;
                case TaxClass.AdvancedOffice: return 4;
                case TaxClass.AdvancedIndustry: return 5;
                default: return -1;
            }
        }

        /// <summary>
        /// Where a business class wants its jobs: (a LC + b MC + c UC) × 0.5 × investment, minus its own people, clamped to its
        /// minimum and maximum. The investment is the game's own value (design 2.3); not read: clamp01(1 − (tax − 2) / 160). Null for a home class or without the three income classes.
        /// </summary>
        public static float? Destination(DemandSnapshot snapshot, DemandLine business)
        {
            int sector = SectorOf(business.Class);
            DemandLine low = snapshot?.Of(TaxClass.LowIncome);
            DemandLine middle = snapshot?.Of(TaxClass.MiddleIncome);
            DemandLine high = snapshot?.Of(TaxClass.HighIncome);
            if (sector < 0 || low == null || middle == null || high == null)
            {
                return null;
            }

            float[] w = AlertMath.Weights[sector];
            float investment = business.GameInvestment is float game && !float.IsNaN(game)
                ? game
                : Math.Max(0f, Math.Min(1f, 1f - ((business.TaxRate - 2f) / 160f)));
            float target = ((w[0] * low.Occupants) + (w[1] * middle.Occupants) + (w[2] * high.Occupants)) * 0.5f * investment - business.Occupants;
            return Math.Max(business.Min, Math.Min(business.Max, target));
        }

        /// <summary>The destination to show ("Going toward"): null for homes, and when it is within <see cref="TowardGap"/> of the demand.</summary>
        public static float? Toward(DemandSnapshot snapshot, DemandLine line)
        {
            float? target = Destination(snapshot, line);
            return target.HasValue && Math.Abs(target.Value - line.Demand) >= TowardGap ? target : null;
        }
    }
}
