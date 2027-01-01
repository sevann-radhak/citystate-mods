using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using CityChallenges.Core;
using CityChallenges.Logic;
using CityChallenges.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UI;

namespace CityChallenges.Game
{
    /// <summary>
    /// The inside view of a monument: the camera is held at a place inside it, the inside mesh replaces the close one, and
    /// its lamps light up. One view at a time. It ends when the player moves the map, when the game or another screen takes
    /// the camera, or when the monument goes. Each frame, the camera is put back on the hold point.
    /// </summary>
    internal sealed class InsideView : MonoBehaviour
    {
        /// <summary>The light of the lamps by day, as a factor of the lamp's lumen. The night gives 1. Set in the game by tests.</summary>
        internal static float DayFactor = 30f;

        private const float WaitSeconds = 10f;
        private const float BarWidth = 1200f;
        private const float BarHeight = 84f;
        private const float BarTop = -130f;
        private const float TextWidth = 928f;
        private const float CloseWidth = 220f;
        private const float CloseHeight = 56f;

        private enum State { Closed, Opening, Open }

        private static InsideView instance;

        private State state = State.Closed;
        private int openings;
        private string id;
        private MonumentModel row;
        private ShownModel model;
        private GameObject holder;
        private Vector3 holderAt;
        private Vector3 point;
        private GameScreen start;
        private bool alertsSaved;
        private bool alertsBefore;
        private float lastFactor = -1f;
        private readonly List<UnityEngine.Object> meshes = new List<UnityEngine.Object>();
        private PartsMade made;
        private readonly List<GameObject> lamps = new List<GameObject>();
        private readonly List<HDAdditionalLightData> lampData = new List<HDAdditionalLightData>();
        private readonly List<float> lampLumen = new List<float>();
        private GameObject bar;

        /// <summary>True while the view is open or opening.</summary>
        internal static bool IsOpen => instance != null && instance.state != State.Closed;

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            if (state != State.Closed) Close("the wonder host went");
            if (instance == this) instance = null;
        }

        /// <summary>Opens the inside view of a monument. A view that is open is closed first.</summary>
        internal static void Open(string monument)
        {
            if (instance == null)
            {
                ModLog.Warning("City Challenges wonder " + monument + ": no loader, the inside view stays closed.");
                return;
            }
            CloseIfOpen();
            instance.state = State.Opening;
            instance.id = monument;
            instance.openings++;
            instance.StartCoroutine(instance.Run(monument, instance.openings));
        }

        /// <summary>Closes the view when one is open. True only when this call closed it.</summary>
        internal static bool CloseIfOpen()
        {
            if (!IsOpen) return false;
            instance.Close("closed by the player");
            return true;
        }

        /// <summary>The monuments were dropped: the view goes with them.</summary>
        internal static void Forget()
        {
            if (instance != null && instance.state != State.Closed) instance.Close("the monuments were dropped");
        }

        private IEnumerator Run(string monument, int token)
        {
            row = FindRow(monument);
            if (row == null || row.Inside == null)
            {
                ModLog.Warning("City Challenges wonder " + monument + ": no inside view in this monument.");
                Stop();
                yield break;
            }

            model = WonderModel.CompleteModelOf(monument);
            if (model == null)
            {
                ModLog.Info("City Challenges wonder " + monument + ": the monument is not complete, the inside view stays closed.");
                Stop();
                yield break;
            }

            // The near mesh may come after the open: it is waited for, at most WaitSeconds of real time.
            var waited = Stopwatch.StartNew();
            while (model.Close.Count == 0)
            {
                if (!Current(token))
                {
                    LeaveOpening(token);
                    yield break;
                }
                if (waited.Elapsed.TotalSeconds > WaitSeconds)
                {
                    ModLog.Warning("City Challenges wonder " + monument + ": the near mesh was not ready in " + WaitSeconds + " s, the inside view stays closed.");
                    Close("the near mesh was not ready");
                    yield break;
                }
                yield return null;
            }

            made = new PartsMade();
            yield return WonderLoad.MakeParts(model, WonderSlabs.FolderOf(row), row.Inside.File, "inside", "The near mesh stays.",
                meshes, () => Current(token), made);
            if (!Current(token))
            {
                LeaveOpening(token);
                yield break;
            }
            if (!made.Ready)
            {
                Close("the inside mesh was not ready");
                yield break;
            }

            if (!Enter(made, token))
            {
                Close("the view could not be opened");
                yield break;
            }

            ModLog.Info("City Challenges wonder " + monument + ": inside view open, " + made.Count + " parts, longest step "
                + made.Longest + " ms, after " + waited.ElapsedMilliseconds + " ms");

            while (state == State.Open)
            {
                // A coroutine runs after Update and before LateUpdate, where the camera is placed.
                yield return null;
                string reason = Hold();
                if (reason != null)
                {
                    Close(reason);
                    yield break;
                }
            }
        }

