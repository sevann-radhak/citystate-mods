using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using FireDepartment.Core;
using UnityEngine;

namespace FireDepartment.Game
{
    /// <summary>The fires of the current city: new fires each day, active fires each frame.</summary>
    internal sealed class FireRunner : MonoBehaviour
    {
        private const string FileName = "fires.json";

        // Time for the survey of the city in one frame.
        private const double SurveyMilliseconds = 0.5;
        private const double FastSurveyMilliseconds = 4.0;

        private readonly Survey survey = new Survey();
        private readonly Stopwatch surveyClock = new Stopwatch();
        private readonly HashSet<ActiveFire> burningDown = new HashSet<ActiveFire>();
        private readonly Dictionary<ActiveFire, FireEffects> effects = new Dictionary<ActiveFire, FireEffects>();
        private float[] scores = Array.Empty<float>(); // by lot index, from the last visit of the survey
        private FireSmoke smoke;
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

        internal static void Create()
        {
            Current = new GameObject("Fire Department").AddComponent<FireRunner>();
            Current.enabled = false; // until the city is ready
            Current.visitLot = Current.VisitLot;
            Current.smoke = FireSmoke.Create(Current.gameObject);
            Current.gameObject.AddComponent<Trucks>();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        // ---------- the city ----------

        internal void Load(string folder)
        {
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
            State.Schedule.Begin(City.Month);
            survey.Restore(State.Buildings);
            enabled = true;
        }

        internal void Day()
        {
            if (!enabled) return;
            int month = City.Month;
            if (!State.Schedule.StationSeen && City.HasOpenStation) State.Schedule.StationOpened(month);
            survey.VisitPart(City.LotCount);
            if (State.Schedule.ShouldStart(month, Settings.Current.fires, State.Buildings, State.Active.Count, dice))
            {
                Ignite(LotPicker.Pick(City.LotCount, WeightOf, dice));
            }
        }

        internal void MonthStarted() => State.History.Prune(City.Month);

        internal void LotRemoved(LotUnit lot)
        {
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
            return canBurn ? FireRules.Weight(City.KindOf(lot)) : 0.0;
        }

        /// <summary>Starts a fire. False when the lot has no private building or burns already.</summary>
        internal bool Ignite(int index)
        {
            LotUnit lot = City.Lot(index);
            if (!City.CanBurn(lot) || IsBurning(index)) return false;

            FireForecast forecast = City.Forecast(lot, out int station, FireSchedule.LimitFactor(dice));
            Vector3 center = lot.data.center;
            var fire = new ActiveFire(index, center.x, center.z, lot.data.builtMonth, station, forecast);
            State.Active.Add(fire);
            State.History.RememberFire(index, City.Month);
            ModLog.Info(string.Format(CultureInfo.InvariantCulture,
                "Fire in lot {0} ({1}, {2} floors), station {3}: arrival {4:0} s, control {5:0} s, limit {6:0} s, cover {7}, saved {8}",
                index, City.KindOf(lot), lot.data.floorsReal, station, forecast.Arrival, forecast.Control, forecast.Limit, forecast.NoCover, forecast.Saved));
            Started?.Invoke(fire);
            return true;
        }

        internal bool IsBurning(int index) => FireIn(index) != null;

        /// <summary>How dark the walls of a building are: 0 = no fire.</summary>
        internal float SootOf(LotUnit lot)
        {
            if (effects.Count == 0) return 0f;
            ActiveFire fire = FireIn(lot.data.lotIndex);
            return fire != null && effects.TryGetValue(fire, out FireEffects shown) ? shown.Soot : 0f;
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

        private void Step(ActiveFire fire, float seconds)
        {
            if (burningDown.Contains(fire)) return;
            LotUnit lot = City.Lot(fire.LotIndex);
            // The player turned fires off, or the building changed.
            if (Settings.Current.fires == FireFrequency.Off || !City.IsSameBuilding(lot, fire.BuiltMonth))
            {
                Remove(fire);
                return;
            }

            FirePhase phase = fire.Advance(seconds);
            Show(fire, lot);
            switch (phase)
            {
                case FirePhase.Saved:
                    End(fire, lot, FireOutcome.Saved);
                    break;
                case FirePhase.Lost when !Settings.Current.buildingsBurnDown:
                    End(fire, lot, FireOutcome.Damaged);
                    break;
                case FirePhase.Lost:
                    burningDown.Add(fire);
                    StartCoroutine(BurnDown.Run(lot, fire.BuiltMonth, burned => BurnedDown(fire, lot, burned)));
                    break;
            }
        }

        private void BurnedDown(ActiveFire fire, LotUnit lot, bool burned)
        {
            burningDown.Remove(fire);
            if (!burned)
            {
                Remove(fire);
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
            ModLog.Try("Smoke and flames", () => shown.Show(0.0));
        }

        private void Show(ActiveFire fire, LotUnit lot)
        {
            try
            {
                if (!effects.TryGetValue(fire, out FireEffects shown)) effects[fire] = shown = new FireEffects(lot, smoke);
                shown.Show(fire.Intensity);
            }
            catch (Exception ex)
            {
                ModLog.Error("Smoke and flames", ex); // a fire without smoke is still a fire
            }
        }

        private void End(ActiveFire fire, LotUnit lot, FireOutcome outcome)
        {
            Remove(fire);
            int month = City.Month;
            State.History.Count(month, outcome);
            State.History.AddEvent(new FireEvent(month, outcome, fire.NoCover, fire.X, fire.Z, City.KindOf(lot)));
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
            return score;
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
