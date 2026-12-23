using FireDepartment.Core;
using Xunit;

namespace FireDepartment.Tests
{
    public class RiskTests
    {
        private const double Tolerance = 1e-9;

        [Fact]
        public void Home_office_and_shop_weights_at_education_50_without_trash()
        {
            Near.Assert(1.0, Risk.Weight(BuildingKind.Home, 0.0, 50.0, false), Tolerance);
            Near.Assert(1.0, Risk.Weight(BuildingKind.Office, 0.0, 50.0, false), Tolerance);
            Near.Assert(1.5, Risk.Weight(BuildingKind.Shop, 0.0, 50.0, false), Tolerance);
        }

        [Fact]
        public void Factory_weight_follows_the_estate_share()
        {
            Near.Assert(2.5, Risk.Weight(BuildingKind.Factory, 0.0, 50.0, false), Tolerance);
            Near.Assert(3.0, Risk.Weight(BuildingKind.Factory, 0.5, 50.0, false), Tolerance);
            Near.Assert(3.5, Risk.Weight(BuildingKind.Factory, 1.0, 50.0, false), Tolerance);
        }

        [Fact]
        public void Estate_share_is_clamped_and_nan_is_half()
        {
            Near.Assert(3.5, Risk.Weight(BuildingKind.Factory, 2.0, 50.0, false), Tolerance);
            Near.Assert(2.5, Risk.Weight(BuildingKind.Factory, -1.0, 50.0, false), Tolerance);
            Near.Assert(3.0, Risk.Weight(BuildingKind.Factory, double.NaN, 50.0, false), Tolerance);
        }

        [Fact]
        public void Education_factor_runs_from_1_2_to_0_8()
        {
            Near.Assert(1.2, Risk.Weight(BuildingKind.Home, 0.0, 0.0, false), Tolerance);
            Near.Assert(0.8, Risk.Weight(BuildingKind.Home, 0.0, 100.0, false), Tolerance);
            Near.Assert(0.8, Risk.Weight(BuildingKind.Home, 0.0, 150.0, false), Tolerance);
            Near.Assert(1.2, Risk.Weight(BuildingKind.Home, 0.0, -20.0, false), Tolerance);
        }

        [Fact]
        public void Education_nan_is_50()
        {
            Near.Assert(1.0, Risk.Weight(BuildingKind.Home, 0.0, double.NaN, false), Tolerance);
        }

        [Fact]
        public void Much_trash_adds_15_percent()
        {
            Near.Assert(1.15, Risk.Weight(BuildingKind.Home, 0.0, 50.0, true), Tolerance);
            Near.Assert(3.22, Risk.Weight(BuildingKind.Factory, 1.0, 100.0, true), Tolerance);
        }

        [Fact]
        public void Weight_is_at_most_4_5()
        {
            Near.Assert(4.5, Risk.Weight(BuildingKind.Factory, 1.0, 0.0, true), Tolerance);
        }

        [Fact]
        public void Weight_is_at_least_0_8()
        {
            Near.Assert(0.8, Risk.Weight(BuildingKind.Home, 0.0, 100.0, false), Tolerance);
            Near.Assert(2.0, Risk.Weight(BuildingKind.Factory, 0.0, 100.0, false), Tolerance);
            Assert.True(Risk.Weight(BuildingKind.Office, 0.0, 100.0, false) >= 0.8);
        }
    }
}
