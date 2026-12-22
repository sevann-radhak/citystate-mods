using System;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class LotPickerTests
    {
        [Fact]
        public void Lot_with_weight_zero_is_never_chosen()
        {
            var dice = new SeededDice(11);
            for (int i = 0; i < 1000; i++)
            {
                int lot = LotPicker.Pick(10, index => index % 2 == 0 ? 0.0 : 1.0, dice);
                Assert.True(lot >= 0, "a suitable lot exists");
                Assert.Equal(1, lot % 2);
            }
        }

        [Fact]
        public void No_suitable_lot_gives_minus_one_after_exactly_200_draws()
        {
            int calls = 0;
            int lot = LotPicker.Pick(50, index => { calls++; return 0.0; }, new SeededDice(3));
            Assert.Equal(-1, lot);
            Assert.Equal(200, calls);
        }

        [Fact]
        public void Empty_city_gives_minus_one_without_draws()
        {
            int calls = 0;
            Assert.Equal(-1, LotPicker.Pick(0, index => { calls++; return 1.0; }, new SeededDice(3)));
            Assert.Equal(0, calls);
        }

        [Fact]
        public void Search_stops_after_8_different_lots_when_all_are_suitable()
        {
            int calls = 0;
            int lot = LotPicker.Pick(1000, index => { calls++; return 1.0; }, new SeededDice(5));
            Assert.True(lot >= 0 && lot < 1000);
            // 8 different lots among 1,000 are found within a few dozen draws, far below 200.
            Assert.True(calls < LotPicker.MaxDraws, $"calls {calls}");
            Assert.True(calls >= LotPicker.TargetCandidates);
        }

        [Fact]
        public void Proportions_follow_the_weights_with_4_lots()
        {
            // Weights 1, 2, 3, 4 give shares 10 %, 20 %, 30 %, 40 %.
            const int picks = 40000;
            var counts = new int[4];
            var dice = new SeededDice(20260101);
            for (int i = 0; i < picks; i++)
            {
                int lot = LotPicker.Pick(4, index => index + 1.0, dice);
                counts[lot]++;
            }
            for (int lot = 0; lot < 4; lot++)
            {
                double expected = (lot + 1) / 10.0;
                double share = counts[lot] / (double)picks;
                Assert.True(Math.Abs(share - expected) <= 0.05 * expected,
                    $"lot {lot}: expected share {expected}, got {share}");
            }
        }
    }
}
