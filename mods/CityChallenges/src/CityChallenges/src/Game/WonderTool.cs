using System.Collections.Generic;
using CityChallenges.Core;
using CityChallenges.Logic;
using CityChallenges.UI;
using UnityEngine;

namespace CityChallenges.Game
{
    /// <summary>
    /// Places a monument (Build) or moves it (Move). A ghost of the slab with the model follows the pointer; the price, the
    /// move's name or the reason of a refusal is shown at the pointer. Lives on the wonder host, disabled until a Build or Move starts.
    /// </summary>
    internal sealed class WonderTool : MonoBehaviour
    {
        /// <summary>Degrees for each step of the wheel, as the game's object tool.</summary>
        private const float TurnStep = 5f;

        private static WonderTool instance;

        private enum Mode { None, Build, Move }

        private Mode mode;
        private string id;
        private GameObject target;
        private GameObject ghost;
        private Mesh slabMesh;
        private float turn;
        private float savedWheel = -1f;
        private Collider[] hiddenColliders = new Collider[0];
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

        /// <summary>Starts the placing of a monument. Our windows close first.</summary>
        internal static void Build(string id)
        {
            if (instance != null) instance.Begin(Mode.Build, id);
        }

        /// <summary>Starts the moving of a monument that is in the city.</summary>
        internal static void Move(string id)
        {
            if (instance != null) instance.Begin(Mode.Move, id);
        }

        private void Begin(Mode next, string wonderId)
        {
            if (mode != Mode.None) Cleanup();
            if (!WonderSlabs.IsRegistered(wonderId)) return;

            MonumentModel row = MonumentModel.Find(wonderId);
            slabMesh = WonderSlabs.SlabMeshOf(wonderId);
            if (row == null || slabMesh == null) return;

            PropEntry found = default(PropEntry);
            if (next == Mode.Move && !WonderSlabs.TryFind(wonderId, out found)) return;

            WonderWindow.CloseIfOpen();
            PathWindow.CloseIfOpen();
            ChallengeWindow.CloseIfOpen();

            mode = next;
            id = wonderId;
            turn = next == Mode.Move ? found.data.rotation : 0f;

            ghost = new GameObject("CC " + wonderId + " ghost");
            ghost.transform.position = Vector3.zero;
            ghost.AddComponent<MeshFilter>().sharedMesh = slabMesh;
            if (WonderSlabs.ShowsModel(wonderId))
            {
                WonderModel.ShowOn(row, ghost, row.Stages, wonderId + WonderModel.GhostSuffix, withClose: false);
            }
            else
            {
                ghost.AddComponent<MeshRenderer>().sharedMaterial = Assets._.Props0;
            }

            if (next == Mode.Move)
            {
                target = found.go;
                hiddenColliders = target.GetComponentsInChildren<Collider>();
                foreach (Collider c in hiddenColliders) c.enabled = false;
            }

            SGModAPI.OpenTool(this);
            if (!enabled)
            {
                // The game did not allow the tool (for example before the city is approved): give everything back.
                Cleanup();
            }
        }

        private void Update()
        {
            if (mode == Mode.None || ghost == null) return;

            // The question is open: the ghost and the text stay still until the player answers.
            if (questionOpen)
            {
                if (ToolManager._ != null && ToolManager._.confirmationPanel != null && ToolManager._.confirmationPanel.activeSelf) return;
                questionOpen = false;
            }

            Vector3 point = Raycaster.hit.point;
            point.y = SGModEdit.GroundHeight(point);
            Turn();
            ghost.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, turn, 0f));

            bool free = !PropTool.PropOverlapsBlocker(ghost.transform, PropTool.PlacementBounds(slabMesh));
            ShowText(free);

