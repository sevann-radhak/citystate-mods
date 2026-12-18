using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CityAdvisor.src.Core.Advising;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Planning;
using CityAdvisor.src.Core.Robustness;
using CityAdvisor.src.Core.Rules;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 1.2.0, part F: the independent audit fixes (staff first, forecast, focus, robustness, texts).</summary>
    public class V120AuditFixTests
    {
        private static readonly DiagnosisEngine Engine = DiagnosisEngine.Default;

        private static BuildingSnapshot Hospital(float workers, float jobs, float users, float capacity, float expected,
            float expand = 1000f, int failedPathfinds = 0, float block = 20f, bool subscribers = false, float monthly = 1000f)
        {
            return new BuildingSnapshot
            {
                Category = Category.Health,
                TypeName = "Hospital",
                IsBuilt = true,
                IsOpen = true,
                Users = users,
                Capacity = capacity,
                ExpectedCapacity = expected,
                ExpandCapacity = expand,
                Workers = workers,
                Jobs = jobs,
                FundingPercent = 100f,
                Floors = 1,
                MaxFloors = 3,
                BlockCapacity = block,
                HasSubscribers = subscribers,
                FailedPathfinds = failedPathfinds,
                MonthlyCost = monthly,
            };
        }

        // ---- G-01, G-02, G-11: staff first ----

        [Fact]
        public void UnderstaffedHospitalIsAStaffProblemNotExpand()
        {
            Diagnosis d = Engine.Diagnose(Hospital(40, 100, 300, 200, 500), TestData.Calm());
            Assert.Equal(ProblemId.FewWorkers, d.Problem);
            Assert.Equal(Severity.Critical, d.Severity);
        }

        [Fact]
        public void TenPercentStaffIsNoWorkers()
        {
            Diagnosis ten = Engine.Diagnose(Hospital(10, 100, 100, 200, 500), TestData.Calm());
            Assert.Equal(ProblemId.NoWorkers, ten.Problem);
            Assert.Equal(Severity.Critical, ten.Severity);
            Assert.Equal(ProblemId.NoWorkers, Engine.Diagnose(Hospital(0, 100, 100, 200, 500), TestData.Calm()).Problem);
        }

        [Fact]
        public void FortyPercentStaffNotFullIsWarning()
        {
            Diagnosis d = Engine.Diagnose(Hospital(40, 100, 100, 200, 500), TestData.Calm());
            Assert.Equal(ProblemId.FewWorkers, d.Problem);
            Assert.Equal(Severity.Warning, d.Severity);
        }

        [Fact]
        public void SeventyPercentStaffNotFullIsWatch()
        {
            Diagnosis d = Engine.Diagnose(Hospital(70, 100, 100, 200, 500), TestData.Calm());
            Assert.Equal(ProblemId.FewWorkers, d.Problem);
            Assert.Equal(Severity.Watch, d.Severity);
        }

        [Fact]
        public void FailedPathfindsWithHalfTheStaffIsNoWorkerRoute()
        {
            Assert.Equal(ProblemId.NoWorkerRoute, Engine.Diagnose(Hospital(50, 100, 100, 200, 500, failedPathfinds: 3), TestData.Calm()).Problem);
            Assert.NotEqual(ProblemId.NoWorkerRoute, Engine.Diagnose(Hospital(50, 100, 100, 200, 500, failedPathfinds: 0), TestData.Calm()).Problem);
        }

        [Fact]
        public void WastedMoneyWithLowStaffUsesTheStaffTexts()
        {
            Diagnosis d = Engine.Diagnose(Hospital(10, 100, 100, 50, 500, block: 20f, subscribers: true), TestData.Calm());
            Assert.Equal(ProblemId.Expenses, d.Problem);
            Assert.Equal(TextKeys.CauseExpensesStaff, d.CauseKey);
            Assert.Equal(TextKeys.FixExpensesStaff, d.FixKey);
        }

        [Fact]
        public void ExpandThatWouldBeOversizedIsNotSafe()
        {
            BuildingSnapshot b = Hospital(100, 100, 96, 100, 100, expand: 800, block: 10);
            Assert.False(GameRules.ExpandIsSafe(b));
        }

        // ---- F3, F4: focus ----

        [Fact]
        public void FocusPlacesOfACardWithPlacesAreItsPlaces()
        {
            Advice card = new Advice { Id = "crime|1", Severity = Severity.Warning, AnyCategory = true, Places = new[] { new MapTarget(1, 2, 3), new MapTarget(4, 5, 6) } };
            Assert.Equal(2, FocusPlaces.PlacesOf(card).Count);
            Assert.True(FocusPlaces.IsMapAlert(card));
            Assert.Empty(FocusPlaces.PlacesOf(null));
            Advice none = new Advice { Id = "x", Severity = Severity.Warning, AnyCategory = true };
            Assert.False(FocusPlaces.IsMapAlert(none));
        }

        [Fact]
        public void FocusNamesNameTheCrimeHealthAndAlertCards()
        {
            System.Func<Category, TextRef> cat = c => new TextRef("cat");
            Assert.Equal(TextKeys.FocusNameCrime, FocusNames.NameOf(new Advice { Id = "crime|5" }, cat).Key);
            Assert.Equal(TextKeys.FocusNameHealth, FocusNames.NameOf(new Advice { Id = "outcomes|health" }, cat).Key);
            Assert.Equal(TextKeys.FocusNameJobs, FocusNames.NameOf(new Advice { Id = "alert|jobs" }, cat).Key);
            Assert.Equal(TextKeys.FocusNameFlood, FocusNames.NameOf(new Advice { Id = "alert|flood" }, cat).Key);
            Assert.Null(FocusNames.NameOf(new Advice { Id = "other" }, cat));
            Assert.Null(FocusNames.NameOf(null, cat));
        }

        // ---- F6: header layout ----

        [Fact]
        public void HeaderLayoutKeepsEverythingApartAndDropsTheCountFirst()
        {
            HeaderPlaces fits = HeaderLayout.Place(200, 60, 150, 80, 1000);
            Assert.True(fits.ShowCount);

            HeaderPlaces tight = HeaderLayout.Place(300, 100, 200, 120, 700);
            Assert.False(tight.ShowCount);

            HeaderPlaces tiny = HeaderLayout.Place(500, 100, 200, 120, 400);
            Assert.False(tiny.ShowCount);
            Assert.True(tiny.ResidentsWidth < 500);
            Assert.True(tiny.StarsX >= tiny.ResidentsWidth + 100 + 32 - 0.01f);
        }

        // ---- F7: plan pin follows the build ----

        [Fact]
        public void PlanTrackerSeesANewBuildingOfTheServiceNearThePin()
        {
            var before = new HashSet<int> { 1 };
            var lots = new List<(int, CoverageService, float, float)>
            {
                (1, CoverageService.Hospital, 0f, 0f),
                (2, CoverageService.Hospital, 150f, 0f),
                (3, CoverageService.Police, 10f, 0f),
                (4, CoverageService.Hospital, 250f, 0f),
            };
            Assert.True(PlanTracker.BuiltNear(lots, before, CoverageService.Hospital, 0f, 0f, 200f));
            Assert.False(PlanTracker.BuiltNear(lots.Where(l => l.Item1 == 4), before, CoverageService.Hospital, 0f, 0f, 200f));
            Assert.False(PlanTracker.BuiltNear(lots.Where(l => l.Item1 == 1), before, CoverageService.Hospital, 0f, 0f, 200f));
            Assert.False(PlanTracker.BuiltNear(lots.Where(l => l.Item1 == 3), before, CoverageService.Hospital, 0f, 0f, 200f));
        }

        // ---- F8: robustness ----

        [Fact]
        public void ContractCheckComparesNamesAndOrder()
        {
            Assert.True(ContractCheck.SameNames(new[] { "A", "B" }, new[] { "A", "B" }));
            Assert.False(ContractCheck.SameNames(new[] { "A", "B" }, new[] { "B", "A" }));
            Assert.False(ContractCheck.SameNames(new[] { "A", "B" }, new[] { "A", "B", "C" }));
            Assert.False(ContractCheck.SameNames(null, new[] { "A" }));
        }

        [Fact]
        public void SelfCheckSkipsTheFirstScansAndNeedsAStreak()
        {
            SelfCheck failing = new();
            Assert.Equal(SelfCheckResult.Pending, failing.Add(false));   // Skipped
            Assert.Equal(SelfCheckResult.Pending, failing.Add(false));   // Skipped
            Assert.Equal(SelfCheckResult.Pending, failing.Add(false));
            Assert.Equal(SelfCheckResult.Pending, failing.Add(false));
            Assert.Equal(SelfCheckResult.Failed, failing.Add(false));

            SelfCheck passing = new();
            _ = passing.Add(true);
            _ = passing.Add(true);
            Assert.Equal(SelfCheckResult.Pending, passing.Add(true));
            Assert.Equal(SelfCheckResult.Pending, passing.Add(true));
            Assert.Equal(SelfCheckResult.Passed, passing.Add(true));

            SelfCheck mixed = new(0);
            _ = mixed.Add(false);
            _ = mixed.Add(false);
            _ = mixed.Add(true);   // A pass resets the streak
            _ = mixed.Add(false);
            Assert.Equal(SelfCheckResult.Pending, mixed.Add(false));
        }

        [Fact]
        public void ContractStateListsTheKeysOfTheOffParts()
        {
            Assert.Empty(ContractState.Ok.OffKeys());
            Assert.Equal(2, new ContractState { Alerts = false, Menus = false }.OffKeys().Count);
            Assert.All(new ContractState { Fleet = false }.OffKeys(), k => Assert.StartsWith("cityadvisor.contract.", k));
        }

        [Fact]
        public void FailGateRetriesHidesAndRecovers()
        {
            FailGate gate = new();
            Assert.True(gate.CanRun(0f));
            Assert.False(gate.Fail(0f));
            Assert.False(gate.CanRun(1f));
            Assert.True(gate.CanRun(6f));
            Assert.False(gate.Fail(6f));
            Assert.True(gate.Fail(12f));      // The third one hides
            Assert.False(gate.CanRun(30f));
            Assert.True(gate.CanRun(80f));    // Hidden: one try a minute
            gate.Success();
            Assert.Equal(0, gate.Fails);
        }

        [Fact]
        public void LogLimiterLetsTheFirstThroughThenOnePerMinute()
        {
            LogLimiter log = new();
            Assert.True(log.Allow("a", 0f, out int first));
            Assert.Equal(0, first);
            Assert.False(log.Allow("a", 10f, out _));
            Assert.False(log.Allow("a", 20f, out _));
            Assert.True(log.Allow("a", 61f, out int skipped));
            Assert.Equal(2, skipped);
            Assert.True(log.Allow("b", 5f, out _));
        }

        [Fact]
        public void PathScrubRemovesTheUserName()
        {
            Assert.Equal("open ~\\Mods\\x.json", PathScrub.Clean(@"open C:\Users\Ana\Mods\x.json", @"C:\Users\Ana"));
            Assert.Equal("open ~/Mods/x.json", PathScrub.Clean("open C:/Users/Ana/Mods/x.json", @"C:\Users\Ana"));
            Assert.DoesNotContain("Bob", PathScrub.Clean("C:/Users/Bob/AppData/x", @"C:\Users\Ana"));
            Assert.Equal("no path here", PathScrub.Clean("no path here", @"C:\Users\Ana"));
            Assert.Null(PathScrub.Clean(null, "x"));
        }

        [Fact]
        public void KeyNamesAreShort()
        {
            Assert.Equal("6", KeyNames.Short("Alpha6"));
            Assert.Equal("F6", KeyNames.Short("F6"));
            Assert.Equal("Num 3", KeyNames.Short("Keypad3"));
        }

        [Fact]
        public void TurnedOffGameAlertsGiveNoCardsAndExpensesAreNotCoveredWithoutTheMod()
        {
            Assert.True(GameAlerts.IsCoveredElsewhere(GameAlert.Expenses));
            Assert.False(GameAlerts.IsCoveredElsewhere(GameAlert.Expenses, modExpenses: false));

            CityState state = new CityState { GameAlerts = new int[40].Select(_ => 9).ToArray(), Contract = new ContractState { Alerts = false } };
            CityReport report = new CityAnalyzer(DiagnosisEngine.Default).Analyze(new List<BuildingSnapshot>(), state, new List<LotNeedSnapshot>());
            CitySnapshot snapshot = new(report, state, new Dictionary<CoverageService, ServiceNumbers>());
            Assert.Empty(new AlertAdvisor().Evaluate(snapshot));
        }

        // ---- F10: machine translation and texts ----

        [Fact]
        public void MachineTranslatedLanguagesMatchTheFiles()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                string language = System.IO.Path.GetFileNameWithoutExtension(file);
                bool marked = LocFiles.Load(file).TryGetValue("cityadvisor.meta.translation", out string kind) && kind == "machine";
                Assert.True(marked == LanguageCatalog.IsMachineTranslated(language), language);
            }
            Assert.False(LanguageCatalog.IsMachineTranslated("English"));
            Assert.False(LanguageCatalog.IsMachineTranslated("Spanish"));
            Assert.False(LanguageCatalog.IsMachineTranslated(null));
        }

        [Fact]
        public void TheCrimeFixHasOnlyTheStepsPlaceholderAndTheOldKeysAreGone()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                var holders = Regex.Matches(texts[CrimeKeys.Fix], @"\{(\d+)\}").Select(m => m.Groups[1].Value).Distinct().ToList();
                Assert.Equal(new[] { "3" }, holders);
                Assert.False(texts.ContainsKey("cityadvisor.focus.all"), file);
                Assert.False(texts.ContainsKey("cityadvisor.city.alerts.showAll"), file);
            }
        }

        [Fact]
        public void TheFooterAndTheTooltipsTakeTheKeyNames()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            Assert.Contains("{0}", english[TextKeys.PanelFooter]);
            Assert.Contains("{1}", english[TextKeys.PanelFooter]);
            Assert.Contains("{0}", english[TextKeys.SettingsMarkers]);
            Assert.Contains("{0}", english[TextKeys.WelcomeStep2Body]);
            Assert.Contains("{0}", english[TextKeys.WelcomeStep5Body]);
        }

        [Fact]
        public void LocalFilesUseLineFeedAndNoByteOrderMark()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                byte[] bytes = System.IO.File.ReadAllBytes(System.IO.Path.Combine(LocFiles.Folder(), file));
                Assert.False(bytes.Length > 2 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, file + " has a BOM");
                Assert.DoesNotContain((byte)'\r', bytes);
            }
        }
    }
}
