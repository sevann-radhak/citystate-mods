using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class SeriousFireRateTests
    {
        private const int Runs = 20;
        private const int Months = 500;
        private const int Buildings = 1000;
        private const double ExpectedPerMonth = 0.20;
        private const double Tolerance = 0.015;

        [Fact]
        public void Serious_fires_are_about_020_per_month_at_1000_buildings()
        {
            long serious = 0;
            for (int run = 0; run < Runs; run++)
            {
                var dice = new SeededDice(1000 + run);

                // Loaded as a city that had its first fire already: the forced first fire is not counted.
                var schedule = new FireSchedule();
                schedule.Load(0, 0, true, false, 1);

                for (int month = 0; month < Months; month++)
                {
                    for (int day = 1; day <= FireSchedule.DaysPerMonth; day++)
                    {
                        bool start = schedule.ShouldStart(month, FireFrequency.Normal, Buildings, 0, dice, day, FireLevels.StartsPerSerious);
                        if (!start) continue;

                        FireLevel level = FireLevels.Draw(BuildingKind.Home, 2, dice);
                        if (level != FireLevel.Small) serious++;
                    }
                }
            }

            double perMonth = serious / (double)(Runs * Months);
            Near.Assert(ExpectedPerMonth, perMonth, Tolerance);
        }
    }
}
