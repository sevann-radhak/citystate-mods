using CityAdvisor.src.Core.Analysis;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>U-01 (1.3.0 audit): the heights of the texts in the detail box of a problem card.</summary>
    public class DetailLayoutTests
    {
        private static void Check((float Cause, float Consequence, float Fix) expected, float room, float cause, float consequence, float fix)
        {
            (float c, float q, float f) = DetailLayout.Split(room, 38f, 6f, cause, consequence, fix);
            Assert.Equal(expected.Cause, c, 3);
            Assert.Equal(expected.Consequence, q, 3);
            Assert.Equal(expected.Fix, f, 3);
        }

        [Fact]
        public void WithButtonsInTheTallBoxTheFixKeepsTwoLines() => Check((38f, 38f, 76f), 170f, 38f, 76f, 76f);

        [Fact]
        public void WithoutButtonsTheConsequenceGetsTwoLines() => Check((38f, 76f, 76f), 238f, 38f, 76f, 76f);

        [Fact]
        public void InTheShortBoxTheConsequenceGoesFirst() => Check((38f, 0f, 76f), 132f, 38f, 76f, 76f);

        [Fact]
        public void WithoutConsequenceTheCauseGrowsInWholeLines() => Check((114f, 0f, 38f), 170f, 114f, 0f, 38f);

        [Fact]
        public void WithoutCauseTheFixGrowsInFull() => Check((0f, 38f, 114f), 170f, 0f, 38f, 114f);

        [Fact]
        public void NothingEverPassesTheRoom()
        {
            float[] heights = { 0f, 38f, 76f, 114f, 152f };
            for (float room = 40f; room <= 300f; room += 2f)
            {
                foreach (float cause in heights)
                {
                    foreach (float consequence in heights)
                    {
                        foreach (float fix in heights)
                        {
                            if (fix < 38f)
                            {
                                continue;
                            }

                            (float c, float q, float f) = DetailLayout.Split(room, 38f, 6f, cause, consequence, fix);
                            float used = c + (c > 0f ? 6f : 0f) + q + (q > 0f ? 6f : 0f) + f;
                            Assert.True(used <= room, $"room {room}, cause {cause}, consequence {consequence}, fix {fix}: used {used}");
                            if (room >= 38f)
                            {
                                Assert.True(f >= 38f, $"room {room}: fix {f}");
                            }
                        }
                    }
                }
            }
        }

        [Fact]
        public void TheProblemBoxIsTallerWhenTheListKeepsItsMinimum()
        {
            Assert.Equal(318f, PanelLayout.ProblemDetailHeight(1684f, 680f), 3);
            Assert.Equal(280f, PanelLayout.ProblemDetailHeight(1084f, 680f), 3);
            Assert.Equal(310f, PanelLayout.ProblemDetailHeight(1130f, 680f), 3);
        }
    }
}
