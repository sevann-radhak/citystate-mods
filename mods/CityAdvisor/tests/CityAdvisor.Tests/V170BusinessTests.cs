using System.Linq;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.7.0 C7: the productivity line of a business (design C3, C4, C6). Pure.</summary>
    public class V170BusinessTests
    {
        private static TextFormatter English() => new(new TestData.DictionarySource(LocFiles.Load("English.json")));

        /// <summary>A business with every number at 50, full labour supply, and a workforce the formula gives (M × T = 51.75).</summary>
        private static BusinessFacts Base() => new BusinessFacts
        {
            Workers = 10,
            Jobs = 20,
            Productivity = 80,
            UtilityMultiplier = 1,
            LaborSupply = 100,
            Education = 50,
            WageAffordability = 50,
            Quality = 50,
            Cost = 50,
            Tax = 50,
            Environment = 50,
            Rent = 50,
            Security = 50,
            DeliverySeconds = 400,
            Workforce = 51.75,
        };

        [Fact]
        public void TheScoreIsTheProductivityTimesTheUtilities()
        {
            Assert.Equal(80, BusinessProductivity.Score(Base()));
            BusinessFacts half = Base();
            half.UtilityMultiplier = 0.5;
            Assert.Equal(40, BusinessProductivity.Score(half));
        }

        [Fact]
        public void WithNoWorkersTheScoreIsZeroAndTheBrakeIsNoWorkers()
        {
            BusinessFacts f = Base();
            f.Workers = 0;
            Assert.Equal(0, BusinessProductivity.Score(f));
            Assert.Equal(BusinessBrake.NoWorkers, BusinessProductivity.MainBrake(f).Value.Brake);
        }

        [Fact]
        public void EducationIsTheMainBrakeOfTheBaseBusiness()
        {
            // 0.2695 × (100 − 50) × 1 = 13.475
            BusinessLoss? main = BusinessProductivity.MainBrake(Base());
            Assert.Equal(BusinessBrake.Education, main.Value.Brake);
            Assert.Equal(13.475, main.Value.Points, 3);
        }

        [Fact]
        public void EmptyJobsAreTheMainBrakeWithNoWorkersInTheSupply()
        {
            BusinessFacts f = Base();
            f.LaborSupply = 0;   // T = 0: the education, quality and tax brakes are gone, the empty jobs take all the M
            f.Workforce = 0;
            Assert.Equal(BusinessBrake.Jobs, BusinessProductivity.MainBrake(f).Value.Brake);
        }

        [Fact]
        public void UtilitiesAreTheMainBrakeWhenTheyCutHalfTheScore()
        {
            BusinessFacts f = Base();
            f.UtilityMultiplier = 0.5;   // (1 − 0.5) × 80 = 40 points
            Assert.Equal(BusinessBrake.Utilities, BusinessProductivity.MainBrake(f).Value.Brake);
        }

        [Fact]
        public void DeliveryTakesThirtyPointsAtTwoThousandSeconds()
        {
            BusinessFacts f = Base();
            f.DeliverySeconds = 2000;   // clamp01(1600 / 1600) × 30 = 30
            Assert.Equal(BusinessBrake.Delivery, BusinessProductivity.MainBrake(f).Value.Brake);
        }

        [Fact]
        public void NoBrakeIsShownBelowTwoPoints()
        {
            BusinessFacts f = Base();
            f.Education = 98;   // 0.2695 × 2 × 1 = 0.539 points: below 2
            f.Quality = 100;
            f.Tax = 100;
            f.Environment = 100;
            f.Rent = 100;
            f.Security = 100;
            Assert.Null(BusinessProductivity.MainBrake(f));
        }

        [Fact]
        public void TheSelfCheckAgreesWithinOnePoint()
        {
            Assert.True(BusinessProductivity.SelfCheckAgrees(Base()));
            BusinessFacts off = Base();
            off.Workforce = 60;   // 51.75 against 60: more than one point apart
            Assert.False(BusinessProductivity.SelfCheckAgrees(off));
        }

        [Fact]
        public void TheBlockHasTheScoreTheBrakeTheFixAndTheNote()
        {
            string block = BusinessTexts.Block(Base(), English(), showBrake: true);
            string[] lines = block.Split('\n');
            Assert.Equal("Productivity: 80 of 100", lines[0]);
            Assert.Equal("Main blocker: education of the workers (−13 points)", lines[1]);
            Assert.Equal("Add school places near their homes.", lines[2]);
            Assert.Equal("Low productivity does not stop growth. It lowers the tax income from this business.", lines[3]);
        }

        /// <summary>The shop of the game test: the surroundings take more than the education, and the game's panel names the education.</summary>
        private static BusinessFacts Shop()
        {
            BusinessFacts f = Base();
            f.Productivity = 66;
            f.Education = 67;     // 0.2695 × 33 = 8.9
            f.Quality = 80;
            f.Tax = 80;
            f.Environment = 40;   // 0.2 × 60 = 12
            f.Security = 80;
            f.Rent = 80;
            f.GameHindrance = 0;
            return f;
        }

        [Fact]
        public void TheCauseOfTheGamesPanelIsSaidWhenItIsAnotherOne()
        {
            string[] lines = BusinessTexts.Block(Shop(), English(), showBrake: true).Split('\n');
            Assert.Equal("Main blocker: surroundings (−12 points)", lines[1]);
            Assert.Equal("The game's panel names education of the workers (−9 points): it only compares education, quality of life and taxes.", lines[3]);
        }

        [Fact]
        public void TheCauseOfTheGamesPanelIsNotSaidTwice()
        {
            BusinessFacts same = Base();
            same.Productivity = 60;
            same.GameHindrance = 0;
            Assert.Null(BusinessProductivity.OtherGameCause(same));   // Both say education
            BusinessFacts good = Shop();
            good.Productivity = 80;
            Assert.Null(BusinessProductivity.OtherGameCause(good));   // From 80 the game names no cause
            BusinessFacts unknown = Shop();
            unknown.GameHindrance = 7;
            Assert.Null(BusinessProductivity.OtherGameCause(unknown));
            BusinessFacts empty = Shop();
            empty.Workers = 0;
            Assert.Null(BusinessProductivity.OtherGameCause(empty));
        }

        [Fact]
        public void TheGamesCauseIsHiddenWithTheBrake()
        {
            Assert.Equal(2, BusinessTexts.Block(Shop(), English(), showBrake: false).Split('\n').Length);
        }

        [Fact]
        public void HidingTheBrakeLeavesTheNumberAndTheNote()
        {
            string[] lines = BusinessTexts.Block(Base(), English(), showBrake: false).Split('\n');
            Assert.Equal(2, lines.Length);
            Assert.Equal("Productivity: 80 of 100", lines[0]);
        }

        [Fact]
        public void BelowZeroTheNoteAboutGrowthIsNotTrue()
        {
            BusinessFacts f = Base();
            f.Productivity = -3;
            string[] lines = BusinessTexts.Block(f, English(), showBrake: false).Split('\n');
            Assert.Equal(new[] { "Productivity: 0 of 100" }, lines);
        }

        [Fact]
        public void NoWorkersHasItsOwnLine()
        {
            BusinessFacts f = Base();
            f.Workers = 0;
            string[] lines = BusinessTexts.Block(f, English(), showBrake: true).Split('\n');
            Assert.Equal("Productivity: 0 of 100", lines[0]);
            Assert.Equal("No workers. Check the route from homes to this place.", lines[1]);
        }

        [Fact]
        public void EveryBusinessKeyIsInEnglishAndTheRetiredNoteIsGone()
        {
            var english = LocFiles.Load("English.json");
            foreach (string key in BusinessKeys.All)
            {
                Assert.True(english.ContainsKey(key), key);
            }
            Assert.False(english.ContainsKey("cityadvisor.lotCheck.noteBusiness"));
        }

        [Fact]
        public void EveryLanguageHasTheBusinessKeys()
        {
            foreach (string file in LocFiles.AllFiles())
            {
                var texts = LocFiles.Load(file);
                Assert.True(BusinessKeys.All.All(texts.ContainsKey), file);
                Assert.False(texts.ContainsKey("cityadvisor.lotCheck.noteBusiness"), file);
            }
        }
    }
}
