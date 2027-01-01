using System.Collections.Generic;
using System.IO;
using CityChallenges.Core;
using CityChallenges.Logic;
using UnityEngine;

namespace CityChallenges.Game
{
    /// <summary>
    /// The slabs of the monuments: a hidden prefab for each monument, registered with the game at each scene, found in the
    /// city, and its own menu button hidden. The model stands on the slab (WonderModel). The slab mesh is kept here only.
    /// </summary>
    internal static class WonderSlabs
    {
        /// <summary>The prefix of the content id of the wonder objects. The object is named by the wonder id after it.</summary>
        private const string ContentPrefix = "6ba638cea7dc4cdfa67d78b2cd7eabe2/";

        private static readonly List<GameObject> prefabs = new List<GameObject>();
        private static readonly List<Mesh> meshes = new List<Mesh>();
        private static readonly Dictionary<string, Mesh> slabMeshes = new Dictionary<string, Mesh>();
        private static readonly HashSet<string> registered = new HashSet<string>();
        private static readonly HashSet<string> withModel = new HashSet<string>();
        private static readonly HashSet<string> withInside = new HashSet<string>();
        private static readonly Dictionary<string, string> folders = new Dictionary<string, string>();
        private static GameObject host;

        /// <summary>The content id of a wonder object.</summary>
        internal static string ContentId(string id)
        {
            return ContentPrefix + id;
        }

        /// <summary>True when the slab of this monument is registered in this scene.</summary>
        internal static bool IsRegistered(string id)
        {
            return registered.Contains(id);
        }

        /// <summary>True when the slab is invisible and the model of the monument is drawn on it.</summary>
        internal static bool ShowsModel(string id)
        {
            return withModel.Contains(id);
        }

        /// <summary>Whether the monument has its inside view: the model shows and the inside file is in the mod folder.</summary>
        internal static bool HasInside(string id)
        {
            return withInside.Contains(id);
        }

        /// <summary>The slab mesh of a monument, as the game measured it at registration. Null when not registered.</summary>
        internal static Mesh SlabMeshOf(string id)
        {
            Mesh mesh;
            return slabMeshes.TryGetValue(id, out mesh) ? mesh : null;
        }

        /// <summary>The folder of the model files of a monument: Wonders in the mod folder.</summary>
        internal static string FolderOf(MonumentModel row)
        {
            string folder;
            return folders.TryGetValue(row.Id, out folder) ? folder : null;
        }

        /// <summary>
        /// Registers each monument with the game. Called at scene ready, after the runner exists. Each monument has its own try.
        /// A monument without its files, or without the game's vehicle material, gets a plain visible slab.
        /// </summary>
        internal static void Register(string modFolder)
        {
            Forget();
            host = new GameObject("CC wonders");
            host.AddComponent<WonderTool>();
            host.AddComponent<LandmarkTool>();
            host.AddComponent<WonderLoad>();
            host.AddComponent<InsideView>();
            ModLog.Try("Monument flames", () => WonderFire.Create(host));

            foreach (MonumentModel row in MonumentModel.All)
            {
                string id = row.Id;
                // A real landmark has no slab: its building is chosen in the city. Only its folder and its model files are known here.
                if (!row.OnSlab)
                {
                    ModLog.Try("Wonder folder " + id, () => RegisterLandmark(modFolder, row));
                    continue;
                }
                ModLog.Try("Wonder slab " + id, () => RegisterOne(modFolder, row));
            }
        }

        /// <summary>A real landmark: its folder and the check of its model files. No prefab and no object.</summary>
        private static void RegisterLandmark(string modFolder, MonumentModel row)
        {
            string folder = Path.Combine(modFolder, "Wonders", row.Folder);
            folders[row.Id] = folder;
            if (WonderModel.FilesPresent(folder, row) && WonderModel.StoneAvailable()) withModel.Add(row.Id);
        }

