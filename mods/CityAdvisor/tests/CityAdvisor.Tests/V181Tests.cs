using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Layout;
using CityAdvisor.src.Core.Localization;
using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Robustness;
using CityAdvisor.src.Core.Zoning;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.8.1: the shared key notice, the place and the canvas of the vehicle card, and one line for the lost land value.</summary>
    public class V181Tests
    {
        // The game canvas at 100 % UI scale and 16:9, centre at 0,0. The card is 560 x 520.
        private static readonly Box Screen = new Box(-1920f, -1080f, 1920f, 1080f);
        private const float W = 560f, H = 520f, Gap = 60f;

        private static Box CardAt((float X, float Y) at, float h = H)
        {
            return new Box(at.X - (W / 2f), at.Y - (h / 2f), at.X + (W / 2f), at.Y + (h / 2f));
        }

        // ---------- keys ----------

        [Fact]
        public void AKeyThatIsNotSetIsSharedWithNobody()
        {
            // KeyCode.None is 0. Fire Department registers its map key without a key.
            Assert.Empty(KeyClash.OwnersOf(0, new List<(string Owner, int Key, bool Self)> { ("Fire Department", 0, false) }));
        }

        [Fact]
        public void TheSignatureDoesNotDependOnTheOrderOfTheMods()
        {
            string a = KeyNotice.Signature(new[] { ("F6", "Fire It"), ("F9", "Other"), ("F6", "Fire It") });
            string b = KeyNotice.Signature(new[] { ("F9", "Other"), ("F6", "Fire It") });
            Assert.Equal("F6=Fire It|F9=Other", a);
            Assert.Equal(a, b);
            Assert.Null(KeyNotice.Signature(new (string Key, string Owner)[0]));
            Assert.Null(KeyNotice.Signature(null));
        }

        [Fact]
        public void TheNoticeShowsOncePerSetOfSharedKeys()
        {
            Assert.True(KeyNotice.ShouldShow("F6=Fire It", null, 0));
            Assert.False(KeyNotice.ShouldShow("F6=Fire It", "F6=Fire It", 0));
            Assert.True(KeyNotice.ShouldShow("F6=Fire It|F9=Other", "F6=Fire It", 0));   // A new mod: a new notice
            Assert.True(KeyNotice.ShouldShow("F6=Fire It", null, KeyNotice.MaxInterrupts));
            Assert.False(KeyNotice.ShouldShow("F6=Fire It", null, KeyNotice.MaxInterrupts + 1));
            Assert.False(KeyNotice.ShouldShow(null, null, 0));
        }

        // ---------- the vehicle card ----------

        [Fact]
        public void TheCardsAreOverTheAlertsAndTheWindows()
        {
            Assert.Equal((0, 2), LayerOrder.CardsOf(0, 1, 0, 1));   // The game's values: alerts 1, windows 1
            Assert.Equal((0, 8), LayerOrder.CardsOf(0, 7, 0, 1));
            Assert.Equal((3, 6), LayerOrder.CardsOf(1, 9, 3, 5));
        }

        [Fact]
        public void TheCardStandsOnTheRightOfItsVehicle()
        {
            Assert.Equal((340f, 0f), VehicleCardPlace.Beside(Screen, null, 0f, 0f, W, H, Gap));
        }

        [Fact]
        public void NearTheRightEdgeTheCardStandsOnTheLeft()
        {
            Assert.Equal((1360f, 0f), VehicleCardPlace.Beside(Screen, null, 1700f, 0f, W, H, Gap));
        }

        [Theory]
        [InlineData(-1000f)]
        [InlineData(-3000f)]
        public void TheCardNeverCoversTheBottomBar(float vehicleY)
        {
            Box card = CardAt(VehicleCardPlace.Beside(Screen, null, 0f, vehicleY, W, H, Gap));
            Assert.Equal(-1080f + VehicleCardPlace.BottomBar + VehicleCardPlace.Margin, card.Y0, 3);
        }

        [Fact]
        public void TheCardDoesNotCoverTheOpenPanel()
        {
            var panel = new Box(400f, -950f, 1860f, 950f);
            foreach (float x in new[] { -1900f, -500f, 0f, 300f, 390f, 1000f })
            {
                Box card = CardAt(VehicleCardPlace.Beside(Screen, new[] { panel }, x, 0f, W, H, Gap));
                Assert.Equal(0f, card.OverlapWith(panel));
                Assert.True(card.X0 >= Screen.X0 && card.X1 <= Screen.X1);
            }
        }

        [Fact]
        public void WithTwoWindowsTheCardUsesTheFreeSpaceBetweenThem()
        {
            var a = new Box(-1920f, -1080f, -700f, 1080f);
            var b = new Box(100f, -1080f, 1920f, 1080f);
            Box card = CardAt(VehicleCardPlace.Beside(Screen, new[] { a, b }, 0f, 0f, W, H, Gap));
            Assert.Equal(0f, card.OverlapWith(a) + card.OverlapWith(b));
        }

        [Fact]
        public void ADraggedCardStaysInsideAndATooHighCardKeepsItsTitleBar()
        {
            Assert.Equal((1620f, 800f), VehicleCardPlace.Inside(Screen, 5000f, 5000f, W, H));
            Box high = CardAt(VehicleCardPlace.Inside(Screen, 0f, 0f, W, 2400f), 2400f);
            Assert.Equal(Screen.Y1 - VehicleCardPlace.Margin, high.Y1, 3);
        }

        // ---------- the lost land value ----------

        [Fact]
        public void TheLostLandValueIsOneLineWithAShortTitle()
        {
            var text = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("Spanish.json")));
            var e = new LotEvent(LotEventKind.None, 0, 3f, "Land value is lower: fires nearby.");
            LotListView view = LotEventText.Into(null, e, text);
            Assert.Equal(text.Get(TextKeys.LotEventValueTitle), view.Title);
            Assert.Equal(new[] { text.Get(TextKeys.LotEventLandValue, 3) }, view.Event);

            var list = new LotListView { Title = "t", Lines = new List<LotListLine> { new() { Text = "a", Met = true } }, Advice = "old" };
            Assert.Equal(new[] { text.Get(TextKeys.LotEventLandValue, 3) }, LotEventText.Into(list, e, text).Event);
            Assert.Equal("t", list.Title);
            Assert.Equal("old", list.Advice);
        }

        [Fact]
        public void AnUnknownStateKeepsTheSentenceOfTheOtherMod()
        {
            var text = new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));
            LotListView view = LotEventText.Into(null, new LotEvent(LotEventKind.Other, 0, 2f, "Flooded."), text);
            Assert.Equal("Flooded.", view.Title);
            Assert.Equal(new[] { text.Get(TextKeys.LotEventLandValue, 2) }, view.Event);
        }
    }
}
