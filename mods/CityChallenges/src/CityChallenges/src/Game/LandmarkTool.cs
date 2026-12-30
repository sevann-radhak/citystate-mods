using System;
using CityChallenges.Core;
using CityChallenges.Logic;
using CityChallenges.UI;
using UnityEngine;

namespace CityChallenges.Game
{
    /// <summary>
    /// Chooses the lot of a real landmark (Choose). The game's outline shows the lot under the pointer; the text at the
    /// pointer says why a lot is not good, or the price. Lives on the wonder host, disabled until a Choose starts.
    /// </summary>
    internal sealed class LandmarkTool : MonoBehaviour
    {
        private static LandmarkTool instance;

        private string id;
        private LotUnit last;
        private string lastText;
        private bool good;
        private bool noLot;
        private LandmarkSpot spot;
        private double lift;
        private bool questionOpen;

        private void Awake()
        {
            instance = this;
            enabled = false;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Starts the choice of a lot for a real landmark. Our windows close first.</summary>
        internal static void Choose(string wonderId)
        {
            if (instance != null) instance.Begin(wonderId);
        }

        private void Begin(string wonderId)
        {
            if (enabled) Cleanup();
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(wonderId);
            MonumentModel row = MonumentModel.Find(wonderId);
            if (def == null || !def.IsReal || row == null) return;
            if (ChallengeRunner.Current == null || ChallengeRunner.Current.PathState == null) return;

            WonderWindow.CloseIfOpen();
            PathWindow.CloseIfOpen();
            ChallengeWindow.CloseIfOpen();
            ChronicleWindow.CloseIfOpen();
            id = wonderId;
            last = null;
            SGModAPI.OpenTool(this);
            if (!enabled)
            {
                Cleanup();
                return;
            }
            LookAtBest(def, row);
        }

        private void Update()
        {
            if (string.IsNullOrEmpty(id)) return;
            if (questionOpen)
            {
                if (ToolManager._ != null && ToolManager._.confirmationPanel != null && ToolManager._.confirmationPanel.activeSelf) return;
                questionOpen = false;
            }

            if (SGInput._.GetSecondaryClick() || Input.GetKeyDown(KeyCode.Escape))
            {
                SFX._.PlayUI("cancel");
                Cleanup();
                return;
            }
            if (Raycaster.overUI) return;

            LotUnit lot = Raycaster.targetLot;
            if (lot != last)
            {
                last = lot;
                Judge(lot);
            }
            ShowText(lot);

            if (!SGInput._.GetActionDown(PlayerInputAction.PrimaryAction)) return;
            if (!good)
            {
                SFX._.PlayUI("wrong");
                return;
            }
            AskBuild(lot);
        }

        /// <summary>
        /// Moves the camera to the best open lot of this kind, the one with the highest scale and then the most workers.
        /// Nothing fits: the camera stays. The time is logged; it runs once for each click.
        /// </summary>
        private void LookAtBest(WonderDefinition def, MonumentModel row)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int count;
            LotUnit best = Landmarks.BestLot(def, row, ChallengeRunner.Current.PathState, out count);
            clock.Stop();
            ModLog.Info("City Challenges landmark " + id + ": " + count + " lots fit; " + clock.ElapsedMilliseconds + " ms.");
            if (best == null) return;
            double lift;
            LandmarkSpot spot = Landmarks.Spot(best, row, out lift);
            float scale = spot.Scale;
            Vector3 ground = new Vector3(best.data.center.x, best.data.height, best.data.center.z);
            float yaw = Quaternion.LookRotation(best.data.lotRotation * Vector3.right, Vector3.up).eulerAngles.y;
            WonderWindow.LookAt(ground, row, scale, yaw);
        }

        /// <summary>Works out what the lot under the pointer gives, once for each new lot. The text rules are in order.</summary>
        private void Judge(LotUnit lot)
        {
            good = false;
            noLot = false;
            spot = default(LandmarkSpot);
            lift = 0;
            MonumentModel row = MonumentModel.Find(id);
            WonderDefinition def = CityChallengesMod.Wonders.Find(id);
            RewardsState state = ChallengeRunner.Current.PathState;
            string building = ModTexts.Get(TextKeys.LandmarkBuilding(def.Building));

            if (lot == null)
            {
                int x, z;
                LandmarkRules.Needed(row.MaxX - row.MinX, row.MaxZ - row.MinZ, out x, out z);
                lastText = ModTexts.Get(TextKeys.LandmarkNeedsBuilding, building, x, z);
                noLot = true;
                return;
            }
            noLot = false;
            if (Landmarks.KindOf(lot) != def.Building || Landmarks.Taken(state, lot))
            {
                lastText = ModTexts.Get(TextKeys.LandmarkWrongKind, building);
                return;
            }
            if (!Landmarks.IsOpen(lot))
            {
                lastText = ModTexts.Get(TextKeys.LandmarkNotOpen);
                return;
            }
            spot = Landmarks.Spot(lot, row, out lift);
            if (spot.Scale <= 0f)
            {
                int x, z;
                LandmarkRules.Needed(row.MaxX - row.MinX, row.MaxZ - row.MinZ, out x, out z);
                lastText = ModTexts.Get(TextKeys.LandmarkTooSmall, x, z);
                return;
            }
            good = true;
            lastText = null;
        }

        private void ShowText(LotUnit lot)
        {
            if (ToolManager._ == null || ToolManager._.propTool == null) return;
            string text;
            bool error;
            if (good)
            {
                text = ModTexts.Get(TextKeys.WonderPrice, WonderMoney.Text(Price()));
                error = false;
            }
            else
            {
                text = lastText;
                error = !noLot;
            }
            // Nothing turns in this tool, so no hint.
            ToolManager._.propTool.constructionCostToolTip.ShowMessage(text, error, null);
        }

