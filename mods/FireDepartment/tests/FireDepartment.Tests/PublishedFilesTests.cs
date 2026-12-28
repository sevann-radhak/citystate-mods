using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace FireDepartment.Tests
{
    /// <summary>The game publishes only some types of files and says nothing about the others. A file that it leaves out is missing for every player.</summary>
    public class PublishedFilesTests
    {
        private static readonly HashSet<string> Shipped = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
        {
            ".csmpkg", ".dll", ".json", ".png", ".jpg", ".jpeg", ".txt", ".md", ".ogg", ".wav", ".fbx",
        };

        [Theory]
        [InlineData("Vehicles")]
        [InlineData("Images")]
        [InlineData("Station")]
        [InlineData("Loc")]
        public void The_game_publishes_every_file_of_the_folder(string folder)
        {
            string[] files = Directory.GetFiles(Path.Combine(ModFolder(), folder), "*", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            Assert.DoesNotContain(files, file => !Shipped.Contains(Path.GetExtension(file)));
        }

        [Theory]
        [InlineData("engine")]
        [InlineData("ladder")]
        public void A_vehicle_has_all_its_files(string vehicle)
        {
            foreach (string file in new[] { "vehicle.json", "albedo.png", "mask.png", "lights.png", "body.txt", "wheel.txt", "flash_left.txt", "flash_right.txt", "lamps.txt" })
            {
                Assert.True(File.Exists(Path.Combine(ModFolder(), "Vehicles", vehicle, file)), vehicle + "/" + file);
            }
        }

        internal static string ModFolder()
        {
            for (var folder = new DirectoryInfo(System.AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string mod = Path.Combine(folder.FullName, "src", "FireDepartment");
                if (File.Exists(Path.Combine(mod, "mod.json"))) return mod;
            }
            throw new DirectoryNotFoundException("src/FireDepartment");
        }
    }
}
