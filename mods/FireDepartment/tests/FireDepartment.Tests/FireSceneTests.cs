using System;
using System.Collections.Generic;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class FireSceneTests
    {
        private static readonly BuildingKind[] Kinds = { BuildingKind.Home, BuildingKind.Shop, BuildingKind.Office, BuildingKind.Factory, BuildingKind.Public };
        private static readonly FireLevel[] Levels = { FireLevel.Small, FireLevel.Moderate, FireLevel.Large, FireLevel.Extreme };
        private static readonly int[] FloorCounts = { 1, 2, 4, 5, 14, 60 };
        private static readonly int[] RoofCounts = { 0, 3, 8, 40 };

        private static SceneFacts Facts(BuildingKind kind, bool heavy, FireLevel level, int roof, int floors, int lot, double limit = 60.0, int month = 6)
        {
            return new SceneFacts(kind, heavy, level, roof, floors * FlamePlan.FloorMetres, lot, month, limit);
        }

        // All facts of the spec: 5 kinds, heavy yes/no, 4 levels, 6 floor counts, 4 roof counts, 50 lots.
        private static IEnumerable<SceneFacts> AllFacts()
        {
            foreach (var kind in Kinds)
            foreach (bool heavy in new[] { false, true })
            foreach (var level in Levels)
            foreach (int floors in FloorCounts)
            foreach (int roof in RoofCounts)
            for (int lot = 0; lot < 50; lot++)
            {
                yield return Facts(kind, heavy, level, roof, floors, lot);
            }
        }

        [Fact]
        public void SmallFireIsClassic()
        {
            foreach (var facts in AllFacts())
            {
                if (facts.Level != FireLevel.Small) continue;
                Assert.Equal(FireCharacter.Classic, FireScene.Of(facts).Character);
            }
        }

        [Fact]
        public void OtherFiresAreNeverClassic()
        {
            foreach (var facts in AllFacts())
            {
                if (facts.Level == FireLevel.Small) continue;
                Assert.NotEqual(FireCharacter.Classic, FireScene.Of(facts).Character);
            }
        }

        [Fact]
        public void PlacesFollowTheLimitsOfTheSpec()
        {
            foreach (var facts in AllFacts())
            {
                if (facts.Level == FireLevel.Small) continue;
                FireScene scene = FireScene.Of(facts);
                int total = FlamePlan.PlaceCount(facts.Level, facts.RoofTiles);
                Assert.Equal(total, scene.Places.Count);
                Assert.InRange(total, 9, 36);
                Assert.True(scene.SmokePlaces >= 1, "at least one smoke place");
                Assert.True(scene.FlamePlaces >= 2, "at least two flame places");
                if (scene.Character != FireCharacter.Smoulder)
                {
                    Assert.True(scene.SmokePlaces <= (total + 2) / 3, "no more smoke than the 1.7 count");
                }

                foreach (var place in scene.Places)
                {
                    Assert.InRange(place.HeightShare, double.Epsilon, 1.0);
                    Assert.InRange(place.Side, 0, 1);
                    Assert.Equal(place.OnRoof, place.HeightShare == 1.0);
                }
            }
        }

        [Fact]
        public void SmoulderSmokeComesBeforeFirstFlame()
        {
            foreach (var facts in AllFacts())
            {
                FireScene scene = FireScene.Of(facts);
                if (scene.Character != FireCharacter.Smoulder) continue;
                int firstFlame = scene.Places.Count;
                for (int i = 0; i < scene.Places.Count; i++)
                {
                    if (scene.Places[i].IsFlame) { firstFlame = i; break; }
                }
                for (int i = firstFlame; i < scene.Places.Count; i++)
                {
                    Assert.True(scene.Places[i].IsFlame, "all smoke places come before the first flame");
                }
            }
        }

        [Fact]
        public void WallFlamesAreOnSideZeroAndIndustrialHasLowFlameAndSparks()
        {
            foreach (var facts in AllFacts())
            {
                FireScene scene = FireScene.Of(facts);
                if (scene.Character == FireCharacter.Wall)
                {
                    foreach (var place in scene.Places)
                    {
                        if (place.Look == PlaceLook.WallFlame) Assert.Equal(0, place.Side);
                    }
                }
                if (scene.Character == FireCharacter.Industrial)
                {
                    bool low = false, sparks = false;
                    foreach (var place in scene.Places)
                    {
                        if (place.Look == PlaceLook.LowFlame) low = true;
                        if (place.Look == PlaceLook.Sparks) sparks = true;
                    }
                    Assert.True(low, "one low flame");
                    Assert.True(sparks, "one spark place");
                }
            }
        }

        [Fact]
        public void WeightsOfTheTableAreKept()
        {
            // Rows of the table with 3 floors (so the window and roof limits do not apply), 20,000 evenly spread rolls each.
            var rows = new (BuildingKind Kind, bool Heavy, FireLevel Level, FireCharacter[] Order, double[] Weights)[]
            {
                (BuildingKind.Home, false, FireLevel.Moderate, new[] { FireCharacter.Smoulder, FireCharacter.Window, FireCharacter.Roof, FireCharacter.Wall, FireCharacter.Industrial }, new[] { 35.0, 45.0, 20.0, 0.0, 0.0 }),
                (BuildingKind.Home, false, FireLevel.Large, new[] { FireCharacter.Smoulder, FireCharacter.Window, FireCharacter.Roof, FireCharacter.Wall, FireCharacter.Industrial }, new[] { 0.0, 35.0, 25.0, 40.0, 0.0 }),
                (BuildingKind.Home, false, FireLevel.Extreme, new[] { FireCharacter.Smoulder, FireCharacter.Window, FireCharacter.Roof, FireCharacter.Wall, FireCharacter.Industrial }, new[] { 0.0, 20.0, 0.0, 80.0, 0.0 }),
                (BuildingKind.Factory, true, FireLevel.Moderate, new[] { FireCharacter.Smoulder, FireCharacter.Window, FireCharacter.Roof, FireCharacter.Wall, FireCharacter.Industrial }, new[] { 0.0, 0.0, 30.0, 0.0, 70.0 }),
                (BuildingKind.Factory, true, FireLevel.Large, new[] { FireCharacter.Smoulder, FireCharacter.Window, FireCharacter.Roof, FireCharacter.Wall, FireCharacter.Industrial }, new[] { 0.0, 0.0, 0.0, 40.0, 60.0 }),
                (BuildingKind.Factory, true, FireLevel.Extreme, new[] { FireCharacter.Smoulder, FireCharacter.Window, FireCharacter.Roof, FireCharacter.Wall, FireCharacter.Industrial }, new[] { 0.0, 0.0, 0.0, 50.0, 50.0 }),
            };

            const int rolls = 20000;
            foreach (var row in rows)
            {
                var counts = new Dictionary<FireCharacter, int>();
                for (int i = 0; i < rolls; i++)
                {
                    var facts = Facts(row.Kind, row.Heavy, row.Level, 0, 3, 0);
                    FireCharacter c = FireScene.Choose(facts, (i + 0.5) / rolls);
                    counts[c] = counts.TryGetValue(c, out int n) ? n + 1 : 1;
                }
                double total = 0.0;
                foreach (double w in row.Weights) total += w;
                for (int k = 0; k < row.Order.Length; k++)
                {
                    double expected = row.Weights[k] / total;
                    double actual = (counts.TryGetValue(row.Order[k], out int got) ? got : 0) / (double)rolls;
                    Assert.InRange(actual, expected - 0.01, expected + 0.01);
                }
            }
        }

        [Fact]
        public void WindowNeedsTwoFloorsAndRoofNeedsFourOrFewer()
        {
            for (int i = 0; i < 20000; i++)
            {
                double roll = (i + 0.5) / 20000;
                Assert.NotEqual(FireCharacter.Window, FireScene.Choose(Facts(BuildingKind.Home, false, FireLevel.Moderate, 0, 1, 0), roll));
                Assert.NotEqual(FireCharacter.Roof, FireScene.Choose(Facts(BuildingKind.Home, false, FireLevel.Large, 0, 5, 0), roll));
            }
        }

        [Fact]
        public void RollOutsideRangeIsRefused()
        {
            var facts = Facts(BuildingKind.Home, false, FireLevel.Large, 0, 3, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => FireScene.Choose(facts, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => FireScene.Choose(facts, -0.1));
            Assert.Throws<ArgumentOutOfRangeException>(() => FireScene.Choose(facts, double.NaN));
        }

        [Fact]
        public void SpeedCornerAndSizeStepAreInTheirRanges()
        {
            foreach (var facts in AllFacts())
            {
                FireScene scene = FireScene.Of(facts);
                Assert.InRange(scene.Speed, 0.85, 1.15);
                Assert.InRange(scene.RoofCorner, 0, 3);
                Assert.InRange(scene.SizeStep, -1, 1);
            }
        }

        [Fact]
        public void OpenCountsGrowWithIntensity()
        {
            foreach (var facts in AllFacts())
            {
                if (facts.Level == FireLevel.Small) continue;
                FireScene scene = FireScene.Of(facts);
                scene.OpenCounts(0.0, out int smoke0, out int flames0);
                Assert.Equal(0, smoke0 + flames0);
                scene.OpenCounts(1.0, out int smokeAll, out int flamesAll);
                Assert.Equal(scene.SmokePlaces, smokeAll);
                Assert.Equal(scene.FlamePlaces, flamesAll);

                int lastSmoke = 0, lastFlames = 0;
                for (int step = 0; step <= 100; step++)
                {
                    scene.OpenCounts(step / 100.0, out int smoke, out int flames);
                    Assert.True(smoke >= lastSmoke && flames >= lastFlames, "never falls when the intensity rises");
                    lastSmoke = smoke;
                    lastFlames = flames;
                }
            }
        }

        [Fact]
        public void OpenCountsAtQuarterHaveSmoke()
        {
            foreach (var facts in AllFacts())
            {
                if (facts.Level == FireLevel.Small) continue;
                FireScene scene = FireScene.Of(facts);
                scene.OpenCounts(0.25, out int smoke, out _);
                Assert.True(smoke >= 1);
            }
        }

        [Fact]
        public void SmoulderFlamesComeAfterSixtyPercentOfTheTime()
        {
            // Find a smoulder scene with many flames.
            FireScene scene = null;
            for (int lot = 0; lot < 500 && scene == null; lot++)
            {
                var candidate = FireScene.Of(Facts(BuildingKind.Home, false, FireLevel.Moderate, 0, 3, lot));
                if (candidate.Character == FireCharacter.Smoulder) scene = candidate;
            }
            Assert.NotNull(scene);

            scene.OpenCounts(0.69, out _, out int early);
            Assert.Equal(0, early);
            scene.OpenCounts(0.72, out _, out int late);
            Assert.True(late >= 1);
        }

        [Fact]
        public void WallOpensMoreThanWindowAtHalfIntensity()
        {
            // Same kind of fire (large, not a factory, 3 floors): the average over many lots is compared, because the
            // speed of each scene differs.
            double wallSum = 0.0, windowSum = 0.0;
            int wallCount = 0, windowCount = 0;
            for (int lot = 0; lot < 2000; lot++)
            {
                FireScene scene = FireScene.Of(Facts(BuildingKind.Home, false, FireLevel.Large, 0, 3, lot));
                scene.OpenCounts(0.5, out int smoke, out int flames);
                double share = (smoke + flames) / (double)scene.Places.Count;
                if (scene.Character == FireCharacter.Wall) { wallSum += share; wallCount++; }
                if (scene.Character == FireCharacter.Window) { windowSum += share; windowCount++; }
            }
            Assert.True(wallCount > 0 && windowCount > 0);
            Assert.True(wallSum / wallCount > windowSum / windowCount);
        }

        [Fact]
        public void OpenCountsDoNotAllocate()
        {
            FireScene scene = FireScene.Of(Facts(BuildingKind.Home, false, FireLevel.Extreme, 0, 5, 3));
            scene.OpenCounts(0.5, out _, out _);
            long before = GC.GetAllocatedBytesForCurrentThread();
            int sum = 0;
            for (int i = 0; i < 100000; i++)
            {
                scene.OpenCounts(i / 100000.0, out int smoke, out int flames);
                sum += smoke + flames;
            }
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.True(sum >= 0);
            Assert.Equal(0, after - before);
        }

        [Fact]
        public void LowQualityThinsFlamesButKeepsSmokeAndAlwaysSomeFlame()
        {
            foreach (var facts in AllFacts())
            {
                if (facts.Level == FireLevel.Small) continue;
                FireScene scene = FireScene.Of(facts);

                bool[] normal = scene.Used(EffectsQuality.Normal);
                bool[] high = scene.Used(EffectsQuality.High);
                for (int i = 0; i < normal.Length; i++)
                {
                    Assert.True(normal[i]);
                    Assert.True(high[i]);
                }

                bool[] low = scene.Used(EffectsQuality.Low);
                bool anyFlame = false;
                for (int i = 0; i < low.Length; i++)
                {
                    if (scene.Places[i].IsSmoke) Assert.True(low[i]);
                    if (scene.Places[i].Look == PlaceLook.Sparks) Assert.False(low[i]);
                    if (scene.Places[i].IsFlame && low[i]) anyFlame = true;
                }
                Assert.True(anyFlame, "never all flames out");
            }
        }

        [Fact]
        public void IndustrialLowFlamesAreBalancedBetweenSides()
        {
            foreach (var facts in AllFacts())
            {
                FireScene scene = FireScene.Of(facts);
                if (scene.Character != FireCharacter.Industrial) continue;
                int side0 = 0, side1 = 0;
                foreach (var place in scene.Places)
                {
                    if (place.Look != PlaceLook.LowFlame) continue;
                    if (place.Side == 0) side0++; else side1++;
                }
                Assert.True(Math.Abs(side0 - side1) <= 1, "low flames on the two sides differ by at most 1");
            }
        }

        [Fact]
        public void LowQualityRuleIsExact()
        {
            int checkedScenes = 0;
            foreach (var facts in AllFacts())
            {
                if (facts.Level == FireLevel.Small) continue;
                FireScene scene = FireScene.Of(facts);
                bool[] used = scene.Used(EffectsQuality.Low);
                bool thin = scene.Places.Count > EffectsRules.LowFullPlaces;
                if (!thin)
                {
                    foreach (bool u in used) Assert.True(u);
                    continue;
                }
                checkedScenes++;
                int wall = 0, roof = 0;
                for (int i = 0; i < scene.Places.Count; i++)
                {
                    ScenePlace place = scene.Places[i];
                    if (place.IsSmoke) { Assert.True(used[i]); continue; }
                    if (place.Look == PlaceLook.Sparks) { Assert.False(used[i]); continue; }
                    int n = place.OnRoof ? roof++ : wall++;
                    Assert.Equal(n % 2 == 0, used[i]);
                }
            }
            Assert.True(checkedScenes > 0);
        }

    }
}
