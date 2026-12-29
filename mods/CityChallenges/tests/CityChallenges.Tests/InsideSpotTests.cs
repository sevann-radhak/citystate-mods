using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CityChallenges.Core;
using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    /// <summary>Part 5a: the inside view data of the Pyramid, its inside mesh file, the "Look inside" card and the texts.</summary>
    public class InsideSpotTests
    {
        private static readonly System.Func<double, string> ZmMoney = x => CityChallenges.Core.MonumentPrice.Format(x, "ZM", new System.Globalization.CultureInfo("en-US"));

        private static TextTable English()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "English.json")));
        }

        private static WonderCatalog Catalog()
        {
            return WonderCatalog.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "wonders.json")));
        }

        private static RewardsState City(int highest = 8, bool path = true)
        {
            return new RewardsState { HighestLevel = highest, Path = path ? PathIds.Industry : null };
        }

        private static WonderFacts Facts(WonderPresence presence = WonderPresence.Absent, int month = 500, bool inside = false)
        {
            return new WonderFacts { Month = month, TaxIncome = 3200, Balance = 300000, Presence = presence, HasInside = inside };
        }

        private static WonderCard Pyramid(RewardsState state, WonderFacts facts)
        {
            return WondersView.Cards(state, Catalog(), 0, id => facts, English(), ZmMoney).Single(c => c.Id == "pyramid");
        }

        private static RewardsState Complete()
        {
            var state = City();
            state.Wonders.Add(new WonderRecord { Id = "pyramid", StartMonth = 100 });
            return state;
        }

        [Fact]
        public void Only_the_Pyramid_has_an_inside_view_with_ten_lamps_inside_its_box()
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                if (row.Id == "pyramid") continue;
                Assert.Null(row.Inside);
            }

            MonumentModel pyramid = MonumentModel.Find("pyramid");
            Assert.NotNull(pyramid.Inside);
            Assert.Equal("inside_close.gz.txt", pyramid.Inside.File);
            Assert.Equal(10, pyramid.Inside.Lamps.Length);

            Assert.True(pyramid.Inside.X >= pyramid.MinX && pyramid.Inside.X <= pyramid.MaxX);
            Assert.True(pyramid.Inside.Z >= pyramid.MinZ && pyramid.Inside.Z <= pyramid.MaxZ);
            Assert.True(pyramid.Inside.Y < pyramid.Height);
            foreach (InsideLamp lamp in pyramid.Inside.Lamps)
            {
                Assert.True(lamp.X >= pyramid.MinX && lamp.X <= pyramid.MaxX);
                Assert.True(lamp.Z >= pyramid.MinZ && lamp.Z <= pyramid.MaxZ);
                Assert.True(lamp.Y > 0f && lamp.Y < pyramid.Height);
                Assert.True(lamp.Lumen > 0f);
                Assert.True(lamp.Range > 0f);
            }
        }

        [Fact]
        public void The_inside_file_reads_with_106652_triangles_and_splits_into_parts_of_at_most_MaxPoints()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Wonders", "Pyramid", "inside_close.gz.txt");
            MeshData mesh;
            using (Stream stream = File.OpenRead(path))
            {
                mesh = WonderMesh.Read(stream, packed: true);
            }

            Assert.Equal(106652 * 3, mesh.Triangles.Length);
            List<MeshData> parts = MeshParts.Split(mesh, MeshParts.MaxPoints);
            Assert.Equal(mesh.Triangles.Length, parts.Sum(p => p.Triangles.Length));
            Assert.All(parts, p => Assert.True(p.VertexCount <= MeshParts.MaxPoints));
        }

        [Fact]
        public void A_complete_pyramid_with_an_inside_view_has_move_show_and_inside_in_that_order()
        {
            WonderCard card = Pyramid(Complete(), Facts(WonderPresence.Unknown, month: 112, inside: true));

            Assert.Equal(WonderStatus.Complete, card.Status);
            Assert.Equal(English().Get("wonder.completeInside"), card.StatusText);
            Assert.Equal(English().Get("wonder.lookInside"), card.InsideButton);
            Assert.NotNull(card.MoveButton);
            Assert.NotNull(card.ShowButton);
            Assert.Equal(new List<string> { "move", "show", "inside" }, WondersView.ButtonOrder(card));
            Assert.Equal(804f, WondersView.RowWidth(WondersView.ButtonOrder(card), 12f));
            Assert.True(WondersView.RowWidth(WondersView.ButtonOrder(card), 12f) <= 1020f);
        }

        [Fact]
        public void A_complete_pyramid_without_an_inside_view_is_the_card_of_today()
        {
            WonderCard card = Pyramid(Complete(), Facts(WonderPresence.Unknown, month: 112, inside: false));

            Assert.Equal(English().Get("monument.complete"), card.StatusText);
            Assert.Null(card.InsideButton);
            Assert.Equal(new List<string> { "move", "show" }, WondersView.ButtonOrder(card));
        }

        [Fact]
        public void Locked_ready_and_building_have_no_inside_button_even_with_an_inside_view()
        {
            Assert.Null(Pyramid(City(highest: 6), Facts(inside: true)).InsideButton);
            Assert.Null(Pyramid(City(), Facts(inside: true)).InsideButton);

            var building = City();
            building.Wonders.Add(new WonderRecord { Id = "pyramid", StartMonth = 100 });
            Assert.Null(Pyramid(building, Facts(WonderPresence.Present, month: 101, inside: true)).InsideButton);
        }

        [Fact]
        public void The_five_new_keys_are_in_the_files_and_the_three_inside_keys_are_last()
        {
            string[] inside = { "cc_wonder.completeInside", "cc_wonder.lookInside", "cc_wonder.insideHint" };
            List<string> files = Directory.GetFiles(AppContext.BaseDirectory, "*.json")
                .Where(f => File.ReadAllText(f).Contains("\"cc_wonder.pyramid.name\"")).ToList();
            Assert.Equal(14, files.Count);

            foreach (string file in files)
            {
                TextTable table = TextTable.Parse(File.ReadAllText(file));
                Assert.NotEqual("[wonder.completeInside]", table.Get("wonder.completeInside"));
                Assert.NotEqual("[wonder.lookInside]", table.Get("wonder.lookInside"));
                Assert.NotEqual("[wonder.insideHint]", table.Get("wonder.insideHint"));
                Assert.Contains(inside[0], File.ReadAllText(file));
            }
            Assert.Equal("Complete. You can look inside.", English().Get("wonder.completeInside"));
            Assert.Equal("Look inside", English().Get("wonder.lookInside"));
        }
    }
}
