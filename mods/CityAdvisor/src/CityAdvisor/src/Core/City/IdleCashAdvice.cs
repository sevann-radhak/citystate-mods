using System;

namespace CityAdvisor.src.Core.City
{
    /// <summary>The advice about spare cash (1.3.0, C1): pay back debt, invest in the sovereign fund, or move the fund to the debt.</summary>
    public enum IdleCase { Debt, Fund, FundDebt, Tax }

    /// <summary>
    /// The spare cash advice: the case, the amount of money it moves, the button presses (each press moves <see cref="PerPress"/>),
    /// the cash left, the monthly gain of the move (the debt case: more balance; the fund-to-debt case: the saving), the monthly loss
    /// of the cash to inflation, and the debt rate of the year in percent (the fund-to-debt card).
    /// Withdrawn: the fund-to-debt case, the money taken out of the fund in whole presses of its button.
    /// TaxPoints (1.4.0, C1): with the residential tax goal of the star open, the points of residential tax the move allows
    /// (the debt case: the monthly gain; the tax case: the monthly balance), the income of one point and the goal's rate.
    /// </summary>
    public sealed record IdleCashAdvice(IdleCase Case, double Amount, int Presses, double PerPress, double KeptCash, double MonthlyGain,
        double InflationLoss, double DebtRatePerYear, double Withdrawn = 0.0, int TaxPoints = 0, double TaxPerPoint = 0.0,
        float TaxTarget = 0f, float TaxRate = 0f);
}
