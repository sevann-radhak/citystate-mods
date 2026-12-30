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
    /// <summary>2.2.0 block 3: the story view of the home card, its redraw key, the cursor, the hold after the buttons, the switches and the 2.1 failures.</summary>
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

        /// <summary>The redraw key of the card for these data, in English.</summary>
        private static string KeyWith(HomeStoryInput input, HomeWealthInput home, string now = "Walking to work.", bool open = true, string tabs = "Wealth/Story")
        {
            var view = new HomeStoryView(HomeStoryBuilder.Build(input, home, Language("English.json")), open, now);
            return HomeStoryView.CardKey(view, "wealth-1", tabs);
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

        // ---------- C1 (2.1 failures): raw data, text size, redraw ----------

        [Fact]
        public void NoRawDataOrKeysOnTheCardInAnyLanguage()
        {
            var forbidden = new[]
            {
                new Regex(@"\w+ \{ \w+ ="), new Regex(@"MoneyArg"), new Regex(@"\{\d\}"), new Regex(@"cityadvisor\."),
                new Regex(@"NaN"), new Regex(@"Infinity"), new Regex(@"10000"), new Regex(@"10,000"), new Regex(@"  "),
            };
            var places = new[] { StoryPlace.Shop, StoryPlace.Office, StoryPlace.Industry, StoryPlace.Education, StoryPlace.Hospital, StoryPlace.Police, StoryPlace.Fire, StoryPlace.PublicService };
            var trips = new[] { StoryTrip.Car, StoryTrip.Walk, StoryTrip.Bus, StoryTrip.Rail, StoryTrip.Ferry, StoryTrip.CableCar, StoryTrip.FerryOrCable, StoryTrip.OtherLine };   // 2.5.1: three new trips

            // Work: every place and trip; no job; nobody works; a trip of 10 000 s (no line); the seven school cases.
            var inputs = new List<HomeStoryInput>();
            foreach (StoryPlace place in places)
            {
                foreach (StoryTrip trip in trips)
                {
                    inputs.Add(Base() with { Place = place, Trip = trip, TripSeconds = 1260f, FreeSeconds = 780f });
                }
            }
            inputs.Add(Base() with { WorkingMembers = 2, WorkLot = -1, Place = null, Trip = StoryTrip.Unknown, TripSeconds = null, FreeSeconds = null });
            inputs.Add(Base() with { WorkingMembers = 0, WorkLot = -1, Place = null, Trip = StoryTrip.Unknown, TripSeconds = null, FreeSeconds = null });
            inputs.Add(Base() with { Trip = StoryTrip.Bus, TripSeconds = 10000f, FreeSeconds = null });
            inputs.Add(Base() with { PrimaryLot = -1, HighSchoolLot = -1 });
            inputs.Add(Base() with { PrimaryLot = -1, HighSchoolLot = 5, HighSchoolUsage = 40f });
            inputs.Add(Base() with { PrimaryLot = 4, PrimaryUsage = 40f, HighSchoolLot = -1 });
            inputs.Add(Base() with { PrimaryUsage = 40f, HighSchoolUsage = 40f });
            inputs.Add(Base() with { PrimaryUsage = 120f, HighSchoolUsage = 40f });
            inputs.Add(Base() with { PrimaryUsage = 40f, HighSchoolUsage = 120f });
            inputs.Add(Base() with { PrimaryUsage = 120f, HighSchoolUsage = 120f });

            // Brakes: each home that the Wealth view can read, plus no home at all.
            var homes = new List<HomeWealthInput>
            {
                Home(HomeClass.Low, 10f), Home(HomeClass.Middle, 60f), Home(HomeClass.High, 90f), null,
                Home(HomeClass.Low, 10f) with { Productivity = 0f, TaxScore = 0f },
                Home(HomeClass.Low, 10f, 10000f),
                Home(HomeClass.Middle, 60f) with { PropertyRent = 100f },
            };

            foreach (string file in AllLanguages)
            {
                TextFormatter text = Language(file);
                foreach (HomeStoryInput input in inputs)
                {
                    foreach (HomeWealthInput home in homes)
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

        [Fact]
        public void TheStoryIsWrappedAtFullSizeAndNeverShrunk()
        {
            string card = SourceOf("UI/HomeCard.cs");
            string story = MethodOf(card, "private float Story(", "private void StepButton(");
            Assert.DoesNotContain("ServicePanel.Text(", story);

            // Every size given to the story's lines and buttons is 26 or more.
            MatchCollection sizes = Regex.Matches(story, @"(Inner|titleWidth|Inner - 120f|label, )\D*?,\s*(\d+)\s*,");
            Assert.True(sizes.Count >= 5, "Expected the sizes of the story lines, found " + sizes.Count);
            foreach (Match m in sizes)
            {
                Assert.True(int.Parse(m.Groups[2].Value) >= 26, "Size below 26: " + m.Value);
            }

            // The label of a button is measured in bold, as it is drawn.
            Assert.Contains("Wide(\"<b>\" + label + \"</b>\", 28)", story);

            // The wrapped text does not shrink.
            string wrapped = MethodOf(card, "private float Wrapped(", "private float Wide(");
            Assert.Contains("enableAutoSizing = false", wrapped);
        }

        [Theory]
        [InlineData("Title")]
        [InlineData("Members")]
        [InlineData("Class")]
        [InlineData("Place")]
        [InlineData("WorkLot")]
        [InlineData("TripMode")]
        [InlineData("Minutes")]
        [InlineData("Jam")]
        [InlineData("Primary")]
        [InlineData("PrimaryLot")]
        [InlineData("HighSchool")]
        [InlineData("HighSchoolFull")]
        [InlineData("Brake")]
        [InlineData("Position")]
        [InlineData("Count")]
        [InlineData("Now")]
        [InlineData("ViewOpen")]
        [InlineData("Tabs")]
        public void OneChangeRedrawsTheCard(string change)
        {
            HomeStoryInput input = Base();
            HomeWealthInput home = Home(HomeClass.Low, 10f);
            string before = KeyWith(input, home);
            HomeStoryInput changed = input;
            string now = "Walking to work.";
            bool open = true;
            string tabs = "Wealth/Story";
            switch (change)
            {
                case "Title": changed = input with { Name = "Bea" }; break;
                case "Members": changed = input with { Members = 4 }; break;
                case "Class": changed = input with { Class = HomeClass.Middle }; break;
                case "Place": changed = input with { Place = StoryPlace.Office }; break;
                case "WorkLot": changed = input with { WorkLot = 12 }; break;
                case "TripMode": changed = input with { Trip = StoryTrip.Walk }; break;
                case "Minutes": changed = input with { TripSeconds = 1800f }; break;
                case "Jam": changed = input with { FreeSeconds = 300f }; break;
                case "Primary": changed = input with { PrimaryUsage = 40f }; break;
                case "PrimaryLot": changed = input with { PrimaryLot = -1 }; break;
                case "HighSchool": changed = input with { HighSchoolLot = -1 }; break;
                case "HighSchoolFull": changed = input with { HighSchoolUsage = 120f }; break;
                case "Brake": home = home with { Productivity = 0f, TaxScore = 0f }; break;
                case "Position": changed = input with { Position = 1 }; break;
                case "Count": changed = input with { Count = 3 }; break;
                case "Now": now = "At work."; break;
                case "ViewOpen": open = false; break;
                case "Tabs": tabs = "Riqueza/Historia"; break;
            }
            Assert.NotEqual(before, KeyWith(changed, home, now, open, tabs));
        }

        [Fact]
        public void TheSameDataGivesTheSameKey()
        {
            Assert.Equal(KeyWith(Base(), Home(HomeClass.Low, 10f)), KeyWith(Base(), Home(HomeClass.Low, 10f)));
        }

        // ---------- C2 and the rules ----------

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
        public void ResetStartsAgainOnTheHouseholdOfTheGame()
        {
            var cursor = new StoryCursor();
            cursor.Follow(4, 0);
            cursor.Move(1, 3);
            cursor.Reset();
            cursor.Follow(4, 0);
            Assert.Equal(0, cursor.Position);
        }

        // ---------- C1: the card stays after "See workplace" or "See school" ----------

        // The window is counted in frames: a stall of the game is one long frame, so seconds would close the card too early.

        [Fact]
        public void WithoutAButtonTheGamesPanelClosingClosesTheCard()
        {
            var hold = new HomeCardHold();
            Assert.Equal(-1, hold.Resolve(-1, 0));
        }

        [Fact]
        public void AfterAButtonTheCardStaysWhenThePanelCloses()
        {
            var hold = new HomeCardHold();
            hold.Start(4, 0);
            Assert.Equal(4, hold.Resolve(4, 0));
            Assert.Equal(4, hold.Resolve(-1, 1));
            Assert.True(hold.Active);
            Assert.Equal(4, hold.Resolve(-1, 10));
        }

        [Fact]
        public void APanelOpenForLongerThanTheWindowAndThenClosedByThePlayerClosesTheCard()
        {
            var hold = new HomeCardHold();
            hold.Start(4, 0);
            Assert.Equal(4, hold.Resolve(4, 1));
            Assert.Equal(4, hold.Resolve(4, 120));
            Assert.Equal(-1, hold.Resolve(-1, 121));
        }

        [Fact]
        public void AStallDoesNotCloseTheCard()
        {
            var hold = new HomeCardHold();
            hold.Start(4, 100);
            Assert.Equal(4, hold.Resolve(-1, 101));
            Assert.True(hold.Active);
        }

        [Fact]
        public void ThePanelClosingAtTheLastFrameOfTheWindowKeepsTheCard()
        {
            var hold = new HomeCardHold();
            hold.Start(4, 0);
            Assert.Equal(4, hold.Resolve(-1, 10));
        }

        [Fact]
        public void ThePanelClosingAfterTheWindowClosesTheCard()
        {
            var hold = new HomeCardHold();
            hold.Start(4, 0);
            Assert.Equal(-1, hold.Resolve(-1, 11));
        }

        [Fact]
        public void AnotherBuildingInTheGamePanelReplacesTheHeldCard()
        {
            var hold = new HomeCardHold();
            hold.Start(4, 0);
            Assert.Equal(4, hold.Resolve(-1, 1));
            Assert.Equal(7, hold.Resolve(7, 2));
            Assert.False(hold.Active);
        }

        [Fact]
        public void ASecondButtonAfterTheWindowKeepsTheHeldHome()
        {
            var hold = new HomeCardHold();
            hold.Start(4, 0);
            Assert.Equal(4, hold.Resolve(-1, 1));
            hold.Start(4, 100);
            Assert.Equal(4, hold.Resolve(-1, 101));
        }

        [Fact]
        public void ReleaseEndsTheHold()
        {
            var hold = new HomeCardHold();
            hold.Start(4, 0);
            hold.Release();
            Assert.Equal(-1, hold.Resolve(-1, 1));
        }

        // ---------- C4: the switches and the no-wealth case ----------

        [Fact]
        public void TheStoryViewIsOffByDefaultAndIsSavedAndRead()
        {
            var saved = new CityAdvisorSettings();
            Assert.False(saved.homeCardStory);

            saved.homeCardStory = true;
            var read = new CityAdvisorSettings();
            Assert.True(SettingsJson.TryRead(SettingsJson.Write(saved), read));
            Assert.True(read.homeCardStory);

            var fileWithoutIt = new CityAdvisorSettings();
            Assert.True(SettingsJson.TryRead("{\"homeCard\":true}", fileWithoutIt));
            Assert.False(fileWithoutIt.homeCardStory);
        }

        [Fact]
        public void TheStorySwitchOffLeavesOneKeyOff()
        {
            var off = new ContractState { Story = false };
            Assert.Single(off.OffKeys());
            Assert.Equal(TextKeys.ContractStory, off.OffKeys()[0]);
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
            Assert.NotEmpty(m.Story);
            Assert.Null(m.Outcome);
        }

        [Fact]
        public void WithoutAJobTheStoryStillSaysWhatHoldsItBack()
        {
            HomeStoryModel m = HomeStoryBuilder.Build(Base() with { WorkLot = -1, Place = null, Trip = StoryTrip.Unknown, TripSeconds = null, FreeSeconds = null }, null, Language("English.json"));
            Assert.NotNull(m.Outcome);
        }
    }
}
