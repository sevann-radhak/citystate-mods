using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.3.0, audit fixes (plan of 2026-12-18): cash texts, jobs, demand, irreversible steps and good practices.</summary>
    public class V130AuditFixTests
    {
        // ---------- Helpers ----------

        private static AdviceTexts Texts(string file = "English.json")
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(file)));
            formatter.SetLanguage(file.Replace(".json", string.Empty));
            return new AdviceTexts(formatter, new ProblemTexts(formatter), _ => "Elementary School");
        }

        private static ProblemTexts ProblemText(string language = "English")
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            return new ProblemTexts(f, v => "$" + Rounding.Whole(v));
        }

        /// <summary>Costs 100 000 a month, 10 000 of debt payment; the debt interest is the debt times the rate.</summary>
        private static FinanceSnapshot Spare(double balance = 1000000, double debt = 0, double reserves = 0, double flow = 20000,
            double rate = 0.005, float inflation = 2f)
        {
            return new FinanceSnapshot
            {
                Balance = balance, MonthlyCashFlow = flow, ServiceCosts = 100000, DebtPayment = 10000, DebtInterest = debt * rate,
                DebtTotal = debt, DebtRepaymentRate = 1, ManualStep = 50000, ReserveMax = 10000000, Reserves = reserves,
                InflationRate = inflation,
            };
        }

        private static CitySnapshot FinanceCity(FinanceSnapshot f)
        {
            var city = new CityState { Overview = new CityOverview { Finance = f } };
            return new CitySnapshot(null, city, new Dictionary<CoverageService, ServiceNumbers>());
        }

        private static Advice FinanceCard(FinanceSnapshot f, string id)
        {
            return new FinanceAdvisor().Evaluate(FinanceCity(f)).Single(a => a.Id == id);
        }

        private static CitySnapshot Snapshot(int[] counts, JobsSnapshot jobs, int? population = 50000)
        {
            var city = new CityState
            {
                Population = population, GameAlerts = counts, Jobs = jobs,
                AlertSpots = new List<AlertSpot>(), AlertLots = new List<AlertLot>(),
            };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], city);
            return new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>());
        }

        private static int[] Counts(params (GameAlert Alert, int Count)[] items)
        {
            int[] counts = new int[(int)GameAlert.Expenses + 1];
            foreach ((GameAlert alert, int count) in items)
            {
                counts[(int)alert] = count;
            }
            return counts;
        }

        [Fact]
        public void TheGrowthCardShowsOneRate()
        {
            // 1.3.2 playtest: the title said "Unemployment 10%" and the cause "Unemployment 11%" (shown rate and real rate).
            Advice card = JobCards(Counts(), Market(2200, 0, 10.4f, real: 11.2f)).Single(a => a.Id == "jobs|growth");

            Assert.Equal(10, card.Args[0]);
            Assert.Equal(10, card.Args[1]);
        }

        private static JobsSnapshot Market(int jobless, int free, float shown, float? real = null)
        {
            return new JobsSnapshot
            {
                Workforce = 20000, Jobless = jobless, Rate = real ?? 100f * jobless / 20000f, ShownRate = shown, FreeBusinessJobs = free,
                Sectors = new List<SectorJobs>(), ResidentialDemand = 10, LC = 100000, MC = 20000, UC = 0,
            };
        }

        private static IReadOnlyList<Advice> JobCards(int[] counts, JobsSnapshot jobs, int? population = 50000)
        {
            return new AlertAdvisor().Evaluate(Snapshot(counts, jobs, population));
        }

        private static readonly TaxClass[] AllClasses = (TaxClass[])Enum.GetValues(typeof(TaxClass));

        private static DemandLine Calm(TaxClass c) => new DemandLine(c, 0f, 100f, -100f, 0f, DemandSnapshot.IsHome(c) ? 1000 : 100, 10f);

        private static DemandLine Line(TaxClass c, float demand, float max = 100f, float min = -100f, float? forecast = null, int occupants = 0,
            float tax = 10f)
        {
            return new DemandLine(c, demand, max, min, forecast ?? demand, occupants, tax);
        }

        private static DemandSnapshot City(params DemandLine[] changed)
        {
            return new DemandSnapshot(AllClasses.Select(c => changed.FirstOrDefault(l => l.Class == c) ?? Calm(c)).ToList());
        }

        private static DemandSnapshot Income(int low, int middle, int high)
        {
            return City(Line(TaxClass.LowIncome, 0f, occupants: low), Line(TaxClass.MiddleIncome, 0f, occupants: middle),
                Line(TaxClass.HighIncome, 0f, occupants: high));
        }

        private static List<Advice> DemandCards(DemandSnapshot demand)
        {
            var state = new CityState { Overview = new CityOverview { Demand = demand } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new BuildingSnapshot[0], state);
            return new DemandAdvisor().Evaluate(new CitySnapshot(report, state, new Dictionary<CoverageService, ServiceNumbers>())).ToList();
        }

        // ---------- Task 3: cash advice ----------

        [Fact]
        public void TheSpareCashTextIsTrueWhenTheDebtIsSmall()
        {
            Advice card = FinanceCard(Spare(debt: 7000, balance: 700000), "finance|idleDebt");
            string fix = Texts("Spanish.json").Fix(card);

            Assert.Contains("al menos 3 meses de costes", fix);
            Assert.Contains("\"repay\"", fix);
            Assert.DoesNotContain("veces", fix);
        }

        [Fact]
        public void TheFundCardNamesTheInvestButton()
        {
            string fix = Texts().Fix(FinanceCard(Spare(reserves: 100000), "finance|idleFund"));

            Assert.Contains("with \"invest\"", fix);
            Assert.Contains("You can take it out at any time", fix);
        }

        [Fact]
        public void TheFundToDebtCardNamesBothButtons()
        {
            string fix = Texts().Fix(FinanceCard(Spare(balance: 360000, debt: 70000, reserves: 120000), "finance|fundDebt"));

            Assert.Contains("\"liquidate\"", fix);
            Assert.Contains("\"repay\"", fix);
        }

        [Fact]
        public void LessThanAMonthOfCashSaysSo()
        {
            var f = new FinanceSnapshot { MonthlyCashFlow = -1000, Balance = 500, AutoLoan = false, ServiceCosts = 5000 };
            Advice card = FinanceCard(f, "finance|negative");

            Assert.Equal(TextKeys.FinanceNegativeCauseNow, card.CauseKey);
            Assert.Equal(TextKeys.ConsequenceFinanceNegativeNow, card.ConsequenceKey);
            Assert.Equal(TextKeys.FinanceNegativeNote, card.NoteKey);
        }

        [Fact]
        public void TheConsequencesOfWorkersAccessAndDebtCards()
        {
            JobsSnapshot jobs = Market(0, 0, 0f);
            IReadOnlyList<Advice> alerts = JobCards(Counts((GameAlert.NoWorkforce, 3), (GameAlert.NoRoadAccess, 2)), jobs);
            Assert.Equal(TextKeys.ConsequenceAlertWorkers, alerts.Single(a => a.Id == "alert|workers").ConsequenceKey);
            Assert.Equal(TextKeys.ConsequenceAlertAccess, alerts.Single(a => a.Id == "alert|access").ConsequenceKey);

            var f = new FinanceSnapshot { Balance = 100000, DebtTotal = 600000, DebtLimit = 1000000, ModeledGdp = 1000000, MonthlyCashFlow = 1000 };
            Assert.Equal(TextKeys.ConsequenceFinanceDebt, FinanceCard(f, "finance|debt").ConsequenceKey);
        }

        // ---------- Task 4: jobs ----------

        [Fact]
        public void TheGrowthCardHasItsOwnFixWithoutMarkedHomes()
        {
            Advice growth = JobCards(Counts(), Market(1600, 0, 8f)).Single(a => a.Id == "jobs|growth");
            Assert.Equal(AlertKeys.JobsGrowthFixRoute, growth.FixKey);

            Advice alert = JobCards(Counts((GameAlert.Unemployed, 36)), Market(1600, 0, 8f)).Single(a => a.Id == "alert|jobs");
            Assert.Equal(AlertKeys.JobsFixRoute, alert.FixKey);
        }

        [Fact]
        public void TheGrowthTitleRoundsDown()
        {
            Advice card = JobCards(Counts(), Market(2300, 0, 11.6f)).Single(a => a.Id == "jobs|growth");

            Assert.Equal(Severity.Watch, card.Severity);
            Assert.Equal(11, card.Args[0]);
        }

        // ---------- Task 5: demand ----------

        [Fact]
        public void UnsetCapsGiveNoDemandCard()
        {
            var lines = AllClasses.Select(c => new DemandLine(c, 0f, 0f, 0f, 0f, 0, 10f)).ToList();

            Assert.Empty(DemandCards(new DemandSnapshot(lines)));
        }

        [Fact]
        public void HighIncomeAtRiskGetsItsOwnFix()
        {
            var en = LocFiles.Load("English.json");
            Advice card = Assert.Single(DemandCards(City(Line(TaxClass.HighIncome, -70f))));
            AdviceTexts t = Texts();

            Assert.Equal(en[TextKeys.DemandAbandonFixHigh], t.Fix(card));
            Assert.Contains("move buildings down a class", t.Cause(card));
            Assert.Contains("fewer than 10 residents", t.Cause(card));
        }

        [Fact]
        public void LowIncomeAtRiskDoesNotTalkOfMovingDown()
        {
            Advice card = Assert.Single(DemandCards(City(Line(TaxClass.LowIncome, -70f))));

            Assert.DoesNotContain("down a class", Texts().Cause(card));
        }

        [Fact]
        public void ThreeClassesGiveTheFirstNameAndTwoMore()
        {
            var en = LocFiles.Load("English.json");
            Advice card = Assert.Single(DemandCards(City(Line(TaxClass.LowIncome, -70f), Line(TaxClass.MiddleIncome, -70f), Line(TaxClass.BasicRetail, -80f))));
            AdviceTexts t = Texts();

            Assert.Equal("Too much built: " + en[TextKeys.CityTaxLowIncome] + " and 2 more", t.Title(card));
            Assert.Equal(en[TextKeys.DemandAbandonFixHomes] + "\n" + en[TextKeys.DemandAbandonFixJobs], t.Fix(card));
            Assert.Equal(3, t.Cause(card).Split('\n').Length);
        }

        [Fact]
        public void AllThreeGroupsGiveThreeFixLines()
        {
            var en = LocFiles.Load("English.json");
            Advice card = Assert.Single(DemandCards(City(Line(TaxClass.LowIncome, -70f), Line(TaxClass.HighIncome, -70f), Line(TaxClass.BasicRetail, -80f))));

            Assert.Equal(en[TextKeys.DemandAbandonFixHomes] + "\n" + en[TextKeys.DemandAbandonFixHigh] + "\n" + en[TextKeys.DemandAbandonFixJobs],
                Texts().Fix(card));
        }

        [Fact]
        public void AFutureSurplusIsSaidInWords()
        {
            DemandLine retail = Line(TaxClass.BasicRetail, 0f, min: -1000f, max: 1000f, occupants: 100);
            DemandSnapshot city = new DemandSnapshot(Income(0, 0, 0).Lines.Append(retail).ToList());

            Assert.Equal("In balance. Where it is going: about 100 jobs too many.", Texts().Text(DemandText.Sentence(city, retail)));
        }

        [Fact]
        public void TheSpanishCauseLinesStartWithTheClass()
        {
            var es = LocFiles.Load("Spanish.json");
            Advice card = Assert.Single(DemandCards(City(Line(TaxClass.MiddleIncome, -70f))));

            Assert.StartsWith(es[TextKeys.CityTaxMiddleIncome] + ": Sobran viviendas.", Texts("Spanish.json").Cause(card));
        }

        // ---------- Task 6: irreversible EXPAND ----------

        [Fact]
        public void ANearlyFullBuildingThatCanExpandSaysItCannotBeUndone()
        {
            var en = LocFiles.Load("English.json");
            var nearly = new Diagnosis(Severity.Warning, ProblemId.NearlyFull, canExpand: true);
            var full = new Diagnosis(Severity.Warning, ProblemId.Full, canExpand: true);

            Assert.EndsWith(en["cityadvisor.fix.expandFinal"], ProblemText().Fix(nearly));
            Assert.DoesNotContain(en["cityadvisor.fix.expandFinal"], ProblemText().Fix(full));
        }

        // ---------- Task 7: good practices ----------

        [Fact]
        public void TheGoodPracticesNameTheIrreversibleStepAndTheStops()
        {
            var en = LocFiles.Load("English.json");
            var es = LocFiles.Load("Spanish.json");

            Assert.Contains("EXPAND cannot be undone", en["cityadvisor.city.practices.read"]);
            Assert.Contains("build only what is urgent", en["cityadvisor.city.practices.stop"]);
            Assert.Contains("AMPLIAR no se puede deshacer", es["cityadvisor.city.practices.read"]);
        }
    }
}
