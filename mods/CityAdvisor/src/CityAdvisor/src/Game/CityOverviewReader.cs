using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Domain;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CityAdvisor.src.Game
{
    /// <summary>
    /// Reads the City tab data: finances (Budget, Estate), the goals of the next star and the pulse (StatsUI).
    /// Main thread only, from the scan. Each part has its own try/catch and is null on error. It calls only methods that
    /// do not change the game: never CalculateMonthlyCashFlow, CheckMilestones, TriggerAutoLoan or FindLotAlert.
    /// </summary>
    public static class CityOverviewReader
    {
        /// <summary>1.3.0: false from a load until the first new month: the balance of the game is provisional (see FinanceSnapshot.Provisional).</summary>
        public static bool BalanceConfirmed { get; set; }

        private const int HistoryMonthsForChange3 = 4;
        private const int HistoryMonthsForChange12 = 13;

        public static CityOverview Read()
        {
            return new CityOverview
            {
                Finance = ReadFinance(),
                Milestones = ReadMilestones(),
                Pulse = ReadPulse(),
                Economy = ReadEconomy(),
                Demand = ReadDemand(),
                Classes = ReadClasses(),
                WarmingUp = ReadWarmingUp(),
                Settling = ReadSettling(),
                GamePass = ReadGamePass(),
            };
        }

        /// <summary>World.cityWarmingUp (P3). False on any error.</summary>
        private static bool ReadWarmingUp()
        {
            try
            {
                return WarmingUpNow();
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool WarmingUpNow() => World._ != null && World.cityWarmingUp;

        /// <summary>World.godLoopPasses, the passes since the load (1.3.2). False on any error.</summary>
        private static bool ReadSettling()
        {
            try
            {
                return SettlingNow();
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool SettlingNow() => World._ != null && World.godLoopPasses < CityOverview.SettledPasses;

        /// <summary>World.godLoopPasses for the self-checks (2.2.1). Null on any error.</summary>
        private static int? ReadGamePass()
        {
            try
            {
                return GamePassNow();
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int? GamePassNow() => World._ != null ? World.godLoopPasses : (int?)null;

        /// <summary>The game's class potentials (Economy.potentialINF to UC, written at the end of each pass) and the population. Null on any error.</summary>
        private static ClassPotentials ReadClasses()
        {
            try
            {
                if (World._ == null)
                {
                    return null;
                }
                return new ClassPotentials(World._.population, Economy.potentialINF, Economy.potentialLC, Economy.potentialMC, Economy.potentialUC);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        // Wealth from which a home moves up, in whole points: the game's potential is 1 from 41.0 (low) and 71.0 (middle).
        // At 40.6 or 70.6 the game still says no, so the mod must not say yes.
        private const int MiddleWealth = 41;
        private const int UpperWealth = 71;

        /// <summary>
        /// The numbers of the goal plans: the wealth of the three income classes and what takes it down, the schools, the
        /// unemployment and the demands. One pass over the lots. Null on any error. Reads only.
        /// </summary>
        private static CityEconomy ReadEconomy()
        {
            try
            {
                LotUnit[] lots = LotManager.lots;
                StatsUI stats = StatsUI._;
                if (lots == null || World._ == null || World._.estateManager == null)
                {
                    return null;
                }

                EstateManager estates = World._.estateManager;
                EstateType[] classes = { EstateType.LC, EstateType.MC, EstateType.UC };
                ClassSums[] sums = { new ClassSums(), new ClassSums(), new ClassSums() };
                List<SchoolStats> schools = new();
                double noUniversity = 0.0, residentsTotal = 0.0;
                for (int i = 0; i < lots.Length; i++)
                {
                    LotUnit lu = lots[i];
                    if (lu == null || lu.data == null || lu.data.state != LotState.Built)
                    {
                        continue;
                    }

                    if (lu.rci == RCI.R && lu.data.residents > 0)
                    {
                        int c = System.Array.IndexOf(classes, lu.estate);
                        if (c < 0)
                        {
                            continue;
                        }

                        double residents = lu.data.residents;
                        ClassSums s = sums[c];
                        s.Residents += residents;
                        s.Lots++;
                        s.Wealth += lu.realtime.wealth * residents;
                        s.Productivity += lu.realtime.productivity * residents;
                        s.Health += lu.realtime.healthcareCost * residents;
                        s.Tax += lu.realtime.tax * residents;
                        s.PropertyRent += lu.realtime.propertyRent * residents;
                        s.LandAffordable += lu.realtime.landAffordable * residents;
                        s.BuildingAffordable += lu.realtime.buildingAffordable * residents;
                        if (lu.realtime.commuteSeconds > 400f)
                        {
                            s.CommuteOver += residents;
                        }
                        s.Penalty += Mathf.Clamp01((lu.realtime.commuteSeconds - 400f) / 1600f) * 30f * residents;
                        if (c < 2 && (int)lu.realtime.wealth >= (c == 0 ? MiddleWealth : UpperWealth))
                        {
                            s.Ready++;
                        }

                        residentsTotal += residents;
                        int[] subs = lu.data.serviceSubTo;
                        int university = (int)ServiceType.University;
                        if (subs == null || university >= subs.Length || subs[university] < 0)
                        {
                            noUniversity += residents;
                        }
                    }
                    else if (lu.rci == RCI.S && lu.serviceType is ServiceType.Elementary or ServiceType.HighSchool or ServiceType.University)
                    {
                        float capacity = (float)lu.GetServiceCapacity();
                        if (capacity > 0f)
                        {
                            schools.Add(new SchoolStats(i, ServiceTypes.KindOf(lu.serviceType), lu.realtime.socioEconomic,
                                lu.data.residents / capacity, lu.realtime.serviceQuality));
                        }
                    }
                }

                float[] snapshot = stats?.currentSnapshot;
                // G-12: only the classes that ask for more; a sector at +80 and one at -80 are not 0.
                float residential = Mathf.Max(0f, Demand(estates, EstateType.LC)) + Mathf.Max(0f, Demand(estates, EstateType.MC)) + Mathf.Max(0f, Demand(estates, EstateType.UC));
                float jobs = Mathf.Max(0f, Demand(estates, EstateType.BR)) + Mathf.Max(0f, Demand(estates, EstateType.BO)) + Mathf.Max(0f, Demand(estates, EstateType.BI))
                    + Mathf.Max(0f, Demand(estates, EstateType.AR)) + Mathf.Max(0f, Demand(estates, EstateType.AO)) + Mathf.Max(0f, Demand(estates, EstateType.AI));
                return new CityEconomy(sums[0].Of(estates.Get(classes[0]).taxRate), sums[1].Of(estates.Get(classes[1]).taxRate),
                    sums[2].Of(estates.Get(classes[2]).taxRate), schools, snapshot != null && snapshot.Length > 42 ? snapshot[42] : 0f, residential, jobs)
                {
                    NoUniversityShare = residentsTotal > 0.0 ? (float)(noUniversity / residentsTotal * 100.0) : 0f,
                    UnemploymentKnown = CityOverview.ValuesReady(GamePassNow(), WarmingUpNow()),   // B10: passes > 3
                    HasElementary = schools.Any(s => s.Kind == ServiceKind.Elementary),
                    HasHighSchool = schools.Any(s => s.Kind == ServiceKind.HighSchool),
                };
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static float Demand(EstateManager estates, EstateType type)
        {
            return estates.Get(type).demand;
        }

        /// <summary>Sums of one income class, weighted by residents.</summary>
        private sealed class ClassSums
        {
            public double Residents, Wealth, Productivity, Health, CommuteOver, Penalty, Tax, PropertyRent, LandAffordable, BuildingAffordable;
            public int Lots, Ready;

            public ClassStats Of(float taxRate)
            {
                double r = Residents > 0.0 ? Residents : 1.0;
                // The game's own tax score of each home (LotUtils.UpdateResidentialProductivity): 60 % the rate of the home's
                // class and 40 % the rates of its work places. It is not clamped: above 45 % it goes below zero and the wealth
                // keeps falling. Without residents: the score of the class rate alone.
                float taxScore = Residents > 0.0 ? (float)(Tax / r) : Mathf.Clamp(100f * (1f - (taxRate / 45f)), 0f, 100f);
                return new ClassStats((int)Residents, Lots, (float)(Wealth / r), Ready, (float)(Productivity / r), (float)(Health / r),
                    (float)(CommuteOver / r * 100.0), taxScore, (float)(Penalty / r))
                {
                    AvgPropertyRent = (float)(PropertyRent / r),
                    AvgLandAffordable = (float)(LandAffordable / r),
                    AvgBuildingAffordable = (float)(BuildingAffordable / r),
                };
            }
        }

        /// <summary>
        /// The demand of each tax class (Estate.demand, maxDemand, minDemand, demandForecast, population, taxRate). Null on any
        /// error. Reads only.
        /// </summary>
        private static DemandSnapshot ReadDemand()
        {
            try
            {
                if (World._ == null || World._.estateManager == null)
                {
                    return null;
                }

                EstateManager estates = World._.estateManager;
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
                List<DemandLine> lines = new();
                foreach ((TaxClass taxClass, EstateType type) in classes)
                {
                    Estate estate = estates.Get(type);
                    lines.Add(new DemandLine(taxClass, estate.demand, estate.maxDemand, estate.minDemand, estate.demandForecast,
                        estate.population, estate.taxRate, IsBusinessSector(type) ? InvestmentOf(type) : null));
                }
                return new DemandSnapshot(lines);
            }
            catch (System.Exception)
            {
                return null;
            }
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
                    Provisional = !BalanceConfirmed,
                    TaxRevenue = budget.totalTaxRevenue,
                    ServiceCosts = budget.totalExpenses,
                    DebtTotal = budget.debtTotal,
                    DebtTrend12 = Change12(37),
                    DebtLimit = budget.GetDebtLimit(),
                    DebtPayment = budget.debtPayment,
                    DebtInterest = budget.debtInterest,
                    DebtRepaymentRate = budget.debtRepaymentRate,
                    ManualStep = budget.repayAmount,
                    InvestStep = budget.investAmount,
                    WithdrawStep = budget.withdrawAmount,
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
                    LandTax = ReadLandTax(budget),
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
                result.Add(new TaxLine(taxClass, estate.taxRate, estate.taxIncome, IsBusinessSector(type) ? InvestmentOf(type) : null, RateWithLandOf(estate)));
            }
            return result;
        }

        /// <summary>1.9.0 B: the land tax. A build without the fields gives null: the row does not show. Never throws.</summary>
        internal static LandTaxLine ReadLandTax(Budget budget)
        {
            try
            {
                return ReadLandTaxFields(budget);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 2.7.0 G5: the game's own rate of a business sector, with its land points (Estate.TaxRateWithLand()). Null when the read fails:
        /// then the advice uses the rate the player sees.
        /// </summary>
        internal static float? RateWithLandOf(Estate estate)
        {
            try
            {
                float rate = ReadRateWithLand(estate);
                return float.IsNaN(rate) || float.IsInfinity(rate) ? (float?)null : rate;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Its own method: a missing game method throws here, inside the try of the caller.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static float ReadRateWithLand(Estate estate) => estate.TaxRateWithLand();

        /// <summary>Its own method: a missing game field throws here, inside the try of the caller.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        // Budget.landTax is money per lot tile (the game shows it with SG.MetroCents). GetLandTax charges it times the tiles of the lot.
        private static LandTaxLine ReadLandTaxFields(Budget budget) => new LandTaxLine(budget.landTax, budget.landTaxIncome, PayingTiles());

        /// <summary>
        /// 2.7.0 G1: the lot tiles that pay the land tax (GameServices' rule, see LotUtils.GetLandTax): an occupied home or business, and a
        /// private school in mode 0. Null when a read fails: then no figure is shown, and no advice.
        /// </summary>
        private static int? PayingTiles()
        {
            try
            {
                return CountPayingTiles();
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Its own method: a missing game field throws here, inside the try of the caller, and the land tax row stays.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static int CountPayingTiles()
        {
            int total = 0;
            foreach (LotUnit lu in LotManager.lots)
            {
                if (lu == null || lu.data == null)
                {
                    continue;
                }

                var estate = (EstateType)lu.data.estate;
                bool housingOrBusiness = estate == EstateType.LC || estate == EstateType.MC || estate == EstateType.UC
                    || estate == EstateType.BR || estate == EstateType.BO || estate == EstateType.BI
                    || estate == EstateType.AR || estate == EstateType.AO || estate == EstateType.AI;
                bool privateSchoolTaxed = CityAdvisor.src.Core.Domain.ServiceRules.IsPrivateSchool((int)lu.serviceType) && (int)lu.data.privateSchoolMode == 0;
                bool occupied = lu.data.residents + lu.data.workers > 0;
                if (!occupied || !(housingOrBusiness || privateSchoolTaxed))
                {
                    continue;
                }

                total += lu.realtime.lotTiles;   // 2.7.0 G1: lotTiles is an int (DLL build 27639566); realtime is a struct
            }
            return total;
        }

        /// <summary>Design 2.3: the business sectors, the only ones with the investment rule. Economy.SectorInvestment works for these.</summary>
        private static bool IsBusinessSector(EstateType type)
        {
            return type == EstateType.BR || type == EstateType.AR || type == EstateType.BO
                || type == EstateType.AO || type == EstateType.BI || type == EstateType.AI;
        }

        /// <summary>The game's investment of a sector (Economy.SectorInvestment, 0 to 1). Null when the call fails: the copy is then the reserve.</summary>
        internal static float? InvestmentOf(EstateType type)
        {
            try
            {
                return ReadInvestment(type);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Its own method: a missing game method throws here, inside the try of the caller.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static float ReadInvestment(EstateType type) => Economy.SectorInvestment(type);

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
                if (MilestoneRules.DebtNotReady(goal.label, value.Value, Budget._ != null ? Budget._.debtTotal : 0.0))
                {
                    value = null;
                    met = false;
                }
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

        /// <summary>2.1.0: the quality of life of the last 13 months, oldest first. Empty when the game has no such history.</summary>
        private static IReadOnlyList<float> QualityOfLife(CityStatsHistory history, int n)
        {
            try
            {
                var values = new List<float>();
                for (int month = System.Math.Max(0, n - 13); month < n; month++)
                {
                    values.Add(history.GetValue(14, month));
                }
                return values;
            }
            catch (System.Exception)
            {
                return System.Array.Empty<float>();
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

                    (PulseCatalog.Part Part, float Value)? weakest = PulseCatalog.Weakest(indicator.Parts, snapshot, World._ != null ? World._.population : (int?)null);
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
                    // B10: the snapshot is 0 while the city loads (positions 16 to 57): no advice then.
                    ValuesReady = CityOverview.ValuesReady(GamePassNow(), WarmingUpNow()),
                    Productivity = snapshot[38],
                    ProductivityChange12 = Change12(38),
                    CarShare = snapshot[58],
                    BusShare = snapshot[67],
                    WalkShare = snapshot[68],
                    Indicators = indicators,
                    QualityOfLife12 = QualityOfLife(history, n),
                };
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}
