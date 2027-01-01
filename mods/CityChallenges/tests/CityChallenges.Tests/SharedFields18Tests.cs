using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.8: the optional keys "x", "y", "z", "progress" and "total" of the status slot.</summary>
    public class SharedFields18Tests
    {
        private static string Read(string name)
        {
            return File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, name));
        }

        private static IList<IDictionary<string, object>> Rows(RewardsState rewards, bool benefits, int now,
            System.Func<string, float[]> placeOf = null)
        {
            WonderCatalog wonders = WonderCatalog.Parse(Read("wonders.json"));
            return StatusRules.Rows(rewards, new CityState(), wonders, null, TextTable.Parse(Read("English.json")),
                "City Challenges", benefits, 0, now, placeOf);
        }

        private static IDictionary<string, object> Row(IList<IDictionary<string, object>> rows, string id)
        {
            return rows.Single(r => (string)r["id"] == id);
        }

        [Fact]
        public void The_mod_row_has_the_total_of_the_last_payment_only_with_benefits()
        {
            var rewards = new RewardsState { LastPath = 100, LastInterest = 20, LastMonuments = 5 };

            Assert.Equal(125f, Row(Rows(rewards, true, 10), "city-challenges")["total"]);
            Assert.False(Row(Rows(rewards, false, 10), "city-challenges").ContainsKey("total"));
        }

        [Fact]
        public void A_work_in_progress_has_its_progress_and_a_complete_one_has_none()
        {
            var rewards = new RewardsState();
            rewards.Wonders.Add(new WonderRecord { Id = "pyramid", StartMonth = 100 });

            Assert.Equal(0.5f, Row(Rows(rewards, true, 106), "wonder.pyramid")["progress"]);
            Assert.False(Row(Rows(rewards, true, 112), "wonder.pyramid").ContainsKey("progress"));
            Assert.False(Row(Rows(rewards, true, -1), "wonder.pyramid").ContainsKey("progress"));
        }

        [Fact]
        public void A_placed_object_gives_its_place_and_an_unknown_one_gives_no_key()
        {
            var rewards = new RewardsState();
            rewards.Wonders.Add(new WonderRecord { Id = "moai", StartMonth = 1 });

            IDictionary<string, object> found = Row(Rows(rewards, true, 5, id => new[] { 1f, 2f, 3f }), "wonder.moai");
            Assert.Equal(1f, found["x"]);
            Assert.Equal(2f, found["y"]);
            Assert.Equal(3f, found["z"]);
            Assert.False(Row(Rows(rewards, true, 5, id => null), "wonder.moai").ContainsKey("x"));
        }

        [Fact]
        public void A_landmark_on_a_real_building_keeps_the_place_of_its_lot()
        {
            var rewards = new RewardsState();
            rewards.Wonders.Add(new WonderRecord { Id = "market", StartMonth = 1, Lot = new LandmarkLot { X = 7, Z = 9 } });

            IDictionary<string, object> row = Row(Rows(rewards, true, 50, id => new[] { 1f, 2f, 3f }), "wonder.market");
            Assert.Equal(7f, row["x"]);
            Assert.Equal(9f, row["z"]);
            Assert.False(row.ContainsKey("y"));
        }
    }
}
