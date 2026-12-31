using System;
using System.IO;
using FireDepartment.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FireDepartment.Game
{
    /// <summary>
    /// Draws the squares of <see cref="BlastShape"/> with our own picture, Images/blast.png, in the way of the water of the trucks: meshes
    /// of squares with the shader HDRP/Unlit. That shader takes no light and no exposure: a colour of the picture stays that colour, by day and at
    /// night. One mesh for each layer: the smoke behind, the fire, the smoke in front. Fixed arrays: no new memory in a frame.
    /// </summary>
    internal sealed class BlastPicture
    {
        private const string PictureFile = "blast.png";
        private const int CellsInRow = 8;
        private const float Border = 0.5f / 256f; // half a point of a cell: the next cell does not show at the edge
        private const float AboveGround = 0.15f;
        private const float Reach = 90f; // metres around the middle where a square can be

        // Unlit smoke does not get darker in the evening by itself: this share of its colour at dusk, and again at night.
        private const float AtDusk = 0.5f, AtNight = 0.7f;

        private static Texture2D texture;
        private static Material smokeMaterial, fireMaterial;

        private readonly Layer[] layers = new Layer[3]; // by BlastLayer

        internal BlastPicture()
        {
            Load();
            for (int i = 0; i < layers.Length; i++)
            {
                var layer = (BlastLayer)i;
                layers[i] = new Layer("Explosion " + layer, layer == BlastLayer.Fire ? fireMaterial : smokeMaterial, RoomOf(layer), i + 1);
            }
        }

        /// <summary>
        /// Reads the picture and makes the materials, one time for the whole launch. Called when the mod starts, so that the first explosion
        /// does not wait for the file.
        /// </summary>
        internal static void Load()
        {
            if (texture == null) texture = ModelFiles.Picture(Path.Combine(Settings.Folder, "Images", PictureFile), false);
            if (smokeMaterial == null) smokeMaterial = Transparent("Explosion smoke");
            if (fireMaterial == null) fireMaterial = Transparent("Explosion fire");
        }

        // The most squares of a layer.
        private static int RoomOf(BlastLayer layer)
        {
            switch (layer)
            {
                case BlastLayer.Back: return BlastShape.DustSquares + BlastShape.SmokeSquares;
                case BlastLayer.Fire: return BlastShape.FireSquares + BlastShape.GlowSquares + BlastShape.DebrisSquares;
                default: return BlastShape.StemSquares + BlastShape.DebrisSquares;
            }
        }

        /// <summary>The picture of this frame.</summary>
        /// <param name="squares">Sorted by layer, see <see cref="BlastShape.Fill"/>.</param>
        /// <param name="count">How many there are.</param>
        /// <param name="middle">The middle of the explosion at the ground.</param>
        /// <param name="view">The camera.</param>
        /// <param name="seconds">Game seconds since the start.</param>
        internal void Show(BlastSquare[] squares, int count, Vector3 middle, Transform view, double seconds)
        {
            float light = Mathf.Lerp(1f, AtDusk, Daylight.Dusk) * Mathf.Lerp(1f, AtNight, Daylight.Night);
            float fire = (float)BlastShape.FireLight(seconds);
            smokeMaterial.SetColor("_UnlitColor", new Color(light, light, light, (float)BlastShape.SmokeOpacity(seconds)));
            fireMaterial.SetColor("_UnlitColor", new Color(fire, fire, fire, 1f));

            Vector3 eye = view.position, right = view.right, up = view.up;
            for (int i = 0; i < layers.Length; i++) layers[i].Begin();
            for (int i = 0; i < count; i++) layers[(int)squares[i].Layer].Add(squares[i], middle, eye, right, up);
            for (int i = 0; i < layers.Length; i++) layers[i].Send(middle);
        }

        internal void Hide()
        {
            for (int i = 0; i < layers.Length; i++) layers[i].Hide();
        }

        internal void Destroy()
        {
            for (int i = 0; i < layers.Length; i++) layers[i].Destroy();
        }

        // As the water of the trucks: seen from both sides, mixed with what is behind it by the opacity of the picture.
        private static Material Transparent(string name)
        {
            Shader unlit = TruckModel.FindShader("HDRP/Unlit") ?? throw new InvalidOperationException("The shader HDRP/Unlit is not in the game.");
            var material = new Material(unlit) { name = name };
            material.SetTexture("_UnlitColorMap", texture);
            material.SetFloat("_DoubleSidedEnable", 1f);
            material.SetFloat("_SurfaceType", 1f);
            material.SetFloat("_BlendMode", 0f);
            HDMaterial.ValidateMaterial(material);
            return material;
        }

        /// <summary>One mesh of squares that all get a new place and a new cell in each frame.</summary>
        private sealed class Layer
        {
            private const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

            private readonly Vector3[] corners;
            private readonly Vector2[] uv;
            private readonly GameObject host;
            private readonly Mesh mesh;
            private int count;

            internal Layer(string name, Material material, int room, int priority)
            {
                corners = new Vector3[room * 4];
                uv = new Vector2[room * 4];
                var index = new int[room * 6];
                for (int i = 0; i < room; i++)
                {
                    int p = i * 4, t = i * 6;
                    index[t] = p;
                    index[t + 1] = index[t + 4] = p + 1;
                    index[t + 2] = index[t + 3] = p + 2;
                    index[t + 5] = p + 3;
                }
                mesh = new Mesh { name = name };
                mesh.MarkDynamic();
                mesh.vertices = corners;
                mesh.uv = uv;
                mesh.triangles = index;

                host = new GameObject(name);
                host.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = host.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.rendererPriority = priority; // the layers in their order, in front of the smoke of the fires (0)
                host.SetActive(false);
            }

            internal void Begin() => count = 0;

            internal void Add(in BlastSquare square, Vector3 middle, Vector3 eye, Vector3 right, Vector3 up)
            {
                int p = count++ * 4;
                var at = new Vector3(middle.x + square.X, middle.y + square.Y, middle.z + square.Z);
                float half = square.Half;
                if (square.Pull > 0f)
                {
                    // Nearer to the camera and smaller: the same picture, but the roof does not cut it.
                    Vector3 way = at - eye;
                    float share = Mathf.Max(0.5f, 1f - square.Pull / Mathf.Max(1f, way.magnitude));
                    at = eye + way * share;
                    half *= share;
                }
                float cos = Mathf.Cos(square.Turn) * half, sin = Mathf.Sin(square.Turn) * half;
                Vector3 x = right * cos + up * sin, y = up * cos - right * sin;
                corners[p] = at - x - y;
                corners[p + 1] = at + x - y;
                corners[p + 2] = at - x + y;
                corners[p + 3] = at + x + y;
                if (square.OnGround)
                {
                    for (int i = p; i < p + 4; i++) corners[i] = OverGround(corners[i], eye, middle.y + AboveGround);
                }

                int row = square.Cell / CellsInRow, column = square.Cell % CellsInRow;
                const float Side = 1f / CellsInRow;
                float left = (column + Border) * Side, rightSide = (column + 1 - Border) * Side;
                float top = 1f - (row + Border) * Side, bottom = 1f - (row + 1 - Border) * Side; // the first row is at the top of the file
                if (square.Mirrored) (left, rightSide) = (rightSide, left);
                uv[p] = new Vector2(left, bottom);
                uv[p + 1] = new Vector2(rightSide, bottom);
                uv[p + 2] = new Vector2(left, top);
                uv[p + 3] = new Vector2(rightSide, top);
            }

            // A corner below the ground goes along the line to the camera until it is above it: it stays at its place in the picture.
            private static Vector3 OverGround(Vector3 corner, Vector3 eye, float ground)
            {
                if (corner.y >= ground || eye.y <= ground + 1f) return corner;
                return Vector3.Lerp(corner, eye, (ground - corner.y) / (eye.y - corner.y));
            }

            internal void Send(Vector3 middle)
            {
                bool any = count > 0;
                if (host.activeSelf != any) host.SetActive(any);
                if (!any) return;
                // The squares that are not used now: all corners at one point, so nothing is drawn.
                for (int i = count * 4; i < corners.Length; i++) corners[i] = middle;
                mesh.SetVertices(corners, 0, corners.Length, Fast);
                mesh.SetUVs(0, uv, 0, uv.Length, Fast);
                mesh.bounds = new Bounds(middle, Vector3.one * (2f * Reach));
            }

            internal void Hide()
            {
                if (host != null && host.activeSelf) host.SetActive(false);
            }

            internal void Destroy()
            {
                UnityEngine.Object.Destroy(mesh);
                if (host != null) UnityEngine.Object.Destroy(host);
            }
        }
    }
}
