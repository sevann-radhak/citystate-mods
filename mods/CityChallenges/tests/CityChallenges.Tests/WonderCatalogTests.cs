using System;
using System.IO;
using CityChallenges.Core;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>The world wonder catalog (wonders.json): the real file, the monuments, and each bad case.</summary>
    public class WonderCatalogTests
    {
        private const string Head = "{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[";

        private static string RealFile()
        {
            return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json"));
        }

        /// <summary>A file with one entry, written by the test.</summary>
        private static string One(string entry)
        {
            return Head + entry + "]}";
        }

        [Fact]
        public void The_real_file_has_the_five_entries_in_the_order_of_the_levels_with_their_values()
        {
            WonderCatalog catalog = WonderCatalog.Parse(RealFile());
            Assert.Equal(12, catalog.Wonders.Count);
            Assert.Equal("obelisk", catalog.Wonders[0].Id);
            Assert.Equal("stonehenge", catalog.Wonders[1].Id);
            Assert.Equal("moai", catalog.Wonders[2].Id);
            Assert.Equal("pisa", catalog.Wonders[3].Id);
            Assert.Equal("lighthouse", catalog.Wonders[4].Id);
            WonderDefinition moai = catalog.Find("moai");
            Assert.True(moai.IsMonument);
            Assert.False(moai.NeedsPath);
            Assert.Equal(2, moai.Level);
            Assert.Equal(0, moai.PriceMonths);
            Assert.Equal(60000, moai.MinPrice);
            Assert.Empty(moai.StageMonths);
            WonderDefinition pisa = catalog.Find("pisa");
            Assert.True(pisa.IsMonument);
            Assert.False(pisa.NeedsPath);
            Assert.Equal(3, pisa.Level);
            Assert.Equal(0, pisa.PriceMonths);
            Assert.Equal(90000, pisa.MinPrice);
            Assert.Empty(pisa.StageMonths);

            WonderDefinition obelisk = catalog.Find("obelisk");
            Assert.True(obelisk.IsMonument);
            Assert.False(obelisk.NeedsPath);
            Assert.Equal(0, obelisk.Level);
            Assert.Equal(0, obelisk.PriceMonths);
            Assert.Equal(10000, obelisk.MinPrice);
            Assert.Empty(obelisk.StageMonths);
            Assert.Equal(0, obelisk.BuildMonths);
            Assert.Equal(1, obelisk.StageCount);

            WonderDefinition stonehenge = catalog.Find("stonehenge");
            Assert.True(stonehenge.IsMonument);
            Assert.False(stonehenge.NeedsPath);
            Assert.Equal(1, stonehenge.Level);
            Assert.Equal(30000, stonehenge.MinPrice);
            Assert.Equal(1, stonehenge.StageCount);
        }

        [Fact]
        public void The_six_landmarks_follow_the_lighthouse_with_their_paths_and_buildings()
        {
            WonderCatalog catalog = WonderCatalog.Parse(RealFile());
            var expected = new[]
            {
                new[] { "factory", "industry", "industry" },
                new[] { "market", "commerce", "shops" },
                new[] { "offices", "commerce", "offices" },
                new[] { "palmhouse", "middle", "none" },
                new[] { "library", "education", "university" },
                new[] { "arch", "traffic", "none" }
            };
            for (int i = 0; i < expected.Length; i++)
            {
                WonderDefinition landmark = catalog.Wonders[5 + i];
                Assert.Equal(expected[i][0], landmark.Id);
                Assert.True(landmark.IsLandmark);
                Assert.Equal(expected[i][1], landmark.Path);
                Assert.Equal(expected[i][2], landmark.Building);
                Assert.Equal(1, landmark.PathPoint);
                Assert.Equal(6, landmark.Level);
                Assert.Equal(40, landmark.IncomeShare);
                Assert.Equal(4, landmark.PriceMonths);
                Assert.Equal(150000, landmark.MinPrice);
                Assert.True(landmark.NeedsPath);
                Assert.Equal(new[] { 6 }, landmark.StageMonths);
                Assert.Equal(expected[i][2] != "none", landmark.IsReal);
            }
        }

        [Theory]
        [InlineData("\"path\": \"nope\", ")]
        [InlineData("\"path\": \"industry\", \"building\": \"castle\", ")]
        [InlineData("\"path\": \"industry\", \"building\": \"shops\", \"pathPoint\": -1, ")]
        public void A_bad_landmark_field_stops_the_file_with_the_id(string bad)
        {
            string json = "{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"bad_landmark\",\"kind\":\"landmark\",\"level\":6," +
                bad + "\"incomeShare\":40,\"priceMonths\":4,\"minPrice\":150000,\"needsPath\":true,\"stageMonths\":[6]}]}";
            var error = Assert.Throws<FormatException>(() => WonderCatalog.Parse(json));
            Assert.Contains("bad_landmark", error.Message);
        }

        [Fact]
        public void A_path_on_a_monument_stops_the_file()
        {
            string json = "{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"obelisk\",\"kind\":\"monument\",\"level\":0,\"path\":\"industry\"," +
                "\"incomeShare\":5,\"priceMonths\":0,\"minPrice\":10000,\"needsPath\":false,\"stageMonths\":[]}]}";
            var error = Assert.Throws<FormatException>(() => WonderCatalog.Parse(json));
            Assert.Contains("obelisk", error.Message);
        }

        [Fact]
        public void The_lighthouse_keeps_its_values_and_needs_a_path()
        {
            WonderDefinition lighthouse = WonderCatalog.Parse(RealFile()).Find("lighthouse");
            Assert.NotNull(lighthouse);
            Assert.False(lighthouse.IsMonument);
            Assert.True(lighthouse.NeedsPath);
            Assert.Equal(4, lighthouse.Level);
            Assert.Equal(3, lighthouse.PriceMonths);
            Assert.Equal(100000, lighthouse.MinPrice);
            Assert.Equal(new[] { 2, 4, 8 }, lighthouse.StageMonths);
            Assert.Equal(8, lighthouse.BuildMonths);
            Assert.Equal(4, lighthouse.StageCount);
        }

        [Fact]
        public void An_unknown_id_is_not_found()
        {
            Assert.Null(WonderCatalog.Parse(RealFile()).Find("moonbase"));
        }

        [Fact]
        public void A_monument_with_level_zero_and_no_stages_is_accepted()
        {
            WonderDefinition def = WonderCatalog.Parse(One(
                "{\"id\":\"a\",\"incomeShare\":5,\"kind\":\"monument\",\"level\":0,\"needsPath\":false,\"priceMonths\":0,\"minPrice\":10000,\"stageMonths\":[]}")).Find("a");
            Assert.True(def.IsMonument);
            Assert.Equal(0, def.Level);
            Assert.Equal(0, def.BuildMonths);
        }

        [Fact]
        public void A_wonder_defaults_are_read_from_the_file_fields()
        {
            WonderDefinition def = WonderCatalog.Parse(One(
                "{\"id\":\"a\",\"incomeShare\":30,\"kind\":\"wonder\",\"level\":4,\"needsPath\":true,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]}")).Find("a");
            Assert.False(def.IsMonument);
            Assert.True(def.NeedsPath);
        }

        [Theory]
        [InlineData("{\"format\":\"city-levels\",\"version\":1,\"wonders\":[]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":2,\"wonders\":[]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[]}")]
        [InlineData("[]")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[5]}")]
        // No id, and two entries with the same id.
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]},{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]}]}")]
        // Kind: missing, or not monument or wonder.
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"temple\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]}]}")]
        // needsPath: missing, or not true or false.
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":\"yes\",\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]}]}")]
        // Numbers: negative level, negative price, a fraction, a level that is not a whole number.
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"monument\",\"needsPath\":false,\"level\":-1,\"priceMonths\":0,\"minPrice\":0,\"stageMonths\":[]}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":-1,\"minPrice\":0,\"stageMonths\":[2]}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":-5,\"stageMonths\":[2]}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4.5,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2]}]}")]
        // Stages: missing, not a list, not rising, below 1, or not whole.
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":2}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[4,2]}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[0,2]}]}")]
        [InlineData("{\"format\":\"city-wonders\",\"version\":1,\"wonders\":[{\"id\":\"a\",\"kind\":\"wonder\",\"needsPath\":true,\"level\":4,\"priceMonths\":3,\"minPrice\":0,\"stageMonths\":[2.5]}]}")]
        public void A_bad_file_is_refused(string json)
        {
            Assert.Throws<FormatException>(() => WonderCatalog.Parse(json));
        }
    }
}
