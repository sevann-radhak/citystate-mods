using System.Linq;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>Bus texts of the Transport card and the depot detail: buses in use, free buses and buses missing in the city.</summary>
    public class DepotDemandTests
    {
        private static TextFormatter English() =>
            new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json")));

        [Theory]
        [InlineData(8, 8, 0)]          // All out: no free bus
        [InlineData(7, 1, 6)]
        [InlineData(5, 9, 0)]          // Never below zero
        [InlineData(0, 0, 0)]
        public void FreeIsBusesNotInUse(int depot, int inUse, int expected)
        {
            Assert.Equal(expected, DepotDemand.Free(depot, inUse));
        }

        [Theory]
        [InlineData(20, 8, 12)]
        [InlineData(9, 15, 0)]         // Enough buses in the city: nothing missing
        [InlineData(5, 0, 5)]          // No open depot
        public void CityMissingIsOnlyAboveZeroWhenShort(int needed, int fleet, int expected)
        {
            Assert.Equal(expected, DepotDemand.CityMissing(needed, fleet));
        }

        [Fact]
        public void CardAndPanelBusTextsAreClear()
        {
            TextFormatter text = English();
            Assert.Equal("9 of 15 buses in use", text.Get(TextKeys.CardBuses, 9, 15));
            Assert.Equal("Buses in use: 9 of 15 · Lines need: 9", text.Get(TextKeys.PanelBuses, 9, 15, 9));
            Assert.Equal("Free buses", text.Get(TextKeys.DetailBusesFree));
            Assert.Equal("Buses missing", text.Get(TextKeys.DetailBusesMissing));
        }

        [Fact]
        public void NewBusKeysAreInEveryLanguage()
        {
            string[] keys = { TextKeys.CardBuses, TextKeys.PanelBuses, TextKeys.DetailBusesFree, TextKeys.DetailBusesMissing,
                TextKeys.DetailBusesCity, TextKeys.DetailBusesCityFree };
            foreach (string file in LocFiles.AllFiles())
            {
                var texts = LocFiles.Load(file);
                Assert.All(keys, k => Assert.True(texts.ContainsKey(k) && texts[k].Trim().Length > 0, file + " lacks " + k));
            }
            Assert.Equal(14, LocFiles.AllFiles().Count());
        }
    }
}
