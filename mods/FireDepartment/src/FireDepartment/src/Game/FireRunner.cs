using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using FireDepartment.Core;
using FireDepartment.UI;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>The fires of the current city: new fires each day, active fires each frame.</summary>
    internal sealed class FireRunner : MonoBehaviour
    {
        private const string FileName = "fires.json";

        // How dark the walls of a building with full damage stay after the fire.
        private const float DamagedWall = 0.6f;

        // Time for the survey of the city in one frame.
        private const double SurveyMilliseconds = 0.5;
        private const double FastSurveyMilliseconds = 4.0;

        private readonly Survey survey = new Survey();
        private readonly Stopwatch surveyClock = new Stopwatch();
        private readonly HashSet<ActiveFire> burningDown = new HashSet<ActiveFire>();
        private readonly Dictionary<ActiveFire, FireEffects> effects = new Dictionary<ActiveFire, FireEffects>();
        private float[] scores = Array.Empty<float>(); // by lot index, from the last visit of the survey
        private readonly Dictionary<int, float> valueLosses = new Dictionary<int, float>(); // from fires, by lot index, for this month
        private FireSmoke smoke;
        private Trucks trucks;
        private DispatchRadio radio;
        private Action updateRadio; // made once, as showLights
        // The lights of the fires, chosen each frame by LightBudget: the owner of all fire glows. Grown only when a fire is added.
        private FireGlow[] glowing = Array.Empty<FireGlow>();
        private FireLight[] glowFires = Array.Empty<FireLight>();
        private bool[] glowLit = Array.Empty<bool>();
        private Action showLights; // made once: no delegate for each frame
        private FireLoopSound fireSound; // the sound of the fires: the nearest one in reach
        private Action soundOfFires; // made once, as showLights
        private Explosions explosions; // the explosions of the fires: one gate for the city
        private Action explosionSound; // made once, as showLights
        private readonly List<Steaming> steaming = new List<Steaming>(); // buildings that steam after their fire. Not saved
        private Action fadeSteam; // made once, as showLights
        private IDice dice;
        private Func<int, double> visitLot;
        private double surveyTime = SurveyMilliseconds;

        /// <summary>Null when no city is on screen.</summary>
        internal static FireRunner Current { get; private set; }

        internal FireState State { get; private set; } = new FireState();

        internal event Action<ActiveFire> Started;

        internal event Action<ActiveFire, FireOutcome> Ended;

        /// <summary>Safe buildings of the last complete survey.</summary>
        internal Survey Survey => survey;

        /// <summary>The fire trucks: their vehicles for other mods.</summary>
        internal Trucks Trucks => trucks;

        internal static void Create()
        {
            Current = new GameObject("Fire Department").AddComponent<FireRunner>();
            Current.enabled = false; // until the city is ready
            Current.visitLot = Current.VisitLot;
            Current.smoke = FireSmoke.Create(Current.gameObject);
            Current.trucks = Current.gameObject.AddComponent<Trucks>();
            Current.showLights = Current.ShowLights;
            ModLog.Try("Sound of the fire", FireLoopSound.Load);
            Current.fireSound = new FireLoopSound(Current.transform);
            Current.soundOfFires = Current.SoundOfFires;
            ModLog.Try("Explosion sounds", Explosions.Load);
            ModLog.Try("Explosion picture", BlastPicture.Load);
            Current.explosions = new Explosions(Current.transform);
            Current.explosionSound = Current.explosions.PlaySound;
            Current.fadeSteam = Current.FadeSteam;
            Current.CreateRadio();
        }

        private void CreateRadio()
        {
            radio = new DispatchRadio(transform);
            updateRadio = () => radio.Update(State.Active, trucks);
            Started += fire => ModLog.Try("Radio", () => radio.Alarm(fire, State.Active));
            Ended += (fire, outcome) => ModLog.Try("Radio", () => radio.Ended(fire, outcome, State.Active));
            ModLog.Try("Radio", DispatchRadio.Load);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        // ---------- the city ----------

        internal void Load(string folder)
        {
            ModLog.Try("Steam after a fire", EndSteam); // the steam of the city before
            ModLog.Try("Radio", radio.Reset);
            string path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return;
            State = FireState.FromJson(File.ReadAllText(path), City.Month, City.Day, out string problem);
            if (problem.Length > 0) ModLog.Warning("Saved fires: " + problem);
        }

        internal void Save(string folder)
        {
            File.WriteAllText(Path.Combine(folder, FileName), State.ToJson(City.Month, City.Day));
        }

        internal void CityReady()
        {
            dice = new SeededDice(Environment.TickCount);
            // Here and not in Load: a city without our file has stations to remember too.
            State.MergeBrickStations(StationSaves.TakeBrickStations());
            State.Schedule.Begin(City.Month);
            ShowDamages(State.Damages.Lots.ToArray()); // the game made the buildings before it read our data
            survey.Restore(State.Buildings);
            enabled = true;
            if (Settings.Current.trucks) StartCoroutine(TruckModel.LoadAll());
        }

        internal void Day()
        {
            if (!enabled) return;
            ModLog.Try("Trucks of the game", () => FireGuard.Look(false));
            int month = City.Month;
            if (!State.Schedule.StationSeen && City.HasOpenStation) State.Schedule.StationOpened(month, City.Day);
            survey.VisitPart(City.LotCount);
            FireFrequency frequency = Settings.Current.fires;
            bool isFirst = !State.Schedule.FirstFireDone; // the player sees the crew work in the first fire
            double factor = FireLevels.StartsPerSerious * (frequency == FireFrequency.Dynamic ? State.Pressure.Value : 1.0);
            // While a drill runs, no new fire starts: ShouldStart is not asked, so the first fire of the city is kept.
            // The game has its own fire stations and the player does not use ours: no random fire, and the schedule is not asked either.
            // A new station without staff: the fire waits for the crew, and the schedule is not asked.
            if (!DrillRuns && State.Active.Count < FireState.MaxSavedFires && !FireGuard.FiresPaused && !City.StationGettingReady && State.Schedule.ShouldStart(month, frequency, State.Buildings, SeriousFires(), dice, City.Day, factor))
            {
                int index = LotPicker.Pick(City.LotCount, WeightOf, dice);
                LotUnit lot = City.Lot(index);
                if (lot != null) Ignite(index, isFirst ? FireLevel.Moderate : FireLevels.Draw(City.KindOf(lot), lot.data.floorsReal, dice));
            }
        }

        internal void MonthStarted()
        {
            int month = City.Month;
            State.History.Prune(month);
            State.Scars.Prune(month);
            valueLosses.Clear();
            if (State.Damages.Lots.Count > 0)
            {
                DamagedLot[] repaired = State.Damages.Lots.ToArray();
                State.Damages.Prune(month);
                ShowDamages(repaired);
            }
            if (dice != null) State.Pressure.Month(State.History.Last12Months(month).Lost, dice);
        }

        private int SeriousFires()
        {
            int count = 0;
            foreach (ActiveFire fire in State.Active)
            {
                if (fire.Level != FireLevel.Small) count++;
            }
            return count;
        }

        /// <summary>Points that the land of this lot is worth less now: a loss near it, or no crew that comes in time.</summary>
        internal float ValueLossOf(LotUnit lot)
        {
            if (!Settings.Current.landValue || !enabled) return 0f;
            int index = lot.data.lotIndex;
            if (!valueLosses.TryGetValue(index, out float scars))
            {
                scars = State.Scars.Places.Count == 0 ? 0f : (float)State.Scars.PointsAt(lot.data.center.x, lot.data.center.z, City.Month);
                scars += (float)(ValueLoss.Damaged * State.Damages.ShareOf(index, lot.data.builtMonth, City.Month));
                valueLosses[index] = scars;
            }
            // Only a city with a station knows what good cover is. Without fires it does not matter, and neither when the mod's fires are paused.
            bool badCover = City.IsPrivate(lot) && Settings.Current.fires != FireFrequency.Off && State.Schedule.StationSeen && !FireGuard.FiresPaused
                && FireRules.LevelOf(ScoreOf(lot)) == Safety.Lost;
            return Mathf.Min(scars + (badCover ? (float)ValueLoss.NoCover : 0f), (float)ValueLoss.Most);
        }

        /// <summary>What the fire does to a lot now, for other mods: burning, damaged or held, and the land value. Empty when nothing.</summary>
        internal IDictionary<string, object> ReportOf(int lotIndex)
        {
            LotUnit lot = City.Lot(lotIndex);
            if (!enabled || lot == null) return new Dictionary<string, object>();

            int month = City.Month;
            float landValue = ValueLossOf(lot);
            string state = "";
            int months = 0;
            string text = "";
            ActiveFire burning = FireIn(lotIndex);
            if (burning != null)
            {
                state = "burning";
                text = Texts.Get(burning.Drill ? "fd_lot_drill" : "fd_lot_burning");
            }
            else if (State.Damages.ShareOf(lotIndex, lot.data.builtMonth, month) > 0.0)
            {
                state = "damaged";
                months = State.Damages.MonthsLeft(lotIndex, lot.data.builtMonth, month);
                text = Texts.Get("fd_lot_damaged", months);
            }
            else if (State.History.IsHeld(lotIndex, month) && lot.data.state == LotState.Vacant)
            {
                state = "held";
                months = State.History.MonthsHeld(lotIndex, month);
                text = Texts.Get("fd_lot_held", months);
            }
            else if (landValue > 0f)
            {
                text = Texts.Get("fd_lot_value");
            }
            return SharedLists.LotReport(state, months, landValue, text);
        }

        internal void LotRemoved(LotUnit lot)
        {
            State.Damages.Forget(lot.data.lotIndex);
            if (lot != BurnDown.Current) State.History.Forget(lot.data.lotIndex);
        }

        /// <summary>Takes the burning buildings and the burned lots out of the list of lots that the game develops now.</summary>
        internal void KeepFree(List<(LotUnit lot, int score)> toDevelop)
        {
            int month = City.Month;
            if (State.Active.Count == 0 && !State.History.HasHeldLots(month)) return;
            toDevelop.RemoveAll(entry => IsBurning(entry.lot.data.lotIndex) || State.History.IsHeld(entry.lot.data.lotIndex, month));
        }

        // ---------- fires ----------

        private double WeightOf(int index)
        {
            LotUnit lot = City.Lot(index);
            bool canBurn = City.CanBurn(lot) && City.IsOccupied(lot) && !State.History.IsImmune(index, City.Month);
            return canBurn ? City.RiskOf(lot) : 0.0;
        }

        /// <summary>Starts a fire. False when the lot has no private building or burns already.</summary>
        internal bool Ignite(int index) => Ignite(index, FireLevel.Moderate);

        internal bool Ignite(int index, FireLevel level, int chain = 1)
        {
            LotUnit lot = City.Lot(index);
            if (!City.CanBurn(lot) || IsBurning(index)) return false;

            if (level == FireLevel.Small)
            {
                Vector3 center = lot.data.center;
                State.Active.Add(ActiveFire.Small(index, center.x, center.z, lot.data.builtMonth, FireLevels.SmallSeconds(dice)));
                return true;
            }

            StartFire(index, lot, level, chain, drill: false);
            return true;
        }

        /// <summary>
        /// Starts a fire drill at a random building: the crew is sent as to a real fire, but nothing is damaged. A building
        /// with a station that is far enough is preferred; the second try takes any building that the crew can reach.
        /// <paramref name="drill"/> is the fire when the drill started.
        /// </summary>
        internal DrillStart StartDrill(out ActiveFire drill)
        {
            drill = null;
            if (DrillRefusal() is DrillStart refusal) return refusal;

            int index = LotPicker.Pick(City.LotCount, lotIndex => DrillWeightOf(lotIndex, far: true), dice);
            if (index < 0) index = LotPicker.Pick(City.LotCount, lotIndex => DrillWeightOf(lotIndex, far: false), dice);
            if (index < 0) return DrillStart.NoBuilding;

            drill = StartFire(index, City.Lot(index), FireLevel.Large, 1, drill: true);
            return DrillStart.Started;
        }

        /// <summary>
        /// Starts a fire drill at the building that the player chose on the fire safety map. The same checks as the random drill;
        /// the building must be able to burn and not burn already, and a crew must be able to reach it.
        /// </summary>
        internal DrillStart StartDrill(int index, out ActiveFire drill)
        {
            drill = null;
            if (DrillRefusal() is DrillStart refusal) return refusal;

            LotUnit lot = City.Lot(index);
            if (!City.CanBurn(lot) || IsBurning(index)) return DrillStart.NoBuilding;
            // The random drill never picks an empty building; the player's choice must not either.
            if (!Drills.HasPeople(lot.data.residents, lot.data.workers)) return DrillStart.NoResidents;
            if (City.Forecast(lot, out _).NoCover != NoCover.None) return DrillStart.NoBuilding;

            drill = StartFire(index, lot, FireLevel.Large, 1, drill: true);
            return DrillStart.Started;
        }

        // The reason why no drill can start now, or null when one can.
        private DrillStart? DrillRefusal()
        {
            if (!enabled) return DrillStart.NoBuilding;
            if (DrillRuns) return DrillStart.Running;
            if (SeriousFires() > 0) return DrillStart.RealFire;
            if (!City.HasOpenStation) return DrillStart.NoStation;
            return null;
        }

        /// <summary>True while a fire drill burns.</summary>
        internal bool DrillRuns
        {
            get
            {
                foreach (ActiveFire fire in State.Active)
                {
                    if (fire.Drill) return true;
                }
                return false;
            }
        }

        // A drill needs a building that can burn and is occupied, with a crew in reach. The far test: a safe forecast and a station
        // at least Drills.MinDrive metres away.
        private double DrillWeightOf(int index, bool far)
        {
            LotUnit lot = City.Lot(index);
            if (!City.CanBurn(lot) || !City.IsOccupied(lot) || IsBurning(index)) return 0.0;

            FireForecast forecast = City.Forecast(lot, out int station);
            if (forecast.NoCover != NoCover.None) return 0.0;
            if (!far) return 1.0;
            if (FireRules.LevelOf(forecast.Score) != Safety.Safe) return 0.0;

            Vector3 way = City.Lot(station).data.center - lot.data.center;
            way.y = 0f;
            return way.magnitude >= Drills.MinDrive ? 1.0 : 0.0;
        }

        // The one place where a fire starts: the crews are sent and the fire is added. A drill is not remembered in the history.
        private ActiveFire StartFire(int index, LotUnit lot, FireLevel level, int chain, bool drill)
        {
            double limitFactor = FireSchedule.LimitFactor(dice);
            FireForecast forecast = City.Forecast(lot, out int station, limitFactor);
            Dispatch dispatch = Dispatch.Plan(level, lot.data.floorsReal, City.Offer(City.Lot(station), forecast),
                () => City.OtherStations(lot, station, limitFactor), State.Fleet, State.Clock, CrewsNear(lot, forecast));
            forecast = dispatch.Forecast;
            if (dispatch.Crews.Count > 0) station = dispatch.Crews[0].Station;
            if (drill) forecast = Drills.Forecast(forecast);

            Vector3 center = lot.data.center;
            ActiveFire fire = new ActiveFire(index, center.x, center.z, lot.data.builtMonth, station, forecast).With(level, chain, dispatch.Crews, dispatch.AllBusy);
            if (drill) fire.AsDrill();
            State.Active.Add(fire);
            if (!drill) State.History.RememberFire(index, City.Month);
            ModLog.Info(string.Format(CultureInfo.InvariantCulture,
                "Fire in lot {0} ({1}, {2} floors, {9}, {10} units), station {3}: arrival {4:0} s, control {5:0} s, limit {6:0} s, cover {7}, saved {8}{11}",
                index, City.KindOf(lot), lot.data.floorsReal, station, forecast.Arrival, forecast.Control, forecast.Limit, forecast.NoCover, forecast.Saved,
                level, dispatch.Crews.Sum(c => c.Engines + c.Ladders), drill ? ", drill" : ""));
            Started?.Invoke(fire);
            return fire;
        }

        // Crews that drive home now and can be at this building in a short time.
        private IReadOnlyList<NearOffer> CrewsNear(LotUnit lot, FireForecast forecast)
        {
            IReadOnlyList<NearOffer> near = null;
            if (forecast.NoCover == NoCover.None) ModLog.Try("Near crews", () => near = trucks.Near(lot));
            return near;
        }

        internal bool IsBurning(int index) => FireIn(index) != null;

        /// <summary>How dark the walls of a building are: 0 = no fire.</summary>
        internal float SootOf(LotUnit lot)
        {
            float soot = DamagedWall * DamageOf(lot);
            if (effects.Count == 0) return soot;
            ActiveFire fire = FireIn(lot.data.lotIndex);
            if (fire == null || fire.Drill) return soot; // a drill makes no smoke on the walls
            return effects.TryGetValue(fire, out FireEffects shown) ? Mathf.Max(soot, shown.Soot) : soot;
        }

        /// <summary>How strong the damage of a building looks now, 0 to 1: it grows in a fire, and falls each month of the repair.</summary>
        internal float DamageOf(LotUnit lot)
        {
            if (State.Active.Count == 0 && State.Damages.Lots.Count == 0) return 0f;
            int index = lot.data.lotIndex;
            double damage = State.Damages.ShareOf(index, lot.data.builtMonth, City.Month);
            ActiveFire fire = FireIn(index);
            return (float)Damage.Look(fire == null ? damage : Math.Max(damage, fire.Damage));
        }

        // The building gets its colours again, with the damage of now.
        private static void ShowDamages(DamagedLot[] lots) => ModLog.Try("Damaged buildings", () =>
        {
            foreach (DamagedLot damaged in lots)
            {
                LotUnit lot = City.Lot(damaged.Lot);
                if (City.IsSameBuilding(lot, damaged.BuiltMonth)) VPIGBuildingManager.UpdateLotColor(lot);
            }
        });

        /// <summary>A place on the burning building for the water of a truck. False: the fire is out.</summary>
        internal bool TryGetTarget(ActiveFire fire, Vector3 truck, int number, out Vector3 target)
        {
            target = default;
            return effects.TryGetValue(fire, out FireEffects shown) && shown.TryGetTarget(truck, number, out target);
        }

        /// <summary>Metres from the ground to the top of the burning building. False: the fire is out, or the size is unknown.</summary>
        internal bool TryGetHeight(ActiveFire fire, out float height)
        {
            height = effects.TryGetValue(fire, out FireEffects shown) ? shown.Height : 0f;
            return height > 0f;
        }

        private ActiveFire FireIn(int index)
        {
            foreach (ActiveFire fire in State.Active)
            {
                if (fire.LotIndex == index) return fire;
            }
            return null;
        }

        private void Update()
        {
            float seconds = Time.deltaTime; // game time: 0 in a pause
            State.Clock += seconds;
            State.Fleet.Prune(State.Clock);
            explosions.Frame();
            for (int i = State.Active.Count - 1; i >= 0; i--)
            {
                ActiveFire fire = State.Active[i];
                try
                {
                    Step(fire, seconds);
                }
                catch (Exception ex)
                {
                    ModLog.Error("Fire", ex);
                    Remove(fire);
                }
            }

            ModLog.Try("Light of the fires", showLights);
            ModLog.Try("Sound of the fire", soundOfFires);
            ModLog.Try("Explosion sounds", explosionSound);
            ModLog.Try("Radio", updateRadio);
            if (steaming.Count > 0) ModLog.Try("Steam after a fire", fadeSteam);

            if (survey.Waiting == 0) return;
            try
            {
                VisitLots();
            }
            catch (Exception ex)
            {
                ModLog.Error("Survey of the city", ex);
                survey.Stop(); // the next day tries again
            }
        }

        // The real lights of the fires: the nearest fires get their two sides toward the camera, as many as LightBudget allows.
        private void ShowLights()
        {
            Vector3 eye = Metropolis_Camera.cam != null ? Metropolis_Camera.cam.transform.position : Vector3.positiveInfinity;
            int count = 0;
            foreach (KeyValuePair<ActiveFire, FireEffects> pair in effects)
            {
                FireGlow glow = pair.Value.Glow;
                if (glow == null) continue;
                if (count == glowing.Length) GrowLights();
                glowing[count] = glow;
                glowFires[count] = new FireLight((glow.Center - eye).magnitude, glow.Chosen);
                count++;
            }
            EffectsQuality quality = Settings.Current.effectsQuality;
            LightBudget.Assign(glowFires, count, trucks.LitTruckLights, glowLit, EffectsRules.MaxLitFires(quality), EffectsRules.FireLightMetres(quality));
            for (int i = 0; i < count; i++) glowing[i].Shine(glowLit[i], eye);
        }

        private void SoundOfFires() => fireSound.Update(effects);

        // Only when there are more fires than before: the arrays keep their size otherwise.
        private void GrowLights()
        {
            int size = Math.Max(4, glowing.Length * 2);
            Array.Resize(ref glowing, size);
            Array.Resize(ref glowFires, size);
            Array.Resize(ref glowLit, size);
        }

        private void Step(ActiveFire fire, float seconds)
        {
            if (burningDown.Contains(fire)) return;
            LotUnit lot = City.Lot(fire.LotIndex);
            // The player does not want public buildings to burn.
            if (!fire.Drill && !Settings.Current.publicBuildings && !City.IsPrivate(lot))
            {
                Remove(fire);
                return;
            }

            // The player does not want fires in a protected landmark: a fire that burns there now is put out.
            if (!fire.Drill && !Settings.Current.landmarkFires && City.IsKept(lot))
            {
                Remove(fire);
                return;
            }

            // The player turned fires off, or the building changed. A drill ends only by its own rules: the option does not stop it.
            if ((!fire.Drill && Settings.Current.fires == FireFrequency.Off) || !City.IsSameBuilding(lot, fire.BuiltMonth))
            {
                Remove(fire);
                return;
            }

            FirePhase phase = fire.Advance(seconds);
            Show(fire, lot);
            if (!fire.SpreadChecked && phase == FirePhase.Burning && !fire.WillBeSaved && fire.Elapsed >= Spread.CheckShare * fire.Limit)
            {
                fire.SpreadChecked = true;
                SpreadFrom(fire, lot);
            }
            switch (phase)
            {
                case FirePhase.Saved when fire.Level == FireLevel.Small:
                    Remove(fire);
                    State.History.CountPutOut(City.Month);
                    break;
                case FirePhase.Saved:
                    End(fire, lot, FireOutcome.Saved);
                    break;
                case FirePhase.Lost when !Settings.Current.buildingsBurnDown || !PublicBuildings.CanBeLost(City.KindOf(lot)) || City.IsKept(lot):
                    End(fire, lot, FireOutcome.Damaged);
                    break;
                case FirePhase.Lost:
                    burningDown.Add(fire);
                    SpreadFrom(fire, lot);
                    StartCoroutine(BurnDown.Run(lot, fire.BuiltMonth, burned => BurnedDown(fire, lot, burned)));
                    break;
            }
        }

        // Nobody came in time: the fire can jump to the building beside it.
        private void SpreadFrom(ActiveFire fire, LotUnit lot)
        {
            if (!Settings.Current.spread || State.Active.Count >= FireState.MaxSavedFires || SeriousFires() >= FireRules.MaxActive(State.Buildings)) return;
            ModLog.Try("Spread of a fire", () =>
            {
                List<Spread.Neighbour> near = City.Neighbours(lot);
                near.RemoveAll(n => IsBurning(n.Lot));
                int next = Spread.Pick(near, City.KindOf(lot), fire.Chain, dice);
                if (next < 0) return;
                LotUnit other = City.Lot(next);
                Ignite(next, FireLevels.DrawSerious(City.KindOf(other), other.data.floorsReal, dice.Next()), fire.Chain + 1);
            });
        }

        private void BurnedDown(ActiveFire fire, LotUnit lot, bool burned)
        {
            burningDown.Remove(fire);
            if (!burned)
            {
                // A protected landmark that became one while it burned: it ends damaged and stays. Otherwise the fire just stops.
                if (City.IsKept(lot) && City.IsSameBuilding(lot, fire.BuiltMonth)) End(fire, lot, FireOutcome.Damaged);
                else Remove(fire);
                return;
            }
            State.History.HoldLot(fire.LotIndex, City.Month);
            End(fire, lot, FireOutcome.Lost);
        }

        private void Remove(ActiveFire fire)
        {
            State.Active.Remove(fire);
            if (!effects.TryGetValue(fire, out FireEffects shown)) return;
            effects.Remove(fire);
            // Only a fire that was put out steams: not a lost one, and not one that is removed for another reason.
            double steam = fire.Phase == FirePhase.Saved && fire.NoCover == NoCover.None
                ? Aftermath.SteamSeconds(fire.Level, false, fire.Drill, !Settings.Current.trucks) : 0.0;
            if (steam > 0.0 && ModLog.Try("Steam after a fire", shown.Steam))
            {
                steaming.Add(new Steaming(shown, fire.LotIndex, fire.BuiltMonth, (float)steam));
                return;
            }
            ModLog.Try("Smoke and flames", () =>
            {
                shown.Show(0.0);
                shown.CloseOutlets(); // also the steam of a try that failed half way
            });
        }

        // The steam lasts its game seconds. A new fire on the lot, or another building there, ends it at once.
        private void FadeSteam()
        {
            for (int i = steaming.Count - 1; i >= 0; i--)
            {
                Steaming entry = steaming[i];
                entry.Left -= Time.deltaTime;
                if (entry.Left > 0f && !IsBurning(entry.Lot) && City.IsSameBuilding(City.Lot(entry.Lot), entry.Built))
                {
                    steaming[i] = entry;
                    continue;
                }
                steaming.RemoveAt(i);
                entry.Effects.CloseOutlets();
            }
        }

        private void EndSteam()
        {
            foreach (Steaming entry in steaming) entry.Effects.CloseOutlets();
            steaming.Clear();
        }

        private struct Steaming
        {
            internal Steaming(FireEffects effects, int lot, int built, float left)
            {
                Effects = effects;
                Lot = lot;
                Built = built;
                Left = left;
            }

            internal readonly FireEffects Effects;
            internal readonly int Lot, Built;
            internal float Left; // game seconds
        }

        private void Show(ActiveFire fire, LotUnit lot)
        {
            try
            {
                if (!effects.TryGetValue(fire, out FireEffects shown)) effects[fire] = shown = new FireEffects(lot, smoke, fire);
                shown.Show(fire);
                if (fire.Phase == FirePhase.Burning || fire.Phase == FirePhase.CrewArrived) ShowExplosion(fire, shown);
            }
            catch (Exception ex)
            {
                ModLog.Error("Smoke and flames", ex); // a fire without smoke is still a fire
            }
        }

        // An explosion of this fire, if one is due. An error: one line in the log, and this fire has no more explosions.
        private void ShowExplosion(ActiveFire fire, FireEffects shown)
        {
            try
            {
                explosions.Check(shown, fire);
            }
            catch (Exception ex)
            {
                ModLog.Warning("Explosions: none more at this fire: " + ex.Message);
                shown.StopExplosions();
            }
        }

        private void End(ActiveFire fire, LotUnit lot, FireOutcome outcome)
        {
            if (fire.Drill)
            {
                // A drill: no damage, no count, no scar, no event, no land value. Only the messages and the other mods hear of it.
                Remove(fire);
                ModLog.Info("Fire drill in lot " + fire.LotIndex + ": " + outcome);
                Ended?.Invoke(fire, outcome);
                return;
            }

            outcome = PublicBuildings.Outcome(City.KindOf(lot), outcome);
            bool kept = City.IsKept(lot);
            outcome = KeptLots.Outcome(kept, outcome);
            int month = City.Month;
            if (outcome != FireOutcome.Lost)
            {
                double damage = outcome == FireOutcome.Damaged ? Math.Max(fire.Damage, Damage.LeastWithoutLoss) : fire.Damage;
                damage = KeptLots.Cap(kept, damage);
                State.Damages.Add(new DamagedLot(fire.LotIndex, fire.BuiltMonth, month, damage));
                valueLosses.Clear();
            }
            Remove(fire);
            State.History.Count(month, outcome);
            if (outcome != FireOutcome.Saved)
            {
                State.Scars.Add(new Scar(fire.X, fire.Z, month));
                valueLosses.Clear();
            }
            State.History.AddEvent(new FireEvent(month, outcome, fire.NoCover, fire.X, fire.Z, City.KindOf(lot), kept));
            ModLog.Info("Fire in lot " + fire.LotIndex + ": " + outcome);
            Ended?.Invoke(fire, outcome);
        }

        // ---------- survey: how many buildings the city has, and how many are safe ----------

        /// <summary>Visits all lots now and publishes the result at the end. For the fire safety map.</summary>
        internal void SurveyNow(bool fast)
        {
            survey.VisitAll(City.LotCount);
            surveyTime = fast ? FastSurveyMilliseconds : SurveyMilliseconds;
        }

        /// <summary>Score of a building from the last visit, 0 to 100. NaN before the first visit.</summary>
        internal float ScoreOf(LotUnit lot)
        {
            int index = lot.data.lotIndex;
            return index < scores.Length ? scores[index] : float.NaN;
        }

        private void VisitLots()
        {
            surveyClock.Restart();
            while (survey.Waiting > 0 && surveyClock.Elapsed.TotalMilliseconds < surveyTime) survey.Visit(City.LotCount, visitLot);
            if (survey.Waiting == 0) surveyTime = SurveyMilliseconds;
            State.Buildings = survey.Buildings;
        }

        private double VisitLot(int index)
        {
            LotUnit lot = City.Lot(index);
            float score = City.CanBurn(lot) ? (float)City.Forecast(lot, out _).Score : float.NaN;
            Remember(index, score);
            return City.IsPrivate(lot) ? score : float.NaN; // a public building is not counted in the safe share
        }

        private void Remember(int index, float score)
        {
            int known = scores.Length;
            if (index >= known)
            {
                Array.Resize(ref scores, Math.Max(City.LotCount, index + 1));
                for (int i = known; i < scores.Length; i++) scores[i] = float.NaN;
            }
            scores[index] = score;
        }
    }
}
