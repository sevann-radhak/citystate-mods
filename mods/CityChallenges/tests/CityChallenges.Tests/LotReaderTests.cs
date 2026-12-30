using System;
using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Game;
using Xunit;

// Stand-ins for the game types that LotReader uses.
public enum LotState { Vacant, Built }
public struct LotPoint { public float x; public float z; }
public class LotData { public LotState state; public LotPoint center; }
public class LotUnit { public LotData data; }
public static class LotManager { public static LotUnit[] lots; }

namespace CityChallenges.Game
{
    internal static class ModLog
    {
        internal static int Warnings;
        internal static void Warning(string text) { Warnings++; }
    }
}

namespace CityChallenges.Logic.Tests
{
    /// <summary>City Challenges 1.7: the reader of the slot "citystate.lot.v1", with a false slot. No game types.</summary>
    public class LotReaderTests
    {
        private static LotUnit Lot(LotState state, float x) =>
            new LotUnit { data = new LotData { state = state, center = new LotPoint { x = x } } };

        private static void WithSlot(object slot, Action check)
        {
            LotManager.lots = new[] { Lot(LotState.Vacant, 10), Lot(LotState.Built, 20), Lot(LotState.Vacant, 30) };
            AppDomain.CurrentDomain.SetData("citystate.lot.v1", slot);
            try { check(); }
            finally
            {
                AppDomain.CurrentDomain.SetData("citystate.lot.v1", null);
                LotManager.lots = null;
            }
        }

        private static Dictionary<string, Func<int, IDictionary<string, object>>> Slot(Func<int, IDictionary<string, object>> provider) =>
            new Dictionary<string, Func<int, IDictionary<string, object>>> { { "mod", provider } };

        [Fact]
        public void Without_a_slot_or_with_a_slot_there_is_the_right_answer()
        {
            WithSlot(null, () =>
            {
                Assert.False(LotReader.Present());
                Assert.Empty(LotReader.HeldPlots());
            });

            var asked = new List<int>();
            WithSlot(Slot(i =>
            {
                asked.Add(i);
                return new Dictionary<string, object> { { "state", i == 0 ? "held" : "burning" } };
            }), () =>
            {
                Assert.True(LotReader.Present());
                HeldPlace place = Assert.Single(LotReader.HeldPlots());
                Assert.Equal(0, place.Index);
                Assert.Equal(10f, place.X);
                Assert.Equal(new[] { 0, 2 }, asked.ToArray()); // the built lot is not asked
            });
        }

        [Fact]
        public void A_slot_that_throws_gives_no_plot_no_error_and_one_warning()
        {
            int before = ModLog.Warnings;
            WithSlot(Slot(i => throw new InvalidOperationException("no")), () =>
            {
                Assert.True(LotReader.Present());
                Assert.Empty(LotReader.HeldPlots());
                Assert.Empty(LotReader.HeldPlots());
            });
            Assert.Equal(before + 1, ModLog.Warnings);
        }
    }
}