        private static void RegisterOne(string modFolder, MonumentModel row)
        {
            string folder = Path.Combine(modFolder, "Wonders", row.Folder);
            bool model = WonderModel.FilesPresent(folder, row) && WonderModel.StoneAvailable();
            bool visible = !model;

            // The slab mesh stays readable: the game reads its vertices for the ground and the object list.
            Mesh mesh = WonderModel.ToMesh(MeshArrays.From(row.SlabMesh(visible)), "CC " + row.Id + " slab", readable: true);
            meshes.Add(mesh);
            slabMeshes[row.Id] = mesh;

            var prefab = new GameObject("CC " + row.Id + " slab");
            Object.DontDestroyOnLoad(prefab);
            prefab.SetActive(false);
            prefab.AddComponent<MeshFilter>().sharedMesh = mesh;
            prefab.AddComponent<MeshRenderer>().sharedMaterial = Assets._.Props0;
            prefabs.Add(prefab);

            var definition = new PropDefinition
            {
                prefab = prefab,
                propSize = 6,
                playerBuildable = true,
                parkKind = ParkKind.Monument,
                seats = Seats(row, folder),
                propTypes = new List<PropType>()
            };
            SGModManager.AddProp(ContentId(row.Id), definition, new SGModScene { playerProps = PropsLibrary._.playerProps });

            registered.Add(row.Id);
            folders[row.Id] = folder;
            if (model) withModel.Add(row.Id);
            if (model && row.Inside != null && System.IO.File.Exists(Path.Combine(folder, row.Inside.File))) withInside.Add(row.Id);
        }

        /// <summary>The seats of a monument, from its model row (the Lighthouse twelve, the Pyramid twenty-four, others none).</summary>
        private static Seat[] Seats(MonumentModel row, string folder)
        {
            var spots = new List<SeatSpot>(row.Seats);
            spots.AddRange(WonderLife.SpotsOf(folder).Seats);
            var seats = new Seat[spots.Count];
            for (int i = 0; i < seats.Length; i++)
            {
                SeatSpot spot = spots[i];
                seats[i] = new Seat { position = new Vector3(spot.X, spot.Y, spot.Z), yaw = spot.Yaw };
            }
            return seats;
        }

        /// <summary>
        /// The first object of this monument in the city. Two objects: the first is used and one line is logged.
        /// False when there is none.
        /// </summary>
        internal static bool TryFind(string id, out PropEntry found)
        {
            found = default(PropEntry);
            string key = ContentId(id);
            int count = 0;
            bool any = false;
            List<PropEntry> all = DataManager._.allProps;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].data.contentID != key) continue;
                if (!any) found = all[i];
                any = true;
                count++;
            }
            if (count > 1) ModLog.Info("City Challenges wonder " + id + ": " + count + " objects in the city, the first is used.");
            return any;
        }

        /// <summary>After the city is ready: the menu buttons of the monuments are hidden, as the player places them with our tool. Then the models.</summary>
        internal static void CityReady()
        {
            foreach (string id in new List<string>(registered))
            {
                string wonder = id;
                ModLog.Try("Wonder menu button " + wonder, () => HideButton(wonder));
            }
            ModLog.Try("Wonder models", WonderModel.Refresh);
        }

        private static void HideButton(string id)
        {
            string contentId = ContentId(id);
            int index = SGModManager.ResolveProp(ref contentId, -1);
            Transform button = MainInterface._.propsUIRectTransform.Find("prop_" + index);
            if (button == null)
            {
                ModLog.Warning("City Challenges wonder " + id + ": menu button not found; it stays in the object menu.");
                return;
            }
            button.gameObject.SetActive(false);
        }

        /// <summary>The scene unloads: the models, the prefabs, the meshes and the host (tool, loader, flames) go.</summary>
        internal static void Forget()
        {
            InsideView.Forget();
            Landmarks.Forget();
            WonderModel.Forget();
            registered.Clear();
            withModel.Clear();
            withInside.Clear();
            folders.Clear();
            slabMeshes.Clear();
            foreach (GameObject prefab in prefabs)
            {
                if (prefab != null) Object.Destroy(prefab);
            }
            prefabs.Clear();
            foreach (Mesh mesh in meshes)
            {
                if (mesh != null) Object.Destroy(mesh);
            }
            meshes.Clear();
            if (host != null) Object.Destroy(host);
            host = null;
        }
    }
}
