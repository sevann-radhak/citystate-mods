using CityChallenges.Logic;
using Xunit;

namespace CityChallenges.Tests
{
    public class LifeSpotsTests
    {
        [Fact]
        public void ReadsLampsFiresAndSeats()
        {
            LifeSpots spots = LifeSpots.Parse("# c\r\nlamp 1 2.5 -3\r\nfire 0 1 0\nseat 4 0.3 5 180\n");
            Assert.Equal(2.5f, Assert.Single(spots.Lamps).Y);
            Assert.False(Assert.Single(spots.Fires).Large);
            Assert.Equal(180f, Assert.Single(spots.Seats).Yaw);
        }

        [Fact]
        public void ReadsSmokeAndBirds()
        {
            LifeSpots spots = LifeSpots.Parse("smoke 1 9 2\nbirds 0 30 -4 12\n");
            Assert.Equal(9f, Assert.Single(spots.Smokes).Y);
            Assert.Equal(12f, Assert.Single(spots.Birds).Speed);
        }

        [Fact]
        public void ReadsFloods()
        {
            LifeSpots spots = LifeSpots.Parse("flood 1 0.8 -2 18 15000 0 9 0 100\nflood 1 1 1 0 100 0 9 0 100\nflood 1 1 1 18 100\n");
            FloodSpot flood = Assert.Single(spots.Floods);
            Assert.Equal(15000f, flood.Candela);
            Assert.Equal(9f, flood.AimY);
        }

        [Fact]
        public void LeavesOutWrongLines()
        {
            LifeSpots spots = LifeSpots.Parse("lamp 1 2\nseat 1 2 3\nfire a b c\ntree 1 2 3\n");
            Assert.Empty(spots.Lamps);
            Assert.Empty(spots.Fires);
            Assert.Empty(spots.Seats);
        }
    }
}
