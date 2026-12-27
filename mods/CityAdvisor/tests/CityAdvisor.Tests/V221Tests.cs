using System;
using System.Collections.Generic;
using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Drawing;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Robustness;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Release 2.2.1: the ground under the service areas, the wheel over the icons and the right click that closes the window.</summary>
    public class V221Tests
    {
        [Fact]
        public void AFlatGroundGivesTheSameHeightEverywhere()
        {
            var grid = new GroundGrid((x, z) => 5f);
            Assert.Equal(5f, grid.HeightAt(37f, -12f));
            Assert.Equal(5f, grid.HeightAt(-400f, 900f));
        }

        [Fact]
        public void ASlopeIsReadExactlyBetweenTheGridPoints()
        {
            // A plane is linear, so the bilinear reading is exact, also with negative coordinates.
            var grid = new GroundGrid((x, z) => (0.1f * x) + (0.2f * z));
            Assert.Equal((0.1f * 33.5f) + (0.2f * -7.25f), grid.HeightAt(33.5f, -7.25f), 3);
            Assert.Equal((0.1f * -21f) + (0.2f * -3f), grid.HeightAt(-21f, -3f), 3);
        }

        [Fact]
        public void TwoReadsInTheSameCellReadTheGroundFourTimes()
        {
            int calls = 0;
            var grid = new GroundGrid((x, z) => { calls++; return 1f; });
            _ = grid.HeightAt(5f, 5f);
            _ = grid.HeightAt(7f, 3f);
            Assert.Equal(4, calls);
        }

        [Fact]
        public void ClearChangesTheVersionAndTheGroundIsReadAgain()
        {
            int calls = 0;
            var grid = new GroundGrid((x, z) => { calls++; return 1f; });
            _ = grid.HeightAt(5f, 5f);
            int before = grid.Version;
            grid.Clear();
            Assert.NotEqual(before, grid.Version);
            _ = grid.HeightAt(5f, 5f);
            Assert.Equal(8, calls);
        }

        [Fact]
        public void TheRightClickOnlyClosesAnEmptyClickWithTheWindowOpen()
        {
            Assert.True(RightClickRules.ClosesWindow(stepDone: false, isClick: true, framesSinceBusy: 100, windowVisible: true, otherModWindow: false));
        }

        [Fact]
        public void TheRightClickClosesNothingWhenItClearedSomething()
        {
            Assert.False(RightClickRules.ClosesWindow(stepDone: true, isClick: true, framesSinceBusy: 100, windowVisible: true, otherModWindow: false));
        }

        [Fact]
        public void ADragClosesNothing()
        {
            Assert.False(RightClickRules.ClosesWindow(stepDone: false, isClick: false, framesSinceBusy: 100, windowVisible: true, otherModWindow: false));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(RightClickRules.AfterToolFrames)]
        public void TheClickThatClosedAGameToolDoesNotCloseTheWindow(int frames)
        {
            Assert.False(RightClickRules.ClosesWindow(stepDone: false, isClick: true, framesSinceBusy: frames, windowVisible: true, otherModWindow: false));
        }

        [Fact]
        public void AClickAfterTheToolClosesTheWindow()
        {
            Assert.True(RightClickRules.ClosesWindow(stepDone: false, isClick: true, framesSinceBusy: RightClickRules.AfterToolFrames + 1, windowVisible: true, otherModWindow: false));
        }

        [Fact]
        public void AHiddenWindowOrAnotherModWindowIsNotClosed()
        {
            Assert.False(RightClickRules.ClosesWindow(stepDone: false, isClick: true, framesSinceBusy: 100, windowVisible: false, otherModWindow: false));
            Assert.False(RightClickRules.ClosesWindow(stepDone: false, isClick: true, framesSinceBusy: 100, windowVisible: true, otherModWindow: true));
        }

        // ---- The self-checks count each pass of the game once ----

        [Fact]
        public void APausedGameNeverFailsTheCheck()
        {
            // The game stands still in one pass: the same old number at every scan.
            SelfCheck check = new(0);
            for (int scan = 0; scan < 50; scan++)
            {
                Assert.Equal(SelfCheckResult.Pending, check.Add(5, false));
            }
            // It runs again and writes its numbers: the check passes.
            Assert.Equal(SelfCheckResult.Pending, check.Add(6, true));
            Assert.Equal(SelfCheckResult.Pending, check.Add(7, true));
            Assert.Equal(SelfCheckResult.Pending, check.Add(8, true));
            Assert.Equal(SelfCheckResult.Passed, check.Add(9, true));
        }

        [Fact]
        public void ASlowPassWithOneGoodScanAgrees()
        {
            // Several scans in each slow pass, some with an old number, in passes one after another.
            SelfCheck check = new(0);
            SelfCheckResult last = SelfCheckResult.Pending;
            for (int pass = 3; pass < 8; pass++)
            {
                _ = check.Add(pass, false);
                _ = check.Add(pass, true);
                last = check.Add(pass, false);
                Assert.NotEqual(SelfCheckResult.Failed, last);
            }
            Assert.Equal(SelfCheckResult.Passed, last);
        }

        [Fact]
        public void AGameThatReallyChangedStillFailsTheCheck()
        {
            // The formula is wrong at every scan of every pass: 2 passes skipped, 3 failures, known when the next pass starts.
            SelfCheck check = new();
            for (int pass = 3; pass < 8; pass++)
            {
                Assert.Equal(SelfCheckResult.Pending, check.Add(pass, false));
                Assert.Equal(SelfCheckResult.Pending, check.Add(pass, false));
            }
            Assert.Equal(SelfCheckResult.Failed, check.Add(8, false));
            Assert.Equal(SelfCheckResult.Failed, check.Add(8, true));   // Decided: it stays
        }

        [Fact]
        public void WithoutTheCounterOfTheGameEachScanCounts()
        {
            SelfCheck check = new(0);
            _ = check.Add(null, false);
            _ = check.Add(null, false);
            Assert.Equal(SelfCheckResult.Failed, check.Add(null, false));
        }

        [Fact]
        public void TheMouseCardIsInTheTableAndIsMinor()
        {
            // 2.3.0 added its guide card in front of it, so the card is found by its title, not by its place.
            WhatsNewCard card = WhatsNew.Table.Single(c => c.TitleKey == TextKeys.WhatsNewV221MouseTitle);
            Assert.Equal("2.2.1", card.Version);
            Assert.Equal(TextKeys.WhatsNewV221MouseTitle, card.TitleKey);
            Assert.True(card.Minor);
            Assert.Equal(WhatsNewAction.None, card.Action);
        }

        [Fact]
        public void TheMouseCardKeysExistInTheFourteenLanguages()
        {
            List<string> files = LocFiles.AllFiles().ToList();
            Assert.Equal(14, files.Count);
            foreach (string file in files)
            {
                Dictionary<string, string> texts = LocFiles.Load(file);
                foreach (string key in new[] { TextKeys.WhatsNewV221MouseTitle, TextKeys.WhatsNewV221MouseBody })
                {
                    Assert.True(texts.ContainsKey(key), file + " has no " + key);
                    Assert.False(string.IsNullOrWhiteSpace(texts[key]), file + " has an empty " + key);
                }
            }
        }
    }
}
