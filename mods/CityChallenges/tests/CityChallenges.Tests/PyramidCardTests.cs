using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The Great Pyramid card: its states, its site size, its texts and the five new text keys.</summary>
    public class PyramidCardTests
    {
        private static readonly System.Func<double, string> ZmMoney = x => CityChallenges.Core.MonumentPrice.Format(x, "ZM", new System.Globalization.CultureInfo("en-US"));

        private const float SlabHeight = 242f;
        private const float LandmarkHeight = 322f;

        private static TextTable English()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json")));
        }

        private static WonderCatalog Catalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "wonders.json")));
        }

        private static RewardsState City(int highest = 8, bool path = true)
        {
            return new RewardsState { HighestLevel = highest, Path = path ? PathIds.Industry : null };
        }

        private static WonderFacts Facts(WonderPresence presence = WonderPresence.Absent, int month = 500,
            double income = 3200, double balance = 300000)
        {
            return new WonderFacts { Month = month, TaxIncome = income, Balance = balance, Presence = presence };
        }

        private static WonderCard Card(RewardsState state, WonderFacts facts, string id = "pyramid", int medal = 0)
        {
            return WondersView.Cards(state, Catalog(), medal, x => facts, English(), ZmMoney).Single(c => c.Id == id);
        }

        [Fact]
        public void Locked_below_level_8_has_the_tall_card_and_the_level_text()
        {
            WonderCard card = Card(City(highest: 6), Facts());

            Assert.Equal(WonderStatus.Locked, card.Status);
            Assert.Equal(LandmarkHeight, card.Height);
            Assert.Equal("Opens at mayor level 8.", card.StatusText);
        }

        [Fact]
        public void Without_a_path_the_card_is_tall_and_says_it_needs_a_path()
        {
            WonderCard card = Card(City(path: false), Facts(WonderPresence.Unknown));

            Assert.Equal(WonderStatus.NeedsPath, card.Status);
            Assert.Equal(LandmarkHeight, card.Height);
        }

        [Fact]
        public void With_too_little_money_the_card_is_tall()
        {
            WonderCard card = Card(City(), Facts(balance: 5000));

            Assert.Equal(WonderStatus.NoMoney, card.Status);
            Assert.Equal(LandmarkHeight, card.Height);
        }

        [Fact]
        public void Ready_is_tall_and_gives_the_site_of_170_by_205_metres()
        {
            WonderCard card = Card(City(), Facts());

            Assert.Equal(WonderStatus.Ready, card.Status);
            Assert.Equal(LandmarkHeight, card.Height);
            Assert.Contains("170 x 205", card.StatusText);
            Assert.NotNull(card.BuildButton);
        }

        [Fact]
        public void Building_is_tall_and_has_show_and_move()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "pyramid", StartMonth = 100 });
            WonderCard card = Card(state, Facts(WonderPresence.Present, month: 101));

            Assert.Equal(WonderStatus.Building, card.Status);
            Assert.Equal(LandmarkHeight, card.Height);
            Assert.NotNull(card.ShowButton);
            Assert.NotNull(card.MoveButton);
        }

        [Fact]
        public void Complete_is_tall_and_says_it_is_in_the_city_not_the_fire_text()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "pyramid", StartMonth = 100 });
            WonderCard card = Card(state, Facts(WonderPresence.Unknown, month: 112));

            Assert.Equal(WonderStatus.Complete, card.Status);
            Assert.Equal(LandmarkHeight, card.Height);
            Assert.Equal("It is in your city.", card.StatusText);
            Assert.NotEqual("Complete. The fire is burning.", card.StatusText);
            Assert.NotNull(card.ShowButton);
            Assert.NotNull(card.MoveButton);
        }

        [Fact]
        public void The_four_slab_monuments_keep_the_short_card_and_the_same_complete_text()
        {
            var state = City();
            foreach (string id in new[] { "obelisk", "stonehenge", "moai", "pisa" })
            {
                state.Wonders.Add(new WonderRecord { Id = id, StartMonth = 100 });
            }
            foreach (string id in new[] { "obelisk", "stonehenge", "moai", "pisa" })
            {
                WonderCard card = Card(state, Facts(WonderPresence.Unknown, month: 112), id);

                Assert.Equal(WonderStatus.Complete, card.Status);
                Assert.Equal(SlabHeight, card.Height);
                Assert.Equal(English().Get(TextKeys.MonumentComplete), card.StatusText);
            }
        }

        [Fact]
        public void The_lighthouse_keeps_the_short_card()
        {
            WonderCard card = Card(City(highest: 4), Facts(), "lighthouse");

            Assert.Equal(SlabHeight, card.Height);
        }

        [Fact]
        public void The_five_new_keys_are_in_all_14_files_in_the_same_order_with_the_same_placeholders()
        {
            string[] keys = { "cc_wonder.readySite", "cc_wonder.tooSteep", "cc_wonder.water", "cc_wonder.outside" };
            List<string> files = Directory.GetFiles(System.AppContext.BaseDirectory, "*.json")
                .Where(f => File.ReadAllText(f).Contains("\"cc_wonder.pyramid.name\""))
                .ToList();
            Assert.Equal(14, files.Count);

            string english = File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "English.json"));
            string[] englishOrder = EntryKeys(english);
            foreach (string file in files)
            {
                string json = File.ReadAllText(file);
                string[] order = EntryKeys(json);
                Assert.Equal(englishOrder, order);
                // Part 2 keys come right before the three inside keys of part 5a, in order.
                int at = Array.IndexOf(order, keys[0]);
                Assert.True(at >= 0);
                Assert.Equal(keys, order.Skip(at).Take(keys.Length).ToArray());
                // The keys of part 5a are followed by the ferry keys of part D, so only the three keys are checked here.
                Assert.Equal(new[] { "cc_wonder.completeInside", "cc_wonder.lookInside", "cc_wonder.insideHint" }, order.Skip(at + keys.Length).Take(3).ToArray());

                TextTable table = TextTable.Parse(json);
                string ready = table.Get(Short(keys[0]));
                Assert.Contains("{0}", ready);
                Assert.Contains("{1}", ready);
                Assert.Contains("{0}", table.Get(Short(keys[1])));
                Assert.Contains("{1}", table.Get(Short(keys[1])));
            }
        }

        [Fact]
        public void Each_translation_of_the_new_keys_differs_from_the_english_text()
        {
            string[] keys = { "cc_wonder.readySite", "cc_wonder.tooSteep", "cc_wonder.water", "cc_wonder.outside" };
            TextTable english = English();
            foreach (string file in Directory.GetFiles(System.AppContext.BaseDirectory, "*.json")
                .Where(f => File.ReadAllText(f).Contains("\"cc_wonder.pyramid.name\"")))
            {
                if (Path.GetFileName(file) == "English.json") continue;
                TextTable table = TextTable.Parse(File.ReadAllText(file));
                foreach (string key in keys)
                {
                    Assert.NotEqual(english.Get(Short(key)), table.Get(Short(key)));
                }
            }
        }

        /// <summary>The key as TextTable stores it: without the "cc_" prefix.</summary>
        private static string Short(string key)
        {
            return key.Substring(TextTable.KeyPrefix.Length);
        }

        /// <summary>The keys of the "entries" array of a language file, in order.</summary>
        private static string[] EntryKeys(string json)
        {
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                var keys = new List<string>();
                foreach (JsonElement entry in doc.RootElement.GetProperty("entries").EnumerateArray())
                {
                    keys.Add(entry.GetProperty("key").GetString());
                }
                return keys.ToArray();
            }
        }
    }
}
