using System;
using System.Collections.Generic;

namespace CityAdvisor.src.Core.City
{
    /// <summary>The groups of the budget screen that the City tab lists (BudgetUI.UpdateBudgetUI).</summary>
    public enum SpendGroup { Education, Health, Security, Energy, Water, Waste, Transport, Parks }

    /// <summary>The tax classes of the game (EstateType LC, MC, UC, BR, AR, BO, AO, BI, AI).</summary>
    public enum TaxClass
    {
        LowIncome, MiddleIncome, HighIncome, BasicRetail, AdvancedRetail, BasicOffice, AdvancedOffice, BasicIndustry, AdvancedIndustry,
    }

    /// <summary>Monthly cost of one service group.</summary>
    public sealed record SpendLine(SpendGroup Group, double Amount);

    /// <summary>Rate (percent) and monthly income of one tax class.</summary>
    public sealed record TaxLine(TaxClass Class, float Rate, float Income, float? GameInvestment = null, float? RateWithLand = null);   // 2.7.0 G5: the game's rate with the land points

    /// <summary>1.9.0 B: the land tax of the game's Budget: its rate and its income. Null when the build has no such fields.
    /// 2.7.0 G1: Tiles: the lot tiles that pay the land tax (the game's rule), or null when they are not read.</summary>
    public sealed record LandTaxLine(float Rate, double Income, int? Tiles = null);

    /// <summary>The finances of the city, read from the game's Budget once per scan. No game types.</summary>
    public sealed record FinanceSnapshot
    {
        /// <summary>Budget.balance</summary>
        public double Balance { get; init; }

        /// <summary>Budget.monthlyCashFlow</summary>
        public double MonthlyCashFlow { get; init; }

        /// <summary>
        /// 1.3.0: true from a load until the first new month. The game computes the balance at the load before the costs of the
        /// month are known (each load of the same save gave another number); it confirms it at the first month. No months of cash then.
        /// </summary>
        public bool Provisional { get; init; }

        /// <summary>totalTaxRevenue</summary>
        public double TaxRevenue { get; init; }

        /// <summary>totalExpenses</summary>
        public double ServiceCosts { get; init; }

        public double DebtTotal { get; init; }

        /// <summary>Debt to GDP of the game (variable 37) now minus 12 months ago. Only its sign is used. Null without history.</summary>
        public float? DebtTrend12 { get; init; }

        /// <summary>GetDebtLimit()</summary>
        public double DebtLimit { get; init; }

        public double DebtPayment { get; init; }

        public double DebtInterest { get; init; }

        public int DebtRepaymentRate { get; init; }

        /// <summary>Budget.repayAmount: the step of the repay button, 50 000 in the base game (the invest button has its own step, equal by default).</summary>
        public double ManualStep { get; init; } = 50000.0;

        /// <summary>Budget.investAmount: the step of the invest button, 50 000 in the base game.</summary>
        public double InvestStep { get; init; } = 50000.0;

        /// <summary>Budget.withdrawAmount: the step of the button that takes money out of the fund, 50 000 in the base game.</summary>
        public double WithdrawStep { get; init; } = 50000.0;

        /// <summary>The most the sovereign fund can hold: 10 000 000 in the base game (Budget.invest, investAmount limit).</summary>
        public double ReserveMax { get; init; } = 10000000.0;

        /// <summary>modeledCityGDP</summary>
        public double ModeledGdp { get; init; }

        public double? DebtToGdp => ModeledGdp > 0 ? DebtTotal / ModeledGdp * 100.0 : (double?)null;

        /// <summary>
        /// 1.3.0: the debt limit is from the same moment as the GDP. The game: limit = max(100 000, 0.67 x modeledCityGDP).
        /// After a load the GDP is 0 for some seconds and the limit is the floor: a debt % from it is false.
        /// </summary>
        public bool DebtReady => ModeledGdp > 0 && DebtLimit > 0 && DebtLimit >= 0.99 * 0.67 * ModeledGdp;

        public bool AutoLoan { get; init; }

        /// <summary>AutoLoanRoom()</summary>
        public double AutoLoanRoom { get; init; }

        /// <summary>Budget.AutoLoanAmount()</summary>
        public double AutoLoanStep { get; init; }

        /// <summary>reservesTotal</summary>
        public double Reserves { get; init; }

        public float InflationRate { get; init; }

        public double InflationLoss { get; init; }

        public bool IsBankrupt { get; init; }

        public IReadOnlyList<SpendLine> Spending { get; init; } = Array.Empty<SpendLine>();

        public IReadOnlyList<TaxLine> Taxes { get; init; } = Array.Empty<TaxLine>();

        /// <summary>
        /// 2.7.0 C4: the money a month that other mods bring to the city's cash (City Challenges' medal and path money). Not in
        /// MonthlyCashFlow: the game does not count it. 0 when there is none. Only the money that is positive.
        /// </summary>
        public double OtherModsIncome { get; init; }

        /// <summary>1.9.0 B: Budget.landTax and Budget.landTaxIncome. Null when the game does not have them (no row then).</summary>
        public LandTaxLine LandTax { get; init; }
    }
}