        private double Price()
        {
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            return def == null ? 0 : WonderRules.Price(def, WonderGame.Facts(id).TaxIncome);
        }

        private void AskBuild(LotUnit lot)
        {
            if (questionOpen) return;
            double price = Price();
            questionOpen = true;
            // The price text would cover the confirm button; it comes back by itself after "No" (Update).
            ToolManager._.propTool.constructionCostToolTip.Hide();
            ToolManager._.RequestDataConfirmation(ModTexts.Get(TextKeys.LandmarkConfirm, WonderMoney.Text(price)), () =>
            {
                questionOpen = false;
                if (string.IsNullOrEmpty(id)) return;
                BuildHere(lot, price);
            });
        }

        /// <summary>
        /// The order of a landmark: check the lot again, lock it, pay, then put the lot into the record before anything can save.
        /// If showing fails, the record and the payment stay; the model is tried again at the next refresh.
        /// </summary>
        private void BuildHere(LotUnit lot, double price)
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            MonumentModel row = MonumentModel.Find(id);
            if (runner == null || runner.PathState == null || def == null || row == null)
            {
                Cleanup();
                return;
            }

            LandmarkLot old = null;
            LandmarkSpot placed = default(LandmarkSpot);
            double placedLift = 0;
            BuildOutcome outcome = WonderBuild.Run(runner.PathState, def, runner.LevelNow(), WonderGame.Facts(id), price,
                () =>
                {
                    Judge(lot);
                    if (!good) return false;
                    placed = spot;
                    placedLift = lift;
                    old = Landmarks.Lock(lot);
                    return true;
                },
                () => WonderGame.Pay(price),
                () =>
                {
                    if (old != null) Landmarks.Unlock(lot, old);
                });

            switch (outcome)
            {
                case BuildOutcome.Built:
                    ModLog.Info("City Challenges landmark " + id + ": built for " + price);
                    WonderRecord record = WonderRules.Find(runner.PathState, id);
                    if (record != null && old != null)
                    {
                        record.Lot = new LandmarkLot
                        {
                            Index = Array.IndexOf(LotManager.lots, lot),
                            X = lot.data.center.x,
                            Z = lot.data.center.z,
                            Kind = def.Building,
                            MinFloors = old.MinFloors,
                            MaxFloors = old.MaxFloors,
                            Low = old.Low,
                            High = old.High,
                            Closed = false
                        };
                    }
                    ModLog.Try("Landmark trees", () => ClearTrees(row, lot, placed, placedLift));
                    SFX._.PlayUI("prop");
                    Cleanup();
                    ModLog.Try("Wonder models", WonderModel.Refresh);
                    ModLog.Try("Wonders window", WonderWindow.Refresh);
                    break;
                case BuildOutcome.Refused:
                    ModLog.Info("City Challenges landmark " + id + ": refused");
                    SFX._.PlayUI("wrong");
                    break;
                default:
                    ModLog.Info("City Challenges landmark " + id + ": not built (" + outcome + ")");
                    Cleanup();
                    break;
            }
        }

        /// <summary>Clears the trees under the model after it stands: the cells inside its footprint plus the 1 m margin.</summary>
        private void ClearTrees(MonumentModel row, LotUnit lot, LandmarkSpot placed, double placedLift)
        {
            if (row == null || lot == null || placed.Scale <= 0f) return;
            LotTile first = lot.data.grid[placed.X, placed.Z];
            LotTile last2 = lot.data.grid[placed.X + placed.Width - 1, placed.Z + placed.Depth - 1];
            Vector3 middle = (first.position + last2.position) * 0.5f;
            float yaw = (Quaternion.LookRotation(lot.data.lotRotation * Vector3.right, Vector3.up)).eulerAngles.y;
            var cells = TreeCells.Inside(middle.x, middle.z, yaw, row.MinX * placed.Scale, row.MaxX * placed.Scale,
                row.MinZ * placed.Scale, row.MaxZ * placed.Scale, 1.0, SG.HALFWORLD);
            foreach (TreeCell cell in cells)
            {
                FloraMatrix._.ClearFloraAtWorldPosition(new Vector3((float)cell.X, middle.y, (float)cell.Z));
            }
            ModLog.Info("City Challenges landmark " + id + ": trees cleared in " + cells.Count + " cells.");
        }

        /// <summary>
        /// "Back to normal": the record is taken out of the city, the lot gets its old limits, and its own building is built again.
        /// Called after the confirm. The payment is not given back (the card says so).
        /// </summary>
        internal static void Back(string wonderId)
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            if (runner == null || runner.PathState == null) return;
            LandmarkLot record = Logic.LandmarkRules.Release(runner.PathState, wonderId);
            LotUnit lot = record == null ? null : Landmarks.Find(record);
            Landmarks.Back(wonderId, lot, record);
            ModLog.Info("City Challenges landmark " + wonderId + ": back to normal");
            ModLog.Try("Wonder models", WonderModel.Refresh);
            ModLog.Try("Wonders window", WonderWindow.Refresh);
        }

        private void OnDisable()
        {
            Cleanup();
        }

        /// <summary>Ends the choice. Safe to call twice.</summary>
        private void Cleanup()
        {
            enabled = false;
            if (questionOpen && ToolManager._ != null) ToolManager._.CancelConfirmation();
            questionOpen = false;
            id = null;
            last = null;
            good = false;
            if (ToolManager._ != null && ToolManager._.propTool != null)
            {
                ToolManager._.propTool.constructionCostToolTip.Hide();
            }
        }
    }
}
