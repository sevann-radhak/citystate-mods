using System;
using System.Collections.Generic;
using System.Linq;
using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class SurveyTests
    {
        private const double Green = 90.0;
        private const double Yellow = 50.0;

        // Visits all lots that wait, and returns their indices.
        private static List<int> Run(Survey survey, int lotCount, Func<int, double> scoreOf = null)
        {
            var visited = new List<int>();
            while (survey.Waiting > 0)
            {
                survey.Visit(lotCount, lot =>
                {
                    visited.Add(lot);
                    return scoreOf == null ? Green : scoreOf(lot);
                });
            }
            return visited;
        }

        [Fact]
        public void The_whole_city_is_visited_once_and_then_the_totals_are_new()
        {
            var survey = new Survey();
            survey.VisitAll(5);
            Assert.False(survey.HasResult);

            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, Run(survey, 5));
            Assert.True(survey.HasResult);
            Assert.Equal(1, survey.Rounds);
            Assert.Equal(5, survey.Buildings);
        }

        [Fact]
        public void Only_green_buildings_are_safe()
        {
            var survey = new Survey();
            double[] scores = { 10.0, 90.0, 20.0, 70.0, 70.1, 0.0, 30.0, 80.0, 40.0, 100.0 };
            survey.VisitAll(scores.Length);
            Run(survey, scores.Length, lot => scores[lot]);
            Assert.Equal(40.0, survey.SafePercent, 9); // 90, 70.1, 80 and 100
        }

        [Fact]
        public void A_lot_without_a_building_does_not_count()
        {
            var survey = new Survey();
            survey.VisitAll(4);
            Run(survey, 4, lot => lot == 0 ? Green : lot == 1 ? Yellow : double.NaN);
            Assert.Equal(2, survey.Buildings);
            Assert.Equal(50.0, survey.SafePercent, 9);
        }

        [Fact]
        public void The_days_of_a_month_visit_each_lot_once()
        {
            const int lots = 100;
            var survey = new Survey();
            var visited = new List<int>();
            for (int day = 0; survey.Rounds == 0; day++)
            {
                Assert.InRange(day, 0, 29);
                survey.VisitPart(lots);
                visited.AddRange(Run(survey, lots));
            }
            Assert.Equal(Enumerable.Range(0, lots), visited.Take(lots));
            Assert.Equal(lots, survey.Buildings);
        }

        // The review of 2026-12-22 found this: the panel showed the share of a few lots, and fires stopped in a small count.
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(500)]
        [InlineData(999)]
        public void A_new_day_during_a_visit_of_the_whole_city_does_not_change_the_totals(int visitsBeforeTheDay)
        {
            const int lots = 1000;
            var survey = new Survey();
            survey.VisitAll(lots);
            for (int i = 0; i < visitsBeforeTheDay; i++) survey.Visit(lots, _ => Green);
            survey.VisitPart(lots);
            Run(survey, lots);
            Assert.Equal(1, survey.Rounds);
            Assert.Equal(lots, survey.Buildings);
        }

        [Fact]
        public void A_visit_of_a_city_that_grows_goes_on_to_the_new_end()
        {
            var survey = new Survey();
            survey.VisitAll(3);
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, Run(survey, 5));
            Assert.Equal(1, survey.Rounds);

            survey.VisitPart(5);
            Assert.Equal(1, survey.Waiting); // the days go on as before
        }

        [Fact]
        public void A_city_that_shrinks_ends_the_round()
        {
            var survey = new Survey();
            survey.VisitAll(10);
            for (int i = 0; i < 4; i++) survey.Visit(10, _ => Green);
            survey.Visit(3, _ => Green);
            Assert.Equal(4, survey.Buildings);
            Assert.Equal(0, survey.Waiting);
        }

        [Fact]
        public void An_empty_city_is_safe()
        {
            var survey = new Survey();
            survey.VisitPart(0);
            Assert.Equal(0, survey.Waiting);

            survey.VisitAll(0);
            Assert.True(survey.HasResult);
            Assert.Equal(0, survey.Waiting);
            Assert.Equal(100.0, survey.SafePercent, 9);
        }

        [Fact]
        public void A_new_visit_keeps_the_last_totals_until_its_end()
        {
            var survey = new Survey();
            survey.VisitAll(10);
            Run(survey, 10);

            survey.VisitAll(10);
            survey.Visit(10, _ => Yellow);
            Assert.Equal(100.0, survey.SafePercent, 9);
            Run(survey, 10, _ => Yellow);
            Assert.Equal(0.0, survey.SafePercent, 9);
        }

        [Fact]
        public void After_an_error_the_next_day_goes_on_behind_the_bad_lot()
        {
            var survey = new Survey();
            survey.VisitAll(60);
            Assert.Throws<InvalidOperationException>(() => survey.Visit(60, _ => throw new InvalidOperationException()));
            survey.Stop();
            Assert.Equal(0, survey.Waiting);

            survey.VisitPart(60);
            Assert.Equal(new[] { 1, 2 }, Run(survey, 60));
        }

        [Fact]
        public void The_buildings_of_a_save_are_no_result()
        {
            var survey = new Survey();
            survey.Restore(42);
            Assert.Equal(42, survey.Buildings);
            Assert.False(survey.HasResult);

            survey.Restore(-3);
            Assert.Equal(0, survey.Buildings);
        }

        [Theory]
        [InlineData(-5, 0)]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(30, 1)]
        [InlineData(31, 2)]
        [InlineData(60, 2)]
        [InlineData(61, 3)]
        public void A_part_is_one_30th_of_the_lots(int lots, int expected)
        {
            Assert.Equal(expected, Survey.PartSize(lots));
        }
    }
}
