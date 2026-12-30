using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7, step B3: the eight new challenges in the pack, with their texts. No game types.</summary>
    public class NewChallengesTests
    {
        private static readonly string[] Comebacks = { "lifeback", "workback", "debtback", "moveback" };
        private static readonly string[] SteadyHand = { "nodebt", "alwayson", "lived", "buslines" };

        private static ChallengeCatalog Pack()
        {
            return ChallengeCatalog.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "base.json")), Metric.Known);
        }

        [Fact]
        public void The_eight_new_challenges_are_in_the_pack_with_the_right_kind_and_no_history()
        {
            ChallengeCatalog catalog = Pack();
            foreach (string id in Comebacks)
            {
                ChallengeDefinition def = catalog.Find(id);
                Assert.NotNull(def);
                Assert.Equal(ChallengeKind.Comeback, def.Kind);
                Assert.NotNull(def.Comeback);
                Assert.False(def.History, id);
                Assert.Equal("comebacks", def.Chapter);
            }
            foreach (string id in SteadyHand)
            {
                ChallengeDefinition def = catalog.Find(id);
                Assert.NotNull(def);
                Assert.Equal(ChallengeKind.Level, def.Kind);
                Assert.False(def.History, id);
                Assert.Equal("steady-hand", def.Chapter);
            }
            Assert.Empty(catalog.Problems);
        }

        [Fact]
        public void Each_new_challenge_has_its_name_and_description_in_English()
        {
            string english = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json"));
            var table = TextTable.Parse(english);
            foreach (string id in Comebacks.Concat(SteadyHand))
            {
                Assert.False(string.IsNullOrEmpty(table.Get("challenge." + id + ".name")), id);
                Assert.False(string.IsNullOrEmpty(table.Get("challenge." + id + ".description")), id);
            }
            Assert.False(string.IsNullOrEmpty(table.Get("chapter.comebacks.name")));
            Assert.False(string.IsNullOrEmpty(table.Get("chapter.steady-hand.name")));
        }
    }
}
