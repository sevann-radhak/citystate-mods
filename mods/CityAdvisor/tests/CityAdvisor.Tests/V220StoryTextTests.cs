using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.2.0 block 2: the story sentences, their choice, and the 14 language files.</summary>
    public class V220StoryTextTests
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

        private static TextFormatter English()
        {
            return new TextFormatter(new DictionarySource(LocFiles.Load("English.json")));
        }

        /// <summary>The home of the three design examples: its own trip is the main blocker, unless stated otherwise.</summary>
        private static HomeWealthInput Home(HomeClass c, float gameWealth, float commuteSeconds = 2000f)
        {
            return new HomeWealthInput
            {
                Class = c, GameWealth = gameWealth, Productivity = 100f, TaxScore = 100f, HomeValue = 50f,
                PropertyRent = 0f, CommuteSeconds = commuteSeconds,
            };
        }

        // ---------- The three examples of the design (English) ----------

        [Fact]
        public void ExampleOneIndustryCarJamAndFullPrimary()
        {
            var input = new HomeStoryInput
            {
                Name = "Ana", Members = 3, WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Industry, Trip = StoryTrip.Car,
                TripSeconds = 1260f, FreeSeconds = 780f, PrimaryLot = 4, PrimaryUsage = 120f, HighSchoolLot = 5, HighSchoolUsage = 80f,
                Class = HomeClass.Low,
            };

            var m = HomeStoryBuilder.Build(input, Home(HomeClass.Low, 10f), English());

            Assert.Equal("This household works in industry. The trip is by car: 21 min, and 8 min of it is traffic. "
                + "The elementary school of its building is full, so it teaches less well.", m.Story);
            Assert.Equal("What holds it back:", m.OutcomeLabel);
            Assert.Equal("the long trip takes wealth away. A job closer to home or a useful bus would help.", m.Outcome);
        }

        [Fact]
        public void ExampleTwoNoJobWithPrimaryButNoHigh()
        {
            var input = new HomeStoryInput
            {
                Name = "Luis", Members = 2, WorkingMembers = 2, WorkLot = -1, Trip = StoryTrip.Unknown,
                PrimaryLot = 4, PrimaryUsage = 50f, HighSchoolLot = -1, Class = HomeClass.Low,
            };

            var m = HomeStoryBuilder.Build(input, null, English());

            Assert.Equal("This household has no job. Its building has an elementary school, but no high school.", m.Story);
            Assert.Equal("What holds it back:", m.OutcomeLabel);
            Assert.Equal("with no job, no income comes in. It needs open jobs that it can reach.", m.Outcome);
        }

        [Fact]
        public void ExampleThreeMiddleReadyOfficeWalkTwoSchools()
        {
            var input = new HomeStoryInput
            {
                Name = "Eva", Members = 2, WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Office, Trip = StoryTrip.Walk,
                TripSeconds = 540f, FreeSeconds = 540f, PrimaryLot = 4, PrimaryUsage = 80f, HighSchoolLot = 5, HighSchoolUsage = 80f,
                Class = HomeClass.Middle,
            };

            var m = HomeStoryBuilder.Build(input, Home(HomeClass.Middle, 75f), English());

            Assert.Equal("This household works in an office. The trip is on foot: 9 min. "
                + "Its building has an elementary school and a high school, and neither is full.", m.Story);
            Assert.Equal("Its future:", m.OutcomeLabel);
            Assert.Equal("the building already has enough wealth for high income. The city and the zone must still allow it.", m.Outcome);
        }

        // ---------- Choice of sentences ----------

        [Fact]
        public void ZeroWorkersWithAJobStillSaysTheWorkAndTheTrip()
        {
            var input = new HomeStoryInput { Name = "A", WorkingMembers = 0, WorkLot = 9, Place = StoryPlace.Shop, Trip = StoryTrip.Car, TripSeconds = 600f, PrimaryLot = -1, HighSchoolLot = -1 };
            var m = HomeStoryBuilder.Build(input, null, English());
            Assert.StartsWith(English().Get(StoryKeys.WorkShop), m.Story);
            Assert.Contains(English().Get(StoryKeys.TripCar, 10), m.Story);
            Assert.DoesNotContain(English().Get(StoryKeys.WorkNone), m.Story);
        }

        [Fact]
        public void BusTripAndBuildingCommuteBrake()
        {
            var input = new HomeStoryInput
            {
                Name = "B", Members = 2, WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Office, Trip = StoryTrip.Bus,
                TripSeconds = 300f, PrimaryLot = -1, HighSchoolLot = -1, Class = HomeClass.Low,
            };
            var m = HomeStoryBuilder.Build(input, Home(HomeClass.Low, 10f, commuteSeconds: 2000f), English());
            Assert.Contains("The trip is by bus: 5 min.", m.Story);
            Assert.Equal("the average trip from its building is long and takes wealth away.", m.Outcome);
        }

        [Fact]
        public void UnknownTripSecondsSaysNoTripSentence()
        {
            var input = new HomeStoryInput { Name = "C", WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Fire, Trip = StoryTrip.Car, PrimaryLot = -1, HighSchoolLot = -1 };
            var m = HomeStoryBuilder.Build(input, null, English());
            Assert.Equal("This household works for the fire department. Its building has no elementary school and no high school.", m.Story);
        }

        [Fact]
        public void UnknownSchoolUseSaysNothingAboutSchools()
        {
            var input = new HomeStoryInput { Name = "D", WorkingMembers = 0, PrimaryLot = 4, PrimaryUsage = null, HighSchoolLot = 5, HighSchoolUsage = 50f };
            var m = HomeStoryBuilder.Build(input, null, English());
            Assert.Equal("This household has no job.", m.Story);
        }

        [Fact]
        public void NullHomeGivesNoOutcome()
        {
            var input = new HomeStoryInput { Name = "E", WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Shop, Trip = StoryTrip.Unknown, PrimaryLot = -1, HighSchoolLot = -1 };
            var m = HomeStoryBuilder.Build(input, null, English());
            Assert.Null(m.Outcome);
            Assert.Null(m.OutcomeLabel);
        }

        [Fact]
        public void NullInputGivesNull()
        {
            Assert.Null(HomeStoryBuilder.Build(null, null, English()));
        }

        [Fact]
        public void EmptyOptionalDataBuildsWithoutError()
        {
            var m = HomeStoryBuilder.Build(new HomeStoryInput(), null, English());
            Assert.NotNull(m);
            Assert.NotNull(m.Title);
        }

        [Fact]
        public void SchoolLotIsThePrimaryThenTheHighSchool()
        {
            var both = HomeStoryBuilder.Build(new HomeStoryInput { PrimaryLot = 4, HighSchoolLot = 5 }, null, English());
            var onlyHigh = HomeStoryBuilder.Build(new HomeStoryInput { PrimaryLot = -1, HighSchoolLot = 5 }, null, English());
            Assert.Equal(4, both.SchoolLot);
            Assert.Equal(5, onlyHigh.SchoolLot);
        }

        // ---------- The 14 language files ----------

        [Fact]
        public void EveryLanguageHasTheStoryKeysWithTheSamePlaceholders()
        {
            Dictionary<string, string> english = LocFiles.Load("English.json");
            foreach (string file in AllLanguages)
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in StoryKeys.Keys)
                {
                    Assert.True(texts.ContainsKey(key), file + " has no " + key);
                    Assert.Equal(Placeholders(english[key]), Placeholders(texts[key]));
                }
            }
        }

        [Fact]
        public void EnglishAndSpanishSentencesAreAtMost25Words()
        {
            foreach (string file in new[] { "English.json", "Spanish.json" })
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in StoryKeys.Keys)
                {
                    int words = texts[key].Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length;
                    Assert.True(words <= 25, file + " " + key + " has " + words + " words");
                }
            }
        }

        [Fact]
        public void NoStorySentenceMentionsFamilyOrChildren()
        {
            var forbidden = new Regex(@"\b(familia|hijos?|family|children|child)\b", RegexOptions.IgnoreCase);
            foreach (string file in new[] { "English.json", "Spanish.json" })
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in StoryKeys.Keys)
                {
                    Assert.False(forbidden.IsMatch(texts[key]), file + " " + key);
                }
            }
        }

        // ---------- Corrections of block 2 (review of the design thread) ----------

        private static TextFormatter Spanish()
        {
            return new TextFormatter(new DictionarySource(LocFiles.Load("Spanish.json")));
        }

        private static HomeStoryInput WorkingHome(StoryPlace place = StoryPlace.Shop, StoryTrip trip = StoryTrip.Unknown, float? seconds = null)
        {
            return new HomeStoryInput
            {
                Name = "F", Members = 2, WorkingMembers = 1, WorkLot = 9, Place = place, Trip = trip, TripSeconds = seconds,
                PrimaryLot = -1, HighSchoolLot = -1, Class = HomeClass.Low,
            };
        }

        [Fact]
        public void OwnTripIsNotReadWhenTheGameGivesNoBusLine()
        {
            // 10 000 s is the game's value for a line without buses: it is not the household's own commute.
            var m = HomeStoryBuilder.Build(WorkingHome(StoryPlace.Office, StoryTrip.Car, 10000f), Home(HomeClass.Low, 10f), English());
            Assert.DoesNotContain("The trip is", m.Story);
            Assert.Equal("the average trip from its building is long and takes wealth away.", m.Outcome);
        }

        [Fact]
        public void OwnTripIsNotReadWhenNoWorkerIsCounted()
        {
            var input = WorkingHome(StoryPlace.Office, StoryTrip.Car, 600f) with { WorkingMembers = 0 };
            var m = HomeStoryBuilder.Build(input, Home(HomeClass.Low, 10f), English());
            Assert.Equal("the average trip from its building is long and takes wealth away.", m.Outcome);
        }

        [Fact]
        public void JobLotIsMinusOneOnlyWithoutAJob()
        {
            Assert.Equal(9, HomeStoryBuilder.Build(WorkingHome() with { WorkingMembers = 0 }, null, English()).WorkLot);
            Assert.Equal(-1, HomeStoryBuilder.Build(WorkingHome() with { WorkLot = -1 }, null, English()).WorkLot);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void WithAJobTheStoryNeverSaysItHasNoJob(int workers)
        {
            var m = HomeStoryBuilder.Build(WorkingHome() with { WorkingMembers = workers }, Home(HomeClass.Low, 10f), English());
            Assert.DoesNotContain(English().Get(StoryKeys.WorkNone), m.Story);
        }

        [Fact]
        public void NoJobAndNoWorkerCountedHoldsBackByTheBuildingNotByTheJob()
        {
            var input = WorkingHome() with { WorkingMembers = 0, WorkLot = -1, Place = null, Trip = StoryTrip.Unknown };
            var m = HomeStoryBuilder.Build(input, Home(HomeClass.Low, 10f), English());
            Assert.StartsWith(English().Get(StoryKeys.WorkNone), m.Story);
            Assert.NotEqual(English().Get(StoryKeys.BrakeNoJob), m.Outcome);
            Assert.Equal(English().Get(StoryKeys.BrakeCommuteBuilding), m.Outcome);
        }

        [Fact]
        public void KeyChangesWhenPositionCountJobOrSchoolChanges()
        {
            var baseInput = WorkingHome() with { Position = 1, Count = 5, PrimaryLot = 4, PrimaryUsage = 50f, HighSchoolLot = 5, HighSchoolUsage = 50f };
            string key = HomeStoryBuilder.Build(baseInput, null, English()).Key;

            Assert.NotEqual(key, HomeStoryBuilder.Build(baseInput with { Position = 2 }, null, English()).Key);
            Assert.NotEqual(key, HomeStoryBuilder.Build(baseInput with { Count = 6 }, null, English()).Key);
            Assert.NotEqual(key, HomeStoryBuilder.Build(baseInput with { WorkLot = 10 }, null, English()).Key);
            Assert.NotEqual(key, HomeStoryBuilder.Build(baseInput with { PrimaryLot = 7 }, null, English()).Key);
        }

        [Fact]
        public void SpanishExampleOneIndustryCarJamAndFullPrimary()
        {
            var input = new HomeStoryInput
            {
                Name = "Ana", Members = 3, WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Industry, Trip = StoryTrip.Car,
                TripSeconds = 1260f, FreeSeconds = 780f, PrimaryLot = 4, PrimaryUsage = 120f, HighSchoolLot = 5, HighSchoolUsage = 80f,
                Class = HomeClass.Low,
            };
            var m = HomeStoryBuilder.Build(input, Home(HomeClass.Low, 10f), Spanish());

            Assert.Equal("Este hogar trabaja en la industria. El viaje es en coche: 21 min, y 8 min son de atasco. "
                + "La primaria de su edificio está llena, y así enseña peor.", m.Story);
            Assert.Equal("Qué lo frena:", m.OutcomeLabel);
            Assert.Equal("el viaje largo le quita riqueza. Un trabajo más cerca o un bus útil le ayudaría.", m.Outcome);
        }

        [Fact]
        public void SpanishExampleTwoNoJobWithPrimaryButNoHigh()
        {
            var input = new HomeStoryInput
            {
                Name = "Luis", Members = 2, WorkingMembers = 2, WorkLot = -1, Trip = StoryTrip.Unknown,
                PrimaryLot = 4, PrimaryUsage = 50f, HighSchoolLot = -1, Class = HomeClass.Low,
            };
            var m = HomeStoryBuilder.Build(input, null, Spanish());

            Assert.Equal("Este hogar no tiene trabajo. Su edificio tiene primaria, pero no secundaria.", m.Story);
            Assert.Equal("Qué lo frena:", m.OutcomeLabel);
            Assert.Equal("sin trabajo no entran ingresos. Necesita puestos libres a los que pueda llegar.", m.Outcome);
        }

        [Fact]
        public void SpanishExampleThreeMiddleReadyOfficeWalkTwoSchools()
        {
            var input = new HomeStoryInput
            {
                Name = "Eva", Members = 2, WorkingMembers = 1, WorkLot = 9, Place = StoryPlace.Office, Trip = StoryTrip.Walk,
                TripSeconds = 540f, FreeSeconds = 540f, PrimaryLot = 4, PrimaryUsage = 80f, HighSchoolLot = 5, HighSchoolUsage = 80f,
                Class = HomeClass.Middle,
            };
            var m = HomeStoryBuilder.Build(input, Home(HomeClass.Middle, 75f), Spanish());

            Assert.Equal("Este hogar trabaja en una oficina. El viaje es a pie: 9 min. "
                + "Su edificio tiene primaria y secundaria, y ninguna está llena.", m.Story);
            Assert.Equal("Su futuro:", m.OutcomeLabel);
            Assert.Equal("la riqueza del edificio ya basta para la renta alta. Falta que la ciudad y la zona lo permitan.", m.Outcome);
        }

        [Theory]
        [InlineData(StoryPlace.Shop, StoryKeys.WorkShop)]
        [InlineData(StoryPlace.Office, StoryKeys.WorkOffice)]
        [InlineData(StoryPlace.Industry, StoryKeys.WorkIndustry)]
        [InlineData(StoryPlace.Education, StoryKeys.WorkEducation)]
        [InlineData(StoryPlace.Hospital, StoryKeys.WorkHospital)]
        [InlineData(StoryPlace.Police, StoryKeys.WorkPolice)]
        [InlineData(StoryPlace.Fire, StoryKeys.WorkFire)]
        [InlineData(StoryPlace.PublicService, StoryKeys.WorkPublic)]
        public void EachPlaceSaysItsSentence(StoryPlace place, string key)
        {
            var m = HomeStoryBuilder.Build(WorkingHome(place), null, English());
            Assert.StartsWith(English().Get(key), m.Story);
        }

        [Theory]
        [InlineData(StoryTrip.Car, 600f, StoryKeys.TripCar)]
        [InlineData(StoryTrip.Walk, 540f, StoryKeys.TripWalk)]
        [InlineData(StoryTrip.Bus, 300f, StoryKeys.TripBus)]
        [InlineData(StoryTrip.Rail, 900f, StoryKeys.TripRail)]
        [InlineData(StoryTrip.Ferry, 900f, CityAdvisor.src.Core.Transit.FerryKeys.Story)]
        [InlineData(StoryTrip.CableCar, 900f, CityAdvisor.src.Core.Transit.CableKeys.Story)]          // 2.5.1
        [InlineData(StoryTrip.FerryOrCable, 900f, CityAdvisor.src.Core.Transit.FerryKeys.StoryEither)]
        [InlineData(StoryTrip.OtherLine, 900f, CityAdvisor.src.Core.Transit.OtherLineKeys.Story)]
        public void EachTripModeSaysItsSentence(StoryTrip trip, float seconds, string key)
        {
            var m = HomeStoryBuilder.Build(WorkingHome(StoryPlace.Office, trip, seconds), null, English());
            int minutes = (int)System.Math.Round(seconds / 60f, System.MidpointRounding.AwayFromZero);
            Assert.Contains(English().Get(key, minutes), m.Story);
        }

        [Theory]
        [InlineData(-1, null, 4, 50f, StoryKeys.SchoolNoPrimary)]
        [InlineData(4, 50f, 5, 120f, StoryKeys.SchoolHighFull)]
        [InlineData(4, 120f, 5, 120f, StoryKeys.SchoolBothFull)]
        public void MoreSchoolCasesSayTheirSentence(int primaryLot, float? primaryUse, int highLot, float highUse, string key)
        {
            var input = WorkingHome() with { PrimaryLot = primaryLot, PrimaryUsage = primaryUse, HighSchoolLot = highLot, HighSchoolUsage = highUse };
            var m = HomeStoryBuilder.Build(input, null, English());
            Assert.Contains(English().Get(key), m.Story);
        }

        [Theory]
        [InlineData("unemployed", StoryKeys.BrakeUnemployed)]
        [InlineData("weakJobs", StoryKeys.BrakeWeakJobs)]
        [InlineData("health", StoryKeys.BrakeHealth)]
        [InlineData("land", StoryKeys.BrakeLand)]
        [InlineData("building", StoryKeys.BrakeBuilding)]
        [InlineData("taxes", StoryKeys.BrakeTaxes)]
        [InlineData("none", StoryKeys.BrakeNone)]
        public void EachBlockerSaysItsSentence(string which, string key)
        {
            HomeWealthInput home = which switch
            {
                "unemployed" => new HomeWealthInput { Class = HomeClass.Low, GameWealth = 10f, Productivity = 0f, TaxScore = 60f, HomeValue = 50f, Workers = 2, Employed = 0 },
                "weakJobs" => new HomeWealthInput { Class = HomeClass.Low, GameWealth = 10f, Productivity = 20f, TaxScore = 60f, HomeValue = 50f, Workers = 2, Employed = 2 },
                "health" => new HomeWealthInput { Class = HomeClass.Low, GameWealth = 10f, Productivity = 100f, TaxScore = 100f, HomeValue = 50f, HealthcareCost = 100f },
                "land" => new HomeWealthInput { Class = HomeClass.Low, GameWealth = 10f, Productivity = 100f, TaxScore = 100f, HomeValue = 0f, LandAffordable = 0f },
                "building" => new HomeWealthInput { Class = HomeClass.Low, GameWealth = 10f, Productivity = 100f, TaxScore = 100f, HomeValue = 0f, LandAffordable = 100f, BuildingAffordable = 0f },
                "taxes" => new HomeWealthInput { Class = HomeClass.Low, GameWealth = 10f, Productivity = 100f, TaxScore = 60f, HomeValue = 50f },
                _ => new HomeWealthInput { Class = HomeClass.Low, GameWealth = 10f, Productivity = 100f, TaxScore = 100f, PropertyRent = 80f, HomeValue = 50f },
            };
            var m = HomeStoryBuilder.Build(WorkingHome(), home, English());
            Assert.Equal(English().Get(key), m.Outcome);
        }

        [Fact]
        public void ReadyMiddleSaysItsSentenceWithItsLabel()
        {
            var home = new HomeWealthInput { Class = HomeClass.Low, GameWealth = 50f, TaxScore = 60f, HomeValue = 50f };
            var m = HomeStoryBuilder.Build(WorkingHome(), home, English());
            Assert.Equal("Its future:", m.OutcomeLabel);
            Assert.Equal(English().Get(StoryKeys.ReadyMiddle), m.Outcome);
        }

        private static string Placeholders(string text)
        {
            return string.Join(",", Regex.Matches(text, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v));
        }
    }
}
