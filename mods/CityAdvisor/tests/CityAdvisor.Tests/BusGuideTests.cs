using System.Collections.Generic;
using System.IO;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.3.0 §4.1: the step the bus guide shows, from what the game shows and what the line has now.</summary>
    public class BusGuideTests
    {
        private static GuideText Step(GuideKind kind, bool laneEditorOn = false, bool busListOn = false, bool connected = false,
            bool routeChanged = false, bool routeUsesTarget = false)
            => BusGuide.Step(kind, laneEditorOn, busListOn, connected, routeChanged, routeUsesTarget);

        [Fact]
        public void LanesNotConnectedAsksToFixUnlessTheLaneEditorIsOpen()
        {
            Assert.Equal(GuideText.Fix, Step(GuideKind.Lanes));
            Assert.Equal(GuideText.Fix, Step(GuideKind.Lanes, busListOn: true));
            Assert.Equal(GuideText.Lanes, Step(GuideKind.Lanes, laneEditorOn: true));
        }

        [Fact]
        public void LanesConnectedMovesOnToTheStopStepAndThenDone()
        {
            Assert.Equal(GuideText.ToStop, Step(GuideKind.Lanes, connected: true));
            Assert.Equal(GuideText.Drag, Step(GuideKind.Lanes, connected: true, busListOn: true));
            Assert.Equal(GuideText.Done, Step(GuideKind.Lanes, connected: true, routeChanged: true));
        }

        [Fact]
        public void LanesConnectedDoneWinsOverTheListBeingOpen()
        {
            Assert.Equal(GuideText.Done, Step(GuideKind.Lanes, laneEditorOn: true, busListOn: true, connected: true, routeChanged: true));
        }

        [Fact]
        public void DragStepShowsTheListOrTheStopStepThenDone()
        {
            Assert.Equal(GuideText.ToStop, Step(GuideKind.Drag));
            Assert.Equal(GuideText.Drag, Step(GuideKind.Drag, busListOn: true));
            Assert.Equal(GuideText.Done, Step(GuideKind.Drag, busListOn: true, routeChanged: true));
        }

        [Fact]
        public void AStopMovedOnTheSameStreetsIsANewRoute()
        {
            // The game puts a new list when a stop moves, also when its streets are the same ones.
            int[] before = { 1, 2, 3 };
            Assert.False(BusGuide.RouteChanged(before, before));
            Assert.True(BusGuide.RouteChanged(before, new[] { 1, 2, 3 }));
        }

        [Fact]
        public void ARouteThatCannotBeReadIsNotANewRoute()
        {
            int[] route = { 1, 2, 3 };
            Assert.False(BusGuide.RouteChanged(route, null));
            Assert.False(BusGuide.RouteChanged(null, route));
            Assert.False(BusGuide.RouteChanged(null, null));
        }

        [Fact]
        public void NoStepShowsAnEmptyPlaceholderInAnyLanguage()
        {
            object[] args = BusGuide.ArgsOf(7, "Bus list");
            foreach (string path in Directory.GetFiles(LocFiles.Folder(), "*.json"))
            {
                Dictionary<string, string> texts = LocFiles.Load(Path.GetFileName(path));
                foreach (string key in new[] { TextKeys.GuideLanes, TextKeys.GuideToStop, TextKeys.GuideDrag, TextKeys.GuideDone })
                {
                    Assert.DoesNotContain("{", string.Format(texts[key], args));
                }
                Assert.Contains("7", string.Format(texts[TextKeys.GuideDrag], args));
                Assert.Contains("Bus list", string.Format(texts[TextKeys.GuideToStop], args));
            }
        }

        [Fact]
        public void DetourIsFixUntilTheRouteUsesTheNewRoadAndHasChanged()
        {
            Assert.Equal(GuideText.Fix, Step(GuideKind.Detour));
            Assert.Equal(GuideText.Fix, Step(GuideKind.Detour, busListOn: true, routeChanged: true));
            Assert.Equal(GuideText.Fix, Step(GuideKind.Detour, routeUsesTarget: true));
            Assert.Equal(GuideText.Done, Step(GuideKind.Detour, routeChanged: true, routeUsesTarget: true));
        }
    }
}
