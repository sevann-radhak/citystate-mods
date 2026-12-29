using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The wonder cards and the medal window's line: one case for each state and for each rule of the line.</summary>
    public class WondersViewTests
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

        private static RewardsState City(int highest = 4, bool path = true)
        {
            return new RewardsState { HighestLevel = highest, Path = path ? PathIds.Industry : null };
        }

        private static WonderFacts Facts(WonderPresence presence = WonderPresence.Absent, int month = 500,
            double income = 3200, double balance = 200000)
        {
            return new WonderFacts { Month = month, TaxIncome = income, Balance = balance, Presence = presence };
        }

        /// <summary>The cards of the real catalog, in the order of the file, with the same facts for each wonder.</summary>
        private static List<WonderCard> Cards(RewardsState state, WonderFacts facts, int medal = 0)
        {
            return WondersView.Cards(state, Catalog(), medal, id => facts, English(), ZmMoney);
        }

        private static WonderCard Card(List<WonderCard> cards, string id)
        {
            return cards.Single(c => c.Id == id);
        }

        private static WonderCard Lighthouse(RewardsState state, WonderFacts facts, int medal = 0)
        {
            return Card(Cards(state, facts, medal), "lighthouse");
        }

        private static string Money(double value)
        {
            return PathsView.Money(value);
        }

        [Fact]
        public void A_locked_wonder_shows_its_level_and_price_and_no_button_to_show()
        {
            WonderCard card = Lighthouse(City(highest: 3), Facts(), medal: 2);

            Assert.Equal(WonderStatus.Locked, card.Status);
            Assert.Equal("Opens at mayor level 4.", card.StatusText);
            Assert.Equal("Price: " + ZmMoney(100000), card.PriceText);
            Assert.Equal("Choose a place", card.BuildButton);
            Assert.False(card.BuildEnabled);
            Assert.Null(card.ShowButton);
            Assert.Null(card.MoveButton);
        }

        [Fact]
        public void A_wonder_without_a_path_says_so()
        {
            WonderCard card = Lighthouse(City(path: false), Facts());

            Assert.Equal(WonderStatus.NeedsPath, card.Status);
            Assert.Equal("Choose a path first.", card.StatusText);
            Assert.False(card.BuildEnabled);
            Assert.Equal("Choose a place", card.BuildButton);
        }

        [Fact]
        public void An_unknown_state_has_no_text_and_no_enabled_button()
        {
            WonderCard card = Lighthouse(City(), Facts(WonderPresence.Unknown));

            Assert.Equal(WonderStatus.NotKnown, card.Status);
            Assert.Equal(string.Empty, card.StatusText);
            Assert.Equal("Price: " + ZmMoney(100000), card.PriceText);
            Assert.False(card.BuildEnabled);
            Assert.Equal("Choose a place", card.BuildButton);
        }

        [Fact]
        public void An_unknown_price_shows_the_no_value_mark()
        {
            WonderCard card = Lighthouse(City(), Facts(income: double.NaN));

            Assert.Equal(WonderStatus.NotKnown, card.Status);
            Assert.Equal(FollowLines.NoValue, card.PriceText);
        }

        [Fact]
        public void Too_little_money_shows_the_amount_needed()
        {
            WonderCard card = Lighthouse(City(), Facts(balance: 99999));

            Assert.Equal(WonderStatus.NoMoney, card.Status);
            Assert.Equal("You need " + ZmMoney(100000) + " in your balance.", card.StatusText);
            Assert.False(card.BuildEnabled);
        }

        [Fact]
        public void A_ready_wonder_has_an_enabled_build_button()
        {
            WonderCard card = Lighthouse(City(), Facts());

            Assert.Equal(WonderStatus.Ready, card.Status);
            Assert.Equal("You can build it now.", card.StatusText);
            Assert.True(card.BuildEnabled);
            Assert.Equal("Choose a place", card.BuildButton);
            Assert.Null(card.ShowButton);
            Assert.Null(card.MoveButton);
        }

        [Fact]
        public void A_building_wonder_shows_the_months_left_and_the_show_and_move_buttons()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            WonderCard card = Lighthouse(state, Facts(WonderPresence.Unknown, month: 103));

            Assert.Equal(WonderStatus.Building, card.Status);
            Assert.Equal("Under construction: ready in 5 months", card.StatusText);
            Assert.Null(card.PriceText);
            Assert.Null(card.BuildButton);
            Assert.False(card.BuildEnabled);
            Assert.Equal("Show", card.ShowButton);
            Assert.Equal("Move", card.MoveButton);
        }

        [Fact]
        public void A_complete_wonder_has_the_show_and_move_buttons()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            WonderCard card = Lighthouse(state, Facts(WonderPresence.Unknown, month: 108));

            Assert.Equal(WonderStatus.Complete, card.Status);
            Assert.Equal("Complete. The fire is burning.", card.StatusText);
            Assert.Null(card.PriceText);
            Assert.Null(card.BuildButton);
            Assert.Equal("Show", card.ShowButton);
            Assert.Equal("Move", card.MoveButton);
        }

        [Fact]
        public void Every_card_has_the_name_and_the_effect()
        {
            WonderCard card = Lighthouse(City(), Facts());

            Assert.Equal("Lighthouse of Alexandria", card.Name);
            Assert.Equal("In a park, it counts as a monument.\nIt pays " + WondersView.IncomeText(30) + " % of your tax income each month.", card.EffectText);
        }

        [Fact]
        public void The_cards_follow_the_order_of_the_file()
        {
            // The city's path is Industry: the Brick Factory has a card (R1); the other landmarks have none.
            Assert.Equal(new[] { "obelisk", "stonehenge", "moai", "pisa", "lighthouse", "factory", "pyramid" }, Cards(City(), Facts()).Select(c => c.Id).ToArray());
        }

        [Fact]
        public void A_monument_has_no_level_and_is_ready_at_once()
        {
            // The mayor level is -1 (no level table) and the path state is at its start: the Obelisk needs neither.
            WonderCard obelisk = Card(Cards(City(highest: 0, path: false), Facts(), medal: -1), "obelisk");

            Assert.Equal(WonderStatus.Ready, obelisk.Status);
            Assert.Equal("You can build it now.", obelisk.StatusText);
            Assert.True(obelisk.BuildEnabled);
            Assert.Equal(0, obelisk.Level);
        }

        [Fact]
        public void A_monument_card_has_the_monument_texts_and_the_kind()
        {
            var state = City(highest: 0, path: false);
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = 100 });
            WonderCard obelisk = Card(Cards(state, Facts(WonderPresence.Unknown, month: 300), medal: -1), "obelisk");

            Assert.Equal(WonderStatus.Complete, obelisk.Status);
            Assert.Equal("It is in your city.", obelisk.StatusText);
            Assert.Equal("In a park, it counts as a monument.\nIt pays " + WondersView.IncomeText(5) + " % of your tax income each month.", obelisk.EffectText);
            Assert.Equal("Monument", obelisk.KindText);
            Assert.Equal("Egyptian Obelisk", obelisk.Name);
        }

        [Fact]
        public void A_wonder_card_has_the_world_wonder_kind()
        {
            Assert.Equal("World wonder", Lighthouse(City(), Facts()).KindText);
        }

        [Fact]
        public void No_cards_for_an_unreadable_state_or_no_catalog()
        {
            var broken = new RewardsState { Unreadable = "{}" };
            Assert.Empty(WondersView.Cards(broken, Catalog(), 4, id => Facts(), English(), ZmMoney));
            Assert.Empty(WondersView.Cards(null, Catalog(), 4, id => Facts(), English(), ZmMoney));
            Assert.Empty(WondersView.Cards(City(), null, 4, id => Facts(), English(), ZmMoney));
        }

        [Fact]
        public void The_line_is_null_without_cards()
        {
            Assert.Null(WondersView.Line(new List<WonderCard>()));
            Assert.Null(WondersView.Line(null));
        }

        [Fact]
        public void The_line_rule_1_shows_a_building_wonder_first()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            var cards = Cards(state, Facts(WonderPresence.Unknown, month: 103));
            Assert.Equal("Lighthouse of Alexandria: Under construction: ready in 5 months", WondersView.Line(cards));
        }

        [Fact]
        public void The_line_rule_2_shows_the_ready_wonder_of_the_highest_level()
        {
            // Level 1: the Stonehenge and the Obelisk are ready, the Lighthouse is locked. The highest ready one is Stonehenge.
            var cards = Cards(City(highest: 1, path: false), Facts());
            Assert.Equal("Stonehenge: You can build it now.", WondersView.Line(cards));
        }

        [Fact]
        public void The_line_rule_3_shows_the_no_money_wonder_of_the_highest_level()
        {
            var cards = Cards(City(), Facts(balance: 5000));
            Assert.Equal("Lighthouse of Alexandria: You need " + ZmMoney(100000) + " in your balance.", WondersView.Line(cards));
        }

        [Fact]
        public void The_line_rule_4_shows_the_path_need_before_the_unknown_state()
        {
            var cards = Cards(City(path: false), Facts(WonderPresence.Unknown));
            Assert.Equal("Lighthouse of Alexandria: Choose a path first.", WondersView.Line(cards));
        }

        [Fact]
        public void The_line_rule_5_shows_the_lowest_locked_wonder()
        {
            var cards = Cards(City(highest: 0, path: false), Facts(WonderPresence.Unknown), medal: -1);
            Assert.Equal("Stonehenge: Opens at mayor level 1.", WondersView.Line(cards));
        }

        [Fact]
        public void The_line_rule_6_shows_the_first_card_that_is_not_known()
        {
            // Everything is unknown: the first card of the file (the Obelisk) gives its name alone. The level is 8, so nothing is locked.
            var cards = Cards(City(highest: 8), Facts(WonderPresence.Unknown));
            Assert.Equal("Egyptian Obelisk", WondersView.Line(cards));
        }

        [Fact]
        public void The_line_rule_7_shows_the_last_card_when_all_are_complete()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "obelisk", StartMonth = 100 });
            state.Wonders.Add(new WonderRecord { Id = "stonehenge", StartMonth = 100 });
            state.Wonders.Add(new WonderRecord { Id = "moai", StartMonth = 100 });
            state.Wonders.Add(new WonderRecord { Id = "pisa", StartMonth = 100 });
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            state.Wonders.Add(new WonderRecord { Id = "factory", StartMonth = 100 });
            state.Wonders.Add(new WonderRecord { Id = "pyramid", StartMonth = 100 });
            var cards = Cards(state, Facts(WonderPresence.Unknown, month: 112));
            // The Pyramid is the last card of the file, complete: its line is its name and its complete text.
            Assert.Equal("Great Pyramid: It is in your city.", WondersView.Line(cards));
        }

        [Fact]
        public void The_index_is_the_card_of_the_line_in_each_rule()
        {
            var cases = new List<List<WonderCard>>
            {
                Cards(City(highest: 4), Facts(WonderPresence.Present)),
                Cards(City(highest: 4), Facts(WonderPresence.Unknown)),
                Cards(City(highest: 0, path: false), Facts(WonderPresence.Absent), medal: -1),
                Cards(City(highest: 3, path: false), Facts()),
                Cards(City(highest: 1, path: false), Facts()),
                Cards(City(highest: 0, path: false), Facts(WonderPresence.Unknown), medal: -1),
                BuildingCards(),
                Cards(City(), Facts(balance: 5000)),
                Cards(City(path: false), Facts(WonderPresence.Unknown)),
                AllCompleteCards(),
            };
            foreach (var cards in cases)
            {
                int index = WondersView.ShownIndex(cards);
                Assert.True(index >= 0);
                Assert.StartsWith(cards[index].Name, WondersView.Line(cards));
            }

            // The two cases that must show the Lighthouse, at index 4.
            foreach (var cards in new[] { Cards(City(), Facts(balance: 5000)), Cards(City(path: false), Facts(WonderPresence.Unknown)) })
            {
                Assert.Equal(4, WondersView.ShownIndex(cards));
                Assert.Equal("lighthouse", cards[4].Id);
            }
        }

        private static List<WonderCard> BuildingCards()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "lighthouse", StartMonth = 100 });
            return Cards(state, Facts(WonderPresence.Present, month: 101));
        }

        private static List<WonderCard> AllCompleteCards()
        {
            var state = City();
            foreach (string id in new[] { "obelisk", "stonehenge", "moai", "pisa", "lighthouse", "factory", "pyramid" })
            {
                state.Wonders.Add(new WonderRecord { Id = id, StartMonth = 100 });
            }
            return Cards(state, Facts(WonderPresence.Unknown, month: 112));
        }

        /// <summary>Level 6. Every monument and the Brick Factory are complete; the Pyramid is not built.</summary>
        private static RewardsState AllBuiltButPyramid()
        {
            var state = City(highest: 6);
            foreach (string id in new[] { "obelisk", "stonehenge", "moai", "pisa", "lighthouse", "factory" })
            {
                state.Wonders.Add(new WonderRecord { Id = id, StartMonth = 100 });
            }
            return state;
        }

        [Fact]
        public void At_level_6_with_all_built_except_the_pyramid_the_line_is_the_locked_pyramid()
        {
            // The Pyramid is locked until level 8. Nothing is closed, so the Locked rule shows it: the next goal.
            var cards = Cards(AllBuiltButPyramid(), Facts(WonderPresence.Unknown, month: 112));

            Assert.Equal("Great Pyramid: Opens at mayor level 8.", WondersView.Line(cards));
        }

        [Fact]
        public void A_closed_brick_factory_is_shown_before_the_locked_pyramid()
        {
            // The factory is a real building that is closed: its card comes before the locked Pyramid (Closed rule).
            WonderFacts open = Facts(WonderPresence.Unknown, month: 112);
            WonderFacts closed = Facts(WonderPresence.Unknown, month: 112);
            closed.Open = LandmarkOpen.Closed;
            var cards = WondersView.Cards(AllBuiltButPyramid(), Catalog(), 0, id => id == "factory" ? closed : open, English(), ZmMoney);

            WonderCard factory = Card(cards, "factory");
            Assert.Equal(WonderStatus.Closed, factory.Status);
            Assert.Equal(factory.Name + ": " + factory.StatusText, WondersView.Line(cards));
            Assert.Equal(cards.IndexOf(factory), WondersView.ShownIndex(cards));
        }

        [Fact]
        public void At_level_6_the_obelisk_that_can_be_built_is_shown_not_the_pyramid()
        {
            // Only the Obelisk is ready: it is the only card with the Ready state, so the line is its line.
            WonderFacts absent = Facts(WonderPresence.Absent, month: 112);
            WonderFacts unknown = Facts(WonderPresence.Unknown, month: 112);
            var cards = WondersView.Cards(AllBuiltButPyramid(), Catalog(), 0, id => id == "obelisk" || id == "pyramid" ? absent : unknown, English(), ZmMoney);

            WonderCard obelisk = Card(cards, "obelisk");
            Assert.Equal(WonderStatus.Ready, obelisk.Status);
            Assert.Equal("Egyptian Obelisk: " + obelisk.StatusText, WondersView.Line(cards));
            Assert.Equal(0, WondersView.ShownIndex(cards));
        }

        [Fact]
        public void The_index_is_minus_one_for_null_and_for_no_cards()
        {
            Assert.Equal(-1, WondersView.ShownIndex(null));
            Assert.Equal(-1, WondersView.ShownIndex(new List<WonderCard>()));
        }

        [Theory]
        [InlineData(0, 5, 0f)]
        [InlineData(1, 5, 254f)]
        [InlineData(4, 5, 438f)]
        [InlineData(2, 3, 0f)]
        [InlineData(-1, 5, 0f)]
        public void The_scroll_top_keeps_the_card_on_screen(int index, int count, float expected)
        {
            Assert.Equal(expected, WondersView.ScrollTop(index, count, 254f, 832f));
        }

        [Fact]
        public void The_line_is_the_name_alone_when_the_state_text_is_empty()
        {
            // The level is 8, so nothing is locked: the Obelisk, the first unknown card, gives its name alone.
            var cards = Cards(City(highest: 8), Facts(WonderPresence.Unknown));
            Assert.Equal("Egyptian Obelisk", WondersView.Line(cards));
        }
    }
}
