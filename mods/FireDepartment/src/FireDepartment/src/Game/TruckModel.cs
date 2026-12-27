using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FireDepartment.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FireDepartment.Game
{
    /// <summary>
    /// The model of one vehicle type, read from <c>Vehicles/&lt;id&gt;</c> one time for the whole launch. Its meshes, textures and
    /// materials are kept for the whole launch too: every truck of a type uses the same ones. A folder that is missing or wrong gives
    /// one log line, and this type has no vehicle.
    /// </summary>
    internal sealed class TruckModel
    {
        // The game's garbage truck: its material is the vehicle material that the model copies.
        private const int VehicleMaterialType = 21;

        // The lights texture has a red row and a white row. The texture offset in V chooses the row.
        private const float FirstRow = 0f;
        private const float SecondRow = 0.5f;

        // Every model of the launch, by vehicle type id. A null value: the folder is wrong, the error is in the log.
        private static readonly Dictionary<string, TruckModel> Models = new Dictionary<string, TruckModel>();

        private Mesh body, wheel, leftLight, rightLight, lamps;
        private Material bodyMaterial, firstMaterial, secondMaterial, lampMaterial;
        private Vector3[] wheelAt;
        private LadderParts ladder; // null: a truck without a moving ladder, drawn with its whole body

        private TruckModel(float wheelRadius, float wheelbase, float centre)
        {
            WheelRadius = wheelRadius;
            Wheelbase = wheelbase;
            Centre = centre;
        }

        /// <summary>Radius of the wheels in metres.</summary>
        internal float WheelRadius { get; }

        /// <summary>Distance between the axles in metres.</summary>
        internal float Wheelbase { get; }

        /// <summary>Middle of the model from the rear axle, in metres: the pivot is at the rear axle.</summary>
        internal float Centre { get; }

        /// <summary>
        /// Colour of the first light on the street. From the optional entry lightColors of vehicle.json; red when it is missing.
        /// A vehicle with other lights brings its own lights.png and lightColors.
        /// </summary>
        internal Color FirstColor { get; private set; }

        /// <summary>Colour of the second light on the street, white when the entry is missing. See <see cref="FirstColor"/>.</summary>
        internal Color SecondColor { get; private set; }

        /// <summary>The colour that a lit beam shows on the street.</summary>
        internal Color ColourOf(Beam beam) => beam == Beam.Second ? SecondColor : FirstColor;

        /// <summary>The model of this type. Null: the model is missing or wrong (one line in the log).</summary>
        internal static TruckModel Get(VehicleType type)
        {
            if (Models.TryGetValue(type.Id, out TruckModel known)) return known;

            TruckModel model = null;
            ModLog.Try("Vehicle " + type.Id, () => model = Load(Path.Combine(Settings.Folder, "Vehicles", type.Id)));
            Models[type.Id] = model;
            return model;
        }

        /// <summary>Reads all models after a city is loaded, one in a frame. So the first fire has no pause for its trucks.</summary>
        internal static IEnumerator LoadAll()
        {
            foreach (VehicleType type in Vehicles.All)
            {
                yield return null;
                Get(type);
            }
        }

        /// <summary>The material of a lit beam: the red row or the white row, shared by all trucks of this model.</summary>
        internal Material MaterialOf(Beam beam) => beam == Beam.Second ? secondMaterial : firstMaterial;

        /// <summary>A new truck of this model, switched off. Its objects have no colliders and are not part of any save.</summary>
        internal TruckObject Make(string name)
        {
            var root = new GameObject(name);
            root.SetActive(false);
            var transform = root.transform;

            LadderRig rig = null;
            if (ladder != null) ModLog.Try("Ladder", () => rig = LadderRig.Make(transform, ladder, bodyMaterial));
            Part(transform, "body", rig == null ? body : ladder.Body, bodyMaterial, Vector3.zero, true);
            var wheels = new Transform[wheelAt.Length];
            for (int i = 0; i < wheelAt.Length; i++)
            {
                wheels[i] = Part(transform, "wheel " + i, wheel, bodyMaterial, wheelAt[i], true).transform;
            }
            MeshRenderer left = Part(transform, "light left", leftLight, firstMaterial, Vector3.zero, false).GetComponent<MeshRenderer>();
            MeshRenderer right = Part(transform, "light right", rightLight, firstMaterial, Vector3.zero, false).GetComponent<MeshRenderer>();
            left.enabled = false; // the lights start off
            right.enabled = false;
            Part(transform, "lamps", lamps, lampMaterial, Vector3.zero, false);

            return new TruckObject(this, root, wheels, left, right, rig);
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, Material material, Vector3 at, bool casts)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = at;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = casts ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return part;
        }

        private static TruckModel Load(string folder)
        {
            var json = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(folder, "vehicle.json")));
            LightColors.Read(json.TryGetValue("lightColors", out object colours) ? colours : null, out double[] first, out double[] second);
            var model = new TruckModel(Number(json, "wheelRadius"), Number(json, "wheelbase"), (Number(json, "minZ") + Number(json, "maxZ")) / 2f)
            {
                FirstColor = ToColour(first),
                SecondColor = ToColour(second),
                wheelAt = Points(json, "wheels"),
                body = ModelFiles.ReadMesh(folder, "body.txt"),
                wheel = ModelFiles.ReadMesh(folder, "wheel.txt"),
                leftLight = ModelFiles.ReadMesh(folder, "flash_left.txt"),
                rightLight = ModelFiles.ReadMesh(folder, "flash_right.txt"),
                lamps = ModelFiles.ReadMesh(folder, "lamps.txt"),
            };
            model.MakeMaterials(folder);
            // A wrong or missing part: the truck is drawn with its whole body, as without this entry.
            if (json.TryGetValue("ladder", out object parts))
            {
                ModLog.Try("Ladder of " + folder, () => model.ladder = LadderParts.Load(folder, (Dictionary<string, object>)parts));
            }
            return model;
        }

        private void MakeMaterials(string folder)
        {
            UnityEngine.Material source = TrafficManager._.agentTypes[VehicleMaterialType].carPrefab.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            bodyMaterial = new Material(source) { name = "Fire truck body" };
            bodyMaterial.SetTexture("_Albedo", ModelFiles.Picture(Path.Combine(folder, "albedo.png"), false));
            bodyMaterial.SetTexture("_M_AO_C_S", ModelFiles.Picture(Path.Combine(folder, "mask.png"), true));
            bodyMaterial.SetTexture("_Normal", null); // as the game's own material
            bodyMaterial.SetTexture("_ColorMask", Texture2D.blackTexture);
            bodyMaterial.SetTexture("_Emissive", Texture2D.blackTexture);

            // The lights are not lit by any light: an unlit material that glows. The red row and the white row have one material each
            // for all trucks of the type; the lamps have a third one, always on.
            Texture2D lights = ModelFiles.Picture(Path.Combine(folder, "lights.png"), false);
            Shader unlit = FindShader("HDRP/Unlit") ?? throw new InvalidOperationException("The shader HDRP/Unlit is not in the game.");
            firstMaterial = Light("Fire truck light first", unlit, lights);
            secondMaterial = Light("Fire truck light second", unlit, lights);
            lampMaterial = Light("Fire truck lamps", unlit, lights);
            SetRow(firstMaterial, FirstRow);
            SetRow(secondMaterial, SecondRow);
            SetRow(lampMaterial, FirstRow);
        }

        private static Material Light(string name, Shader shader, Texture texture)
        {
            var material = new Material(shader) { name = name };
            material.SetTexture("_UnlitColorMap", texture);
            material.SetTexture("_EmissiveColorMap", texture);
            material.SetColor("_UnlitColor", Color.white);
            material.SetColor("_EmissiveColor", Color.white * 2f);
            material.SetFloat("_EmissiveExposureWeight", 0f);
            HDMaterial.ValidateMaterial(material);
            return material;
        }

        private static void SetRow(Material material, float row)
        {
            material.SetTextureOffset("_UnlitColorMap", new Vector2(0f, row));
            material.SetTextureOffset("_EmissiveColorMap", new Vector2(0f, row));
        }

        internal static Shader FindShader(string name) =>
            Shader.Find(name) ?? Resources.FindObjectsOfTypeAll<Shader>().FirstOrDefault(s => s.name == name);

        private static Vector3 Point(Dictionary<string, object> json, string name)
        {
            var xyz = (List<object>)json[name];
            return new Vector3((float)(double)xyz[0], (float)(double)xyz[1], (float)(double)xyz[2]);
        }

        // The meshes and the joints of a ladder, from the entry "ladder" of vehicle.json. All meshes are in the space of the truck,
        // with the ladder stowed.
        internal sealed class LadderParts
        {
            internal Mesh Body, Turntable, Base, Tip;
            internal Mesh[] Fly;
            internal Vector3 TurnAxis, RaisePivot, TipHinge;
            internal float Stowed;

            internal static LadderParts Load(string folder, Dictionary<string, object> json)
            {
                var parts = new LadderParts
                {
                    TurnAxis = Point(json, "turnAxis"),
                    RaisePivot = Point(json, "raisePivot"),
                    TipHinge = Point(json, "tipHinge"),
                    Stowed = Number(json, "stowedLength"),
                    Body = ModelFiles.ReadMesh(folder, "ladder_body.txt"),
                    Turntable = ModelFiles.ReadMesh(folder, "turntable.txt"),
                    Base = ModelFiles.ReadMesh(folder, "ladder_base.txt"),
                    Tip = ModelFiles.ReadMesh(folder, "ladder_tip.txt"),
                    Fly = new Mesh[(int)Number(json, "flySections")],
                };
                for (int k = 0; k < parts.Fly.Length; k++) parts.Fly[k] = ModelFiles.ReadMesh(folder, "ladder_fly" + (k + 1) + ".txt");
                return parts;
            }
        }

        /// <summary>
        /// The moving ladder of one truck: the turntable turns, the ladder on it rises, the fly sections slide out, and the basket
        /// at the tip stays level.
        /// </summary>
        internal sealed class LadderRig
        {
            private readonly LadderParts parts;
            private readonly Transform turntable, ladder, tip;
            private readonly Transform[] fly;
            private readonly Vector3[] flyAt; // place of each fly section when stowed
            private readonly MeshRenderer[] flyRenderers;
            private float turn, raise, length; // as drawn now

            private LadderRig(LadderParts parts, Transform turntable, Transform ladder, Transform tip)
            {
                this.parts = parts;
                this.turntable = turntable;
                this.ladder = ladder;
                this.tip = tip;
                fly = new Transform[parts.Fly.Length];
                flyAt = new Vector3[parts.Fly.Length];
                flyRenderers = new MeshRenderer[parts.Fly.Length];
                length = parts.Stowed;
            }

            /// <summary>Metres that the foot of the ladder is behind the axis of the turntable.</summary>
            internal float PivotBack => parts.TurnAxis.z - parts.RaisePivot.z;

            /// <summary>Height of the foot of the ladder above the ground.</summary>
            internal float PivotHeight => parts.RaisePivot.y;

            internal Vector3 TurnAxis => parts.TurnAxis;

            internal float Stowed => parts.Stowed;

            /// <summary>Where the water leaves a raised ladder: the hinge of the basket, as it is drawn.</summary>
            internal Vector3 TipPosition => tip.position;

            internal static LadderRig Make(Transform truck, LadderParts parts, Material material)
            {
                var turntable = new GameObject("turntable").transform;
                try
                {
                    turntable.SetParent(truck, false);
                    turntable.localPosition = parts.TurnAxis;
                    Part(turntable, "turntable mesh", parts.Turntable, material, -parts.TurnAxis, true);

                    var ladder = new GameObject("ladder").transform;
                    ladder.SetParent(turntable, false);
                    ladder.localPosition = parts.RaisePivot - parts.TurnAxis;
                    Part(ladder, "ladder base", parts.Base, material, -parts.RaisePivot, true);

                    var tip = new GameObject("tip").transform;
                    tip.SetParent(ladder, false);
                    tip.localPosition = parts.TipHinge - parts.RaisePivot;
                    Part(tip, "tip mesh", parts.Tip, material, -parts.TipHinge, true);

                    var rig = new LadderRig(parts, turntable, ladder, tip);
                    for (int k = 0; k < parts.Fly.Length; k++)
                    {
                        GameObject section = Part(ladder, "ladder fly " + (k + 1), parts.Fly[k], material, -parts.RaisePivot, true);
                        rig.fly[k] = section.transform;
                        rig.flyAt[k] = -parts.RaisePivot;
                        rig.flyRenderers[k] = section.GetComponent<MeshRenderer>();
                        rig.flyRenderers[k].enabled = false; // stowed, they are inside the base: not drawn
                    }
                    return rig;
                }
                catch
                {
                    UnityEngine.Object.Destroy(turntable.gameObject);
                    throw;
                }
            }

            /// <summary>Draws the ladder at this pose. Only a change moves the objects.</summary>
            internal void Set(float newTurn, float newRaise, float newLength)
            {
                if (newTurn == turn && newRaise == raise && newLength == length) return;
                turn = newTurn;
                raise = newRaise;
                length = newLength;

                turntable.localRotation = Quaternion.Euler(0f, turn, 0f);
                ladder.localRotation = Quaternion.Euler(-raise, 0f, 0f);
                float extension = Mathf.Max(0f, length - parts.Stowed);
                bool drawn = extension > 0.01f;
                for (int k = 0; k < fly.Length; k++)
                {
                    fly[k].localPosition = flyAt[k] + new Vector3(0f, 0f, extension * (k + 1) / fly.Length);
                    flyRenderers[k].enabled = drawn;
                }
                tip.localPosition = parts.TipHinge - parts.RaisePivot + new Vector3(0f, 0f, extension);
                tip.localRotation = Quaternion.Euler(raise, 0f, 0f);
            }

            /// <summary>Back to the pose of a truck that drives.</summary>
            internal void Stow() => Set(0f, 0f, parts.Stowed);
        }

        private static float Number(Dictionary<string, object> json, string name) => (float)(double)json[name];

        private static Color ToColour(double[] rgb) => new Color((float)rgb[0], (float)rgb[1], (float)rgb[2]);

        private static Vector3[] Points(Dictionary<string, object> json, string name) =>
            ((List<object>)json[name]).Select(entry =>
            {
                var xyz = (List<object>)entry;
                return new Vector3((float)(double)xyz[0], (float)(double)xyz[1], (float)(double)xyz[2]);
            }).ToArray();
    }

    /// <summary>Where the water of a truck with a ladder comes from: the roof of the truck, the tip, or nowhere while the ladder moves.</summary>
    internal enum LadderWater { Roof, Tip, None }

    /// <summary>One truck in the game: its objects, its place on a route and its siren.</summary>
    internal sealed class TruckObject
    {
        // A jump of more than this many metres is a new place, not a drive: the wheels do not turn.
        private const double MaxRollMetres = 5.0;

        // Trucks made in one run, for their light phases.
        private static long lightCounter;

        private readonly TruckModel model;
        private readonly Transform[] wheels;
        private readonly MeshRenderer leftRenderer, rightRenderer;
        private Beam leftBeam, rightBeam; // the beams on the renderers now: both off at the start
        private RoadPath route;
        private double distance;
        private float roll;

        // The moving ladder: null for a truck without one.
        private TruckModel.LadderRig rig;
        private LadderPose pose;
        private bool wallKnown; // the data of the wall below are set for the fire where the truck stands
        private float wallMetres, wallHeight; // flat from the axis of the turntable to the wall; the building from the ground
        private Vector2 wallWay; // from the axis to the wall, in the space of the truck: right and forward

        internal TruckObject(TruckModel model, GameObject root, Transform[] wheels, MeshRenderer left, MeshRenderer right,
            TruckModel.LadderRig rig)
        {
            this.rig = rig;
            this.model = model;
            this.wheels = wheels;
            leftRenderer = left;
            rightRenderer = right;
            Root = root;
            LightPhase = (lightCounter++ * 0.618 * 3.0) % 3.0; // trucks do not flash together
        }

        /// <summary>The root object. Its children have no colliders, and it is destroyed with the city.</summary>
        internal GameObject Root { get; }

        /// <summary>Seconds that shift the flash cycle of this truck, between 0 and 3.</summary>
        internal double LightPhase { get; }

        /// <summary>Where the light on the street comes from, in the root's space: so high above the cab that the roof is not all white.</summary>
        internal Vector3 LightAt => new Vector3(0f, 5f, model.Wheelbase);

        /// <summary>Where the water leaves the truck: on the roof, behind the cab.</summary>
        internal Vector3 Nozzle => Root.transform.TransformPoint(0f, 3.3f, model.Wheelbase * 0.4f);

        /// <summary>True when the truck has a ladder that moves.</summary>
        internal bool HasLadder => rig != null;

        /// <summary>True when the ladder does not know its wall yet.</summary>
        internal bool NeedsWall => rig != null && !wallKnown;

        /// <summary>Where the water leaves the raised ladder.</summary>
        internal Vector3 LadderTip => rig != null ? rig.TipPosition : Nozzle;

        /// <summary>The place on the burning building that the ladder works at, and the height of the building from the ground.</summary>
        internal void SetWall(Vector3 wall, float height)
        {
            if (rig == null) return;
            Vector3 local = Root.transform.InverseTransformPoint(wall);
            wallWay = new Vector2(local.x - rig.TurnAxis.x, local.z - rig.TurnAxis.z);
            wallMetres = wallWay.magnitude;
            wallHeight = height;
            wallKnown = true;
        }

        /// <summary>
        /// One frame of the ladder of a truck at its fire: it rises while the fire burns and lowers when it is out. Far away it is
        /// drawn stowed. Returns where the water comes from.
        /// </summary>
        internal LadderWater WorkLadder(float seconds, bool fireOut, bool far)
        {
            if (rig == null || !wallKnown) return LadderWater.Roof;

            pose.Step(seconds, true, fireOut);
            // The foot of the ladder is behind the axis, so it is that much further from the wall when it points there.
            LadderOutput at = pose.Solve(wallMetres + rig.PivotBack, wallWay.x, wallWay.y, wallHeight - rig.PivotHeight, rig.Stowed);
            // Far away with the water already coming from the ladder: it goes on from the roof without a pause.
            WaterGoesOn = far && at.Fits && at.Spraying;
            if (far || !at.Fits)
            {
                rig.Stow();
                return LadderWater.Roof;
            }
            rig.Set((float)at.Turn, (float)at.Raise, (float)at.Length);
            return at.Spraying ? LadderWater.Tip : LadderWater.None;
        }

        /// <summary>True when the ladder sprays but is drawn stowed because it is far away.</summary>
        internal bool WaterGoesOn { get; private set; }

        /// <summary>True when the truck can drive off without the ladder jumping: no ladder, or a ladder that is down.</summary>
        internal bool LadderDown => rig == null || !wallKnown || pose.Phase == LadderPhase.Stowed;

        /// <summary>The truck drives: the ladder is stowed, and its wall is forgotten.</summary>
        internal void StowLadder()
        {
            if (rig == null || !wallKnown) return;
            wallKnown = false;
            WaterGoesOn = false;
            pose = default;
            rig.Stow();
        }

        /// <summary>The ladder of this truck is not moved any more.</summary>
        internal void DropLadder()
        {
            TruckModel.LadderRig dropped = rig;
            rig = null;
            dropped?.Stow();
        }

        /// <summary>Siren of this truck; null when it has none or it is not made yet.</summary>
        internal AudioSource Siren { get; set; }

        /// <summary>Shown on screen or not.</summary>
        internal bool Visible
        {
            get => Root.activeSelf;
            set
            {
                if (Root.activeSelf != value) Root.SetActive(value);
            }
        }

        /// <summary>Shows the beams of the two lights. Only a change touches the renderers.</summary>
        internal void Light(Beam left, Beam right)
        {
            if (left != leftBeam)
            {
                leftBeam = left;
                Show(leftRenderer, left);
            }
            if (right != rightBeam)
            {
                rightBeam = right;
                Show(rightRenderer, right);
            }
        }

        /// <summary>The colour of a lit beam of this truck's model.</summary>
        internal Color ColourOf(Beam beam) => model.ColourOf(beam);

        private void Show(MeshRenderer renderer, Beam beam)
        {
            renderer.enabled = beam != Beam.Off;
            if (beam != Beam.Off) renderer.sharedMaterial = model.MaterialOf(beam);
        }

        /// <summary>
        /// Puts the truck on a route: the middle of the model is at <paramref name="middle"/> metres on the route. The rear axle is the pivot
        /// of the model, the front axle is one wheelbase further along the route.
        /// </summary>
        internal void Place(RoadPath path, double middle)
        {
            double rear = middle - model.Centre;
            RoadPoint from = path.At(rear);
            RoadPoint to = path.At(rear + model.Wheelbase);
            Vector3 start = ToVector(from);
            Vector3 way = ToVector(to) - start;

            Transform transform = Root.transform;
            if (way.sqrMagnitude > 0.0001f) transform.SetPositionAndRotation(start, Quaternion.LookRotation(way, Vector3.up));
            else transform.position = start;

            if (path == route) Roll(middle - distance);
            route = path;
            distance = middle;
        }

        /// <summary>Destroys the truck and its siren.</summary>
        internal void Destroy()
        {
            if (Root != null) UnityEngine.Object.Destroy(Root);
            Siren = null;
        }

        private void Roll(double metres)
        {
            if (wheels.Length == 0 || Math.Abs(metres) > MaxRollMetres) return;
            roll = Mathf.Repeat(roll + (float)(metres / model.WheelRadius * Mathf.Rad2Deg), 360f);
            Quaternion turn = Quaternion.Euler(roll, 0f, 0f);
            foreach (Transform wheel in wheels) wheel.localRotation = turn;
        }

        private static Vector3 ToVector(RoadPoint p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);
    }
}
