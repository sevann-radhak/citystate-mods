using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7: "rebuilt" is hidden without Fire Department. No game types.</summary>
    public class HiddenRebuiltTests
    {
        [Fact]
        public void Comebacks_can_be_all_gold_when_rebuilt_is_hidden()
        {
            ChallengeCatalog catalog = ChallengeCatalog.Parse(
                File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "base.json")), Metric.Known);
            var state = new CityState();
            foreach (ChallengeDefinition def in catalog.Challenges.Where(d => d.Chapter == "comebacks" && d.Metric != Metric.RebuiltLots))
                state.Medals[def.Id] = new MedalRecord { ChallengeId = def.Id, Level = MedalLevel.Gold, Month = 10 };
            var engine = new ChallengeEngine(catalog, state, null);

            Assert.Equal(4, state.Medals.Count);
            Assert.False(engine.IsChapterAllGold("comebacks"));
            Assert.True(engine.IsChapterAllGold("comebacks", def => def.Metric != Metric.RebuiltLots));
        }
    }
}
