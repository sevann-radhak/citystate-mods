using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The Easter Island Moai and the Tower of Pisa, with the three monuments of 1.3 in the same city.</summary>
    public class Monuments14Tests
    {
        private static WonderCatalog Catalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(System.AppContext.BaseDirectory, "wonders.json")));
        }

        private static RewardsState City(int highest, bool path = false)
        {
            return new RewardsState { HighestLevel = highest, Path = path ? PathIds.Industry : null };
        }

        private static WonderFacts Facts(double balance, WonderPresence presence = WonderPresence.Absent, int month = 500)
        {
            return new WonderFacts { Month = month, TaxIncome = 3200, Balance = balance, Presence = presence };
        }

        [Fact]
        public void The_moai_is_locked_below_mayor_level_2()
        {
            Assert.Equal(WonderStatus.Locked, WonderRules.StatusOf(Catalog().Find("moai"), City(1), 1, Facts(200000)));
        }

        [Fact]
        public void The_moai_is_ready_at_level_2_without_a_path_at_60000()
        {
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Catalog().Find("moai"), City(2), 2, Facts(60000)));
        }

        [Fact]
        public void The_moai_has_no_money_at_59999()
        {
            Assert.Equal(WonderStatus.NoMoney, WonderRules.StatusOf(Catalog().Find("moai"), City(2), 2, Facts(59999)));
        }

        [Fact]
        public void The_pisa_is_locked_below_mayor_level_3()
        {
            Assert.Equal(WonderStatus.Locked, WonderRules.StatusOf(Catalog().Find("pisa"), City(2), 2, Facts(200000)));
        }

        [Fact]
        public void The_pisa_is_ready_at_level_3_without_a_path_at_90000()
        {
            Assert.Equal(WonderStatus.Ready, WonderRules.StatusOf(Catalog().Find("pisa"), City(3), 3, Facts(90000)));
        }

        [Fact]
        public void The_pisa_has_no_money_at_89999()
        {
            Assert.Equal(WonderStatus.NoMoney, WonderRules.StatusOf(Catalog().Find("pisa"), City(3), 3, Facts(89999)));
        }

        [Theory]
        [InlineData("moai")]
        [InlineData("pisa")]
        public void A_new_monument_is_complete_in_its_start_month_and_in_an_unknown_month(string id)
        {
            var state = City(4, path: true);
            state.Wonders.Add(new WonderRecord { Id = id, StartMonth = 500 });

            Assert.Equal(WonderStatus.Complete, WonderRules.StatusOf(Catalog().Find(id), state, 4, Facts(0, WonderPresence.Present, 500)));
            Assert.Equal(WonderStatus.Complete, WonderRules.StatusOf(Catalog().Find(id), state, 4, Facts(0, WonderPresence.Present, -1)));
        }

        [Theory]
        [InlineData("moai")]
        [InlineData("pisa")]
        public void A_complete_monument_gives_no_done_notice_and_no_fireworks_in_24_months(string id)
        {
            var state = City(4, path: true);
            state.Wonders.Add(new WonderRecord { Id = id, StartMonth = 100 });
            state.AskedWonders.Add(id);

            for (int month = 100; month < 124; month++)
            {
                WonderStep step = WonderMonth.Run(state, Catalog(), 4, month,
                    other => other == id ? WonderPresence.Present : WonderPresence.Absent, true);
                Assert.DoesNotContain(step.Notices, n => n.Kind == NoticeKind.WonderDone);
                Assert.Equal(0, step.FireworksStars);
            }
        }

        [Fact]
        public void A_1_3_city_with_the_three_old_monuments_gets_one_notice_for_the_pisa()
        {
            var state = City(4, path: true);
            foreach (string id in new[] { "obelisk", "stonehenge", "lighthouse" })
            {
                state.Wonders.Add(new WonderRecord { Id = id, StartMonth = 100 });
                state.AskedWonders.Add(id);
            }
            System.Func<string, WonderPresence> presence = id =>
                id == "obelisk" || id == "stonehenge" || id == "lighthouse" ? WonderPresence.Present : WonderPresence.Absent;

            WonderStep first = WonderMonth.Run(state, Catalog(), 4, 150, presence, true);
            WonderStep second = WonderMonth.Run(state, Catalog(), 4, 151, presence, true);
            WonderStep third = WonderMonth.Run(state, Catalog(), 4, 152, presence, true);

            Assert.Equal(new[] { "pisa" }, first.Notices.Where(n => n.Kind == NoticeKind.WonderReady).Select(n => n.WonderId).ToArray());
            Assert.Empty(second.Notices.Where(n => n.Kind == NoticeKind.WonderReady));
            Assert.Equal(new[] { "moai", "pisa" }, state.NewWonders.OrderBy(id => id).ToArray());
            Assert.Empty(third.Notices.Where(n => n.Kind == NoticeKind.WonderReady));
            Assert.All(new[] { "obelisk", "stonehenge", "lighthouse" }, id => Assert.Equal(100, WonderRules.Find(state, id).StartMonth));
        }

        [Fact]
        public void A_save_with_all_five_wonders_comes_back_the_same()
        {
            var state = City(4, path: true);
            foreach (string id in new[] { "obelisk", "stonehenge", "moai", "pisa", "lighthouse" })
            {
                state.Wonders.Add(new WonderRecord { Id = id, StartMonth = 100 });
                state.AskedWonders.Add(id);
            }

            string text = RewardsSave.Write(state);
            RewardsState back;
            string error;
            Assert.True(RewardsSave.TryRead(text, out back, out error), error);

            Assert.Equal(new[] { "obelisk", "stonehenge", "moai", "pisa", "lighthouse" }, back.Wonders.Select(w => w.Id).ToArray());
            Assert.All(back.Wonders, w => Assert.Equal(100, w.StartMonth));
            Assert.Equal(new[] { "obelisk", "stonehenge", "moai", "pisa", "lighthouse" }, back.AskedWonders.ToArray());
        }
    }
}
