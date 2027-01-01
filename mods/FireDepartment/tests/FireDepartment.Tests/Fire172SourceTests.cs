using System.IO;
using Xunit;

namespace FireDepartment.Tests
{
    // Checks of the code that cannot run here: the order of the checks and the places where the game's state is read.
    public class Fire172SourceTests
    {
        [Fact]
        public void The_trucks_of_the_mod_do_not_ask_the_game_for_its_vehicle_type()
        {
            Assert.DoesNotContain("ServiceVehicleAgentType", Source("Game", "Trucks.cs"));
        }

        [Fact]
        public void The_numbers_are_checked_first_in_Patches_Apply()
        {
            string source = Source("Game", "Patches.cs");
            int apply = source.IndexOf("internal static void Apply(", System.StringComparison.Ordinal);
            int check = source.IndexOf("StationSaves.CheckNumbers", apply, System.StringComparison.Ordinal);
            int firstPatch = source.IndexOf("Add(harmony", apply, System.StringComparison.Ordinal);
            Assert.True(check > apply && check < firstPatch, "CheckNumbers must run before the first patch");
            Assert.Contains("SavesProtected = NumbersRight &&", source);
        }

        [Fact]
        public void Hide_of_a_save_stops_before_the_loop_when_the_numbers_are_wrong()
        {
            string source = Source("Game", "StationSaves.cs");
            int hide = source.IndexOf("internal static void Hide(LotData[]", System.StringComparison.Ordinal);
            int check = source.IndexOf("if (!Patches.NumbersRight) return;", hide, System.StringComparison.Ordinal);
            int loop = source.IndexOf("for (int i = 0; i < lots.Length; i++)", hide, System.StringComparison.Ordinal);
            Assert.True(check > hide && check < loop, "the check of the numbers must come before the loop of Hide");
        }

        // A fire service of another source sets Ready too: without this check, a load would give the wrong number to our stations.
        [Fact]
        public void The_stations_are_not_ready_when_the_numbers_are_wrong()
        {
            string source = Source("Game", "StationContent.cs");
            int prepare = source.IndexOf("internal static void Prepare()", System.StringComparison.Ordinal);
            int check = source.IndexOf("NotReadyReason = WhatIsMissing();", prepare, System.StringComparison.Ordinal);
            int ready = source.IndexOf("Ready = true;", prepare, System.StringComparison.Ordinal);
            Assert.True(prepare > 0 && check > prepare && check < ready, "the check of the numbers must come before Ready");
            Assert.Equal(ready, source.LastIndexOf(" Ready = true;", System.StringComparison.Ordinal) + 1); // the only place that sets it
            int missing = source.IndexOf("private static string WhatIsMissing()", System.StringComparison.Ordinal);
            int numbers = source.IndexOf("if (!Patches.NumbersRight) return \"", missing, System.StringComparison.Ordinal);
            Assert.True(numbers > missing && numbers < source.IndexOf("Family", missing, System.StringComparison.Ordinal), "the numbers are checked first");
        }

        [Fact]
        public void The_random_fires_are_paused_when_the_numbers_are_wrong()
        {
            Assert.Contains("FiresPaused => !Patches.NumbersRight ||", Source("Game", "FireGuard.cs"));
        }

        [Fact]
        public void The_city_reads_the_numbers_for_its_stations_and_its_forecast()
        {
            string source = Source("Game", "City.cs");
            int reads = 0, index = 0;
            while ((index = source.IndexOf("Patches.NumbersRight", index, System.StringComparison.Ordinal)) >= 0)
            {
                reads++;
                index++;
            }
            Assert.Equal(2, reads);
        }

        [Fact]
        public void A_choice_stores_what_the_game_had()
        {
            Assert.Contains("Settings.Current.fireGuardFound = (int)GuardRules.ToStore(Found, stationKnown);", Source("Game", "FireGuard.cs"));
            Assert.Contains("public int fireGuardFound;", Source("Game", "Settings.cs"));
        }

        [Fact]
        public void The_guard_and_the_fire_code_are_started_with_the_scene_and_the_city()
        {
            string mod = Source("", "FireDepartmentMod.cs");
            Assert.Contains("ModLog.Try(\"Fires of the game\", GameFireCode.Look);", mod);
            Assert.Contains("ModLog.Try(\"Trucks of the game\", () => FireGuard.Look(true));", mod);
            Assert.Contains("ModLog.Try(\"Trucks of the game\", () => FireGuard.Look(false));", Source("Game", "FireRunner.cs"));
        }

        private static string Source(string folder, string file)
        {
            return File.ReadAllText(Path.Combine(FindSource(), folder, file));
        }

        private static string FindSource()
        {
            for (var folder = new DirectoryInfo(System.AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string src = Path.Combine(folder.FullName, "src", "FireDepartment", "src");
                if (Directory.Exists(Path.Combine(src, "Game"))) return src;
            }
            throw new DirectoryNotFoundException("The source folder is not above " + System.AppContext.BaseDirectory);
        }
    }
}
