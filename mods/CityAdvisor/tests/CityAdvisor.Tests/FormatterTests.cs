using System.Collections.Generic;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    public class FormatterTests
    {
        [Theory]
        [InlineData(null, null)]
        [InlineData("", null)]
        [InlineData("Spanish", "Spanish")]
        public void AnEmptySavedLanguageMeansTheGameLanguage(string saved, string expected)
        {
            Assert.Equal(expected, LanguageCatalog.PickedOrNull(saved));
        }

        [Fact]
        public void WithAnEmptyLanguageNumbersFollowTheGameLanguage()
        {
            var formatter = new TextFormatter(new TestData.DictionarySource(new System.Collections.Generic.Dictionary<string, string> { ["n"] = "{0}" }));
            formatter.SetLanguage(LanguageCatalog.PickedOrNull("") ?? "Spanish");
            string spanish = 12345.ToString("N0", LanguageCatalog.CultureFor("Spanish"));

            Assert.Equal(spanish, formatter.Get("n", 12345));
            Assert.NotEqual("12,345", spanish);
        }

        [Fact]
        public void ABrokenTranslationShowsItsTextInsteadOfThrowing()
        {
            var source = new TestData.DictionarySource(new Dictionary<string, string> { ["k"] = "Broken {0 text }" });
            var f = new TextFormatter(source);
            Assert.Equal("Broken {0 text }", f.Get("k", 2));
        }

        [Fact]
        public void FillsPlaceholdersInOrder()
        {
            var source = new TestData.DictionarySource(new Dictionary<string, string> { ["k"] = "{0} of {1}" });
            var f = new TextFormatter(source);
            Assert.Equal("2 of 5", f.Get("k", 2, 5));
        }

        [Fact]
        public void GroupsThousandsWithTheCurrentCulture()
        {
            var source = new TestData.DictionarySource(new Dictionary<string, string> { ["k"] = "{0}" });
            var f = new TextFormatter(source);

            f.SetLanguage("English");
            Assert.Equal("1,771", f.Get("k", 1771));

            f.SetLanguage("Spanish");
            Assert.Equal("1.771", f.Get("k", 1771));
        }

        [Fact]
        public void MissingKeyReturnsKeyAndReportsOnce()
        {
            var reported = new List<string>();
            var f = new TextFormatter(new TestData.DictionarySource(new Dictionary<string, string>()), reported.Add);

            Assert.Equal("cityadvisor.nope", f.Get("cityadvisor.nope"));
            Assert.Equal("cityadvisor.nope", f.Get("cityadvisor.nope"));
            Assert.Single(reported);
        }

        [Fact]
        public void UnknownLanguageUsesInvariantCulture()
        {
            Assert.Equal(System.Globalization.CultureInfo.InvariantCulture, LanguageCatalog.CultureFor("Klingon"));
        }

        [Fact]
        public void EveryGameLanguageHasAFileNameAndCulture()
        {
            Assert.Equal(14, LanguageCatalog.Languages.Count);
            foreach (string language in LanguageCatalog.Languages)
            {
                Assert.True(LanguageCatalog.IsSupported(language));
                Assert.NotEqual(System.Globalization.CultureInfo.InvariantCulture, LanguageCatalog.CultureFor(language));
            }
        }

        [Fact]
        public void EnglishProblemTextsAreBuiltFromRealFile()
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            f.SetLanguage("English");
            var texts = new ProblemTexts(f);

            var b = TestData.Open(users: 1771f, capacity: 1491f);
            var report = new CityAnalyzer(CityAdvisor.src.Core.Rules.DiagnosisEngine.Default)
                .Analyze(new[] { b }, new CityState());
            ProblemGroup group = new ProblemGroup(Category.Education, ProblemId.OverCapacity, Severity.Critical,
                new[] { report.Buildings[0] }, 1771f, 1491f, 0f);

            Assert.Equal("1 of Education: over capacity", texts.Title(group));
            Assert.Equal("1,771 users for 1,491 places (119 %).", texts.Cause(group));
        }

        [Theory]
        [InlineData("English", "Primary #4")]
        [InlineData("Spanish", "Primaria #4")]
        public void EducationBuildingNamesFollowTheModLanguage(string language, string expected)
        {
            // The game name is in the game's language (Spanish here); the mod's name wins for education levels.
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load(language + ".json")));
            f.SetLanguage(language);
            var texts = new ProblemTexts(f);
            var snapshot = new BuildingSnapshot { Category = Category.Education, TypeName = "Educación primaria", Kind = ServiceKind.Elementary };
            var report = new BuildingReport(snapshot, 4, Diagnosis.Ok, 0.5f);

            Assert.Equal(expected, texts.BuildingName(report));
        }

        [Fact]
        public void SpanishProblemTextsUseSpanishGrouping()
        {
            var f = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("Spanish.json")));
            f.SetLanguage("Spanish");
            var texts = new ProblemTexts(f);

            var group = new ProblemGroup(Category.Education, ProblemId.OverCapacity, Severity.Critical,
                new List<BuildingReport>(), 1771f, 1491f, 0f);
            Assert.Equal("1.771 usuarios para 1.491 plazas (119 %).", texts.Cause(group));
        }
    }
}
