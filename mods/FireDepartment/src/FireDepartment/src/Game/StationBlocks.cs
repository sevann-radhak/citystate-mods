using System;
using System.Collections.Generic;
using System.IO;
using FireDepartment.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FireDepartment.Game
{
    /// <summary>
    /// The blocks of our own station building, near and far, with one material. Read from <c>Station/brick</c>, once for the whole
    /// launch when it works and again in the next scene when it fails: s0_U.txt (row and shape, see <see cref="BlockSlots"/>),
    /// s0_U_LOD1.txt for the far version (not needed), albedo.png, and normal.png, mask.png, tint.png and station.json with the places of the sign (not needed).
    /// Without the folder or with a wrong file the building is off.
    /// </summary>
    internal static class StationBlocks
    {
        private const int GameRows = 8; // the rows of a set of the game: we leave the last ones empty

        private static bool read; // with a good result
        private static GameObject parent;
        private static readonly List<Object> made = new List<Object>(); // of the try that runs now

        /// <summary>For tests only: plain blocks with letters in place of the files. It counts from the next city that loads.</summary>
        internal static bool Plain { get; private set; }

        /// <summary>For tests only: see <see cref="Plain"/>.</summary>
        internal static void UsePlain(bool plain)
        {
            Plain = plain;
            read = false;
        }

        /// <summary>The set of the near blocks. Null when a block is wrong.</summary>
        internal static Set Near { get; private set; }

        /// <summary>The set of the far blocks. Null when no block has a far version.</summary>
        internal static Set Far { get; private set; }

        /// <summary>
        /// Reads and checks all blocks. A good result stays for the launch. After an error the building is off in this scene, with one
        /// line in the log, and the next scene tries again: a file can be busy while Steam updates the mod.
        /// </summary>
        internal static bool Load(Set police)
        {
            if (read && Near != null) return true;
            read = false;
            Near = Far = null;
            if (parent != null) Object.Destroy(parent);
            made.Clear();
            string folder = Path.Combine(Settings.Folder, "Station", "brick");
            try
            {
                Read(Plain ? null : folder, police);
                read = true;
                made.Clear();
                ModLog.Info("Own station building: " + (Plain ? "plain test blocks" : "blocks of " + folder));
            }
            catch (Exception ex)
            {
                Near = Far = null;
                Object.Destroy(parent);
                foreach (Object part in made) Object.Destroy(part); // they have no owner: each try would leave its pictures in the memory
                made.Clear();
                ModLog.Warning("Own station building is off in this scene, the fire stations look like police stations. The next city that loads tries again. "
                    + StationReport.Short(ex));
            }
            return Near != null;
        }

        private static void Read(string folder, Set police)
        {
            // The parent is off, so the game never draws the blocks themselves.
            parent = new GameObject("Fire station blocks");
            parent.SetActive(false);
            Object.DontDestroyOnLoad(parent);

            Material material = MakeMaterial(police.material, folder);
            Dictionary<string, object> places = ReadPlaces(folder);
            Set near = NewSet(material), far = NewSet(material);
            bool anyFar = false;
            for (int row = 0; row < BlockSlots.Rows; row++)
            {
                for (int shape = 0; shape < BlockSlots.Shapes; shape++)
                {
                    if (!BlockSlots.IsNeeded(row, shape)) continue;
                    GameObject block = Block(parent, ReadMesh(folder, row, shape, false), material);
                    AddPlaces(block, BlockSlots.Name(row, shape, false), places, police.GetSubSetOrNull(row, shape));
                    near.GetSubSetArray(row)[shape] = block;

                    Mesh farMesh = ReadMesh(folder, row, shape, true);
                    if (farMesh == null) continue;
                    far.GetSubSetArray(row)[shape] = Block(parent, farMesh, material);
                    anyFar = true;
                }
            }
            FillPlaces(near);
            FillPlaces(far);
            near.contentID = StationIds.BrickStyle;
            Near = near;
            Far = anyFar ? far : null;
        }

        // Null only for a far block without a file.
        private static Mesh ReadMesh(string folder, int row, int shape, bool far)
        {
            string name = BlockSlots.Name(row, shape, far);
            ObjMesh mesh;
            if (folder == null)
            {
                mesh = PlainBlocks.Mesh(row, shape, far);
            }
            else
            {
                string file = Path.Combine(folder, name + ".txt");
                if (far && !File.Exists(file)) return null;
                mesh = ObjReader.Read(File.ReadAllText(file));
            }
            string error = BlockCheck.ErrorOf(mesh);
            if (error != null) throw new InvalidDataException("block " + name + ": " + error);
            Mesh result = ModelFiles.ToMesh(mesh, "Fire station " + name);
            made.Add(result);
            return result;
        }

        private static Set NewSet(Material material)
        {
            Set set = ScriptableObject.CreateInstance<Set>();
            set.hideFlags = HideFlags.DontUnloadUnusedAsset;
            set.material = material;
            made.Add(set);
            for (int row = 0; row < GameRows; row++) set.SetSubSetArray(row, new GameObject[row < BlockSlots.Rows ? BlockSlots.Shapes : 0]);
            return set;
        }

        private static void FillPlaces(Set set)
        {
            for (int row = 0; row < BlockSlots.Rows; row++)
            {
                GameObject[] blocks = set.GetSubSetArray(row);
                for (int shape = 0; shape < BlockSlots.Shapes; shape++)
                {
                    if (!BlockSlots.IsNeeded(row, shape)) blocks[shape] = set.GetSubSetArray(BlockSlots.RowFor(row, shape))[shape];
                }
            }
        }

        // The game takes one mesh and one material from each block.
        private static GameObject Block(GameObject parent, Mesh mesh, Material material)
        {
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var block = new GameObject(mesh.name);
            block.transform.SetParent(parent.transform, false);
            block.AddComponent<MeshFilter>().sharedMesh = mesh;
            block.AddComponent<MeshRenderer>().sharedMaterial = material;
            return block;
        }

        // The entry "anchors" of station.json: a list of places for each block. Null without the file.
        private static Dictionary<string, object> ReadPlaces(string folder)
        {
            string file = folder == null ? null : Path.Combine(folder, "station.json");
            if (file == null || !File.Exists(file)) return null;
            var json = (Dictionary<string, object>)Json.Parse(File.ReadAllText(file));
            return json.TryGetValue("anchors", out object anchors) ? (Dictionary<string, object>)anchors : null;
        }

        // The places for the sign and the things on the roof. Without own ones the sign is where the police has it.
        private static void AddPlaces(GameObject block, string name, Dictionary<string, object> own, GameObject police)
        {
            PropGatherer places = block.AddComponent<PropGatherer>();
            if (own != null)
            {
                if (!own.TryGetValue(name, out object list)) return;
                foreach (Dictionary<string, object> place in (List<object>)list)
                {
                    var at = (List<object>)place["position"];
                    places.props.Add(new PropUnit
                    {
                        position = new Vector3(Convert.ToSingle(at[0]), Convert.ToSingle(at[1]), Convert.ToSingle(at[2])),
                        rotationY = Convert.ToSingle(place["rotationY"]),
                        propType = (PropType)Enum.Parse(typeof(PropType), (string)place["type"]),
                        space = Convert.ToInt32(place["space"]),
                    });
                }
                return;
            }
            if (police == null || !police.TryGetComponent(out PropGatherer source)) return;
            foreach (PropUnit prop in source.props)
            {
                if (prop.propType != PropType.BrandSign) continue;
                places.props.Add(new PropUnit { position = prop.position, rotationY = prop.rotationY, propType = prop.propType, space = prop.space });
            }
        }

        // ---------- material: the same steps as the game does for the building of a mod ----------

        private static Material MakeMaterial(Material source, string folder)
        {
            var material = new Material(source) { name = "Fire station", hideFlags = HideFlags.DontUnloadUnusedAsset };
            made.Add(material);
            material.SetTexture("_BaseColorMap", folder == null ? PlainPicture() : Keep(ModelFiles.Picture(Path.Combine(folder, "albedo.png"), false)));
            material.SetTexture("_NormalMap", Optional(folder, "normal.png") ?? Texture2D.normalTexture);
            material.SetTexture("_MaskMap", Optional(folder, "mask.png") ?? SGModBuildingCategory.NeutralMask());
            material.SetTexture("_TintMask", Optional(folder, "tint.png") ?? Texture2D.blackTexture);
            SetNumber(material, "_NormalScale", 1f);
            foreach (string map in new[] { "_MetallicRemap", "_AORemap", "_SmoothnessRemap" })
            {
                SetNumber(material, map + "Min", 0f);
                SetNumber(material, map + "Max", 1f);
            }
            NoWindowLights(material);
            return material;
        }

        // At night the game lights the windows of a building: they are in the lower right quarter of its picture. Ours has walls and
        // floors there, and the copy of the police material brings the setting and perhaps a light map.
        private static void NoWindowLights(Material material)
        {
            if (material.HasProperty("_WindowGrid")) material.SetVector("_WindowGrid", Vector4.zero);
            foreach (string map in new[] { "_EmissionMap", "_EmissiveColorMap" })
            {
                if (material.HasProperty(map)) material.SetTexture(map, Texture2D.blackTexture);
            }
        }

        private static void SetNumber(Material material, string name, float value)
        {
            if (material.HasProperty(name)) material.SetFloat(name, value);
        }

        private static Texture2D Optional(string folder, string name)
        {
            string file = folder == null ? null : Path.Combine(folder, name);
            return file != null && File.Exists(file) ? Keep(ModelFiles.Picture(file, true)) : null;
        }

        private static Texture2D PlainPicture()
        {
            var texture = new Texture2D(PlainBlocks.PictureSize, PlainBlocks.PictureSize, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixelData(PlainBlocks.Picture(), 0);
            texture.Apply(true, true);
            return Keep(texture);
        }

        private static Texture2D Keep(Texture2D texture)
        {
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            made.Add(texture);
            return texture;
        }
    }
}
