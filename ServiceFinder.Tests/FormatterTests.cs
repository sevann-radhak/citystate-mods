using System.Collections.Generic;
using ServiceFinder.src.Core.Analysis;
using ServiceFinder.src.Core.Domain;
using ServiceFinder.src.Core.Localization;
using Xunit;

namespace ServiceFinder.Tests
{
    public class FormatterTests
    {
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

            Assert.Equal("servicefinder.nope", f.Get("servicefinder.nope"));
            Assert.Equal("servicefinder.nope", f.Get("servicefinder.nope"));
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
            var report = new CityAnalyzer(ServiceFinder.src.Core.Rules.DiagnosisEngine.Default)
                .Analyze(new[] { b }, new CityState());
            ProblemGroup group = new ProblemGroup(Category.Education, ProblemId.OverCapacity, Severity.Critical,
                new[] { report.Buildings[0] }, 1771f, 1491f, 0f);

            Assert.Equal("1 of Education: over capacity", texts.Title(group));
            Assert.Equal("1,771 users for 1,491 places (119 %).", texts.Cause(group));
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
