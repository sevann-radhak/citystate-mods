using System;
using System.Collections.Generic;
using CityAdvisor.src.Core.Coverage;
using CityAdvisor.src.Core.Drawing;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The soft 400 m rings. Own materials (clones of the game's overlay shader) with their own opacity, so
    /// the ring strength is real: the game's shared material fixes its opacity at 0.9, which made the rings solid.
    /// One fill and one edge mesh for all buildings, rebuilt only when the set changes, drawn every frame.
    /// The vertex layout follows SGModDraw, because the shader (LineRenderer style) reads it:
    /// uv = (distance along the line, 0 or 1 across it) and tangent = direction of the line.
    /// 2.2.1: the vertices follow the ground (GroundGrid), so a slope does not cut the area.
    /// </summary>
    public sealed class RingRenderer
    {
        private const int DiscSegments = 48;
        private const int DiscRings = 10;      // One ring every 40 m of the 400 m area, so the disc follows the slope
        private const int EdgeSegments = 96;
        private const float EdgeWidth = 3f;
        private const float Lift = 3f;

        /// <summary>A faint ring (closed building): its share of the fill and edge opacity. At the default strength: fill 0.02, edge 0.25.</summary>
        private const float FaintFill = 0.25f, FaintEdge = 0.78f;
        private static readonly float Radius = CoverageThresholds.FreeDistanceMeters;

        /// <summary>The ground under the rings. Its heights are read once and kept until <see cref="GroundChanged"/>.</summary>
        private readonly GroundGrid ground = new(SampleGround);

        private Material fillMat, edgeMat, previewMat;
        private Mesh fillMesh, edgeMesh, previewMesh;
        private bool warnedNoShader;
        private float opacity = 0.08f;
        private string pendingDrawLog;

        /// <summary>The list the current meshes were built from, and the ground version they were built on. Null: no meshes.</summary>
        private List<(Vector3 Centre, Color Colour, bool Faint)> builtRings;
        private int builtGroundVersion = -1;
        private bool groundLogged;

        /// <summary>True when the shader was found and the materials exist.</summary>
        public bool IsCreated => fillMat != null;

        /// <summary>Number of building rings in the current mesh.</summary>
        public int Count { get; private set; }

        /// <summary>Edge opacity used with the current fill opacity (for the log).</summary>
        public float EdgeOpacity => EdgeFor(opacity);

        /// <summary>The line "Rings drawn: ..." once, after the first frame that drew the meshes. Null otherwise.</summary>
        public string TakeDrawLog()
        {
            string line = pendingDrawLog;
            pendingDrawLog = null;
            return line;
        }

        /// <summary>The ground changed (a new city, or a tool moved earth): the next Build reads the heights again.</summary>
        public void GroundChanged() => ground.Clear();

        public void Create()
        {
            Destroy();

            // Built-in vertex-colour shader with alpha blending: the colour alpha is the strength. It ships in every
            // build, so the rings do not depend on the game's overlay shader, which hid them.
            Shader colored = Shader.Find("Hidden/Internal-Colored");
            if (colored != null)
            {
                fillMat = NewColoredMaterial(colored);
                edgeMat = NewColoredMaterial(colored);
                previewMat = NewColoredMaterial(colored);
                coloredMode = true;
                Debug.Log("City Advisor: rings use Hidden/Internal-Colored.");
            }
            else
            {
                Material source = Assets._ != null ? Assets._.tunnelGuide : null;
                if (source == null)
                {
                    if (!warnedNoShader)
                    {
                        warnedNoShader = true;
                        Debug.LogWarning("City Advisor: no shader for the rings, they are not drawn.");
                    }
                    return;
                }

                fillMat = new Material(source);
                edgeMat = new Material(source);
                previewMat = new Material(source);
                coloredMode = false;
                Debug.Log("City Advisor: rings use the game overlay shader (fallback).");
            }
            SetOpacity(opacity);
        }

        /// <summary>True when the rings use the vertex-colour shader (alpha = strength).</summary>
        private bool coloredMode;

        private static Material NewColoredMaterial(Shader shader)
        {
            var mat = new Material(shader)
            {
                renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent,
            };
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.SetInt("_ZWrite", 0);
            mat.color = Color.white;
            return mat;
        }

        /// <summary>Sets the fill strength (0.02 .. 0.30). Only the material values change: no rebuild.</summary>
        public void SetOpacity(float value)
        {
            opacity = Mathf.Clamp(value, 0.02f, 0.30f);
            if (fillMat == null)
            {
                return;
            }
            if (coloredMode)
            {
                SetAlpha(fillMat, opacity);
                SetAlpha(edgeMat, EdgeFor(opacity));
                SetAlpha(previewMat, opacity * 1.5f);
                return;
            }
            SetFloats(fillMat, opacity, 0f, 1f, 0f);
            SetFloats(edgeMat, EdgeFor(opacity), 0f, 1f, 2f);
            SetFloats(previewMat, opacity * 1.5f, 0f, 1f, 0f);
        }

        /// <summary>
        /// Rebuilds the meshes: one soft disc and one edge per building, in its colour. A faint ring is almost only its edge.
        /// 2.2.1: the same list on the same ground keeps the meshes (the view redraws often; a rebuild costs about ten times more vertices than before).
        /// </summary>
        public void Build(IReadOnlyList<(Vector3 Centre, Color Colour, bool Faint)> rings)
        {
            if (rings != null && builtRings != null && builtGroundVersion == ground.Version && SameRings(builtRings, rings))
            {
                return;
            }

            ClearMeshes();
            Count = rings?.Count ?? 0;
            if (fillMat == null || rings == null || rings.Count == 0)
            {
                return;
            }

            MeshData fill = TryGroundMesh((d, g) =>
            {
                foreach ((Vector3 centre, Color colour, bool faint) in rings)
                {
                    // The vertex alpha multiplies the opacity of the material.
                    Color inside = colour;
                    inside.a = faint ? FaintFill : 1f;
                    AddDisc(d, centre, Radius, inside, g);
                }
            });
            MeshData edge = TryGroundMesh((d, g) =>
            {
                foreach ((Vector3 centre, Color colour, bool faint) in rings)
                {
                    Color outline = colour;
                    outline.a = faint ? FaintEdge : 1f;
                    AddAnnulus(d, centre, Radius - EdgeWidth / 2f, Radius + EdgeWidth / 2f, outline, g);
                }
            });

            fillMesh = fill.ToMesh();
            edgeMesh = edge.ToMesh();
            builtRings = new List<(Vector3 Centre, Color Colour, bool Faint)>(rings);
            builtGroundVersion = ground.Version;
        }

        /// <summary>The preview ring of a planned site: one soft disc at 1.5 times the fill strength.</summary>
        public void SetPreview(bool show, Vector3 centre, Color colour)
        {
            Destroy(ref previewMesh);
            if (!show || previewMat == null)
            {
                return;
            }

            colour.a = 1f;
            previewMesh = TryGroundMesh((d, g) => AddDisc(d, centre, Radius, colour, g)).ToMesh();
        }

        /// <summary>Draws the meshes for this frame. Call from LateUpdate.</summary>
        public void Draw(Camera cam)
        {
            if (cam == null)
            {
                return;
            }

            int drawn = 0;
            drawn += Draw(fillMat, fillMesh, cam);
            drawn += Draw(edgeMat, edgeMesh, cam);
            drawn += Draw(previewMat, previewMesh, cam);
            if (drawn > 0 && pendingDrawLog == null && !loggedDraw)
            {
                loggedDraw = true;
                pendingDrawLog = "Rings drawn: " + drawn + " meshes, fill=" + opacity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                    + " edge=" + EdgeOpacity.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        private bool loggedDraw;

        public void ClearMeshes()
        {
            Destroy(ref fillMesh);
            Destroy(ref edgeMesh);
            builtRings = null;
            Count = 0;
        }

        public void Destroy()
        {
            ClearMeshes();
            Destroy(ref previewMesh);
            DestroyMaterial(ref fillMat);
            DestroyMaterial(ref edgeMat);
            DestroyMaterial(ref previewMat);
        }

        private int Draw(Material mat, Mesh mesh, Camera cam)
        {
            if (mat == null || mesh == null)
            {
                return 0;
            }
            var parameters = new RenderParams(mat)
            {
                camera = cam,
                worldBounds = mesh.bounds,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderMesh(parameters, mesh, 0, Matrix4x4.identity);
            return 1;
        }

        /// <summary>The edge is a little stronger than the fill, but never above 0.35.</summary>
        private static float EdgeFor(float fill)
        {
            return Mathf.Min(0.35f, fill * 4f);
        }

        /// <summary>The ground height at (x, z): the game's terrain, never below the sea. Throws when the game has no terrain yet.</summary>
        private static float SampleGround(float x, float z)
        {
            float height = Raycaster._.GetTerrainHeightAt(new Vector3(x, 0f, z));
            return Mathf.Max(height, FloraMatrix.oceanLevel);
        }

        /// <summary>
        /// Builds a mesh on the ground. If the game's terrain cannot be read, the mesh is built flat (at the building's height), as before
        /// 2.2.1, and one line is logged.
        /// </summary>
        private MeshData TryGroundMesh(Action<MeshData, GroundGrid> build)
        {
            try
            {
                var data = new MeshData();
                build(data, ground);
                return data;
            }
            catch (Exception e)
            {
                if (!groundLogged)
                {
                    groundLogged = true;
                    Debug.LogWarning("City Advisor: the ground under the rings could not be read, they are drawn flat: " + e.Message);
                }
                var flat = new MeshData();
                build(flat, null);
                return flat;
            }
        }

        private static bool SameRings(List<(Vector3 Centre, Color Colour, bool Faint)> built, IReadOnlyList<(Vector3 Centre, Color Colour, bool Faint)> rings)
        {
            if (built.Count != rings.Count)
            {
                return false;
            }
            for (int i = 0; i < built.Count; i++)
            {
                if (built[i].Centre != rings[i].Centre || built[i].Colour != rings[i].Colour || built[i].Faint != rings[i].Faint)
                {
                    return false;
                }
            }
            return true;
        }

        private static void SetAlpha(Material mat, float alpha)
        {
            if (mat != null)
            {
                Color c = mat.color;
                c.a = alpha;
                mat.color = c;
            }
        }

        private static void SetFloats(Material mat, float alpha, float pulse, float width, float minPixels)
        {
            SetFloat(mat, "_Opacity", alpha);
            SetFloat(mat, "_HiddenOpacity", alpha * 0.5f);
            SetFloat(mat, "_PulseStrength", pulse);
            SetFloat(mat, "_Width", width);
            SetFloat(mat, "_MinPixels", minPixels);
        }

        private static void SetFloat(Material mat, string name, float value)
        {
            if (mat != null && mat.HasProperty(name))
            {
                mat.SetFloat(name, value);
            }
        }

        /// <summary>
        /// A vertex at (dx, dz) from the centre of a building, on the ground (or at the building's height when <paramref name="ground"/> is null),
        /// lifted above the ground by <see cref="Lift"/>.
        /// </summary>
        private static Vector3 Point(Vector3 centre, float dx, float dz, GroundGrid ground)
        {
            float x = centre.x + dx, z = centre.z + dz;
            float y = ground != null ? ground.HeightAt(x, z) : centre.y;
            return new Vector3(x, y + Lift, z);
        }

        /// <summary>A disc as concentric fans: the centre, then DiscRings rings of DiscSegments. uv.y = 0.5 everywhere (the middle of the line), tangent = direction of the circle.</summary>
        private static void AddDisc(MeshData d, Vector3 centre, float radius, Color colour, GroundGrid ground)
        {
            int start = d.Count;
            d.Add(Point(centre, 0f, 0f, ground), colour, new Vector2(0f, 0.5f), new Vector4(1f, 0f, 0f, 1f));
            for (int ring = 1; ring <= DiscRings; ring++)
            {
                float r = radius * ring / DiscRings;
                for (int k = 0; k <= DiscSegments; k++)
                {
                    float a = Mathf.PI * 2f * k / DiscSegments;
                    d.Add(Point(centre, Mathf.Cos(a) * r, Mathf.Sin(a) * r, ground), colour,
                        new Vector2(0f, 0.5f), CircleTangent(a));
                }
            }
            for (int k = 0; k < DiscSegments; k++)
            {
                d.Triangle(start, start + 1 + k, start + 2 + k);
            }
            for (int ring = 1; ring < DiscRings; ring++)
            {
                int inner = start + 1 + ((ring - 1) * (DiscSegments + 1));
                int outer = inner + DiscSegments + 1;
                for (int k = 0; k < DiscSegments; k++)
                {
                    d.Triangle(inner + k, outer + k, outer + k + 1);
                    d.Triangle(inner + k, outer + k + 1, inner + k + 1);
                }
            }
        }

        /// <summary>A ring band. Inner vertices uv.y = 0, outer uv.y = 1, uv.x = arc length from the start.</summary>
        private static void AddAnnulus(MeshData d, Vector3 centre, float inner, float outer, Color colour, GroundGrid ground)
        {
            int start = d.Count;
            for (int k = 0; k <= EdgeSegments; k++)
            {
                float a = Mathf.PI * 2f * k / EdgeSegments;
                Vector3 dir = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float along = a * Radius;
                Vector4 tangent = CircleTangent(a);
                d.Add(Point(centre, dir.x * inner, dir.z * inner, ground), colour, new Vector2(along, 0f), tangent);
                d.Add(Point(centre, dir.x * outer, dir.z * outer, ground), colour, new Vector2(along, 1f), tangent);
            }
            for (int k = 0; k < EdgeSegments; k++)
            {
                int i0 = start + 2 * k, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
                d.Triangle(i0, i1, i3);
                d.Triangle(i0, i3, i2);
            }
        }

        /// <summary>Unit tangent of the circle at angle a, as the shader expects it (w = 1).</summary>
        private static Vector4 CircleTangent(float a)
        {
            return new Vector4(-Mathf.Sin(a), 0f, Mathf.Cos(a), 1f);
        }

        /// <summary>Vertex data of one mesh: positions, colours, uvs, tangents and triangles.</summary>
        private sealed class MeshData
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Color> colours = new();
            private readonly List<Vector2> uvs = new();
            private readonly List<Vector4> tangents = new();
            private readonly List<int> triangles = new();

            public int Count => vertices.Count;

            public void Add(Vector3 position, Color colour, Vector2 uv, Vector4 tangent)
            {
                vertices.Add(position);
                colours.Add(colour);
                uvs.Add(uv);
                tangents.Add(tangent);
            }

            public void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }

            public Mesh ToMesh()
            {
                if (vertices.Count == 0)
                {
                    return null;
                }

                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                var normals = new Vector3[vertices.Count];
                for (int i = 0; i < normals.Length; i++)
                {
                    normals[i] = Vector3.up;
                }
                mesh.SetVertices(vertices);
                mesh.SetColors(colours);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTangents(tangents);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static void Destroy(ref Mesh mesh)
        {
            if (mesh != null)
            {
                UnityEngine.Object.Destroy(mesh);
                mesh = null;
            }
        }

        private static void DestroyMaterial(ref Material mat)
        {
            if (mat != null)
            {
                UnityEngine.Object.Destroy(mat);
                mat = null;
            }
        }
    }
}
