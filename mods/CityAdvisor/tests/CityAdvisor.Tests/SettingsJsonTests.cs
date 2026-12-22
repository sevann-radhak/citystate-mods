using System;
using System.Globalization;
using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Settings;
using CityAdvisor.src.Core.Transit;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>1.6.0 arreglo: settings.json se escribe y se lee con el JSON propio (las listas de clases del mod no se perdían).</summary>
    public class SettingsJsonTests
    {
        /// <summary>A settings.json with every kind of field (1.5.0 itself wrote no icon and no layer lists: see RealFile150).</summary>
        private const string Settings150 =
            "{\"schema\":7,\"showMarkers\":true,\"showLabels\":false,\"markerScale\":1.25,\"showRings\":true,\"ringOpacity\":0.12," +
            "\"icon\":{\"dock\":false,\"hasPosition\":true,\"x\":0.5,\"y\":0.25,\"anchored\":true,\"right\":false,\"top\":true,\"dx\":-40.5,\"dy\":12}," +
            "\"sortKey\":2,\"filterKey\":1,\"language\":\"es\",\"levelKey\":0,\"subTypes\":[1,3],\"keepFilter\":true,\"keptCategories\":[4,7]," +
            "\"showNatureSources\":false,\"showLowNature\":true,\"textScale\":1.1,\"diagnostics\":true,\"welcomeDone\":true,\"theme\":1," +
            "\"lastSeenVersion\":\"1.5.0\",\"seenNew\":[\"a\",\"b\"],\"homeCard\":false,\"newCityLoads\":2}";

        /// <summary>The text the game's JsonUtility really wrote for 1.5.0: indented, and without icon, transitLayers and fleetLayers.</summary>
        private const string RealFile150 =
            "{\n    \"schema\": 7,\n    \"showMarkers\": true,\n    \"showLabels\": true,\n    \"markerScale\": 1.0,\n    \"showRings\": false,\n" +
            "    \"ringOpacity\": 0.07999999821186066,\n    \"sortKey\": 0,\n    \"filterKey\": 0,\n    \"language\": \"Spanish\",\n    \"levelKey\": 0,\n" +
            "    \"subTypes\": [],\n    \"keepFilter\": false,\n    \"keptCategories\": [],\n    \"showNatureSources\": true,\n    \"showLowNature\": true,\n" +
            "    \"textScale\": 1.0,\n    \"diagnostics\": true,\n    \"welcomeDone\": true,\n    \"theme\": 0,\n    \"lastSeenVersion\": \"1.5.0\",\n" +
            "    \"seenNew\": [\n        \"bus-advice\",\n        \"theme\"\n    ],\n    \"homeCard\": true,\n    \"newCityLoads\": 3\n}";

        private static T In<T>(Action<T> change) where T : new()
        {
            T value = new T();
            change(value);
            return value;
        }

        /// <summary>Runs the action in a culture, and puts the current culture back afterwards.</summary>
        private static void InCulture(string name, Action action)
        {
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo(name);
                action();
            }
            finally
            {
                CultureInfo.CurrentCulture = before;
            }
        }

        private static CityAdvisorSettings Sample()
        {
            CityAdvisorSettings s = new()
            {
                schema = 7,
                showMarkers = true,
                markerScale = 1.375f,
                ringOpacity = 0.1234567f,
                language = "pt-BR \"quoted\" \\ tab\tñ日本",
                lastSeenVersion = null,
                textScale = 1.2f,
                seenNew = { "x\u00e9y", "" },
                subTypes = { 2, 5 },
                icon = new IconPlacement { dock = false, x = 0.3f, dx = -12.5f },
            };
            s.transitLayers.Add(new TransitLayerSettings { mode = 1, showLines = false, showStops = true, showVehicles = false });
            s.transitLayers.Add(new TransitLayerSettings { mode = 4, showLines = true, showStops = false, showVehicles = true });
            s.fleetLayers.Add(new FleetLayerSettings { kind = 2, showVehicles = true, showParked = true, inAllView = false });
            return s;
        }

        private static void AssertSame(CityAdvisorSettings a, CityAdvisorSettings b)
        {
            Assert.Equal(SettingsJson.Write(a), SettingsJson.Write(b));
            Assert.Equal(a.markerScale, b.markerScale);
            Assert.Equal(a.ringOpacity, b.ringOpacity);
            Assert.Equal(a.language, b.language);
            Assert.Equal(a.lastSeenVersion, b.lastSeenVersion);
            Assert.Equal(a.seenNew, b.seenNew);
            Assert.Equal(a.subTypes, b.subTypes);
            Assert.Equal(a.icon.dock, b.icon.dock);
            Assert.Equal(a.icon.x, b.icon.x);
            Assert.Equal(a.icon.dx, b.icon.dx);
            Assert.Equal(a.transitLayers.Count, b.transitLayers.Count);
            Assert.Equal(a.fleetLayers.Count, b.fleetLayers.Count);
        }

        [Fact]
        public void RoundTripKeepsEveryFieldAndBothLayerLists()
        {
            CityAdvisorSettings written = Sample();
            string text = SettingsJson.Write(written);

            CityAdvisorSettings read = new();
            Assert.True(SettingsJson.TryRead(text, read));

            AssertSame(written, read);
            Assert.Equal(2, read.transitLayers.Count);
            Assert.Equal(1, read.transitLayers[0].mode);
            Assert.False(read.transitLayers[0].showLines);
            Assert.Equal(4, read.transitLayers[1].mode);
            Assert.Single(read.fleetLayers);
            Assert.True(read.fleetLayers[0].showParked);
            Assert.Null(read.lastSeenVersion);
            Assert.Equal("pt-BR \"quoted\" \\ tab\tñ日本", read.language);
        }

        [Fact]
        public void RoundTripInSpanishCultureUsesDotsForNumbers()
        {
            InCulture("es-ES", () =>
            {
                string text = SettingsJson.Write(Sample());
                Assert.Contains("\"markerScale\": 1.375", text);
                Assert.Contains("\"icon\": {", text);
                Assert.Contains("\"dx\":-12.5", text);

                CityAdvisorSettings read = new();
                Assert.True(SettingsJson.TryRead(text, read));
                AssertSame(Sample(), read);
                Assert.Equal(-12.5f, read.icon.dx);
            });
        }

        [Fact]
        public void RoundTripInTurkishCultureUsesDotsForNumbers()
        {
            InCulture("tr-TR", () =>
            {
                string text = SettingsJson.Write(Sample());
                Assert.Contains("\"markerScale\": 1.375", text);
                Assert.DoesNotContain("1,375", text);

                CityAdvisorSettings read = new();
                Assert.True(SettingsJson.TryRead(text, read));
                AssertSame(Sample(), read);
            });
        }

        [Fact]
        public void ReadsASettingsFileLikeVersion150WithItsValues()
        {
            CityAdvisorSettings read = new();
            Assert.True(SettingsJson.TryRead(Settings150, read));

            Assert.Equal(7, read.schema);
            Assert.True(read.showMarkers);
            Assert.False(read.showLabels);
            Assert.Equal(1.25f, read.markerScale);
            Assert.Equal(0.12f, read.ringOpacity);
            Assert.False(read.icon.dock);
            Assert.True(read.icon.anchored);
            Assert.Equal(-40.5f, read.icon.dx);
            Assert.Equal(new System.Collections.Generic.List<int> { 1, 3 }, read.subTypes);
            Assert.Equal(new System.Collections.Generic.List<int> { 4, 7 }, read.keptCategories);
            Assert.Equal("es", read.language);
            Assert.True(read.diagnostics);
            Assert.Equal(1, read.theme);
            Assert.Equal("1.5.0", read.lastSeenVersion);
            Assert.Equal(new System.Collections.Generic.List<string> { "a", "b" }, read.seenNew);
            Assert.False(read.homeCard);
            Assert.Equal(2, read.newCityLoads);
        }

        [Fact]
        public void ReadsTheRealFileOf150AndKeepsTheDefaultsOfWhatItNeverWrote()
        {
            CityAdvisorSettings read = new();
            Assert.True(SettingsJson.TryRead(RealFile150, read));

            Assert.True(read.diagnostics);
            Assert.True(read.welcomeDone);
            Assert.Equal("Spanish", read.language);
            Assert.Equal("1.5.0", read.lastSeenVersion);
            Assert.Equal(0.08f, read.ringOpacity);
            Assert.Equal(2, read.seenNew.Count);
            Assert.True(read.icon.dock);
            Assert.False(read.icon.hasPosition);
            Assert.Empty(read.transitLayers);
            Assert.Empty(read.fleetLayers);
        }

        [Fact]
        public void FileWithoutTheListsKeepsTheirDefaults()
        {
            CityAdvisorSettings read = new();
            Assert.True(SettingsJson.TryRead(Settings150, read));

            Assert.Empty(read.transitLayers);
            Assert.Empty(read.fleetLayers);
            Assert.False(read.showNatureSources);   // Present in the file: read as written
        }

        [Fact]
        public void MissingFieldsKeepTheirDefaults()
        {
            CityAdvisorSettings read = new();
            Assert.True(SettingsJson.TryRead("{}", read));

            Assert.True(read.showLabels);
            Assert.Equal(1f, read.markerScale);
            Assert.True(read.homeCard);
            Assert.True(read.showNatureSources);
            Assert.Equal(0, read.schema);
        }

        [Fact]
        public void UnknownFieldsAreIgnoredAndWrongTypesKeepTheDefault()
        {
            CityAdvisorSettings read = new();
            string text = "{\"schema\":7,\"futureField\":{\"deep\":[1,2,{\"x\":true}]},\"markerScale\":\"big\",\"showRings\":1," +
                          "\"subTypes\":\"nope\",\"icon\":5,\"language\":3,\"textScale\":1.2}";
            Assert.True(SettingsJson.TryRead(text, read));

            Assert.Equal(7, read.schema);
            Assert.Equal(1f, read.markerScale);      // A string where a number belongs
            Assert.False(read.showRings);            // A number where a bool belongs
            Assert.Empty(read.subTypes);             // A string where a list belongs
            Assert.NotNull(read.icon);               // A number where an object belongs
            Assert.Null(read.language) ;             // The default of language is null
            Assert.Equal(1.2f, read.textScale);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("{\"schema\":7")]
        [InlineData("[1,2,3]")]
        [InlineData("{\"schema\":7} trailing")]
        [InlineData("{\"markerScale\":NaN}")]
        public void DamagedTextIsRefusedAndTheObjectIsNotTouched(string text)
        {
            CityAdvisorSettings target = Sample();
            string before = SettingsJson.Write(target);

            Assert.False(SettingsJson.TryRead(text, target));

            Assert.Equal(before, SettingsJson.Write(target));
        }

        [Fact]
        public void NonFiniteNumbersAreLeftOutAndTheDefaultStays()
        {
            CityAdvisorSettings s = new() { markerScale = float.NaN, ringOpacity = float.PositiveInfinity, textScale = 1.3f };
            string text = SettingsJson.Write(s);

            Assert.DoesNotContain("markerScale", text);
            Assert.DoesNotContain("ringOpacity", text);

            CityAdvisorSettings read = new();
            Assert.True(SettingsJson.TryRead(text, read));
            Assert.Equal(1f, read.markerScale);
            Assert.Equal(1.3f, read.textScale);
        }

        [Fact]
        public void NullAndDamagedItemsInListsAreSkipped()
        {
            CityAdvisorSettings s = new();
            s.transitLayers.Add(null);
            s.transitLayers.Add(new TransitLayerSettings { mode = 2 });
            string text = SettingsJson.Write(s);

            CityAdvisorSettings read = new();
            Assert.True(SettingsJson.TryRead(text, read));
            Assert.Single(read.transitLayers);
            Assert.Equal(2, read.transitLayers[0].mode);

            CityAdvisorSettings broken = new();
            Assert.True(SettingsJson.TryRead("{\"fleetLayers\":[7,\"x\",{\"kind\":3,\"showVehicles\":true}]}", broken));
            Assert.Single(broken.fleetLayers);
            Assert.Equal(3, broken.fleetLayers[0].kind);
        }

        [Fact]
        public void WriteStartsWithSchemaAndIsStable()
        {
            string text = SettingsJson.Write(Sample());

            Assert.False(text.StartsWith("\uFEFF", StringComparison.Ordinal));
            Assert.StartsWith("{\n    \"schema\": 7,\n", text, StringComparison.Ordinal);   // One setting per line: "diagnostics" is edited by hand
            Assert.Equal(text, SettingsJson.Write(Sample()));
        }

        [Fact]
        public void DefaultsOnlyWriteAndReadBackToDefaults()
        {
            string text = SettingsJson.Write(In<CityAdvisorSettings>(_ => { }));
            CityAdvisorSettings read = In<CityAdvisorSettings>(_ => { });
            read.markerScale = 1.6f;

            Assert.True(SettingsJson.TryRead(text, read));
            Assert.Equal(1f, read.markerScale);
            Assert.True(read.showLabels);
        }
    }
}