        private bool Current(int token)
        {
            return state == State.Opening && token == openings && WonderModel.IsCurrent(model);
        }

        /// <summary>The one step that shows the view: the mesh levels, the lamps, the camera, the alert icons and the bar.</summary>
        private bool Enter(PartsMade made, int token)
        {
            try
            {
                foreach (Renderer near in model.Close) near.enabled = false; foreach (Renderer life in model.LifeClose) life.enabled = false; foreach (Renderer life in model.LifeMid) life.enabled = false;
                foreach (Renderer part in made.Parts)
                {
                    part.enabled = true;
                    model.Inside.Add(part);
                }
                WonderModel.SetLevels(model, row);

                holder = model.Holder;
                holderAt = holder.transform.position;
                point = holder.transform.TransformPoint(row.Inside.X, row.Inside.Y, row.Inside.Z);
                MakeLamps();

                Metropolis_Camera camera = Metropolis_Camera._;
                float yaw = holder.transform.eulerAngles.y + row.Inside.Turn;
                camera.RestoreSavedState(point, point, row.Inside.Distance, row.Inside.Distance, yaw, row.Inside.Tilt);

                start = GameScreen.Now();
                HideAlerts();
                MakeBar();
                state = State.Open;
                return true;
            }
            catch (Exception error)
            {
                ModLog.Error("Inside view", error);
                return false;
            }
        }

        /// <summary>One frame of the hold. Returns the reason to end the view, or null when it goes on.</summary>
        private string Hold()
        {
            try
            {
                if (holder == null || !WonderModel.IsCurrent(model)) return "ended: " + InsideEnd.ModelGone;
                Metropolis_Camera camera = Metropolis_Camera._;
                var frame = new InsideFrame
                {
                    ModelCurrent = true,
                    HolderMoved = (holder.transform.position - holderAt).sqrMagnitude > 0.0001f,
                    Following = Metropolis_Camera.followingAgent,
                    OtherScreen = OtherScreenOpen(),
                    FollowerOff = Horizontal(camera.follower.transform.position - point),
                    LookOff = Horizontal(camera.LookAt - point),
                    MoveInput = MoveInput(),
                };
                InsideEnd end = InsideRules.Judge(frame);
                if (end == InsideEnd.None)
                {
                    camera.LookAt = point;
                    camera.follower.transform.position = point;
                    UpdateLamps();
                    return null;
                }
                return "ended: " + end;
            }
            catch (Exception error)
            {
                ModLog.Error("Inside view", error);
                return "an error";
            }
        }

        private bool OtherScreenOpen()
        {
            GameScreen now = GameScreen.Now();
            if (now.Equals(start)) return false;
            if (now.Equals(GameScreen.City))
            {
                start = now;
                return false;
            }
            return true;
        }

        private static bool MoveInput()
        {
            SGInput input = SGInput._;
            return input.GetAction(PlayerInputAction.MoveCameraLeft) || input.GetAction(PlayerInputAction.MoveCameraRight)
                || input.GetAction(PlayerInputAction.MoveCameraForward) || input.GetAction(PlayerInputAction.MoveCameraBackward)
                || input.GetAction(PlayerInputAction.SecondaryAction);
        }

        private static float Horizontal(Vector3 offset)
        {
            return Mathf.Sqrt(offset.x * offset.x + offset.z * offset.z);
        }

        private void MakeLamps()
        {
            float factor = InsideRules.LampFactor(WonderDusk.Of(Sun._.hour, Sun._.maxHour), DayFactor);
            foreach (InsideLamp lamp in row.Inside.Lamps)
            {
                var go = new GameObject("CC inside lamp");
                go.transform.SetParent(model.Root.transform, false);
                go.transform.localPosition = new Vector3(lamp.X, lamp.Y, lamp.Z);
                HDAdditionalLightData data = go.AddHDLight(HDLightTypeAndShape.Point);
                data.color = new Color(1f, 0.62f, 0.3f);
                data.SetRange(lamp.Range);
                data.SetIntensity(lamp.Lumen * factor, LightUnit.Lumen);
                Light native = go.GetComponent<Light>();
                if (native != null) native.shadows = LightShadows.None;
                lamps.Add(go);
                lampData.Add(data);
                lampLumen.Add(lamp.Lumen);
            }
            lastFactor = factor;
        }

