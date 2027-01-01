using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using CityChallenges.Core;
using CityChallenges.Logic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityChallenges.Game
{
    /// <summary>
    /// The arrays of a mesh in the game's types. Made off the main thread: the main thread only sets them and uploads.
    /// The bounds are computed here too.
    /// </summary>
    internal sealed class MeshArrays
    {
        public Vector3[] Positions;
        public Vector3[] Normals;
        public Vector4[] Tangents;
        public Vector2[] Uvs;
        public int[] Triangles;
        public Bounds Bounds;

        public static MeshArrays From(MeshData data)
        {
            int n = data.VertexCount;
            var result = new MeshArrays
            {
                Positions = new Vector3[n],
                Normals = new Vector3[n],
                Tangents = new Vector4[n],
                Uvs = new Vector2[n],
                Triangles = data.Triangles
            };
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(data.Positions[i * 3], data.Positions[i * 3 + 1], data.Positions[i * 3 + 2]);
                result.Positions[i] = p;
                result.Normals[i] = new Vector3(data.Normals[i * 3], data.Normals[i * 3 + 1], data.Normals[i * 3 + 2]);
                result.Tangents[i] = new Vector4(data.Tangents[i * 4], data.Tangents[i * 4 + 1], data.Tangents[i * 4 + 2], data.Tangents[i * 4 + 3]);
                result.Uvs[i] = new Vector2(data.Uvs[i * 2], data.Uvs[i * 2 + 1]);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            if (n == 0)
            {
                min = Vector3.zero;
                max = Vector3.zero;
            }
            result.Bounds = new Bounds();
            result.Bounds.SetMinMax(min, max);
            return result;
        }
    }

    /// <summary>
    /// The pictures and the stone material of one monument. One set for each monument, shared by its city model and its ghost,
    /// kept until the scene unloads. Models use them but do not own them.
    /// </summary>
    internal sealed class MonumentPictures
    {
        public Texture2D Albedo, Mask, Foot;
        public Material Stone, FootMaterial;
        /// <summary>True once the foot was tried, good or bad: a bad foot is not read again and again.</summary>
        public bool FootTried;
        public readonly List<UnityEngine.Object> Owned = new List<UnityEngine.Object>();
    }

    /// <summary>One model of a monument on a holder (the slab of the city, or the ghost), with the stage it shows.</summary>
    internal sealed class ShownModel
    {
        public string Key;
        public string Id;
        public int Stage;
        public GameObject Holder;
        public GameObject Root;
        public Renderer Base, Near, Far;

        /// <summary>The near mesh of the last stage, in parts. Empty until all parts are made and enabled in one step.</summary>
        public readonly List<Renderer> Close = new List<Renderer>();

        /// <summary>The life set: the large things, shown with the normal mesh, and all things, shown with the close one.</summary>
        public readonly List<Renderer> LifeMid = new List<Renderer>();
        public readonly List<Renderer> LifeClose = new List<Renderer>();

        /// <summary>False for a closed landmark and for the ghost of the tool: the lamp glow of the life set stays dark.</summary>
        public bool LampsOn;

        /// <summary>The inside view's mesh, in parts. Empty unless the inside view is open; then it is the first level.</summary>
        public readonly List<Renderer> Inside = new List<Renderer>();

        /// <summary>Every mesh and picture this model made on its own (not the shared pictures). Destroyed with it.</summary>
        public readonly List<UnityEngine.Object> Owned = new List<UnityEngine.Object>();
    }

    /// <summary>
    /// Our model of a monument: the base, the mesh levels and the stage. The base shows at once; the pictures and the meshes
    /// are read in a task and made in steps, one for each frame. The city model follows the record of the wonder; the ghost of
    /// the tool shows the last stage.
    /// </summary>
    internal static class WonderModel
    {
        /// <summary>The key of the ghost of a monument: the tool's preview, one for each monument.</summary>
        internal const string GhostSuffix = "/ghost";

        private static readonly Dictionary<string, ShownModel> shown = new Dictionary<string, ShownModel>();
        private static readonly Dictionary<string, MonumentPictures> pictures = new Dictionary<string, MonumentPictures>();

        /// <summary>True when the model under this key is current: not replaced and not dropped.</summary>
        internal static bool IsCurrent(ShownModel model)
        {
            ShownModel now;
            return model != null && model.Root != null && shown.TryGetValue(model.Key, out now) && now == model;
        }

        /// <summary>The shown model of a monument at its last stage, with its holder. Null when there is none.</summary>
        internal static ShownModel CompleteModelOf(string id)
        {
            ShownModel model;
            if (!shown.TryGetValue(id, out model) || model.Holder == null || model.Root == null) return null;
            foreach (MonumentModel row in MonumentModel.All)
            {
                if (row.Id == id) return model.Stage == row.Stages ? model : null;
            }
            return null;
        }

        /// <summary>Stone material is possible: the game's vehicle material with the slots of the stone.</summary>
        internal static bool StoneAvailable()
        {
            return VehicleMaterial() != null;
        }

        /// <summary>
        /// The files of the monument: the mesh files of each stage and the pictures. The foot picture is optional: without it
        /// the base has its colour.
        /// </summary>
        internal static bool FilesPresent(string folder, MonumentModel row)
        {
            if (!File.Exists(Path.Combine(folder, BakedFiles.Albedo)) || !File.Exists(Path.Combine(folder, BakedFiles.Mask))) return false;
            for (int stage = 1; stage <= row.Stages; stage++)
            {
                foreach (string file in row.StageFiles(stage))
                {
                    if (!File.Exists(Path.Combine(folder, file))) return false;
                }
            }
            return true;
        }

        /// <summary>True when the shared pictures and the stone material of a monument are all made and the foot was tried.</summary>
        internal static bool HasPictures(string id)
        {
            MonumentPictures entry;
            return pictures.TryGetValue(id, out entry) && entry.Albedo != null && entry.Mask != null && entry.Stone != null && entry.FootTried;
        }

        /// <summary>The shared pictures of a monument. Made in its first step; the same set is used after that.</summary>
        internal static MonumentPictures PicturesOf(string id)
        {
            MonumentPictures entry;
            if (!pictures.TryGetValue(id, out entry))
            {
                entry = new MonumentPictures();
                pictures[id] = entry;
            }
            return entry;
        }

        /// <summary>
        /// Makes a mesh of the game from its arrays. Called on the main thread. A readable mesh keeps its vertices (the game
        /// reads the slab); the others are uploaded without them, to save memory.
        /// </summary>
        internal static Mesh ToMesh(MeshArrays data, string name, bool readable)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(data.Positions);
            mesh.SetNormals(data.Normals);
            mesh.SetTangents(data.Tangents);
            mesh.SetUVs(0, data.Uvs);
            mesh.SetTriangles(data.Triangles, 0, false);
            mesh.bounds = data.Bounds;
            mesh.UploadMeshData(!readable);
            return mesh;
        }

        /// <summary>
        /// A material like the game's vehicle material (the agent type at index 21 first, then the first with the slots).
        /// Null when the game has none of them.
        /// </summary>
        private static Material VehicleMaterial()
        {
            Material found = null;
            ModLog.Try("Wonder material", () =>
            {
                var types = TrafficManager._.agentTypes;
                if (types == null) return;
                if (types.Length > 21) found = Usable(types[21].carPrefab);
                for (int i = 0; found == null && i < types.Length; i++) found = Usable(types[i].carPrefab);
            });
            return found;
        }

        private static Material Usable(GameObject prefab)
        {
            if (prefab == null) return null;
            MeshRenderer renderer = prefab.GetComponentInChildren<MeshRenderer>(true);
            Material material = renderer == null ? null : renderer.sharedMaterial;
            if (material == null) return null;
            bool slots = material.HasProperty("_Albedo") && material.HasProperty("_M_AO_C_S") && material.HasProperty("_ColorMask");
            return slots ? material : null;
        }

        /// <summary>A copy of the vehicle material with these pictures. The caller keeps it. Null when there is no material.</summary>
        internal static Material NewMaterial(string name, Texture albedo, Texture mask)
        {
            Material source = VehicleMaterial();
            if (source == null) return null;
            var material = new Material(source) { name = name };
            material.SetTexture("_Albedo", albedo);
            material.SetTexture("_M_AO_C_S", mask);
            material.SetTexture("_Normal", null);
            material.SetTexture("_ColorMask", Texture2D.blackTexture);
            material.SetTexture("_Emissive", Texture2D.blackTexture);
            return material;
        }

        /// <summary>The mask of plain rough stone: no metal, no dark corners. For the base and the foot.</summary>
        internal static readonly Color PlainStone = new Color(0f, 1f, 0f, 25f / 255f);

        /// <summary>A picture of one colour. The caller's list owns it.</summary>
        internal static Texture2D Flat(List<UnityEngine.Object> owner, Color colour, bool linear)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false, linear);
            texture.SetPixel(0, 0, colour);
            texture.Apply(false, true);
            owner.Add(texture);
            return texture;
        }

        /// <summary>Compares the monuments in the city with their records and shows the right stage. Then the fires are set. Called after each month and each build.</summary>
        internal static void Refresh()
        {
            RewardsState state = ChallengeRunner.Current == null ? null : ChallengeRunner.Current.PathState;
            WonderCatalog catalog = CityChallengesMod.Wonders;
            if (state != null && catalog != null)
            {
                int month = PathGame.TotalMonths();
                foreach (MonumentModel row in MonumentModel.All)
                {
                    string id = row.Id;
                    ModLog.Try("Wonder model " + id, () => RefreshOne(state, catalog, row, month));
                }
            }
            ModLog.Try("Wonder fires", SetFires);
        }

        private static void RefreshOne(RewardsState state, WonderCatalog catalog, MonumentModel row, int month)
        {
            WonderDefinition definition = catalog.Find(row.Id);
            if (definition == null) return;
            if (definition.IsReal)
            {
                RefreshLandmark(state, definition, row, month);
                return;
            }

            PropEntry entry;
            if (!WonderSlabs.TryFind(row.Id, out entry) || !WonderSlabs.ShowsModel(row.Id))
            {
                Drop(row.Id);
                return;
            }

            WonderRecord record = WonderRules.Find(state, row.Id);
            int stage = record == null ? row.Stages : WonderRules.StageOf(definition, record, month);
            stage = Math.Max(1, Math.Min(row.Stages, stage));

            ShownModel current;
            if (shown.TryGetValue(row.Id, out current) && current.Holder == entry.go && current.Stage == stage) return;

            Drop(row.Id);
            ShowOn(row, entry.go, stage, row.Id, withClose: stage == row.Stages);
        }

        /// <summary>
        /// A real landmark: its model stands on its lot (see <see cref="Landmarks"/>). An unknown presence keeps what is shown;
        /// an absent lot drops the model.
        /// </summary>
        private static void RefreshLandmark(RewardsState state, WonderDefinition definition, MonumentModel row, int month)
        {
            if (!WonderSlabs.ShowsModel(row.Id))
            {
                Landmarks.NoteOnce(row.Id, "City Challenges landmark " + row.Id + ": its model files are missing; the normal building stays.");
                return;
            }
            WonderRecord record = WonderRules.Find(state, row.Id);
            WonderPresence presence = Landmarks.Presence(record);
            if (presence == WonderPresence.Unknown || Landmarks.Failed(row.Id)) return;
            if (presence == WonderPresence.Absent)
            {
                Drop(row.Id);
                Landmarks.Remove(row.Id);
                return;
            }

            int stage = Math.Max(1, Math.Min(row.Stages, WonderRules.StageOf(definition, record, month)));
            ShownModel current;
            if (shown.TryGetValue(row.Id, out current) && current.Stage == stage && Landmarks.HolderOf(row.Id) != null) return;

            LotUnit lot = Landmarks.Find(record.Lot);
            Drop(row.Id);
            LandmarkSpot spot;
            double lift;
            if (lot == null || !Landmarks.SpotFor(row.Id, row, lot, out spot, out lift)) return;
            Landmarks.Show(row.Id, row, lot, spot, lift, stage);
        }

        /// <summary>Starts the model of a stage on a holder: the base now, the pictures and the meshes in steps.</summary>
        internal static ShownModel ShowOn(MonumentModel row, GameObject holder, int stage, string key, bool withClose)
        {
            var root = new GameObject("CC " + key.Replace('/', ' ') + " model");
            root.transform.SetParent(holder.transform, false);
            var model = new ShownModel { Key = key, Id = row.Id, Stage = stage, Holder = holder, Root = root };
            shown[key] = model;

            AddBase(model, row, root);
            WonderLoad.Begin(model, row, WonderSlabs.FolderOf(row), withClose);
            return model;
        }

        /// <summary>The base at once, in its colour. The foot picture replaces the colour when it is ready.</summary>
        private static void AddBase(ShownModel model, MonumentModel row, GameObject root)
        {
            Color colour = new Color(row.Red / 255f, row.Green / 255f, row.Blue / 255f);
            Texture2D albedo = Flat(model.Owned, colour, false);
            Texture2D mask = Flat(model.Owned, PlainStone, true);
            Material material = NewMaterial("CC " + row.Id + " base colour", albedo, mask);
            if (material == null) return;
            model.Owned.Add(material);

            var part = new GameObject("base");
            part.transform.SetParent(root.transform, false);
            Mesh mesh = ToMesh(MeshArrays.From(row.BaseMesh()), "CC " + row.Id + " base mesh", readable: false);
            model.Owned.Add(mesh);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            model.Base = renderer;
        }

        /// <summary>Removes the model under a key: its objects and what it made. The shared pictures stay. Safe when there is none.</summary>
        internal static void Drop(string key)
        {
            ShownModel model;
            if (!shown.TryGetValue(key, out model)) return;
            shown.Remove(key);
            if (model.Root != null) UnityEngine.Object.Destroy(model.Root);
            foreach (UnityEngine.Object owned in model.Owned)
            {
                if (owned != null) UnityEngine.Object.Destroy(owned);
            }
            model.Owned.Clear();
        }

        /// <summary>The scene unloads: all models, then the shared pictures and their materials go.</summary>
        internal static void Forget()
        {
            foreach (string key in new List<string>(shown.Keys)) Drop(key);
            shown.Clear();
            foreach (MonumentPictures entry in pictures.Values)
            {
                foreach (UnityEngine.Object owned in entry.Owned)
                {
                    if (owned != null) UnityEngine.Object.Destroy(owned);
                }
                entry.Owned.Clear();
            }
            pictures.Clear();
        }

        /// <summary>Adds a part of the model: a mesh with the stone material, shadows on.</summary>
        internal static Renderer Part(ShownModel model, string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(model.Root.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return renderer;
        }

        /// <summary>The mesh levels of the model: the inside view first when it is open, else the close one when it is there, then the normal and the far one.</summary>
        internal static void SetLevels(ShownModel model, MonumentModel row)
        {
            var levels = new List<LOD>();
            List<Renderer> first = model.Inside.Count > 0 ? model.Inside : model.Close;
            if (first.Count > 0) levels.Add(new LOD(row.Close, With(first, model.LifeClose)));
            if (model.Near != null) levels.Add(new LOD(row.Normal, With(new List<Renderer> { model.Near }, model.LifeMid)));
            if (model.Far != null) levels.Add(new LOD(0.0001f, new[] { model.Far }));

            LODGroup group = model.Root.GetComponent<LODGroup>();
            if (group == null) group = model.Root.AddComponent<LODGroup>();
            group.SetLODs(levels.ToArray());
            group.RecalculateBounds();
        }

        private static Renderer[] With(List<Renderer> model, List<Renderer> life)
        {
            var all = new List<Renderer>(model);
            all.AddRange(life);
            return all.ToArray();
        }

        /// <summary>The lamps of a landmark are lit unless it is closed (R10).</summary>
        private static bool LampsLit(string id)
        {
            RewardsState state = ChallengeRunner.Current == null ? null : ChallengeRunner.Current.PathState;
            if (state == null) return false;
            WonderDefinition definition = CityChallengesMod.Wonders == null ? null : CityChallengesMod.Wonders.Find(id);
            if (definition == null || !definition.IsReal) return true;
            return Landmarks.Open(WonderRules.Find(state, id)) != LandmarkOpen.Closed;
        }

        /// <summary>A lamp: a light at its place, moved 0.4 m along -Z of the model, with no flame.</summary>
        private static void AddLamps(MonumentModel row, ShownModel model, List<WonderFire.Spot> places)
        {
            Vector3 back = model.Holder.transform.TransformDirection(Vector3.back) * 0.4f;
            var lamps = new List<LampSpot>(row.Lamps);
            int own = lamps.Count;
            lamps.AddRange(WonderLife.SpotsOf(WonderSlabs.FolderOf(row)).Lamps);
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 at = model.Holder.transform.TransformPoint(lamps[i].X, lamps[i].Y, lamps[i].Z) + back;
                places.Add(new WonderFire.Spot(at, false, model.Holder, lamp: true, life: i >= own));
            }
        }

        /// <summary>The fires of the monuments in the city at their last stage, in world places. The city models only.</summary>
        private static void SetFires()
        {
            var places = new List<WonderFire.Spot>();
            foreach (MonumentModel row in MonumentModel.All)
            {
                ShownModel model;
                if (!shown.TryGetValue(row.Id, out model) || model.Stage != row.Stages || model.Holder == null) continue;
                // Flood lights first: in the share of the real lights they come before the torches and lamps.
                model.LampsOn = LampsLit(row.Id);
                if (model.LampsOn)
                {
                    foreach (FloodSpot flood in WonderLife.SpotsOf(WonderSlabs.FolderOf(row)).Floods)
                    {
                        Vector3 at = model.Holder.transform.TransformPoint(flood.X, flood.Y, flood.Z);
                        Vector3 aim = model.Holder.transform.TransformPoint(flood.AimX, flood.AimY, flood.AimZ);
                        places.Add(new WonderFire.Spot(at, false, model.Holder, lamp: true, life: true, range: flood.Range, candela: flood.Candela,
                            aim: aim, angle: flood.Angle));
                    }
                }
                var fires = new List<FireSpot>(row.Fires);
                int own = fires.Count;
                fires.AddRange(WonderLife.SpotsOf(WonderSlabs.FolderOf(row)).Fires);
                for (int i = 0; i < fires.Count; i++)
                {
                    Vector3 at = model.Holder.transform.TransformPoint(fires[i].X, fires[i].Y, fires[i].Z);
                    places.Add(new WonderFire.Spot(at, fires[i].Large, model.Holder, life: i >= own));
                }
                foreach (FireSpot smoke in WonderLife.SpotsOf(WonderSlabs.FolderOf(row)).Smokes)
                {
                    Vector3 at = model.Holder.transform.TransformPoint(smoke.X, smoke.Y, smoke.Z);
                    places.Add(new WonderFire.Spot(at, false, model.Holder, smoke: true));
                }
                // A closed real landmark is dark: no lamps, no glow.
                if (model.LampsOn) AddLamps(row, model, places);
            }
            WonderFire.Refresh(places);
        }
    }

    /// <summary>The names of the baked picture files of a monument (the deployed ones).</summary>
    internal static class BakedFiles
    {
        internal const string Albedo = "albedo.dxt1.gz.txt";
        internal const string Mask = "mask.dxt5.gz.txt";
        internal const string Foot = "foot.dxt1.gz.txt";
    }

    /// <summary>The result of WonderLoad.MakeParts: the parts (all disabled), whether all of them were made, the longest step in ms and the count.</summary>
    internal sealed class PartsMade
    {
        public readonly List<Renderer> Parts = new List<Renderer>();
        public bool Ready;
        public long Longest;
        public int Count;
    }

    /// <summary>The loader of the models: a component of the wonder host, so its coroutines stop when the host goes.</summary>
    internal sealed class WonderLoad : MonoBehaviour
    {
        private static WonderLoad instance;

        /// <summary>What a task reads: the meshes of the stage, and the pictures when they are still needed. Errors are text.</summary>
        private sealed class Files
        {
            public MeshArrays Near, Far;
            public byte[] Albedo, Mask, Foot;
            public string AlbedoError, MaskError, FootError;
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Starts the steps that make a model. Without the loader only the base stays.</summary>
        internal static void Begin(ShownModel model, MonumentModel row, string folder, bool withClose)
        {
            if (instance == null)
            {
                ModLog.Warning("City Challenges wonder " + row.Id + ": no loader, only the base is shown.");
                return;
            }
            instance.StartCoroutine(instance.Run(model, row, folder, withClose));
        }

        private IEnumerator Run(ShownModel model, MonumentModel row, string folder, bool withClose)
        {
            string name = row.Id;
            var watch = Stopwatch.StartNew();
            bool needPictures = !WonderModel.HasPictures(name);
            bool packed = row.Packed; // read before the task: the task uses no model row
            Task<Files> read = Task.Run(() => ReadStage(folder, model.Stage, needPictures, packed));
            yield return new WaitUntil(() => read.IsCompleted);
            if (!WonderModel.IsCurrent(model)) yield break;
            Files files = Result(read, name);
            if (files == null) yield break;

            // One step for each frame. A step that fails gives one warning; the base stays.
            long colour = 0, mask = 0, far = 0, normal = 0, close = 0, enable = 0;
            int closeCount = 0;
            MonumentPictures pictures = WonderModel.PicturesOf(name);
            Stopwatch step = Stopwatch.StartNew();
            if (!needPictures && pictures.FootMaterial != null && model.Base != null) model.Base.sharedMaterial = pictures.FootMaterial;

            if (needPictures)
            {
                step.Restart();
                if (!Step(name, "colour picture", () => MakeColour(pictures, files, name))) yield break;
                colour = step.ElapsedMilliseconds;
                yield return null;
                if (!WonderModel.IsCurrent(model)) yield break;

                step.Restart();
                if (!Step(name, "mask picture", () => MakeMask(pictures, files, model, name))) yield break;
                mask = step.ElapsedMilliseconds;
                yield return null;
                if (!WonderModel.IsCurrent(model)) yield break;
            }

            step.Restart();
            if (!Step(name, "far mesh", () =>
            {
                Mesh mesh = WonderModel.ToMesh(files.Far, "CC " + name + " far", readable: false);
                model.Owned.Add(mesh);
                model.Far = WonderModel.Part(model, "far", mesh, pictures.Stone);
            })) yield break;
            far = step.ElapsedMilliseconds;
            yield return null;
            if (!WonderModel.IsCurrent(model)) yield break;

            step.Restart();
            if (!Step(name, "normal mesh", () =>
            {
                Mesh mesh = WonderModel.ToMesh(files.Near, "CC " + name + " near", readable: false);
                model.Owned.Add(mesh);
                model.Near = WonderModel.Part(model, "near", mesh, pictures.Stone);
                WonderModel.SetLevels(model, row);
            })) yield break;
            normal = step.ElapsedMilliseconds;
            yield return null;
            if (!WonderModel.IsCurrent(model)) yield break;

            if (withClose)
            {
                // The close mesh: only the last stage has one. MakeParts reads and makes its parts, all disabled; they are enabled below in one step.
                var made = new PartsMade();
                yield return MakeParts(model, folder, "stage" + model.Stage + "_close.gz.txt", "close", "The normal mesh stays.",
                    model.Owned, () => true, made);
                if (!made.Ready) yield break;
                close = made.Longest;
                closeCount = made.Count;

                step.Restart();
                if (!Step(name, "close parts", () =>
                {
                    try
                    {
                        foreach (Renderer part in made.Parts) part.enabled = true;
                        model.Close.AddRange(made.Parts);
                        WonderModel.SetLevels(model, row);
                    }
                    catch
                    {
                        foreach (Renderer part in made.Parts) part.enabled = false;
                        model.Close.Clear();
                        throw;
                    }
                }, "The normal mesh stays.")) yield break;
                enable = step.ElapsedMilliseconds;

                // The life set comes last: a fault in it leaves the finished model as it is.
                if (WonderLife.Present(folder)) yield return AddLife(model, row, folder);
            }

            long longest = Math.Max(Math.Max(Math.Max(colour, mask), Math.Max(far, normal)), Math.Max(close, enable));
            string closeText = withClose ? ", close " + close + " in " + closeCount + " parts" : string.Empty;
            string afterText = withClose ? ", close mesh after " + watch.ElapsedMilliseconds + " ms" : string.Empty;
            ModLog.Info("City Challenges wonder " + name + ": model ready, longest step " + longest + " ms (colour " + colour + ", mask " + mask
                + ", far " + far + ", normal " + normal + closeText + ")" + afterText);
        }

        /// <summary>The life set of a finished monument: the shared pictures (made once), then the two meshes in parts.</summary>
        private IEnumerator AddLife(ShownModel model, MonumentModel row, string folder)
        {
            MonumentPictures shared = WonderModel.PicturesOf(WonderLife.Id);
            if (shared.Stone == null)
            {
                string from = WonderLife.PicturesFolder(folder);
                if (!Step(row.Id, "life pictures", () =>
                {
                    var files = new Files
                    {
                        Albedo = ReadBaked(from, BakedFiles.Albedo, BakedPicture.AlbedoSize, false, out string albedoError),
                        Mask = ReadBaked(from, BakedFiles.Mask, BakedPicture.MaskSize, true, out string maskError)
                    };
                    files.AlbedoError = albedoError;
                    files.MaskError = maskError;
                    shared.FootTried = true;
                    MakeColour(shared, files, WonderLife.Id);
                    MakeMask(shared, files, new ShownModel(), WonderLife.Id);
                }, "The model stays without it.")) yield break;
                yield return null;
                if (!WonderModel.IsCurrent(model)) yield break;
            }

            var mid = new PartsMade();
            yield return MakeParts(model, folder, WonderLife.Mid, "life", "The model stays without it.", model.Owned, () => true, mid, shared);
            if (!mid.Ready) yield break;
            var near = new PartsMade();
            yield return MakeParts(model, folder, WonderLife.Close, "life close", "The model stays without it.", model.Owned, () => true, near, shared);
            if (!near.Ready) yield break;

            LifeSpots spots = WonderLife.SpotsOf(folder);
            var birds = new PartsMade();
            if (spots.Birds.Count > 0 && File.Exists(Path.Combine(folder, WonderLife.Birds)))
            {
                yield return MakeParts(model, folder, WonderLife.Birds, "life birds", "The set stays without them.", model.Owned, () => true, birds, shared);
                if (!WonderModel.IsCurrent(model)) yield break;
            }

            // The glow of the lamp glasses: seen from far, also where the lamp has no real light.
            var glow = new PartsMade();
            MonumentPictures lit = WonderLife.GlowPictures();
            if (lit != null && File.Exists(Path.Combine(folder, WonderLife.Glow)))
            {
                yield return MakeParts(model, folder, WonderLife.Glow, "life glow", "The lamps stay without glow.", model.Owned, () => true, glow, lit);
                if (!WonderModel.IsCurrent(model)) yield break;
            }

            Step(row.Id, "life set", () =>
            {
                foreach (Renderer part in mid.Parts) part.enabled = true;
                foreach (Renderer part in near.Parts) part.enabled = true;
                model.LifeMid.AddRange(mid.Parts);
                model.LifeClose.AddRange(near.Parts);
                if (birds.Ready)
                {
                    BirdSpot spot = spots.Birds[0];
                    foreach (Renderer part in birds.Parts)
                    {
                        part.transform.localPosition = new Vector3(spot.X, spot.Y, spot.Z);
                        part.gameObject.AddComponent<BirdFlight>().Speed = spot.Speed;
                        part.enabled = true;
                    }
                    model.LifeMid.AddRange(birds.Parts);
                    model.LifeClose.AddRange(birds.Parts);
                }
                if (glow.Ready)
                {
                    foreach (Renderer part in glow.Parts)
                    {
                        part.shadowCastingMode = ShadowCastingMode.Off;
                        part.gameObject.SetActive(false);
                        part.enabled = true;
                    }
                    model.LifeMid.AddRange(glow.Parts);
                    model.LifeClose.AddRange(glow.Parts);
                    model.Root.AddComponent<LampGlow>().Set(model, glow.Parts);
                }
                WonderModel.SetLevels(model, row);
            }, "The model stays without it.");
        }

        /// <summary>
        /// Reads a mesh file in a task and makes its parts, one step for each frame. Each part is disabled and goes into
        /// <paramref name="made"/>; Ready is true only when all of them exist. It stops when the model is no longer current or
        /// <paramref name="wanted"/> is false. The meshes go into <paramref name="owned"/>. The label names the parts ("close", "inside").
        /// </summary>
        internal static IEnumerator MakeParts(ShownModel model, string folder, string file, string label, string stays,
            List<UnityEngine.Object> owned, Func<bool> wanted, PartsMade made, MonumentPictures own = null)
        {
            string name = model.Id;
            Task<List<MeshArrays>> read = Task.Run(() => ReadParts(folder, file));
            yield return new WaitUntil(() => read.IsCompleted);
            if (!WonderModel.IsCurrent(model) || !wanted()) yield break;
            List<MeshArrays> parts = ResultOfParts(read, name, label);
            if (parts == null) yield break;

            var step = Stopwatch.StartNew();
            made.Count = parts.Count;
            for (int i = 0; i < parts.Count; i++)
            {
                MeshArrays data = parts[i];
                string partName = label + " " + (i + 1);
                step.Restart();
                if (!Step(name, label + " part " + (i + 1), () =>
                {
                    Mesh mesh = WonderModel.ToMesh(data, "CC " + name + " " + partName, readable: false);
                    owned.Add(mesh);
                    Renderer part = WonderModel.Part(model, partName, mesh, (own ?? WonderModel.PicturesOf(name)).Stone);
                    part.enabled = false;
                    made.Parts.Add(part);
                }, stays)) yield break;
                made.Longest = Math.Max(made.Longest, step.ElapsedMilliseconds);
                yield return null;
                if (!WonderModel.IsCurrent(model) || !wanted()) yield break;
            }
            made.Ready = true;
        }

        /// <summary>The albedo picture of the monument, then its foot picture: a wrong foot is one warning and the base keeps its colour.</summary>
        private static void MakeColour(MonumentPictures pictures, Files files, string name)
        {
            if (pictures.Albedo == null)
            {
                if (files.Albedo == null) throw new InvalidDataException(files.AlbedoError ?? "no albedo");
                pictures.Albedo = Baked(files.Albedo, BakedPicture.AlbedoSize, false, false, false);
                pictures.Owned.Add(pictures.Albedo);
            }

            if (!pictures.FootTried)
            {
                pictures.FootTried = true;
                if (files.Foot != null)
                {
                    pictures.Foot = Baked(files.Foot, BakedPicture.FootSize, false, false, true);
                    pictures.Owned.Add(pictures.Foot);
                }
                else
                {
                    ModLog.Warning("City Challenges wonder " + name + ": the foot picture is wrong (" + files.FootError + "). The base keeps its colour.");
                }
            }
        }

        /// <summary>The mask picture, the stone material of the stage, and the foot material when there is a foot picture.</summary>
        private static void MakeMask(MonumentPictures pictures, Files files, ShownModel model, string name)
        {
            if (pictures.Mask == null)
            {
                if (files.Mask == null) throw new InvalidDataException(files.MaskError ?? "no mask");
                pictures.Mask = Baked(files.Mask, BakedPicture.MaskSize, true, true, false);
                pictures.Owned.Add(pictures.Mask);
            }
            if (pictures.Stone == null)
            {
                pictures.Stone = WonderModel.NewMaterial("CC " + name + " stone", pictures.Albedo, pictures.Mask);
                if (pictures.Stone == null) throw new InvalidOperationException("no vehicle material");
                pictures.Owned.Add(pictures.Stone);
            }
            if (pictures.Foot != null && pictures.FootMaterial == null)
            {
                // Not the mask of the stone: that one is a sheet with metal parts, and the foot repeats outside of it.
                Texture2D plain = WonderModel.Flat(pictures.Owned, WonderModel.PlainStone, true);
                pictures.FootMaterial = WonderModel.NewMaterial("CC " + name + " foot", pictures.Foot, plain);
                if (pictures.FootMaterial != null) pictures.Owned.Add(pictures.FootMaterial);
            }
            if (model.Base != null && pictures.FootMaterial != null) model.Base.sharedMaterial = pictures.FootMaterial;
        }

        /// <summary>A picture from its unpacked blocks, with all its mip levels already in them. Repeats for the foot.</summary>
        private static Texture2D Baked(byte[] bytes, int size, bool dxt5, bool linear, bool repeat)
        {
            var texture = new Texture2D(size, size, dxt5 ? TextureFormat.DXT5 : TextureFormat.DXT1, true, linear);
            texture.LoadRawTextureData(bytes);
            texture.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 8;
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>Runs one step. False when it failed, after one warning.</summary>
        private static bool Step(string name, string what, Action action, string stays = "The base stays.")
        {
            try
            {
                action();
                return true;
            }
            catch (Exception error)
            {
                ModLog.Warning("City Challenges wonder " + name + ": the " + what + " could not be made (" + error.Message + "). " + stays);
                return false;
            }
        }

        /// <summary>Reads the files of a stage. Runs in a task: no Unity call.</summary>
        private static Files ReadStage(string folder, int stage, bool pictures, bool packed)
        {
            string ending = packed ? ".gz.txt" : ".txt";
            var files = new Files
            {
                Near = MeshArrays.From(ReadMesh(folder, "stage" + stage + ending, packed)),
                Far = MeshArrays.From(ReadMesh(folder, "stage" + stage + "_far" + ending, packed))
            };
            if (pictures)
            {
                files.Albedo = ReadBaked(folder, BakedFiles.Albedo, BakedPicture.AlbedoSize, false, out files.AlbedoError);
                files.Mask = ReadBaked(folder, BakedFiles.Mask, BakedPicture.MaskSize, true, out files.MaskError);
                files.Foot = ReadBaked(folder, BakedFiles.Foot, BakedPicture.FootSize, false, out files.FootError);
            }
            return files;
        }

        /// <summary>
        /// Unpacks one baked picture (gzip, no header) and checks its length against the size and the format. Returns null with
        /// the reason when the file is wrong.
        /// </summary>
        private static byte[] ReadBaked(string folder, string file, int size, bool dxt5, out string error)
        {
            error = null;
            long expected = BakedPicture.ExpectedBytes(size, dxt5);
            try
            {
                var bytes = new byte[expected];
                int total = 0;
                using (var gzip = new GZipStream(File.OpenRead(Path.Combine(folder, file)), CompressionMode.Decompress))
                {
                    while (total < bytes.Length)
                    {
                        int read = gzip.Read(bytes, total, bytes.Length - total);
                        if (read == 0) break;
                        total += read;
                    }
                    if (total == bytes.Length && gzip.ReadByte() != -1)
                    {
                        error = "longer than " + expected + " bytes";
                        return null;
                    }
                }
                if (total != bytes.Length)
                {
                    error = "shorter than " + expected + " bytes";
                    return null;
                }
                return bytes;
            }
            catch (Exception failure)
            {
                error = failure.Message;
                return null;
            }
        }

        private static MeshData ReadMesh(string folder, string file, bool packed)
        {
            using (Stream stream = File.OpenRead(Path.Combine(folder, file)))
            {
                return WonderMesh.Read(stream, packed);
            }
        }

        private static Files Result(Task<Files> task, string name)
        {
            try
            {
                return task.Result;
            }
            catch (Exception error)
            {
                ModLog.Warning("City Challenges wonder " + name + ": the model files could not be read (" + error.Message + "). The base stays.");
                return null;
            }
        }

        /// <summary>Reads a close (or inside) mesh file and divides it into parts of at most MeshParts.MaxPoints points. Runs in a task.</summary>
        private static List<MeshArrays> ReadParts(string folder, string file)
        {
            MeshData whole = ReadMesh(folder, file, true);
            var parts = new List<MeshArrays>();
            foreach (MeshData part in MeshParts.Split(whole, MeshParts.MaxPoints)) parts.Add(MeshArrays.From(part));
            return parts;
        }

        private static List<MeshArrays> ResultOfParts(Task<List<MeshArrays>> task, string name, string label)
        {
            try
            {
                return task.Result;
            }
            catch (Exception error)
            {
                ModLog.Warning("City Challenges wonder " + name + ": the " + label + " mesh could not be read (" + error.Message + ").");
                return null;
            }
        }
    }
}
