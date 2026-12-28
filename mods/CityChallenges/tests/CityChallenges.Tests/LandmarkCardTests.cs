using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The buttons, their order and the height of the cards, for each state of a real landmark and of a slab.</summary>
    public class LandmarkCardTests
    {
        private static readonly System.Func<double, string> ZmMoney = x => CityChallenges.Core.MonumentPrice.Format(x, "ZM", new System.Globalization.CultureInfo("en-US"));

        private static TextTable English()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        private static WonderCatalog Catalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "wonders.json")));
        }

        private static WonderFacts Facts(WonderPresence presence = WonderPresence.Absent, int month = 500, double balance = 200000, LandmarkOpen open = LandmarkOpen.Open)
        {
            return new WonderFacts { Month = month, TaxIncome = 3200, Balance = balance, Presence = presence, Open = open };
        }

        /// <summary>The order of the buttons of one card, or null when the card is not shown.</summary>
        private static List<string> Order(RewardsState state, WonderFacts facts, string id)
        {
            List<WonderCard> cards = WondersView.Cards(state, Catalog(), 6, x => facts, English(), ZmMoney);
            WonderCard card = cards.FirstOrDefault(c => c.Id == id);
            return card == null ? null : WondersView.ButtonOrder(card);
        }

        private static RewardsState Industry(int highest = 6, WonderRecord record = null)
        {
            var state = new RewardsState { HighestLevel = highest, Path = PathIds.Industry };
            if (record != null) state.Wonders.Add(record);
            return state;
        }

        private static WonderRecord Standing(string id, int start)
        {
            return new WonderRecord { Id = id, StartMonth = start };
        }

        [Fact]
        public void A_real_landmark_in_each_state_has_the_buttons_of_its_state()
        {
            Assert.Equal(new[] { "build" }, Order(Industry(highest: 3), Facts(), "factory")); // locked: build is shown but disabled
            Assert.Equal(new[] { "build" }, Order(Industry(), Facts(), "factory"));
            Assert.Equal(new[] { "build" }, Order(Industry(), Facts(balance: 0), "factory"));
            Assert.Equal(new[] { "back", "show" }, Order(Industry(record: Standing("factory", 499)), Facts(WonderPresence.Present, 500), "factory"));
            Assert.Equal(new[] { "back", "show" }, Order(Industry(record: Standing("factory", 0)), Facts(WonderPresence.Present, 500), "factory"));
            Assert.Equal(new[] { "back", "show" }, Order(Industry(record: Standing("factory", 0)), Facts(WonderPresence.Present, 500, open: LandmarkOpen.Closed), "factory"));
            Assert.Equal(new[] { "back", "show" }, Order(new RewardsState { HighestLevel = 6, Path = PathIds.Commerce, Wonders = { Standing("factory", 0) } }, Facts(WonderPresence.Present, 500), "factory"));
        }

        [Fact]
        public void A_demolished_real_landmark_that_is_ready_again_has_only_build()
        {
            Assert.Equal(new[] { "build" }, Order(Industry(record: Standing("factory", 0)), Facts(WonderPresence.Absent, 500), "factory"));
        }

        [Fact]
        public void A_slab_monument_in_each_state_has_the_buttons_of_its_state()
        {
            Assert.Equal(new[] { "build" }, Order(Industry(highest: 1), Facts(), "lighthouse")); // locked: disabled
            Assert.Equal(new[] { "build" }, Order(new RewardsState { HighestLevel = 6, Path = PathIds.Industry }, Facts(), "lighthouse"));
            Assert.Equal(new[] { "move", "show" }, Order(Industry(record: Standing("lighthouse", 0)), Facts(WonderPresence.Present, 500), "lighthouse"));
        }

        [Fact]
        public void The_real_landmark_card_is_taller_and_its_buttons_are_lower()
        {
            List<WonderCard> cards = WondersView.Cards(Industry(record: Standing("factory", 0)), Catalog(), 6,
                x => Facts(WonderPresence.Present, 500), English(), ZmMoney);
            WonderCard factory = cards.Single(c => c.Id == "factory");
            WonderCard lighthouse = cards.Single(c => c.Id == "lighthouse");
            Assert.Equal(WondersView.LandmarkCardHeight, factory.Height);
            Assert.Equal(WondersView.SlabCardHeight, lighthouse.Height);
            Assert.Equal(266f, WondersView.LayoutOf(factory).ButtonTop);
            Assert.Equal(186f, WondersView.LayoutOf(lighthouse).ButtonTop);
        }

        [Fact]
        public void The_scroll_uses_the_height_of_each_card()
        {
            var tall = new WonderCard { Id = "a", Height = 322f };
            var short1 = new WonderCard { Id = "b", Height = 242f };
            var list = new List<WonderCard> { tall, short1, short1 };
            Assert.Equal(0f, WondersView.ScrollTopFor(list, 0, 12f, 100f));
            Assert.Equal(334f, WondersView.ScrollTopFor(list, 1, 12f, 100f));
            Assert.Equal(0f, WondersView.ScrollTopFor(list, -1, 12f, 100f));
        }

        [Fact]
        public void The_real_rows_have_their_folder_with_the_model_files()
        {
            string root = Path.Combine(System.AppContext.BaseDirectory, "Wonders");
            foreach (MonumentModel row in MonumentModel.All.Where(r => !r.OnSlab))
            {
                string folder = Path.Combine(root, row.Folder);
                Assert.True(Directory.Exists(folder), row.Id + ": no folder " + row.Folder);
                foreach (string file in new[] { "albedo.dxt1.gz.txt", "mask.dxt5.gz.txt", "foot.dxt1.gz.txt" })
                {
                    Assert.True(File.Exists(Path.Combine(folder, file)), row.Id + ": missing " + file);
                }
            }
        }
    }
}
