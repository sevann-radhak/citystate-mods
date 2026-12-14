using ServiceFinder.src.Core.Localization;
using Xunit;

namespace ServiceFinder.Tests
{
    /// <summary>Short building names: known long names shorten, the number stays, unknown names are kept.</summary>
    public class BuildingNamesTests
    {
        [Theory]
        [InlineData("Educación primaria #4", "Primaria #4")]
        [InlineData("Educación secundaria #2", "Secundaria #2")]
        [InlineData("Comisaría de policía #4", "Policía #4")]
        [InlineData("Cochera de autobuses #1", "Cochera #1")]
        [InlineData("Educación primaria", "Primaria")]
        public void KnownNamesAreShortened(string game, string expected)
        {
            Assert.Equal(expected, BuildingNames.Shorten(game));
        }

        [Theory]
        [InlineData("Hospital #3")]
        [InlineData("Estación de bomberos #1")]
        [InlineData("Elementary school #2")]
        [InlineData("Educación primaria extra #1")]
        public void UnknownNamesAreKept(string game)
        {
            Assert.Equal(game, BuildingNames.Shorten(game));
        }

        [Fact]
        public void CaseAndSpacesDoNotMatter()
        {
            Assert.Equal("Primaria #4", BuildingNames.Shorten("  educación PRIMARIA   #4 "));
        }

        [Fact]
        public void EmptyNameIsReturnedAsIs()
        {
            Assert.Equal(string.Empty, BuildingNames.Shorten(string.Empty));
            Assert.Null(BuildingNames.Shorten(null));
        }
    }
}