        /// <summary>The lamps follow the daylight. The intensity is set only when it changed by more than 1 %.</summary>
        private void UpdateLamps()
        {
            float factor = InsideRules.LampFactor(WonderDusk.Of(Sun._.hour, Sun._.maxHour), DayFactor);
            if (Math.Abs(factor - lastFactor) <= 0.01f * lastFactor) return;
            for (int i = 0; i < lampData.Count; i++)
            {
                if (lampData[i] != null) lampData[i].SetIntensity(lampLumen[i] * factor, LightUnit.Lumen);
            }
            lastFactor = factor;
        }

        private void HideAlerts()
        {
            MainInterface main = MainInterface._;
            if (main == null) return;
            alertsBefore = main.showAlertIcons;
            alertsSaved = true;
            main.showAlertIcons = false;
            main.alertsChanged = true;
        }

        private void MakeBar()
        {
            SGModUIResources kit = SGModUIResources._;
            RectTransform canvas = (RectTransform)MainInterface._.uiCanvas.transform;
            bar = new GameObject("City Challenges inside bar", typeof(RectTransform));
            var rect = (RectTransform)bar.transform;
            rect.SetParent(canvas, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, BarTop);
            rect.sizeDelta = new Vector2(BarWidth, BarHeight);
            rect.SetSiblingIndex(FollowPanel.IndexAboveMapIcons(canvas, MainInterface._.alertCanvas));

            RectTransform panel = kit.CreatePanel(rect, 0f, 0f, BarWidth, BarHeight);
            Fit.SmallText(kit.CreateLabel(panel, ModTexts.Get(TextKeys.WonderInsideHint), 20f, 6f, TextWidth, 72f, 26f,
                TextAlignmentOptions.MidlineLeft, true));
            float left = BarWidth - CloseWidth - 20f;
            Button close = Fit.Label(kit.CreateButton(panel, ModTexts.Get(TextKeys.GuideClose), left, 14f, CloseWidth, CloseHeight,
                () => Close("closed by the close button"), 26f));
            if (close == null) ModLog.Warning("City Challenges inside view: no close button.");
        }

        /// <summary>
        /// Ends the view. Safe to call two times, also from inside the coroutine. Each step has its own try, so one error does
        /// not stop the others.
        /// </summary>
        private void Close(string reason)
        {
            state = State.Closed;
            openings++;
            ModLog.Info("City Challenges wonder " + (id ?? "?") + ": inside view closed, " + reason + ".");

            ModLog.Try("Inside view alert icons", () =>
            {
                MainInterface main = MainInterface._;
                if (alertsSaved && main != null)
                {
                    main.showAlertIcons = alertsBefore;
                    main.alertsChanged = true;
                }
                alertsSaved = false;
            });
            ModLog.Try("Inside view bar", () =>
            {
                if (bar != null) Destroy(bar);
                bar = null;
            });
            ModLog.Try("Inside view lamps", () =>
            {
                foreach (GameObject lamp in lamps)
                {
                    if (lamp != null) Destroy(lamp);
                }
                lamps.Clear();
                lampData.Clear();
                lampLumen.Clear();
            });
            ModLog.Try("Inside view parts", () =>
            {
                if (made == null) return;
                foreach (Renderer part in made.Parts)
                {
                    if (part == null) continue;
                    part.enabled = false;
                    Destroy(part.gameObject);
                }
                made = null;
            });
            ModLog.Try("Inside view levels", () =>
            {
                if (model == null || !WonderModel.IsCurrent(model)) return;
                model.Inside.Clear();
                foreach (Renderer near in model.Close) near.enabled = true; foreach (Renderer life in model.LifeClose) life.enabled = true; foreach (Renderer life in model.LifeMid) life.enabled = true;
                WonderModel.SetLevels(model, row);
            });
            ModLog.Try("Inside view meshes", () =>
            {
                foreach (UnityEngine.Object mesh in meshes)
                {
                    if (mesh != null) Destroy(mesh);
                }
                meshes.Clear();
            });
        }

        /// <summary>A step found the model changed. The opening is ended only by the newest opening; an older one just stops.</summary>
        private void LeaveOpening(int token)
        {
            if (token == openings) Close("the model changed");
        }

        /// <summary>Ends the coroutine path for a view that never showed: back to closed, nothing to undo but the state.</summary>
        private void Stop()
        {
            state = State.Closed;
            openings++;
        }

        private static MonumentModel FindRow(string monument)
        {
            foreach (MonumentModel row in MonumentModel.All)
            {
                if (row.Id == monument) return row;
            }
            return null;
        }
    }
}
