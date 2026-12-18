using System;

namespace CityAdvisor.src.Core.City
{
    /// <summary>The advice about spare cash (1.3.0, C1): pay back debt, invest in the sovereign fund, or move the fund to the debt.</summary>
    public enum IdleCase { Debt, Fund, FundDebt }

    /// <summary>
    /// The spare cash advice: the case, the amount of money it moves, the button presses (each press moves <see cref="PerPress"/>),
    /// the cash left, the monthly gain of the move (the debt case: more balance; the fund-to-debt case: the saving), the monthly loss
    /// of the cash to inflation, and the debt rate of the year in percent (the fund-to-debt card).
    /// Withdrawn: the fund-to-debt case, the money taken out of the fund in whole presses of its button.
    /// </summary>
    public sealed record IdleCashAdvice(IdleCase Case, double Amount, int Presses, double PerPress, double KeptCash, double MonthlyGain,
        double InflationLoss, double DebtRatePerYear, double Withdrawn = 0.0);
}
