using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>
    /// The top of the Great Pyramid is golden, as on the cover. The first 1.8.0 had it orange: green was 0.65 of red.
    /// The numbers come from the baked picture, the one that the game gets, not from its source.
    /// </summary>
    public class GoldTopTests
    {
        private static readonly string Pyramid = Path.Combine(AppContext.BaseDirectory, "Wonders", "Pyramid");

        [Fact]
        public void The_baked_top_is_gold_and_not_orange()
        {
            byte[] data = Unzip("albedo.dxt1.gz.txt");
            const int blocks = 2048 / 4;
            double red = 0, green = 0, blue = 0;
            int count = 0;
            // The gold is at x 1024 to 1536 and y 0 to 512 from the top. The file starts with the lowest row.
            for (int row = 400; row < 496; row++)
            {
                for (int column = 272; column < 368; column++)
                {
                    int at = (row * blocks + column) * 8;
                    for (int end = 0; end < 4; end += 2)
                    {
                        int colour = data[at + end] | data[at + end + 1] << 8;
                        red += (colour >> 11 & 31) / 31.0;
                        green += (colour >> 5 & 63) / 63.0;
                        blue += (colour & 31) / 31.0;
                        count++;
                    }
                }
            }
            Assert.InRange(red / count, 0.75, 0.92);
            Assert.InRange(green / red, 0.78, 0.90);
            Assert.InRange(blue / red, 0.18, 0.35);
        }

        [Fact]
        public void Two_flood_lights_show_the_top_at_night_and_the_set_keeps_to_the_limit_of_real_lights()
        {
            LifeSpots spots = LifeSpots.Parse(File.ReadAllText(Path.Combine(Pyramid, "life_spots.txt")));
            Assert.Equal(2, spots.Floods.Count(f => f.AimY > 84f && f.Y > 84f));
            Assert.True(spots.Floods.Count + spots.Fires.Count < LifeLights.MaxLights);
        }

        private static byte[] Unzip(string name)
        {
            using (var file = new GZipStream(File.OpenRead(Path.Combine(Pyramid, name)), CompressionMode.Decompress))
            using (var all = new MemoryStream())
            {
                file.CopyTo(all);
                return all.ToArray();
            }
        }
    }
}
