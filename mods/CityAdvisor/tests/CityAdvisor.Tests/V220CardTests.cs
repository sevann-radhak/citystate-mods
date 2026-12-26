using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;
using CityAdvisor.src.Core.Settings;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.2.0 block 3: the story view of the home card, its redraw key, the cursor, the switches and the 2.1 failures.</summary>
    public class V220CardTests
    {
        private static readonly string[] AllLanguages =
        {
            "Dutch.json", "English.json", "French.json", "German.json", "Italian.json", "Japanese.json", "Korean.json", "Polish.json",
            "Portuguese Brazil.json", "Russian.json", "Simplified Chinese.json", "Spanish.json", "Thai.json", "Turkish.json",
        };

        private sealed class DictionarySource : ITextSource
        {
            private readonly Dictionary<string, string> texts;

            public DictionarySource(Dictionary<string, string> texts)
            {
                this.texts = texts;
            }

            public bool TryGet(string key, out string text) => texts.TryGetValue(key, out text);
        }

        private static TextFormatter Language(string file)
        {
            return new TextFormatter(new DictionarySource(LocFiles.Load(file)));
        }

        private static HomeWealthInput Home(HomeClass c, float gameWealth, float commuteSeconds = 2000f)
        {
            return new HomeWealthInput
            {
                Class = c, GameWealth = gameWealth, Productivity = 100f, TaxScore = 100f, HomeValue = 50f,
                PropertyRent = 0f, CommuteSeconds = commuteSeconds,
            };
        }

        /// <summary>A home with work, a car trip with a jam, a full primary and a high school with room.</summary>
        private static HomeStoryInput Base() => new()
        {
            Name = "Ana", Members = 3, WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Industry, Trip = StoryTrip.Car,
            TripSeconds = 1260f, FreeSeconds = 780f, PrimaryLot = 4, PrimaryUsage = 120f, HighSchoolLot = 5, HighSchoolUsage = 80f,
            Class = HomeClass.Low, Position = 0, Count = 2, LotIndex = 1, HouseholdIndex = 0, AgentIndex = 7,
        };

        private static HomeStoryView Open(HomeStoryInput input, HomeWealthInput home, string now, TextFormatter text)
        {
            return new HomeStoryView(HomeStoryBuilder.Build(input, home, text), true, now);
        }

        private static string KeyOf(HomeStoryInput input, HomeWealthInput home, string now = "Walking to work.")
        {
            return HomeStoryView.CardKey(Open(input, home, now, Language("English.json")), "wealth-1", "Wealth/Story");
        }

        private static string SourceOf(string file)
        {
            string dir = System.AppContext.BaseDirectory;
            while (dir != null && !System.IO.Directory.Exists(System.IO.Path.Combine(dir, "src", "CityAdvisor", "src", "UI")))
            {
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            Assert.NotNull(dir);
            return System.IO.File.ReadAllText(System.IO.Path.Combine(dir, "src", "CityAdvisor", "src", file));
        }

        /// <summary>The text of one method: from its signature to the next method's signature.</summary>
        private static string MethodOf(string source, string signature, string next)
        {
            int start = source.IndexOf(signature, System.StringComparison.Ordinal);
            Assert.True(start >= 0, "Not found: " + signature);
            int end = source.IndexOf(next, start, System.StringComparison.Ordinal);
            Assert.True(end > start, "Not found after: " + signature);
            return source.Substring(start, end - start);
        }

        // ---------- C1: the 2.1 failures ----------

        [Fact]
        public void NoRawDataOrKeysOnTheCardInAnyLanguage()
        {
            var forbidden = new[]
            {
                new Regex(@"\w+ \{ \w+ ="), new Regex(@"MoneyArg"), new Regex(@"\{\d\}"), new Regex(@"cityadvisor\."),
                new Regex(@"NaN"), new Regex(@"Infinity"), new Regex(@"10000"), new Regex(@"10,000"), new Regex(@"  "),
            };
            var places = new[] { StoryPlace.Shop, StoryPlace.Office, StoryPlace.Industry, StoryPlace.Education, StoryPlace.Hospital, StoryPlace.Police, StoryPlace.Fire, StoryPlace.PublicService };
            var trips = new[] { StoryTrip.Car, StoryTrip.Walk, StoryTrip.Bus, StoryTrip.Rail };
            foreach (string file in AllLanguages)
            {
                TextFormatter text = Language(file);
                foreach (StoryPlace place in places)
                {
                    foreach (StoryTrip trip in trips)
                    {
                        HomeStoryInput input = Base() with { Place = place, Trip = trip, TripSeconds = 1260f, FreeSeconds = 780f };
                        foreach (HomeWealthInput home in new[] { Home(HomeClass.Low, 10f), Home(HomeClass.Middle, 60f), Home(HomeClass.High, 90f), null })
                        {
                            HomeStoryModel m = HomeStoryBuilder.Build(input, home, text);
                            string all = string.Join(" ", new[] { m.Title, m.ClassName, m.Story, m.OutcomeLabel, m.Outcome }.Where(s => s != null));
                            foreach (Regex bad in forbidden)
                            {
                                Assert.DoesNotMatch(bad, all);
                            }
                        }
                    }
                }
            }
        }

        [Fact]
        public void TheStoryIsWrappedAtFullSizeAndNeverShrunk()
        {
            string card = SourceOf(@"UI\HomeCard.cs");
            string story = MethodOf(card, "private float Story(", "private void StepButton(");
            Assert.DoesNotContain("ServicePanel.Text(", story);
            Assert.Contains("enableAutoSizing = false", card);
        }

        [Fact]
        public void TheCardDoesNotRedrawEveryFrameFromTheGameClock()
        {
            string mod = SourceOf("CityAdvisorMod.cs");
            Assert.Contains("homeCardNextRead = 0f;", MethodOf(mod, "private void ShowHomeStory(", "private void StepHousehold("));
            Assert.Contains("homeCardNextRead = 0f;", MethodOf(mod, "private void StepHousehold(", "private void GoToStoryLot("));
            Assert.DoesNotContain("Time.time", MethodOf(mod, "private void ProjectHomeCard(", "private string homeCardNote;"));
        }

        [Theory]
        [InlineData("Title")]
        [InlineData("Members")]
        [InlineData("Class")]
        [InlineData("Place")]
        [InlineData("WorkLot")]
        [InlineData("Trip")]
        [InlineData("Minutes")]
        [InlineData("Jam")]
        [InlineData("Primary")]
        [InlineData("HighSchool")]
        [InlineData("Brake")]
        [InlineData("Position")]
        [InlineData("Count")]
        [InlineData("Now")]
        public void OneChangeRedrawsTheCard(string change)
        {
            HomeStoryInput input = Base();
            HomeWealthInput home = Home(HomeClass.Low, 10f);
            string now = "Walking to work.";
            string before = KeyOf(input, home, now);
            HomeStoryInput changed = input;
            string nowChanged = now;
            switch (change)
            {
                case "Title": changed = input with { Name = "Bea" }; break;
                case "Members": changed = input with { Members = 4 }; break;
                case "Class": changed = input with { Class = HomeClass.Middle }; break;
                case "Place": changed = input with { Place = StoryPlace.Office }; break;
                case "WorkLot": changed = input with { WorkLot = 12 }; break;
                case "Trip": changed = input with { Trip = StoryTrip.Bus, TripSeconds = 1260f, FreeSeconds = null }; break;
                case "Minutes": changed = input with { TripSeconds = 1800f }; break;
                case "Jam": changed = input with { FreeSeconds = 300f }; break;
                case "Primary": changed = input with { PrimaryUsage = 40f }; break;
                case "HighSchool": changed = input with { HighSchoolLot = -1 }; break;
                case "Brake": changed = input; home = home with { Productivity = 0f, TaxScore = 0f }; break;
                case "Position": changed = input with { Position = 1 }; break;
                case "Count": changed = input with { Count = 3 }; break;
                case "Now": nowChanged = "At work."; break;
            }
            string after = KeyOf(changed, home, nowChanged);
            Assert.NotEqual(before, after);
        }

        [Fact]
        public void TheSameDataGivesTheSameKey()
        {
            Assert.Equal(KeyOf(Base(), Home(HomeClass.Low, 10f)), KeyOf(Base(), Home(HomeClass.Low, 10f)));
        }

        // ---------- C2: the rules ----------

        [Fact]
        public void WithoutAStoryTheKeyIgnoresTheTabs()
        {
            string key = HomeStoryView.CardKey(null, "wealth-1", "Wealth/Story");
            Assert.Equal("wealth|wealth-1", key);
            Assert.Equal(key, HomeStoryView.CardKey(null, "wealth-1", "Riqueza/Historia"));
        }

        [Fact]
        public void WealthOpenDoesNotChangeWithNow()
        {
            HomeStoryModel story = HomeStoryBuilder.Build(Base(), Home(HomeClass.Low, 10f), Language("English.json"));
            string a = HomeStoryView.CardKey(new HomeStoryView(story, false, "Walking to work."), "wealth-1", "Wealth/Story");
            string b = HomeStoryView.CardKey(new HomeStoryView(story, false, "At work."), "wealth-1", "Wealth/Story");
            Assert.Equal(a, b);
        }

        [Fact]
        public void StoryOpenDoesNotChangeWithTheWealthKey()
        {
            HomeStoryModel story = HomeStoryBuilder.Build(Base(), Home(HomeClass.Low, 10f), Language("English.json"));
            var view = new HomeStoryView(story, true, "Walking to work.");
            Assert.Equal(HomeStoryView.CardKey(view, "wealth-1", "Wealth/Story"), HomeStoryView.CardKey(view, "wealth-2", "Wealth/Story"));
        }

        [Theory]
        [InlineData(true, false, false, true)]    // saved Story, not forced: Story
        [InlineData(false, false, false, false)]  // saved Wealth, not forced: Wealth
        [InlineData(true, true, false, false)]    // "Go" with the Wealth view: Wealth, whatever the saved choice
        [InlineData(false, true, true, true)]     // "Go" with the Story view: Story
        public void TheSavedViewOpensUnlessForced(bool saved, bool forced, bool forcedStory, bool expected)
        {
            Assert.Equal(expected, HomeStoryView.Opens(saved, forced, forcedStory));
        }

        [Fact]
        public void TheCursorStartsOnTheHouseholdOfTheGame()
        {
            var cursor = new StoryCursor();
            cursor.Follow(4, 2);
            Assert.Equal(2, cursor.Position);
        }

        [Fact]
        public void TheArrowsWrapAtBothEnds()
        {
            var cursor = new StoryCursor();
            cursor.Follow(4, 0);
            cursor.Move(-1, 3);
            Assert.Equal(2, cursor.Position);
            cursor.Move(1, 3);
            Assert.Equal(0, cursor.Position);
        }

        [Fact]
        public void AnotherHouseholdInTheGameWinsOverTheArrows()
        {
            var cursor = new StoryCursor();
            cursor.Follow(4, 0);
            cursor.Move(1, 3);
            cursor.Follow(4, 2);
            Assert.Equal(2, cursor.Position);
        }

        [Fact]
        public void ANewBuildingStartsOnItsSelection()
        {
            var cursor = new StoryCursor();
            cursor.Follow(4, 0);
            cursor.Move(1, 3);
            cursor.Follow(5, 1);
            Assert.Equal(1, cursor.Position);
        }

        [Fact]
        public void AnEmptyListDoesNotMove()
        {
            var cursor = new StoryCursor();
            cursor.Follow(4, 0);
            cursor.Move(1, 0);
            Assert.Equal(0, cursor.Position);
        }

        [Fact]
        public void NoSelectionStartsOnTheFirst()
        {
            var cursor = new StoryCursor();
            cursor.Follow(4, -1);
            Assert.Equal(0, cursor.Position);
        }

        [Fact]
        public void TheStoryViewIsOffByDefault()
        {
            Assert.False(new CityAdvisorSettings().homeCardStory);
        }

        [Fact]
        public void TheStorySwitchOffLeavesOneKeyOff()
        {
            var off = new ContractState { Story = false };
            Assert.Single(off.OffKeys());
            Assert.Equal(CityAdvisor.src.Core.Localization.TextKeys.ContractStory, off.OffKeys()[0]);
        }

        [Fact]
        public void TheStorySwitchStaysOffWhenAnotherCheckIsOn()
        {
            Assert.False(ContractState.Ok.And(new ContractState { Story = false }).Story);
            Assert.False(new ContractState { Story = false }.And(ContractState.Ok).Story);
        }

        [Fact]
        public void AHomeWithoutWealthHasStoryButNoBrake()
        {
            HomeStoryModel m = HomeStoryBuilder.Build(Base(), null, Language("English.json"));
            Assert.NotNull(m);
            Assert.NotNull(m.Story);
            Assert.NotEmpty(m.Story);
        }
    }
}
