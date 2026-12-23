using System.IO;
using System.Text.RegularExpressions;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class VersionTests
    {
        [Fact]
        public void The_csproj_and_mod_json_have_the_version_of_the_code()
        {
            string mod = FindModFolder();
            string csproj = File.ReadAllText(Path.Combine(mod, "FireDepartment.csproj"));
            string json = File.ReadAllText(Path.Combine(mod, "mod.json"));

            Assert.Equal(GuideRules.CurrentVersion, Regex.Match(csproj, "<Version>([^<]+)</Version>").Groups[1].Value);
            Assert.Equal(GuideRules.CurrentVersion, Regex.Match(json, "\"version\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value);
        }

        [Theory]
        [InlineData("", "1.1.0", true)] // the first version, 1.0.0
        [InlineData("1.0.0", "1.1.0", true)]
        [InlineData("1.0.9", "1.1.0", true)]
        [InlineData("1.1.0", "1.1.0", false)]
        [InlineData("1.2.0", "1.1.0", false)]
        [InlineData("not a version", "1.1.0", true)]
        public void A_seen_version_is_older_when_it_is_below_the_version(string seen, string version, bool older)
        {
            Assert.Equal(older, GuideRules.IsOlder(seen, version));
        }

        [Theory]
        [InlineData("", "fd_new_130_first")] // the first version, 1.0.0
        [InlineData("1.0.0", "fd_new_130_first")]
        [InlineData("1.0.9", "fd_new_130_first")]
        [InlineData("1.1.0", "fd_new_130_older")]
        [InlineData("1.1.5", "fd_new_130_older")]
        [InlineData("1.2.0", "fd_new_130")]
        [InlineData("1.2.1", "fd_new_130")]
        public void What_s_new_shows_the_first_card_to_players_older_than_1_1_0(string seen, string key)
        {
            Assert.Equal(key, GuideRules.NewsText(seen));
        }

        private static string FindModFolder()
        {
            for (var folder = new DirectoryInfo(System.AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string mod = Path.Combine(folder.FullName, "src", "FireDepartment");
                if (Directory.Exists(Path.Combine(mod, "Loc"))) return mod;
            }
            throw new DirectoryNotFoundException("The Loc folder is not above " + System.AppContext.BaseDirectory);
        }
    }
}
