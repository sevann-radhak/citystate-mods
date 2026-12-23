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

            Part(transform, "body", body, bodyMaterial, Vector3.zero, true);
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

            return new TruckObject(this, root, wheels, left, right);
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
                body = ReadMesh(folder, "body.txt"),
                wheel = ReadMesh(folder, "wheel.txt"),
                leftLight = ReadMesh(folder, "flash_left.txt"),
                rightLight = ReadMesh(folder, "flash_right.txt"),
                lamps = ReadMesh(folder, "lamps.txt"),
            };
            model.MakeMaterials(folder);
            return model;
        }

        private void MakeMaterials(string folder)
        {
            UnityEngine.Material source = TrafficManager._.agentTypes[VehicleMaterialType].carPrefab.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            bodyMaterial = new Material(source) { name = "Fire truck body" };
            bodyMaterial.SetTexture("_Albedo", Picture(Path.Combine(folder, "albedo.png"), false));
            bodyMaterial.SetTexture("_M_AO_C_S", Picture(Path.Combine(folder, "mask.png"), true));
            bodyMaterial.SetTexture("_Normal", null); // as the game's own material
            bodyMaterial.SetTexture("_ColorMask", Texture2D.blackTexture);
            bodyMaterial.SetTexture("_Emissive", Texture2D.blackTexture);

            // The lights are not lit by any light: an unlit material that glows. The red row and the white row have one material each
            // for all trucks of the type; the lamps have a third one, always on.
            Texture2D lights = Picture(Path.Combine(folder, "lights.png"), false);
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

        private static Texture2D Picture(string file, bool linear)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(file))) throw new InvalidDataException("Not a picture: " + file);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            texture.Compress(true);     // a quarter of the graphics memory
            texture.Apply(false, true); // no second copy in the main memory
            return texture;
        }

        // The files have the form of OBJ and the name .txt: the game leaves out .obj files when it publishes a mod.
        // Mesh of an OBJ file: one vertex for each corner, the normals and texture coordinates of the file.
        private static Mesh ReadMesh(string folder, string file)
        {
            ObjMesh obj = ObjReader.Read(File.ReadAllText(Path.Combine(folder, file)));
            var vertices = new Vector3[obj.Positions.Length / 3];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = new Vector3(obj.Positions[3 * i], obj.Positions[3 * i + 1], obj.Positions[3 * i + 2]);
                normals[i] = new Vector3(obj.Normals[3 * i], obj.Normals[3 * i + 1], obj.Normals[3 * i + 2]);
                uv[i] = new Vector2(obj.TexCoords[2 * i], obj.TexCoords[2 * i + 1]);
            }

            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(file), indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = obj.Triangles;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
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

        internal TruckObject(TruckModel model, GameObject root, Transform[] wheels, MeshRenderer left, MeshRenderer right)
        {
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
