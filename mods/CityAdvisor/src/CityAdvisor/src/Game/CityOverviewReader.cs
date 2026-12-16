using CityAdvisor.src.Core.City;
using System.Collections.Generic;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// Reads the City tab data: finances (Budget, Estate), the goals of the next star and the pulse (StatsUI).
    /// Main thread only, from the scan. Each part has its own try/catch and is null on error. It calls only methods that
    /// do not change the game: never CalculateMonthlyCashFlow, CheckMilestones, TriggerAutoLoan or FindLotAlert.
    /// </summary>
    public static class CityOverviewReader
    {
        private const int HistoryMonthsForChange3 = 4;
        private const int HistoryMonthsForChange12 = 13;

        public static CityOverview Read()
        {
            return new CityOverview
            {
                Finance = ReadFinance(),
                Milestones = ReadMilestones(),
                Pulse = ReadPulse(),
            };
        }

        private static FinanceSnapshot ReadFinance()
        {
            try
            {
                Budget budget = Budget._;
                if (budget == null || World._ == null || World._.estateManager == null)
                {
                    return null;
                }

                EstateManager estates = World._.estateManager;
                return new FinanceSnapshot
                {
                    Balance = budget.balance,
                    MonthlyCashFlow = budget.monthlyCashFlow,
                    TaxRevenue = budget.totalTaxRevenue,
                    ServiceCosts = budget.totalExpenses,
                    DebtTotal = budget.debtTotal,
                    DebtTrend12 = Change12(37),
                    DebtLimit = budget.GetDebtLimit(),
                    DebtPayment = budget.debtPayment,
                    DebtInterest = budget.debtInterest,
                    DebtRepaymentRate = budget.debtRepaymentRate,
                    ModeledGdp = budget.modeledCityGDP,
                    AutoLoan = budget.autoLoan,
                    AutoLoanRoom = budget.AutoLoanRoom(),
                    AutoLoanStep = Budget.AutoLoanAmount(),
                    Reserves = budget.reservesTotal,
                    InflationRate = budget.inflationRate,
                    InflationLoss = budget.inflationLoss,
                    IsBankrupt = budget.IsBankrupt(),
                    Spending = ReadSpending(budget, estates),
                    Taxes = ReadTaxes(estates),
                };
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>The costs by group, as the game's budget screen adds them (BudgetUI.UpdateBudgetUI).</summary>
        private static List<SpendLine> ReadSpending(Budget budget, EstateManager estates)
        {
            double Of(EstateType type) => estates.Get(type).expenses;
            return new List<SpendLine>
            {
                new SpendLine(SpendGroup.Education, Of(EstateType.EDU)),
                new SpendLine(SpendGroup.Health, Of(EstateType.HOS)),
                new SpendLine(SpendGroup.Security, Of(EstateType.POL) + Of(EstateType.FIR)),
                new SpendLine(SpendGroup.Energy, Of(EstateType.POW)),
                new SpendLine(SpendGroup.Water, Of(EstateType.WAT)),
                new SpendLine(SpendGroup.Waste, Of(EstateType.WAS)),
                new SpendLine(SpendGroup.Transport, Of(EstateType.TRA) + budget.GetTransportationUpkeep()),
                new SpendLine(SpendGroup.Parks, Of(EstateType.LEI) + budget.parksUpkeep),
            };
        }

        private static List<TaxLine> ReadTaxes(EstateManager estates)
        {
            (TaxClass Class, EstateType Type)[] classes =
            {
                (TaxClass.LowIncome, EstateType.LC),
                (TaxClass.MiddleIncome, EstateType.MC),
                (TaxClass.HighIncome, EstateType.UC),
                (TaxClass.BasicRetail, EstateType.BR),
                (TaxClass.AdvancedRetail, EstateType.AR),
                (TaxClass.BasicOffice, EstateType.BO),
                (TaxClass.AdvancedOffice, EstateType.AO),
                (TaxClass.BasicIndustry, EstateType.BI),
                (TaxClass.AdvancedIndustry, EstateType.AI),
            };
            List<TaxLine> result = new();
            foreach ((TaxClass taxClass, EstateType type) in classes)
            {
                Estate estate = estates.Get(type);
                result.Add(new TaxLine(taxClass, estate.taxRate, estate.taxIncome));
            }
            return result;
        }

        private static MilestoneSnapshot ReadMilestones()
        {
            try
            {
                StatsUI stats = StatsUI._;
                if (stats == null)
                {
                    return null;
                }

                int stars = stats.milestoneStars;
                bool cheated = stats.cheated;
                List<MilestoneGoalView> goals = new();
                if (stars >= 0 && stars < 5 && !cheated && StatsUI.Milestones != null && stars < StatsUI.Milestones.Length
                    && StatsUI.Milestones[stars] != null)
                {
                    foreach (StatsUI.MilestoneGoal goal in StatsUI.Milestones[stars])
                    {
                        if (goal != null)
                        {
                            goals.Add(ReadGoal(stats, goal));
                        }
                    }
                }
                return new MilestoneSnapshot { Stars = stars, Cheated = cheated, Goals = goals };
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>One goal. value() and Met() can throw (the rank goal reads GameRank._, which can be null).</summary>
        private static MilestoneGoalView ReadGoal(StatsUI stats, StatsUI.MilestoneGoal goal)
        {
            float? value = null;
            bool met = false;
            try
            {
                value = goal.value();
                met = goal.Met();
            }
            catch (System.Exception)
            {
                value = null;
                met = false;
            }

            float? change = null;
            try
            {
                change = ChangeOver(stats, MilestoneRules.HistoryVariables(goal.label), HistoryMonthsForChange3);
            }
            catch (System.Exception)
            {
                change = null;
            }

            return new MilestoneGoalView
            {
                LabelKey = goal.label,
                AdviceKey = goal.advice,
                Value = value,
                Target = goal.target,
                AtMost = goal.atMost,
                Unit = goal.unit ?? string.Empty,
                Met = met,
                Change3 = change,
            };
        }

        /// <summary>Value now minus value 3 months ago from the history: the minimum of the variables. Null without enough months.</summary>
        private static float? ChangeOver(StatsUI stats, int[] variables, int months)
        {
            if (variables.Length == 0)
            {
                return null;
            }

            CityStatsHistory history = stats.history;
            int n = history.totalRecordedMonths;
            if (n < months)
            {
                return null;
            }

            float Min(int month)
            {
                float best = float.MaxValue;
                foreach (int variable in variables)
                {
                    float v = history.GetValue(variable, month);
                    if (v < best)
                    {
                        best = v;
                    }
                }
                return best;
            }
            return Min(n - 1) - Min(n - months);
        }

        /// <summary>One variable now minus 12 months ago, from the history. Null without 13 months or on any error.</summary>
        private static float? Change12(int variable)
        {
            try
            {
                StatsUI stats = StatsUI._;
                if (stats == null)
                {
                    return null;
                }

                CityStatsHistory history = stats.history;
                int n = history.totalRecordedMonths;
                return n >= HistoryMonthsForChange12 ? history.GetValue(variable, n - 1) - history.GetValue(variable, n - 13) : (float?)null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static PulseSnapshot ReadPulse()
        {
            try
            {
                StatsUI stats = StatsUI._;
                float[] snapshot = stats?.currentSnapshot;
                if (snapshot == null || snapshot.Length < 69)
                {
                    return null;
                }

                CityStatsHistory history = stats.history;
                int n = history.totalRecordedMonths;
                List<PulseIndicator> indicators = new();
                foreach (PulseCatalog.Indicator indicator in PulseCatalog.Indicators)
                {
                    float? change = null;
                    try
                    {
                        if (n >= HistoryMonthsForChange12)
                        {
                            change = history.GetValue(indicator.Variable, n - 1) - history.GetValue(indicator.Variable, n - 13);
                        }
                    }
                    catch (System.Exception)
                    {
                        change = null;
                    }

                    (PulseCatalog.Part Part, float Value)? weakest = PulseCatalog.Weakest(indicator.Parts, snapshot);
                    indicators.Add(new PulseIndicator
                    {
                        Variable = indicator.Variable,
                        NameKey = indicator.NameKey,
                        Value = snapshot[indicator.Variable],
                        Change12 = change,
                        WeakestKey = weakest?.Part.Key,
                        WeakestValue = weakest?.Value ?? 0f,
                        Parts = PulseCatalog.PartsOf(indicator.Parts, snapshot),
                    });
                }
                return new PulseSnapshot
                {
                    Productivity = snapshot[38],
                    ProductivityChange12 = Change12(38),
                    CarShare = snapshot[58],
                    BusShare = snapshot[67],
                    WalkShare = snapshot[68],
                    Indicators = indicators,
                };
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}
