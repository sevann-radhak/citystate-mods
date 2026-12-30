using System;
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

        /// <summary>The model row of the monument being placed: its ground limit decides whether the site is read.</summary>
        private MonumentModel monument;

        /// <summary>Decides when the site is read again while the ghost moves.</summary>
        private SiteClock clock = new SiteClock();

        /// <summary>The last read of the site. Null until the first read of a start.</summary>
        private SiteRead? lastRead;

        /// <summary>Set when the game's water test throws. All points count as dry until the next start of the tool.</summary>
        private bool underWaterBroken;

        /// <summary>The ground and water read of the site: outside the map (then nothing else is read), and the lowest and highest ground.</summary>
        private struct SiteRead
        {
            public bool Outside;
            public bool Water;
            public double Lowest;
            public double Highest;
        }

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
            ChronicleWindow.CloseIfOpen();

            mode = next;
            id = wonderId;
            monument = row;
            clock = new SiteClock();
            lastRead = null;
            underWaterBroken = false;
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

            bool blocked = PropTool.PropOverlapsBlocker(ghost.transform, PropTool.PlacementBounds(slabMesh));
            SiteResult site = Answer(point, blocked, false);
            ShowText(site);

            if (Raycaster.overUI) return;
            if (SGInput._.GetSecondaryClick())
            {
                SFX._.PlayUI("cancel");
                Cleanup();
                return;
            }
            if (!SGInput._.GetActionDown(PlayerInputAction.PrimaryAction)) return;
            // The place is read again on the click, so that a refusal is not a stale answer.
            site = Answer(point, blocked, true);
            if (site.Answer != SiteAnswer.Free)
            {
                ShowText(site);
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

        /// <summary>
        /// The answer of the place under the ghost. Without a large site: Blocked or Free, as before, and no ground is read.
        /// With a site: the ground and water are read when a read is due (or now, on a click), then judged with this frame's blocked test.
        /// </summary>
        private SiteResult Answer(Vector3 point, bool blocked, bool now)
        {
            if (monument == null || monument.GroundLimit <= 0f)
            {
                return new SiteResult(blocked ? SiteAnswer.Blocked : SiteAnswer.Free, 0);
            }

            bool due = clock.Due(point.x, point.z, turn, Time.unscaledTimeAsDouble);
            if (now || due || lastRead == null)
            {
                lastRead = ReadSite(point.x, point.z, turn);
            }
            SiteRead read = lastRead.Value;
            return SiteRules.Judge(read.Outside, read.Water, blocked, read.Lowest, read.Highest, monument.GroundLimit);
        }

        /// <summary>
        /// Reads the edge of the map first. Outside: no ground is read. Else the ground and the water at each point of the site.
        /// </summary>
        private SiteRead ReadSite(float x, float z, float yaw)
        {
            var read = new SiteRead();
            SitePoint[] points = SiteRules.Points(monument, x, z, yaw);
            if (SiteRules.IsOutside(points, SG.HALFWORLD))
            {
                read.Outside = true;
                return read;
            }

            read.Lowest = double.MaxValue;
            read.Highest = double.MinValue;
            foreach (SitePoint p in points)
            {
                var world = new Vector3((float)p.X, 0f, (float)p.Z);
                double ground = SGModEdit.GroundHeight(world);
                if (ground < read.Lowest) read.Lowest = ground;
                if (ground > read.Highest) read.Highest = ground;
                if (IsUnderWater(world)) read.Water = true;
            }
            return read;
        }

        /// <summary>Whether the point is under water. If the game's test throws, the points count as dry until the next start.</summary>
        private bool IsUnderWater(Vector3 world)
        {
            if (underWaterBroken || TerrainMaskMap._ == null) return false;
            try
            {
                return TerrainMaskMap._.UnderWater(world);
            }
            catch (Exception e)
            {
                underWaterBroken = true;
                ModLog.Info("City Challenges wonder " + id + ": the water test failed (" + e.GetType().Name + "); all points count as dry until the next start.");
                return false;
            }
        }

        /// <summary>The text of a place that is not free. A too steep place gives its height difference and the limit, in whole metres.</summary>
        private string SiteText(SiteResult site)
        {
            switch (site.Answer)
            {
                case SiteAnswer.Outside: return ModTexts.Get(TextKeys.WonderOutside);
                case SiteAnswer.Water: return ModTexts.Get(TextKeys.WonderWater);
                case SiteAnswer.TooSteep: return ModTexts.Get(TextKeys.WonderTooSteep, site.Metres, (int)Math.Round(monument.GroundLimit));
                default: return ModTexts.Get(TextKeys.WonderBlocked);
            }
        }

        /// <summary>The price (or the name of the move, or the reason) at the pointer.</summary>
        private void ShowText(SiteResult site)
        {
            if (ToolManager._ == null || ToolManager._.propTool == null) return;
            bool free = site.Answer == SiteAnswer.Free;
            string text;
            if (!free) text = SiteText(site);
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
            monument = null;
            lastRead = null;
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
