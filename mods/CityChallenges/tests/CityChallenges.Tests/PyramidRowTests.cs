using System;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>Part 1 of the Great Pyramid: the catalog row, the model row, the stage files and the triangles.</summary>
    public class PyramidRowTests
    {
        private static WonderCatalog Real()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static WonderDefinition Pyramid()
        {
            return Real().Find("pyramid");
        }

        private static WonderRecord Record(int start)
        {
            return new WonderRecord { Id = "pyramid", StartMonth = start };
        }

        [Fact]
        public void The_catalog_row_is_a_wonder_at_level_8_with_a_path_and_a_share_of_60()
        {
            WonderDefinition pyramid = Pyramid();

            Assert.NotNull(pyramid);
            Assert.Equal(8, pyramid.Level);
            Assert.False(pyramid.IsMonument);
            Assert.False(pyramid.IsLandmark);
            Assert.True(pyramid.NeedsPath);
            Assert.Equal(60, pyramid.IncomeShare);
        }

        [Fact]
        public void The_catalog_row_has_the_price_and_the_stages_of_PyramidValues()
        {
            WonderDefinition pyramid = Pyramid();

            Assert.Equal(PyramidValues.PriceMonths, pyramid.PriceMonths);
            Assert.Equal(PyramidValues.MinPrice, pyramid.MinPrice);
            Assert.Equal(PyramidValues.StageMonths, pyramid.StageMonths);
            Assert.Equal(5, pyramid.StageCount);
        }

        [Fact]
        public void The_pyramid_is_the_last_row_of_the_catalog_file()
        {
            Assert.Equal("pyramid", Real().Wonders.Last().Id);
        }

        [Fact]
        public void The_stage_of_the_pyramid_follows_its_months()
        {
            WonderDefinition pyramid = Pyramid();

            Assert.Equal(1, WonderRules.StageOf(pyramid, Record(100), 100));
            Assert.Equal(1, WonderRules.StageOf(pyramid, Record(100), 101));
            Assert.Equal(2, WonderRules.StageOf(pyramid, Record(100), 102));
            Assert.Equal(3, WonderRules.StageOf(pyramid, Record(100), 105));
            Assert.Equal(4, WonderRules.StageOf(pyramid, Record(100), 108));
            Assert.Equal(4, WonderRules.StageOf(pyramid, Record(100), 111));
            Assert.Equal(5, WonderRules.StageOf(pyramid, Record(100), 112));
        }

        [Fact]
        public void The_price_is_the_least_price_or_the_months_of_income_whichever_is_more()
        {
            WonderDefinition pyramid = Pyramid();

            Assert.Equal(250000, WonderRules.Price(pyramid, 0));
            Assert.Equal(250000, WonderRules.Price(pyramid, 41666));
            Assert.Equal(250002, WonderRules.Price(pyramid, 41667));
            Assert.Equal(444000, WonderRules.Price(pyramid, 74000));
        }

        [Fact]
        public void The_largest_income_share_is_180_with_one_landmark_and_at_most_200()
        {
            WonderCatalog catalog = Real();
            int monuments = catalog.Wonders.Where(w => !w.IsLandmark).Sum(w => w.IncomeShare);
            int landmark = catalog.Wonders.Where(w => w.IsLandmark).Max(w => w.IncomeShare);

            Assert.Equal(180, monuments + landmark); // monuments and wonders, including the Pyramid, plus one landmark
            Assert.True(monuments + landmark <= 200);
        }

        [Fact]
        public void The_lighthouse_has_the_twelve_seats_of_1_4_and_the_others_none_but_the_pyramid()
        {
            MonumentModel lighthouse = MonumentModel.Find("lighthouse");
            Assert.Equal(12, lighthouse.Seats.Length);
            for (int i = 0; i < 12; i++)
            {
                Assert.Equal(-20f + 3.6f * i, lighthouse.Seats[i].X, 4);
                Assert.Equal(0.35f, lighthouse.Seats[i].Y, 4);
                Assert.Equal(-22f, lighthouse.Seats[i].Z, 4);
                Assert.Equal(180f, lighthouse.Seats[i].Yaw, 4);
            }

            foreach (MonumentModel row in MonumentModel.All.Where(r => r.Id != "lighthouse" && r.Id != "pyramid"))
            {
                Assert.Empty(row.Seats);
            }
        }

        [Fact]
        public void The_pyramid_has_24_seats_8_small_fires_and_1_lamp_all_inside_its_box()
        {
            MonumentModel row = MonumentModel.Find("pyramid");

            Assert.Equal(24, row.Seats.Length);
            Assert.Equal(8, row.Fires.Length);
            Assert.All(row.Fires, fire => Assert.False(fire.Large));
            Assert.Single(row.Lamps);

            foreach (SeatSpot seat in row.Seats) Assert.True(seat.X >= row.MinX && seat.X <= row.MaxX && seat.Z >= row.MinZ && seat.Z <= row.MaxZ);
            foreach (FireSpot fire in row.Fires) Assert.True(fire.X >= row.MinX && fire.X <= row.MaxX && fire.Z >= row.MinZ && fire.Z <= row.MaxZ);
            foreach (LampSpot lamp in row.Lamps) Assert.True(lamp.X >= row.MinX && lamp.X <= row.MaxX && lamp.Z >= row.MinZ && lamp.Z <= row.MaxZ);
        }

        [Fact]
        public void The_pyramid_stage_files_are_packed_with_the_right_names()
        {
            MonumentModel row = MonumentModel.Find("pyramid");

            Assert.True(row.Packed);
            Assert.Equal(new[] { "stage1.gz.txt", "stage1_far.gz.txt" }, row.StageFiles(1).ToArray());
            Assert.Equal(new[] { "stage5.gz.txt", "stage5_far.gz.txt", "stage5_close.gz.txt" }, row.StageFiles(5).ToArray());
        }

        [Fact]
        public void The_old_rows_have_no_packed_stage_file_names()
        {
            foreach (MonumentModel row in MonumentModel.All.Where(r => r.Id != "pyramid"))
            {
                Assert.False(row.Packed, row.Id);
                for (int stage = 1; stage <= row.Stages; stage++)
                {
                    foreach (string file in row.StageFiles(stage).Where(f => !f.Contains("close")))
                    {
                        Assert.False(file.EndsWith(".gz.txt", StringComparison.Ordinal), row.Id + " " + file);
                    }
                }
            }
        }

        [Fact]
        public void The_pyramid_triangles_per_stage_match_the_files()
        {
            MonumentModel row = MonumentModel.Find("pyramid");
            string folder = Path.Combine(WonderMeshTests.WonderFolder(), row.Folder);
            int[] near = { 6142, 7028, 8886, 9978, 5284 };
            int[] far = { 1764, 2574, 3930, 3880, 1918 };

            for (int stage = 1; stage <= 5; stage++)
            {
                Assert.Equal(near[stage - 1], Triangles(folder, "stage" + stage + ".gz.txt"));
                Assert.Equal(far[stage - 1], Triangles(folder, "stage" + stage + "_far.gz.txt"));
            }
            Assert.Equal(85547, Triangles(folder, "stage5_close.gz.txt"));
        }

        [Fact]
        public void Every_ground_limit_is_zero_except_the_pyramid()
        {
            foreach (MonumentModel row in MonumentModel.All.Where(r => r.Id != "pyramid"))
            {
                Assert.Equal(0f, row.GroundLimit);
            }
            Assert.Equal(10f, MonumentModel.Find("pyramid").GroundLimit);
        }

        private static int Triangles(string folder, string file)
        {
            MeshData mesh;
            using (Stream stream = File.OpenRead(Path.Combine(folder, file)))
            {
                mesh = WonderMesh.Read(stream, packed: true);
            }
            Assert.All(mesh.Positions, value => Assert.True(float.IsFinite(value), file + " has a value that is not a number."));
            return mesh.Triangles.Length / 3;
        }
    }
}
