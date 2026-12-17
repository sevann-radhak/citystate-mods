using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>SPEC v8.3: four levels, network and service marks, homes at risk of the health alert, game alerts.</summary>
    public class V83Tests
    {
        private static CityReport Analyze(CityState city, params BuildingSnapshot[] buildings) =>
            new CityAnalyzer(DiagnosisEngine.Default).Analyze(buildings, city);

        private static CityState Load(Category category, float load) => category switch
        {
            Category.Energy => new CityState { PowerLoad = load },
            Category.Water => new CityState { WaterLoad = load },
            _ => new CityState { WasteLoad = load },
        };

        // ---------- Networks ----------

        [Theory]
        [InlineData(0.75f, Severity.Ok)]
        [InlineData(0.79f, Severity.Ok)]
        [InlineData(0.80f, Severity.Watch)]
        [InlineData(0.89f, Severity.Watch)]
        [InlineData(0.90f, Severity.Warning)]
        [InlineData(0.92f, Severity.Warning)]
        [InlineData(0.95f, Severity.Warning)]
        [InlineData(0.96f, Severity.Critical)]
        [InlineData(1.01f, Severity.Critical)]
        public void NetworkLevelsFollowTheMarks(float load, Severity expected)
        {
            foreach (Category c in new[] { Category.Energy, Category.Water, Category.Waste })
            {
                CategorySummary card = Analyze(Load(c, load), TestData.Open(c)).Categories[(int)c];
                Assert.Equal(expected, card.Level);
            }
        }

        [Fact]
        public void TheOwnersCasesGetTheRightChip()
        {
            Assert.Equal(Severity.Ok, Analyze(new CityState { PowerLoad = 0.75f }, TestData.Open(Category.Energy)).Categories[(int)Category.Energy].Level);
            Assert.Equal(Severity.Watch, Analyze(new CityState { PowerLoad = 0.85f }, TestData.Open(Category.Energy)).Categories[(int)Category.Energy].Level);
            Assert.Equal(Severity.Warning, Analyze(new CityState { WasteLoad = 0.92f }, TestData.Open(Category.Waste)).Categories[(int)Category.Waste].Level);
            Assert.Equal(Severity.Critical, Analyze(new CityState { WaterLoad = 1.01f }, TestData.Open(Category.Water)).Categories[(int)Category.Water].Level);
        }

        [Fact]
        public void AWatchedNetworkHasItsGroup()
        {
            ProblemGroup g = Analyze(new CityState { PowerLoad = 0.8f }, TestData.Open(Category.Energy)).Problems.Single(p => p.IsNetwork);
            Assert.Equal(ProblemId.NetworkWatch, g.Problem);
            Assert.Equal(Severity.Watch, g.Severity);
        }

        [Fact]
        public void NetworkBandsOnTheMap()
        {
            Assert.Equal(UsageLevel.Good, UsageScale.LevelOfNetwork(0.79f, true));
            Assert.Equal(UsageLevel.Watch, UsageScale.LevelOfNetwork(0.80f, true));
            Assert.Equal(UsageLevel.Full, UsageScale.LevelOfNetwork(0.9f, true));
            Assert.Equal(UsageLevel.Over, UsageScale.LevelOfNetwork(0.96f, true));
        }

        [Fact]
        public void ANetworkCriticalWithinSixMonthsIsWatch()
        {
            Assert.Equal(Severity.Watch, ProblemGrouper.NetworkLevel(0.70f, 5).Severity);
            Assert.Equal(Severity.Ok, ProblemGrouper.NetworkLevel(0.70f, 8).Severity);
            Assert.Equal(Severity.Ok, ProblemGrouper.NetworkLevel(0.70f).Severity);

            NetworkHistory history = new();
            history.RecordMonth(new CityState { PowerLoad = 0.60f });
            history.RecordMonth(new CityState { PowerLoad = 0.70f });
            Assert.Equal(3, history.MonthsToCritical()[Category.Energy]);   // +10 points a month, 26 to go

            CityState city = new() { PowerLoad = 0.70f, NetworkMonths = history.MonthsToCritical() };
            Assert.Equal(Severity.Watch, Analyze(city, TestData.Open(Category.Energy)).Categories[(int)Category.Energy].Level);
        }

        // ---------- Service buildings ----------

        [Theory]
        [InlineData(79f, Severity.Ok)]
        [InlineData(80f, Severity.Watch)]
        [InlineData(94f, Severity.Watch)]
        [InlineData(95f, Severity.Warning)]
        [InlineData(101f, Severity.Warning)]
        [InlineData(119f, Severity.Warning)]
        [InlineData(120f, Severity.Critical)]
        public void ServiceLevelsFollowTheMarks(float users, Severity expected)
        {
            foreach (Category c in new[] { Category.Education, Category.Health, Category.Security })
            {
                Diagnosis d = DiagnosisEngine.Default.Diagnose(TestData.Open(c, users, 100f), TestData.Calm());
                Assert.Equal(expected, d.Severity);
            }
        }

        [Fact]
        public void FullWithinSixMonthsIsWatch()
        {
            BuildingSnapshot b = TestData.Open(Category.Education, 60f, 100f);
            b.Trend = new UsageTrend(true, 0.08f, 5);
            Diagnosis d = DiagnosisEngine.Default.Diagnose(b, TestData.Calm());
            Assert.Equal(Severity.Watch, d.Severity);
            Assert.Equal(ProblemId.FillingSoon, d.Problem);

            b.Trend = new UsageTrend(true, 0.15f, 3);
            Assert.Equal(Severity.Warning, DiagnosisEngine.Default.Diagnose(b, TestData.Calm()).Severity);

            b.Trend = new UsageTrend(true, 0.05f, 8);
            Assert.Equal(Severity.Ok, DiagnosisEngine.Default.Diagnose(b, TestData.Calm()).Severity);
        }

        [Theory]
        [InlineData(Category.Education)]
        [InlineData(Category.Health)]
        [InlineData(Category.Security)]
        [InlineData(Category.Energy)]
        [InlineData(Category.Water)]
        [InlineData(Category.Waste)]
        public void NoCardIsOkAboveOneHundredPercent(Category c)
        {
            CityState city = c.IsUtility() ? Load(c, 1.01f) : TestData.Calm();
            BuildingSnapshot b = c.IsUtility() ? TestData.Open(c) : TestData.Open(c, 101f, 100f);
            CategorySummary card = Analyze(city, b).Categories[(int)c];
            Assert.NotEqual(Severity.Ok, card.Level);
            Assert.True(card.Level >= Severity.Warning);
        }

        // ---------- Bus fleet ----------

        [Theory]
        [InlineData(84, Severity.Ok)]
        [InlineData(85, Severity.Watch)]
        [InlineData(95, Severity.Warning)]
        [InlineData(105, Severity.Warning)]
        [InlineData(106, Severity.Critical)]
        public void FleetLevelsFollowTheMarks(int needed, Severity expected)
        {
            Assert.Equal(expected, ProblemGrouper.FleetSeverity(new CityState { LinesBusesNeeded = needed, DepotBuses = 100 }));
        }

        // ---------- Watch is not a problem ----------

        [Fact]
        public void WatchCardsAreNotProblems()
        {
            Advice watch = new() { Severity = Severity.Watch };
            Assert.False(watch.IsProblem);
            Assert.True(new Advice { Severity = Severity.Warning }.IsProblem);
        }

        [Fact]
        public void TheChipCountsTheWorstLevel()
        {
            CategorySummary s = new(Category.Education);
            s.Add(Severity.Watch);
            s.Add(Severity.Watch);
            Assert.Equal(Severity.Watch, s.Level);
            Assert.Equal(2, s.LevelCount);
            s.Add(Severity.Warning);
            Assert.Equal(Severity.Warning, s.Level);
            Assert.Equal(1, s.LevelCount);
        }

        // ---------- Health of the homes ----------

        [Fact]
        public void TheHealthLimitFollowsTheGame()
        {
            Assert.Null(HomeHealth.Limit(14999));
            Assert.Equal(5f, HomeHealth.Limit(15000).Value, 3);
            Assert.Equal(27.5f, HomeHealth.Limit(22500).Value, 3);
            Assert.Equal(50f, HomeHealth.Limit(30000).Value, 3);
            Assert.Equal(50f, HomeHealth.Limit(60000).Value, 3);
        }

        [Theory]
        [InlineData(20f, 22500, Severity.Critical)]   // limit 27.5
        [InlineData(30f, 22500, Severity.Warning)]    // less than 5 points above
        [InlineData(34f, 22500, Severity.Watch)]      // limit at 25 500 is 36.5
        [InlineData(40f, 22500, Severity.Ok)]
        [InlineData(4f, 12000, Severity.Watch)]       // no alert yet; at 15 000 the limit is 5
        [InlineData(8f, 12000, Severity.Ok)]
        public void HomeLevels(float target, int population, Severity expected)
        {
            Assert.Equal(expected, HomeHealth.LevelOf(target, population));
        }

        private static HomeHealthInput Home(int lot, float quality, float commute, float nature, float air, float quiet, bool hospital = true)
        {
            HomeHealthInput h = new()
            {
                LotIndex = lot,
                Residents = 4,
                HasHospital = hospital,
                HospitalQuality = quality,
                CommuteHospital = commute,
                ParksNature = nature,
                AirQuality = air,
                Quietness = quiet,
            };
            return h with { HealthTarget = HomeHealth.Target(h) };
        }

        [Theory]
        [InlineData(60f, 40f, 30f, 50f, 60f, true)]
        [InlineData(90f, 90f, 70f, 95f, 95f, true)]
        [InlineData(0f, 0f, 20f, 30f, 40f, false)]
        [InlineData(40f, 10f, 50f, 70f, 80f, true)]
        public void TheLossesExplainTheTarget(float quality, float commute, float nature, float air, float quiet, bool hospital)
        {
            HomeHealthInput h = Home(1, quality, commute, nature, air, quiet, hospital);
            HealthLosses l = HomeHealth.Losses(h);
            // A perfect home: hospital 100, nature 50, clean air. Nature above 50 adds points back.
            float expected = 100f - l.NoHospital - l.WeakHospital - l.LongTrip - l.LowNature - l.Pollution
                + (System.Math.Max(0f, nature - 50f) * 0.2f);
            Assert.Equal(System.Math.Max(0f, System.Math.Min(100f, expected)), HomeHealth.Target(h), 1);
        }

        [Fact]
        public void TheMainCauseIsTheBiggestLoss()
        {
            Assert.Equal(HealthCause.NoHospital, HomeHealth.Losses(Home(1, 0f, 0f, 50f, 90f, 90f, false)).Main);
            Assert.Equal(HealthCause.WeakHospital, HomeHealth.Losses(Home(1, 30f, 90f, 50f, 90f, 90f)).Main);
            Assert.Equal(HealthCause.Pollution, HomeHealth.Losses(Home(1, 95f, 95f, 50f, 10f, 10f)).Main);
        }

        [Fact]
        public void TheOutlookMatchesTheGameAlert()
        {
            var homes = new List<HomeHealthInput>
            {
                Home(1, 10f, 20f, 30f, 40f, 40f),   // low: below 27.5
                Home(2, 95f, 95f, 60f, 95f, 95f),   // safe
                Home(3, 0f, 0f, 20f, 30f, 30f, false),
            };
            HealthOutlook o = HomeHealth.Evaluate(homes, 22500);
            Assert.Equal(Severity.Critical, o.Level);
            Assert.Equal(homes.Count(h => h.HealthTarget < 27.5f), o.Worst.Count);
            Assert.NotEmpty(o.Causes);
            Assert.Equal(homes.Count(h => h.HealthTarget < 50f), o.AtFullPopulation);
        }

        [Fact]
        public void TheWorstHomesAreFastInALargeCity()
        {
            // Audit C-01: Worst was O(H²). 20 000 homes at risk must take well under a second.
            var homes = new List<HomeHealthInput>();
            for (int i = 0; i < 20000; i++)
            {
                homes.Add(i % 2 == 0 ? Home(i, 10f, 20f, 30f, 40f, 40f) : Home(i, 40f, 45f, 40f, 50f, 50f));
            }
            HealthOutlook o = HomeHealth.Evaluate(homes, 60000);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int worst = o.Worst.Count + o.Worst.Count;
            Severity level = o.Level;
            clock.Stop();
            Assert.True(worst > 0);
            Assert.Equal(Severity.Critical, level);
            Assert.True(clock.ElapsedMilliseconds < 200, "Worst took " + clock.ElapsedMilliseconds + " ms");
        }

        [Fact]
        public void TheHealthCardCountsTheHomesAtRisk()
        {
            CityState city = new()
            {
                Population = 22500,
                Homes = new[] { Home(1, 10f, 20f, 30f, 40f, 40f), Home(2, 10f, 20f, 30f, 40f, 40f) },
            };
            CityReport report = Analyze(city, TestData.Open(Category.Health, 50f, 100f));
            CategorySummary health = report.Categories[(int)Category.Health];
            Assert.Equal(Severity.Critical, health.Level);
            Assert.Equal(2, health.HomesAtRisk);

            Advice card = new ServicesAdvisor().Evaluate(new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>()))
                .Single(a => a.Id == "outcomes|health");
            Assert.Equal(Severity.Critical, card.Severity);
            Assert.Equal(2, card.Homes);
        }

        [Fact]
        public void TheHealthCardGivesTheLevelOfEachHome()
        {
            CityState city = new()
            {
                Population = 22500,
                Homes = new[] { Home(1, 10f, 20f, 30f, 40f, 40f), Home(2, 10f, 20f, 30f, 40f, 40f) },
            };
            CityReport report = Analyze(city, TestData.Open(Category.Health, 50f, 100f));
            Advice card = new ServicesAdvisor().Evaluate(new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>()))
                .Single(a => a.Id == "outcomes|health");

            Assert.Equal(card.Places.Count, card.PlaceLevels.Count);
            Assert.Equal(report.Health.Homes.Take(card.Places.Count).Select(h => h.Level), card.PlaceLevels);
            Assert.Equal(card.PlaceLevels[0], card.PlaceLevel(0));
        }

        [Fact]
        public void APlaceWithoutItsOwnLevelHasTheCardLevel()
        {
            var card = new Advice { Severity = Severity.Warning, Places = new[] { new MapTarget(1f, 2f, 3f) } };
            Assert.Equal(Severity.Warning, card.PlaceLevel(0));
            Assert.Equal(Severity.Warning, card.PlaceLevel(5));
        }

        [Theory]
        [InlineData(0f, 1f)]
        [InlineData(250f, 1f)]
        [InlineData(500f, 2f)]
        [InlineData(560f, 2.25f)]
        [InlineData(5000f, 3f)]
        public void NatureDotsGrowWithTheCameraHeightInSteps(float height, float expected)
        {
            Assert.Equal(expected, NatureLayer.ZoomScale(height));
        }

        [Fact]
        public void NatureDotsAreBiggerButNeverAboveTheMaximum()
        {
            Assert.Equal(NatureLayer.DotMeters, NatureLayer.DotSize(1f, 1f));
            Assert.Equal(NatureLayer.DotMeters * 2f, NatureLayer.DotSize(1f, 2f));
            Assert.Equal(NatureLayer.MaxDotMeters, NatureLayer.DotSize(100f, NatureLayer.MaxZoomScale));
            Assert.True(NatureLayer.DotSize(0.01f, 1f) > 0f);
        }

        [Fact]
        public void TheHealthCardHasItsHomesAndTheSingularTitleForOne()
        {
            CityState city = new()
            {
                Population = 22500,
                Homes = new[] { Home(7, 10f, 20f, 30f, 40f, 40f) },
            };
            CityReport report = Analyze(city, TestData.Open(Category.Health, 50f, 100f));
            Advice card = new ServicesAdvisor().Evaluate(new CitySnapshot(report, city, new Dictionary<CoverageService, ServiceNumbers>()))
                .Single(a => a.Id == "outcomes|health");
            Assert.Single(card.Places);
            Assert.Equal(HealthKeys.Title("critical") + HealthKeys.OneSuffix, card.TitleKey);

            var text = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("Spanish.json")));
            Assert.Equal("1 vivienda: asistencia sanitaria deficiente", new AdviceTexts(text, new ProblemTexts(text), null).Title(card));
            Assert.Equal("1 vivienda en riesgo", text.Get(HealthKeys.Counted(TextKeys.CardHomesAtRisk, 1), 1));
            Assert.Equal("2 viviendas en riesgo", text.Get(HealthKeys.Counted(TextKeys.CardHomesAtRisk, 2), 2));
        }

        [Theory]
        [InlineData(0, false)]
        [InlineData(1, true)]
        [InlineData(2, false)]
        public void OnlyTheCountOneUsesTheSingularKey(int count, bool singular)
        {
            Assert.Equal(singular, HealthKeys.Counted(HealthKeys.Forecast, count).EndsWith(HealthKeys.OneSuffix));
        }

        [Fact]
        public void EverySingularTextKeepsItsNumber()
        {
            foreach (string language in LocFiles.AllFiles())
            {
                Dictionary<string, string> values = LocFiles.Load(language);
                foreach (string key in HealthKeys.Keys.Concat(new[] { TextKeys.CardHomesAtRiskOne }).Where(k => k.EndsWith(HealthKeys.OneSuffix)))
                {
                    string plural = values[key.Substring(0, key.Length - HealthKeys.OneSuffix.Length)];
                    foreach (string ph in new[] { "{0}", "{1}", "{3}" }.Where(plural.Contains))
                    {
                        Assert.True(values[key].Contains(ph), language + ": " + key + " " + ph);
                    }
                }
            }
        }

        [Fact]
        public void HealthTextsHaveTheNumbers()
        {
            var text = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            var texts = new AdviceTexts(text, new ProblemTexts(text), null);
            Advice card = new()
            {
                TitleKey = HealthKeys.Title("critical"),
                CauseKey = HealthKeys.Cause,
                FixKey = HealthKeys.Fix(HealthCause.LongTrip),
                NoteKey = HealthKeys.Forecast,
                Args = new object[]
                {
                    12, 36,
                    new List<TextRef> { new(HealthKeys.Part(HealthCause.LongTrip), 9), new(HealthKeys.Part(HealthCause.Pollution), 7) },
                    40, 25452,
                },
            };
            Assert.Equal("12 homes: poor health care", texts.Title(card));
            Assert.Contains("Limit now: 36 points", texts.Cause(card));
            Assert.Contains("long trip to the hospital −9 pts · pollution and noise −7 pts", texts.Cause(card));
            Assert.Contains("40 homes", texts.Note(card));
        }

        // ---------- Game alerts ----------

        private static int[] Alerts(params (GameAlert Alert, int Count)[] items)
        {
            int[] counts = new int[21];
            foreach ((GameAlert a, int c) in items)
            {
                counts[(int)a] = c;
            }
            return counts;
        }

        [Fact]
        public void AGameAlertMakesTheCardAtLeastAWarning()
        {
            CityState city = new() { GameAlerts = Alerts((GameAlert.Security, 7)) };
            CategorySummary security = Analyze(city, TestData.Open(Category.Security, 10f, 100f)).Categories[(int)Category.Security];
            Assert.Equal(Severity.Warning, security.Level);
            Assert.Equal(7, security.GameAlerts);
        }

        [Fact]
        public void GameAlertCardsAndTheOthers()
        {
            int[] counts = Alerts((GameAlert.Education, 5), (GameAlert.Parking, 3), (GameAlert.Unemployed, 9), (GameAlert.OverloadWarning, 2));
            List<Advice> cards = AdvisorGameAlerts(counts, new List<Advice>());
            Advice education = cards.Single(a => a.Category == Category.Education && !a.AnyCategory);
            Assert.Equal(Severity.Warning, education.Severity);
            // Unemployment and parking have their own cards (AlertAdvisor): nothing is left for "other alerts".
            Assert.DoesNotContain(cards, a => a.AnyCategory);

            // A problem card of the category already says it: no extra card.
            var existing = new List<Advice> { new() { Category = Category.Education, Severity = Severity.Critical } };
            Assert.DoesNotContain(AdvisorGameAlerts(counts, existing), a => a.Category == Category.Education && !a.AnyCategory);
        }

        private static List<Advice> AdvisorGameAlerts(int[] counts, List<Advice> cards) =>
            ServicesAdvisor.GameAlertAdvice(counts, cards).ToList();

        [Fact]
        public void TheOtherAlertsCardIsShownOnlyWithoutAFilter()
        {
            Advice others = new() { AnyCategory = true, Severity = Severity.Info };
            Assert.True(new ViewFilter(new HashSet<Category>(), null, BuildingFilter.All).PassesAdvice(others));
            Assert.False(new ViewFilter(new HashSet<Category> { Category.Health }, null, BuildingFilter.All).PassesAdvice(others));
        }

        [Fact]
        public void EveryOutcomeKeyIsInEveryLanguage()
        {
            foreach (string language in LocFiles.AllFiles())
            {
                Dictionary<string, string> values = LocFiles.Load(language);
                foreach (string key in HealthKeys.Keys)
                {
                    Assert.True(values.ContainsKey(key), language + ": " + key);
                }
                Assert.Contains("{3}", values[TextKeys.PanelSummary]);
            }
        }
    }
}