            if (Raycaster.overUI) return;
            if (SGInput._.GetSecondaryClick())
            {
                SFX._.PlayUI("cancel");
                Cleanup();
                return;
            }
            if (!SGInput._.GetActionDown(PlayerInputAction.PrimaryAction)) return;
            if (!free)
            {
                SFX._.PlayUI("wrong");
                return;
            }
            if (mode == Mode.Move) MoveHere(point);
            else AskBuild(point);
        }

        /// <summary>Turns the ghost with the wheel while the modifier is held. The camera keeps its zoom for that time.</summary>
        private void Turn()
        {
            Metropolis_Camera camera = Metropolis_Camera._;
            bool turning = SGInput._.GetAction(PlayerInputAction.Modifier);
            if (turning)
            {
                if (savedWheel < 0f) savedWheel = camera.scrollwheelSensity;
                camera.scrollwheelSensity = 0f;
                float wheel = Input.mouseScrollDelta.y;
                if (wheel != 0f)
                {
                    turn += wheel * TurnStep;
                    ToolManager._.UsedHint("proprotate");
                }
            }
            else if (savedWheel >= 0f)
            {
                camera.scrollwheelSensity = savedWheel;
                savedWheel = -1f;
            }
        }

        /// <summary>The price (or the name of the move, or the reason) at the pointer.</summary>
        private void ShowText(bool free)
        {
            if (ToolManager._ == null || ToolManager._.propTool == null) return;
            string text;
            if (!free) text = ModTexts.Get(TextKeys.WonderBlocked);
            else if (mode == Mode.Move) text = ModTexts.Get(TextKeys.WonderName(id));
            else text = ModTexts.Get(TextKeys.WonderPrice, WonderMoney.Text(Price()));
            string hint = ToolManager._.Hint("proprotate", PlayerInputAction.Modifier);
            ToolManager._.propTool.constructionCostToolTip.ShowMessage(text, !free, hint);
        }

        private double Price()
        {
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            return def == null ? 0 : WonderRules.Price(def, WonderGame.Facts(id).TaxIncome);
        }

        /// <summary>Asks for the price first. The order is placed when the player confirms.</summary>
        private void AskBuild(Vector3 point)
        {
            if (questionOpen) return;
            double price = Price();
            questionOpen = true;
            float yaw = turn;
            // The price text would cover the confirm button; it comes back by itself after "No" (Update).
            ToolManager._.propTool.constructionCostToolTip.Hide();
            ToolManager._.RequestDataConfirmation(ModTexts.Get(TextKeys.WonderConfirm, WonderMoney.Text(price)), () =>
            {
                questionOpen = false;
                if (mode != Mode.Build) return;
                BuildHere(point, yaw, price);
            });
        }

        /// <summary>The order of a build: place, then pay, then record (WonderBuild). The price is the one the player saw.</summary>
        private void BuildHere(Vector3 at, float yaw, double price)
        {
            ChallengeRunner runner = ChallengeRunner.Current;
            WonderDefinition def = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            if (runner == null || runner.PathState == null || def == null)
            {
                Cleanup();
                return;
            }

            var data = new PropData { contentID = WonderSlabs.ContentId(id), position = at, rotation = yaw };
            GameObject placed = null;
            string placeError = null;
            BuildOutcome outcome = WonderBuild.Run(runner.PathState, def, runner.LevelNow(), WonderGame.Facts(id), price,
                () => SGModEdit.TryAddProp(data, out placed, out placeError),
                () => WonderGame.Pay(price),
                () =>
                {
                    if (placed != null && !SGModEdit.TryRemoveProp(placed, out PropData _, out string undoError))
                    {
                        ModLog.Warning("City Challenges wonder " + id + ": the object could not be removed (" + undoError + ").");
                    }
                });

            switch (outcome)
            {
                case BuildOutcome.Built:
                    ModLog.Info("City Challenges wonder " + id + ": built for " + price);
                    ModLog.Try("Wonder trees", () => ClearTrees(MonumentModel.Find(id), at, yaw));
                    SFX._.PlayUI("prop");
                    Cleanup();
                    ModLog.Try("Wonder models", WonderModel.Refresh);
                    ModLog.Try("Wonders window", WonderWindow.Refresh);
                    break;
                case BuildOutcome.Refused:
                    ModLog.Info("City Challenges wonder " + id + ": refused: " + placeError);
                    SFX._.PlayUI("wrong");
                    break;
                default:
                    ModLog.Info("City Challenges wonder " + id + ": not built (" + outcome + ")");
                    Cleanup();
                    SGModAPI.Notify(StatusText(runner, def, price));
                    break;
            }
        }

        /// <summary>The status text of the card of this monument. Without one: the name and the price.</summary>
        private string StatusText(ChallengeRunner runner, WonderDefinition def, double price)
        {
            List<WonderCard> cards = runner.WonderCards();
            if (cards != null)
            {
                foreach (WonderCard card in cards)
                {
                    if (card.Id == id && !string.IsNullOrEmpty(card.StatusText)) return card.StatusText;
                }
            }
            return ModTexts.Get(TextKeys.WonderName(id)) + ": " + ModTexts.Get(TextKeys.WonderPrice, WonderMoney.Text(price));
        }

        /// <summary>Moves the monument to the pointer. Free places only; the turn is the one of the ghost.</summary>
        private void MoveHere(Vector3 at)
        {
            if (target == null)
            {
                Cleanup();
                return;
            }
            bool done = SGModEdit.TryMoveProp(target, at, turn, out string error);
            if (done)
            {
                ModLog.Info("City Challenges wonder " + id + ": moved");
                ModLog.Try("Wonder trees", () => ClearTrees(MonumentModel.Find(id), at, turn));
                Cleanup();
                ModLog.Try("Wonder models", WonderModel.Refresh);
                return;
            }
            ModLog.Info("City Challenges wonder " + id + ": refused: " + error);
            SFX._.PlayUI("wrong");
        }

        /// <summary>The margin of the cleared cells beyond the slab, in metres.</summary>
        private const double TreeMargin = 1.0;

        /// <summary>
        /// Clears the trees inside the footprint of the monument, after it stands (a refused build clears nothing). The cells
        /// are the 4 m cells of the world whose centre is inside the turned slab plus 1 m.
        /// </summary>
        private void ClearTrees(MonumentModel row, Vector3 at, float yaw)
        {
            if (row == null) return;
            List<TreeCell> cells = TreeCells.Inside(at.x, at.z, yaw, row.MinX, row.MaxX, row.MinZ, row.MaxZ, TreeMargin, SG.HALFWORLD);
            foreach (TreeCell cell in cells)
            {
                FloraMatrix._.ClearFloraAtWorldPosition(new Vector3((float)cell.X, at.y, (float)cell.Z));
            }
            ModLog.Info("City Challenges wonder " + id + ": trees cleared in " + cells.Count + " cells.");
        }

        private void OnDisable()
        {
            Cleanup();
        }

        /// <summary>Ends the tool: ghost, text, camera wheel, colliders and the question are given back. Safe to call twice.</summary>
        private void Cleanup()
        {
            mode = Mode.None;
            enabled = false;
            if (questionOpen && ToolManager._ != null) ToolManager._.CancelConfirmation();
            questionOpen = false;
            if (ghost != null)
            {
                WonderModel.Drop(id + WonderModel.GhostSuffix);
                Destroy(ghost);
            }
            ghost = null;
            slabMesh = null;
            if (savedWheel >= 0f && Metropolis_Camera._ != null)
            {
                Metropolis_Camera._.scrollwheelSensity = savedWheel;
            }
            savedWheel = -1f;
            foreach (Collider c in hiddenColliders)
            {
                if (c != null) c.enabled = true;
            }
            hiddenColliders = new Collider[0];
            target = null;
            if (ToolManager._ != null && ToolManager._.propTool != null)
            {
                ToolManager._.propTool.constructionCostToolTip.Hide();
            }
        }
    }
}
