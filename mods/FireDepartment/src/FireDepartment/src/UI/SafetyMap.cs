using System.Reflection;
using FireDepartment.Core;
using FireDepartment.Game;
using UnityEngine;

namespace FireDepartment.UI
{
    /// <summary>
    /// The fire safety map: the building bars of the game with our own indicator value, and the panel beside them. A button in
    /// the maps menu of the game and a key open and close it. A map of the game replaces it.
    /// </summary>
    internal sealed class SafetyMap
    {
        /// <summary>A value that the game does not use. Patches.BeforeGetBuildingBar gives it its own bars.</summary>
        internal const Indicator MapIndicator = (Indicator)9120;

        private const float RefreshSeconds = 1f;
        private const float SurveyPauseSeconds = 5f; // while the map is open, it visits the whole city again and again

        // Private in the game: it toggles the bars and selects the button of the map.
        private static readonly MethodInfo DisplayBuildingBars = typeof(Overlays).GetMethod(
            "DisplayBuildingBars", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(Indicator), typeof(string) }, null);

        private readonly SGModKey key;
        private PanelFollow follow;
        private SafetyPanel panel;
        private GameScreen openedWith;
        private int roundsSeen;
        private float nextSurvey, nextRefresh; // real time, so the map also works in a pause

        private SafetyMap(SGCodeMod mod)
        {
            key = SGModAPI.RegisterKey(mod, "map", Texts.Get("fd_key_map"), KeyCode.None);
            MapButton.Add(Texts.Get("fd_map_tooltip"), () => ModLog.Try("Fire safety map", Toggle));
        }

        /// <summary>Null when the game offers no way to draw the map.</summary>
        internal static SafetyMap Create(SGCodeMod mod) => Patches.MapReady && DisplayBuildingBars != null ? new SafetyMap(mod) : null;

        /// <summary>The bar of a building for <see cref="MapIndicator"/>, like Overlays.GetBuildingBar.</summary>
        internal static bool TryGetBar(LotUnit lot, out float score, out int occupants)
        {
            score = 0f;
            occupants = lot.rci == RCI.R ? lot.data.residents : lot.data.jobs;
            FireRunner runner = FireRunner.Current;
            if (runner == null || !City.CanBurn(lot) || occupants == 0) return false;

            float forecast = runner.ScoreOf(lot);
            if (float.IsNaN(forecast)) return false;
            score = ColorScore(FireRules.LevelOf(forecast));
            return true;
        }

        // The game colours a bar from its score: 0 is red, 50 is gold, 100 is green.
        private static float ColorScore(Safety level)
        {
            switch (level)
            {
                case Safety.Lost: return 0f;
                case Safety.Uncertain: return 50f;
                default: return 100f;
            }
        }

        /// <summary>Each frame.</summary>
        internal void Tick()
        {
            if (key.Down) Toggle();
            if (panel == null) return;

            if (Overlays._.overlayType != MapIndicator)
            {
                panel.Close(); // the player chose a map of the game
                return;
            }
            GiveWay();
            FireRunner runner = FireRunner.Current;
            // A hidden panel leaves the panel of the game alone: the player opened it from a window of the game.
            if (panel.Visible) ModLog.Try("Card of the fire safety map", () => FollowGamePanel(runner));
            bool surveyDone = runner.Survey.Rounds != roundsSeen;
            if (surveyDone)
            {
                roundsSeen = runner.Survey.Rounds;
                nextSurvey = Time.unscaledTime + SurveyPauseSeconds;
                Overlays._.RefreshBuildingBars();
            }
            else if (Time.unscaledTime >= nextSurvey)
            {
                StartSurvey(runner, fast: false);
            }
            if (surveyDone || Time.unscaledTime >= nextRefresh) Refresh(runner);
        }

        // The panel hides when the player opens a tool, a menu or a window of the game, and comes back when only the city is open.
        // The coloured buildings stay, as in a map of the game: the player sees where a new station helps.
        private void GiveWay()
        {
            GameScreen now = GameScreen.NowWithoutMaps();
            if (!now.Equals(openedWith)) openedWith = GameScreen.City;
            panel.Visible = now.Equals(openedWith);
        }

        // The card shows the building of the game's panel: a click opens that panel, also when it was open before the map.
        // The mod takes the building and closes the panel, so it does not cover the city while the map is open.
        private void FollowGamePanel(FireRunner runner)
        {
            LotUnit shown = Census._ != null && Census._.isActiveAndEnabled ? Census._.GetCurrentCensusLot() : null;
            if (!follow.Changed(shown)) return;

            string why = City.WhyNoCard(shown);
            ModLog.Info($"Card: the game shows lot {shown.data.lotIndex}, {shown.rci} {shown.data.state}, " + (why == null ? "card shown" : "no card: " + why));
            panel.ShowLot(why == null ? shown : null, why);
            ModLog.Try("Close the building panel", CloseGamePanel);
            Refresh(runner);
        }

        private static void CloseGamePanel() => Census._.ClosePanel();

        private void StartSurvey(FireRunner runner, bool fast)
        {
            nextSurvey = float.MaxValue; // until this one is done
            roundsSeen = runner.Survey.Rounds;
            runner.SurveyNow(fast);
        }

        private void Toggle()
        {
            if (panel != null) panel.Close();
            else Open();
        }

        private void Open()
        {
            FireRunner runner = FireRunner.Current;
            StartSurvey(runner, fast: true);
            DisplayBuildingBars.Invoke(Overlays._, new object[] { MapIndicator, MapButton.Id });
            panel = new SafetyPanel(OnPanelClosed);
            follow = new PanelFollow(); // a panel that is open now counts
            openedWith = GameScreen.NowWithoutMaps(); // the player can open the map with a tool in the hand, and wants to see the panel
            Refresh(runner);
            GuideWindow.GiveWay();
        }

        private void Refresh(FireRunner runner)
        {
            nextRefresh = Time.unscaledTime + RefreshSeconds;
            panel.Refresh(runner);
        }

        // The X, Escape, the button, the key and a map of the game all end here.
        private void OnPanelClosed()
        {
            panel = null;
            if (Overlays._.overlayType == MapIndicator) Overlays._.TurnOffAllOverlays();
        }
    }
}
