using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Checks every Loc/*.json file against the keys the code uses.</summary>
    public class LocalizationFilesTests
    {
        private const string Meta = "cityadvisor.meta.";

        /// <summary>Every key the code can ask for.</summary>
        private static HashSet<string> UsedKeys()
        {
            var keys = new HashSet<string>();
            keys.UnionWith(WealthKeys.Keys);
            keys.UnionWith(StoryKeys.Keys);
            keys.UnionWith(CityAdvisor.src.Core.Nature.ParkKeys.Keys);
            // 2.7.0: the achievements card (C2) and its help line
            keys.UnionWith(new[] { CityAdvisor.src.Core.City.AchievementsCard.TitleKey, CityAdvisor.src.Core.City.AchievementsCard.LevelKey,
                CityAdvisor.src.Core.City.AchievementsCard.MoneyKey, CityAdvisor.src.Core.City.AchievementsCard.BuildingKey,
                CityAdvisor.src.Core.City.AchievementsCard.BuildingPlainKey, CityAdvisor.src.Core.City.AchievementsCard.MonumentsKey,
                CityAdvisor.src.Core.City.AchievementsCard.LandmarksKey, CityAdvisor.src.Core.City.AchievementsCard.HelpKey });

            foreach (FieldInfo field in typeof(TextKeys).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var value = (string)field.GetValue(null);
                if (!value.EndsWith(".")) keys.Add(value);
            }

            foreach (Category c in System.Enum.GetValues(typeof(Category)))
            {
                keys.Add(ProblemKeys.CategoryName(c));
                if (c.IsUtility()) keys.Add(ProblemKeys.NetworkFix(c));
            }

            foreach (ProblemId p in System.Enum.GetValues(typeof(ProblemId)))
            {
                if (!ProblemKeys.IsNetwork(p)) keys.Add(ProblemKeys.Status(p));
                if (p == ProblemId.None || p == ProblemId.UnderConstruction || p == ProblemId.Upgrading
                    || p == ProblemId.Vacant || p == ProblemId.OverCapacity) continue;
                keys.Add(ProblemKeys.Cause(p));
                if (ProblemKeys.IsNetwork(p)) { keys.Add(ProblemKeys.Title(p)); continue; }
                keys.Add(ProblemKeys.Title(p));
                keys.Add(ProblemKeys.Fix(p));
            }
            keys.Add(ProblemKeys.Cause(ProblemId.UnderConstruction));
            keys.Add(ProblemKeys.Cause(ProblemId.Upgrading));
            keys.Add(ProblemKeys.Cause(ProblemId.Vacant));
            keys.Add(ProblemKeys.Title(ProblemId.OverCapacity));
            keys.Add(ProblemKeys.Cause(ProblemId.OverCapacity));
            keys.Add(ProblemKeys.Cause(ProblemId.NetworkOverloaded));
            keys.Add(ProblemKeys.Cause(ProblemId.NetworkNearLimit));

            foreach (FieldInfo field in typeof(CoverageKeys).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                keys.Add((string)field.GetValue(null));
            }
            foreach (FieldInfo field in typeof(AdviceKeys).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                keys.Add((string)field.GetValue(null));
            }
            keys.UnionWith(CityAdvisor.src.Core.Transit.TransitRules.Keys);
            keys.UnionWith(HealthKeys.Keys);
            keys.UnionWith(CrimeKeys.Keys);
            keys.UnionWith(CoachKeys.Keys);
            keys.UnionWith(FireKeys.Keys);      // 1.7.1: the texts of a fire station
            keys.UnionWith(MonthKeys.Keys);
            keys.UnionWith(AlertKeys.Keys);
            keys.UnionWith(ProblemKeys.Keys);   // 1.3.2 F3: cityadvisor.cause.networkFull
            keys.UnionWith(CityAdvisor.src.Core.Transit.TransitAdvisor.Keys);
            keys.UnionWith(CityAdvisor.src.Core.Results.ResultAdvisor.Keys);   // 1.6.0 §3.4: result cards
            keys.UnionWith(CityAdvisor.src.Core.Zoning.LotCheckKeys.Keys);     // 1.6.0 §4: lot list and "Ver dónde"
            keys.UnionWith(CityAdvisor.src.Core.Outcomes.BusinessKeys.All);    // 1.7.0 C4: productivity line of a business
            keys.UnionWith(CityAdvisor.src.Core.Transit.FerryKeys.Keys);       // The ferry lines of another mod
            keys.UnionWith(CityAdvisor.src.Core.Transit.CableKeys.Keys);       // 2.5.1: the cable car lines of another mod
            keys.UnionWith(CityAdvisor.src.Core.Transit.OtherLineKeys.Keys);   // 2.5.1: the other lines of another mod
            keys.UnionWith(CityAdvisor.src.Core.Yearly.PaperKeys.Keys);        // 2.5.0: the yearly paper
            return keys;
        }

        private static readonly Regex Placeholder = new Regex(@"\{(\d+)\}");

        [Fact]
        public void EnglishHasExactlyTheKeysTheCodeUses()
        {
            HashSet<string> english = LocFiles.Load("English.json").Keys.Where(k => !k.StartsWith(Meta)).ToHashSet();
            HashSet<string> used = UsedKeys();

            Assert.Empty(used.Except(english));   // keys used by code but missing in English
            Assert.Empty(english.Except(used));   // keys in English that nothing uses
        }

        [Fact]
        public void EveryLanguageFileHasTheSameKeysAsEnglish()
        {
            HashSet<string> english = LocFiles.Load("English.json").Keys.Where(k => !k.StartsWith(Meta)).ToHashSet();
            foreach (string file in LocFiles.AllFiles())
            {
                HashSet<string> keys = LocFiles.Load(file).Keys.Where(k => !k.StartsWith(Meta)).ToHashSet();
                Assert.True(english.SetEquals(keys), file + " has different keys than English");
            }
        }

        [Fact]
        public void EveryLanguageHasAFile()
        {
            var files = LocFiles.AllFiles().ToHashSet();
            foreach (string language in LanguageCatalog.Languages)
            {
                Assert.Contains(language + ".json", files);
            }
            Assert.Equal(LanguageCatalog.Languages.Count, files.Count);
        }

        [Fact]
        public void PlaceholdersMatchEnglishInEveryLanguage()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            foreach (string file in LocFiles.AllFiles())
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (var pair in english)
                {
                    if (pair.Key.StartsWith(Meta)) continue;
                    string expected = PlaceholderSet(pair.Value);
                    string actual = PlaceholderSet(texts[pair.Key]);
                    Assert.True(expected == actual, file + ": placeholders differ in " + pair.Key);
                }
            }
        }

        [Fact]
        public void NoTextIsEmpty()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                foreach (var pair in LocFiles.Load(file))
                {
                    Assert.False(string.IsNullOrWhiteSpace(pair.Value), file + ": empty text for " + pair.Key);
                }
            }
        }

        [Fact]
        public void AllKeysUseTheModPrefix()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                Assert.All(LocFiles.Load(file).Keys, k => Assert.StartsWith("cityadvisor.", k));
            }
        }

        [Fact]
        public void NoKeyOrTextHasTheOldModName()
        {
            const string oldName = "Service Finder";   // The mod's name before City Advisor
            string oldPrefix = oldName.Replace(" ", string.Empty).ToLowerInvariant() + ".";
            foreach (string file in LocFiles.AllFiles())
            {
                foreach (var pair in LocFiles.Load(file))
                {
                    Assert.False(pair.Key.StartsWith(oldPrefix), file + ": " + pair.Key);
                    Assert.DoesNotContain(oldName, pair.Value);
                }
            }
        }

        [Fact]
        public void ThePanelTitleIsTheModNameInEveryLanguage()
        {
            Assert.All(LocFiles.AllFiles(), f => Assert.Equal("City Advisor", LocFiles.Load(f)[TextKeys.PanelTitle]));
        }

        [Fact]
        public void EnglishAndSpanishAreWrittenByHand()
        {
            Assert.DoesNotContain(Meta + "translation", LocFiles.Load("English.json").Keys);
            Assert.DoesNotContain(Meta + "translation", LocFiles.Load("Spanish.json").Keys);
        }

        private static string PlaceholderSet(string text)
        {
            return string.Join(",", Placeholder.Matches(text).Select(m => m.Groups[1].Value).OrderBy(v => v));
        }
    }
}
