using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class NewsEventsTests
    {
        private const int Year = 1;                 // fire months 12 to 23; asked as 13 to 24
        private const int First = Year * 12 + 1;
        private const int Last = Year * 12 + 12;

        private static readonly Dictionary<string, Dictionary<string, string>> Languages = LoadLanguages();

        private static Func<string, string> English => key => Languages["English"][key];

        private static FireEvent Fire(int month, FireOutcome outcome, bool landmark = false, BuildingKind kind = BuildingKind.Home) =>
            new FireEvent(month, outcome, NoCover.None, 1f, 2f, kind, landmark);

        private static IList<IDictionary<string, object>> Build(FireHistory h, int first = First, int last = Last, int now = Last,
            Func<string, string> text = null) => NewsEvents.Build(h, first, last, now, text ?? English);

        [Fact]
        public void The_slot_and_the_limits_are_the_contract()
        {
            Assert.Equal("citystate.events.v1", SharedLists.Events);
            Assert.Equal(3, NewsEvents.MaxEvents);
            Assert.Equal(120, NewsEvents.MaxText);
            Assert.Equal("fire", NewsEvents.Kind);
        }

        [Fact]
        public void No_fire_gives_no_news()
        {
            Assert.Empty(Build(new FireHistory()));
        }

        [Fact]
        public void One_saved_fire_gives_only_the_summary_with_weight_1_in_the_last_month()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Saved);

            IList<IDictionary<string, object>> news = Build(h);

            IDictionary<string, object> summary = Assert.Single(news);
            Assert.Equal(Last, summary["month"]);
            Assert.Equal(1, summary["weight"]);
            Assert.Equal("fire", summary["kind"]);
            Assert.Equal("Fires this year: 1. Saved: 1. Damaged: 0. Lost: 0.", summary["text"]);
        }

        [Fact]
        public void Lost_building_and_landmark_give_three_lines_in_order()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Lost);
            h.AddEvent(Fire(14, FireOutcome.Lost, kind: BuildingKind.Shop));
            h.Count(15, FireOutcome.Saved);
            h.AddEvent(Fire(15, FireOutcome.Saved, landmark: true));
            h.Count(16, FireOutcome.Damaged);

            IList<IDictionary<string, object>> news = Build(h);

            Assert.Equal(3, news.Count);
            Assert.Equal(Last, news[0]["month"]);
            Assert.Equal(2, news[0]["weight"]);
            Assert.Equal("Fires this year: 3. Saved: 1. Damaged: 1. Lost: 1.", news[0]["text"]);

            Assert.Equal(15, news[1]["month"]);      // the fire of month 14, dated one month later
            Assert.Equal(2, news[1]["weight"]);
            Assert.Equal("A fire destroyed a shop.", news[1]["text"]);

            Assert.Equal(16, news[2]["month"]);      // the fire of month 15, dated one month later
            Assert.Equal(3, news[2]["weight"]);
            Assert.Equal(English(NewsEvents.LandmarkKey), news[2]["text"]);
        }

        [Fact]
        public void A_year_not_seen_from_January_has_no_summary_but_keeps_its_fires()
        {
            var h = new FireHistory();
            h.Count(15, FireOutcome.Lost);
            h.AddEvent(Fire(15, FireOutcome.Lost, landmark: true));
            int startFire = First - 1;

            IList<IDictionary<string, object>> late = NewsEvents.Build(h, First, Last, Last, English, startFire + 1);
            IList<IDictionary<string, object>> whole = NewsEvents.Build(h, First, Last, Last, English, startFire);

            Assert.Equal(2, late.Count);
            Assert.Equal(English(NewsEvents.LandmarkKey), late[1]["text"]);
            Assert.Equal(3, whole.Count);
            Assert.StartsWith("Fires this year: 1.", (string)whole[0]["text"]);
            Assert.Equal(late[0]["text"], whole[1]["text"]);
        }

        [Fact]
        public void The_newest_lost_building_is_the_one_told()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Lost);
            h.AddEvent(Fire(14, FireOutcome.Lost, kind: BuildingKind.Home));
            h.Count(20, FireOutcome.Lost);
            h.AddEvent(Fire(20, FireOutcome.Lost, kind: BuildingKind.Factory));

            IList<IDictionary<string, object>> news = Build(h);

            Assert.Equal(21, news[1]["month"]);
            Assert.Equal("A fire destroyed a factory.", news[1]["text"]);
        }

        [Fact]
        public void Several_lost_buildings_of_one_kind_say_several_without_a_number()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Lost);
            h.AddEvent(Fire(14, FireOutcome.Lost, kind: BuildingKind.Factory));
            h.Count(16, FireOutcome.Lost);
            h.AddEvent(Fire(16, FireOutcome.Lost, kind: BuildingKind.Factory));
            h.Count(20, FireOutcome.Lost);
            h.AddEvent(Fire(20, FireOutcome.Lost, kind: BuildingKind.Factory));

            IList<IDictionary<string, object>> news = Build(h);

            Assert.Equal(21, news[1]["month"]);
            Assert.Equal("Fires destroyed several factories.", news[1]["text"]);
        }

        [Fact]
        public void Several_of_one_kind_do_not_change_the_singular_of_another_kind()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Lost);
            h.AddEvent(Fire(14, FireOutcome.Lost, kind: BuildingKind.Home));
            h.Count(16, FireOutcome.Lost);
            h.AddEvent(Fire(16, FireOutcome.Lost, kind: BuildingKind.Factory));
            h.Count(20, FireOutcome.Lost);
            h.AddEvent(Fire(20, FireOutcome.Lost, kind: BuildingKind.Factory));

            IList<IDictionary<string, object>> news = Build(h);

            Assert.Equal("Fires destroyed several factories.", news[1]["text"]);
        }

        [Fact]
        public void A_public_kind_that_is_never_lost_gives_no_lost_line()
        {
            Assert.Null(NewsEvents.LostKey(BuildingKind.Public));
            Assert.Equal("fd_news_lost_office", NewsEvents.LostKey(BuildingKind.Office));
        }

        [Fact]
        public void A_year_with_fires_outside_it_gives_nothing()
        {
            var h = new FireHistory();
            h.Count(11, FireOutcome.Lost); // the year before
            h.Count(24, FireOutcome.Lost); // the year after

            Assert.Empty(Build(h));
        }

        [Fact]
        public void The_month_rule_puts_month_12_in_year_1_and_24_in_year_2()
        {
            var h = new FireHistory();
            h.Count(12, FireOutcome.Saved);
            h.Count(24, FireOutcome.Saved);

            Assert.Equal("Fires this year: 1. Saved: 1. Damaged: 0. Lost: 0.", Build(h)[0]["text"]);
            Assert.Equal("Fires this year: 1. Saved: 1. Damaged: 0. Lost: 0.", Build(h, 25, 36, 36)[0]["text"]);
            Assert.Equal(36, Build(h, 25, 36, 36)[0]["month"]);
        }

        [Fact]
        public void A_year_that_is_not_over_gives_nothing()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Saved);

            Assert.Empty(Build(h, First, Last, now: 23));
        }

        [Fact]
        public void A_year_that_is_not_fully_in_the_kept_months_gives_nothing()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Saved);

            // Now is month 36: the kept months are 13 to 36, so the year 12 to 23 is not whole.
            Assert.Empty(Build(h, First, Last, now: 36));
        }

        [Fact]
        public void A_range_that_is_not_one_year_gives_nothing()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Saved);

            Assert.Empty(Build(h, First, 20));
            Assert.Empty(Build(h, 0, Last));
        }

        [Fact]
        public void Missing_history_or_text_gives_nothing_and_never_throws()
        {
            Assert.Empty(NewsEvents.Build(null, First, Last, Last, English));
            Assert.Empty(NewsEvents.Build(new FireHistory(), First, Last, Last, null));
        }

        [Fact]
        public void A_text_that_is_empty_is_left_out()
        {
            var h = new FireHistory();
            h.Count(14, FireOutcome.Saved);

            Assert.Empty(Build(h, text: key => null));
        }

        [Fact]
        public void Clean_removes_tags_and_limits_the_length()
        {
            Assert.Equal("bfire/b", NewsEvents.Clean("<b>fire</b>"));
            Assert.Null(NewsEvents.Clean("   "));
            Assert.Null(NewsEvents.Clean(null));

            string long200 = new string('a', 200);
            string clean = NewsEvents.Clean(long200);
            Assert.Equal(NewsEvents.MaxText, clean.Length);
            Assert.EndsWith("…", clean);
        }

        [Fact]
        public void Every_language_fits_in_120_characters_with_the_longest_numbers()
        {
            foreach (string language in Languages.Keys)
            {
                Dictionary<string, string> text = Languages[language];
                foreach (string key in new[] { NewsEvents.SummaryKey, "fd_news_lost_home", "fd_news_lost_shop",
                             "fd_news_lost_office", "fd_news_lost_factory", "fd_news_lost_home_many", "fd_news_lost_shop_many",
                             "fd_news_lost_office_many", "fd_news_lost_factory_many", NewsEvents.LandmarkKey })
                {
                    Assert.True(text.ContainsKey(key), language + " has no " + key);
                }

                string summary = string.Format(System.Globalization.CultureInfo.InvariantCulture, text[NewsEvents.SummaryKey], 999, 999, 999, 999);
                Assert.True(summary.Length <= NewsEvents.MaxText, language + " summary is " + summary.Length + " letters");
                foreach (string key in new[] { "fd_news_lost_home", "fd_news_lost_shop", "fd_news_lost_office", "fd_news_lost_factory",
                             "fd_news_lost_home_many", "fd_news_lost_shop_many", "fd_news_lost_office_many", "fd_news_lost_factory_many", NewsEvents.LandmarkKey })
                {
                    Assert.True(text[key].Length <= NewsEvents.MaxText, language + " " + key + " is too long");
                }
            }
        }

        [Fact]
        public void Summary_has_the_four_numbers_in_every_language()
        {
            foreach (string language in Languages.Keys)
            {
                string summary = Languages[language][NewsEvents.SummaryKey];
                for (int i = 0; i <= 3; i++)
                {
                    Assert.True(summary.Contains("{" + i + "}"), language + " summary has no {" + i + "}");
                }
            }
        }

        private static Dictionary<string, Dictionary<string, string>> LoadLanguages()
        {
            string loc = Path.Combine(FindModFolder(), "Loc");
            return Directory.GetFiles(loc, "*.json").ToDictionary(Path.GetFileNameWithoutExtension, file =>
            {
                using JsonDocument json = JsonDocument.Parse(File.ReadAllText(file));
                return json.RootElement.GetProperty("entries").EnumerateArray()
                    .ToDictionary(entry => entry.GetProperty("key").GetString(), entry => entry.GetProperty("text").GetString());
            });
        }

        private static string FindModFolder()
        {
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            {
                string mod = Path.Combine(folder.FullName, "src", "FireDepartment");
                if (Directory.Exists(Path.Combine(mod, "Loc"))) return mod;
            }
            throw new DirectoryNotFoundException("The Loc folder is not above " + AppContext.BaseDirectory);
        }
    }
}
