using CityAdvisor.src.Core.Settings;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>2.0.0: the safe look of the map markers ("simpleMarkers" in settings.json). Off by default; no button.</summary>
    public class SimpleMarkersSettingsTests
    {
        [Fact]
        public void TheSimpleLookIsOffByDefault()
        {
            Assert.False(new CityAdvisorSettings().simpleMarkers);
        }

        [Fact]
        public void TheWrittenFileHasTheFieldAndReadsItBack()
        {
            string text = SettingsJson.Write(new CityAdvisorSettings { simpleMarkers = true });
            Assert.Contains("\"simpleMarkers\": true", text);

            var read = new CityAdvisorSettings();
            Assert.True(SettingsJson.TryRead(text, read));
            Assert.True(read.simpleMarkers);
        }

        [Fact]
        public void AFileWithoutTheFieldKeepsTheDefault()
        {
            var read = new CityAdvisorSettings();
            Assert.True(SettingsJson.TryRead("{\"showLabels\": true}", read));
            Assert.False(read.simpleMarkers);
        }
    }
}
