using CityAdvisor.src.Core.Fleet;
using CityAdvisor.src.Core.Localization;
using Xunit;

namespace CityAdvisor.Tests
{
    /// <summary>SPEC v8.5: the vehicle card and the camera follow.</summary>
    public class V85Tests
    {
        private static VehicleSnapshot V(int agent, int lot, VehicleState state = VehicleState.Moving, FleetKind kind = FleetKind.Bus,
            float speed = 10f, int line = -1) =>
            new VehicleSnapshot(agent, kind, lot, 0f, 0f, 0f, 0f, state, speed, line);

        // ---------- Selection ----------

        [Fact]
        public void ClickChoosesTheVehicleWithoutFollow()
        {
            var f = new VehicleFollow();
            Assert.True(f.Click(V(4, 7)));
            Assert.True(f.HasVehicle);
            Assert.Equal(4, f.AgentIndex);
            Assert.Equal(7, f.OwnerLot);
            Assert.False(f.Following);
        }

        [Fact]
        public void ClickOnTheChosenVehicleClearsIt()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7));
            f.ToggleFollow();
            Assert.False(f.Click(V(4, 7)));
            Assert.False(f.HasVehicle);
            Assert.False(f.Following);
        }

        [Fact]
        public void ClickOnAnotherVehicleStopsTheFollow()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7));
            f.ToggleFollow();
            Assert.True(f.Click(V(5, 7)));
            Assert.Equal(5, f.AgentIndex);
            Assert.False(f.Following);
        }

        [Fact]
        public void EmptySlotIsNotChosen()
        {
            var f = new VehicleFollow();
            Assert.False(f.Click(V(-1, 7)));
            Assert.False(f.HasVehicle);
        }

        [Fact]
        public void ClearStopsEverything()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7));
            f.ToggleFollow();
            f.Clear();
            Assert.False(f.HasVehicle);
            Assert.False(f.Following);
            Assert.Equal(FollowEnd.None, f.Ended);
        }

        // ---------- Follow ----------

        [Fact]
        public void ToggleStartsAndStopsTheFollow()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7));
            f.ToggleFollow();
            Assert.True(f.Following);
            f.ToggleFollow();
            Assert.False(f.Following);
            Assert.Equal(FollowEnd.None, f.Ended);
        }

        [Fact]
        public void ParkedVehicleIsNotFollowed()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7, VehicleState.Parked));
            Assert.False(f.CanFollow);
            f.ToggleFollow();
            Assert.False(f.Following);
        }

        [Fact]
        public void ParkingStopsTheFollowWithANote()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7));
            f.ToggleFollow();
            f.Update(new[] { V(4, 7, VehicleState.Parked) });
            Assert.False(f.Following);
            Assert.Equal(FollowEnd.Parked, f.Ended);
            Assert.True(f.HasVehicle);   // The card stays and says why
        }

        [Fact]
        public void DrivingAgainClearsTheParkedNote()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7));
            f.ToggleFollow();
            f.Update(new[] { V(4, 7, VehicleState.Parked) });
            f.Update(new[] { V(4, 7) });
            Assert.Equal(FollowEnd.None, f.Ended);
            Assert.False(f.Following);
            Assert.True(f.CanFollow);
        }

        [Fact]
        public void MissingVehicleIsGone()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7));
            f.ToggleFollow();
            f.Update(new[] { V(5, 7) });
            Assert.False(f.Following);
            Assert.Equal(FollowEnd.Gone, f.Ended);
            Assert.False(f.CanFollow);
            f.ToggleFollow();
            Assert.False(f.Following);
        }

        [Fact]
        public void SameAgentOfAnotherOwnerIsNotTheVehicle()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7));
            f.Update(new[] { V(4, 8) });
            Assert.Equal(FollowEnd.Gone, f.Ended);
        }

        [Fact]
        public void UpdateKeepsTheLastRead()
        {
            var f = new VehicleFollow();
            f.Click(V(4, 7, speed: 5f));
            f.Update(new[] { V(4, 7, VehicleState.AtStop, speed: 0f) });
            Assert.Equal(VehicleState.AtStop, f.Last.State);
        }

        // ---------- Texts ----------

        private static FleetTexts English() =>
            new FleetTexts(new TextFormatter(new TestData.DictionarySource(LocFiles.Load("English.json"))));

        private static FleetTexts Spanish() =>
            new FleetTexts(new TextFormatter(new TestData.DictionarySource(LocFiles.Load("Spanish.json"))));

        [Fact]
        public void CardTitleNamesTheLineOfABus()
        {
            Assert.Equal("Bus · Línea 2", Spanish().CardTitle(V(1, 1, line: 3), 2));
            Assert.Equal("Bus", Spanish().CardTitle(V(1, 1), 0));
            Assert.Equal("Camión de basura", Spanish().CardTitle(V(1, 1, kind: FleetKind.Garbage), 2));
        }

        [Fact]
        public void CardStateShowsSpeed()
        {
            Assert.Equal("en vía · 36 km/h", Spanish().CardState(V(1, 1, speed: 10f)));
            Assert.Equal("en parada · 0 km/h", Spanish().CardState(V(1, 1, VehicleState.AtStop, speed: 0f)));
            Assert.Equal("estacionado", Spanish().CardState(V(1, 1, VehicleState.Parked)));
            Assert.Equal("on the road · 36 km/h", English().CardState(V(1, 1, speed: 10f)));
        }

        [Fact]
        public void CardNoteAndButton()
        {
            FleetTexts es = Spanish();
            Assert.Null(es.CardNote(FollowEnd.None));
            Assert.Equal("Estacionado: seguimiento detenido", es.CardNote(FollowEnd.Parked));
            Assert.Equal("Ya no está en el mapa: seguimiento detenido", es.CardNote(FollowEnd.Gone));
            Assert.Equal("Seguir", es.FollowButton(false));
            Assert.Equal("Dejar de seguir", es.FollowButton(true));
            Assert.Equal("Stop following", English().FollowButton(true));
        }
    }
}
