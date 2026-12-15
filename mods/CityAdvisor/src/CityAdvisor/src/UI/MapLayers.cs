using CityAdvisor.src.Core.Outcomes;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Analysis;
using CityAdvisor.src.Core.Transit;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityAdvisor.src.UI
{
    /// <summary>
    /// The map layers of v8.2, drawn as our own meshes (vertex colours with their own opacity, like the rings; the
    /// game's SGModDraw is too opaque): transit lines and stops, the nature sources and the homes with
    /// little nature. Each mesh is rebuilt only when its content changes and drawn every frame. Safe before Create.
    /// </summary>
    public sealed class MapLayers
    {
        public const float LineWidth = 4f;
        public const float HighlightWidth = 8f;
        public const float LineOpacity = 0.8f;
        public const float StopSize = 9f;
        public const float HomeSize = 9f;

        private const float LineLift = 1.2f;
        private const float StopLift = 1.6f;
        private const float NatureLift = 1.0f;

        private Material groundMat;
        private readonly LayerMesh lines = new(), nature = new(), health = new();
        private string linesKey, natureKey, healthKey;

        // The last nature content, so the dots can be rebuilt at another size when the camera height changes.
        private IReadOnlyList<NatureSource> natureSources = new NatureSource[0];
        private IReadOnlyList<(NatureLot Lot, NatureBand Band)> natureHomes = new (NatureLot, NatureBand)[0];
        private bool natureShowSources, natureShowHomes, natureOn;
        private float natureZoom = 1f;

        // Strong green with a dark green edge: it reads on grass and trees, also from far.
        private static readonly Color NatureFill = new(0.36f, 1f, 0.22f, 0.95f);
        private static readonly Color NatureEdge = new(0.02f, 0.22f, 0.06f, 0.9f);

        public bool IsCreated => groundMat != null;

        public void Create()
        {
            Destroy();
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                Debug.LogWarning("City Advisor: no shader for the map layers, they are not drawn.");
                return;
            }

            groundMat = NewMaterial(shader, CompareFunction.LessEqual);
        }

        public void Destroy()
        {
            ClearTransit();
            ClearNature();
            ClearHealth();
            DestroyMaterial(ref groundMat);
        }

        /// <summary>Lines and stops of the shown modes. Rebuilt only when a route, a choice or the highlight changes.</summary>
        public void ShowLines(IReadOnlyList<TransitLine> shown, System.Func<TransitMode, TransitLayerSettings> settingsOf, int highlightId)
        {
            string key = string.Join("|", shown.Select(l =>
            {
                TransitLayerSettings s = settingsOf(l.Mode);
                return l.ShapeKey + (s.showLines ? "L" : "") + (s.showStops ? "S" : "") + (l.Id == highlightId ? "H" : "");
            }));
            if (key == linesKey && lines.HasMesh)
            {
                return;
            }

            linesKey = key;
            var b = new MeshBuilder();
            foreach (TransitLine line in shown)
            {
                if (settingsOf(line.Mode).showLines)
                {
                    float width = line.Id == highlightId ? HighlightWidth : LineWidth;
                    b.Polyline(line.Points, width, ColourOf(line, LineOpacity), LineLift);
                }
            }

            // One disc per stop place: a stop shared by lines is drawn once, in the colour of the first line.
            HashSet<(int, int)> placed = new();
            foreach (TransitLine line in shown)
            {
                if (!settingsOf(line.Mode).showStops)
                {
                    continue;
                }

                foreach (MapPoint stop in line.Stops)
                {
                    if (placed.Add(((int)Mathf.Round(stop.X), (int)Mathf.Round(stop.Z))))
                    {
                        Vector3 at = new(stop.X, stop.Y + StopLift, stop.Z);
                        b.Disc(at, StopSize / 2f, Color.white);
                        b.Disc(at + (Vector3.up * 0.05f), (StopSize / 2f) - 0.9f, ColourOf(line, 1f));
                    }
                }
            }
            lines.Set(b);
        }

        public void ClearTransit()
        {
            lines.Clear();
            linesKey = null;
        }

        /// <summary>Green dots on the nature sources (size by weight) and a red or gold disc on the homes with little nature.</summary>
        public void ShowNature(IReadOnlyList<NatureSource> sources, IReadOnlyList<(NatureLot Lot, NatureBand Band)> homes,
            bool showSources, bool showHomes)
        {
            natureSources = sources ?? new NatureSource[0];
            natureHomes = homes ?? new (NatureLot, NatureBand)[0];
            natureShowSources = showSources;
            natureShowHomes = showHomes;
            natureOn = true;
            BuildNature();
        }

        /// <summary>Rebuilds the nature mesh when its content or the zoom step changed.</summary>
        private void BuildNature()
        {
            IReadOnlyList<NatureSource> sources = natureSources;
            IReadOnlyList<(NatureLot Lot, NatureBand Band)> homes = natureHomes;
            bool showSources = natureShowSources, showHomes = natureShowHomes;
            string key = (showSources ? sources.Count + ":" + sources.Sum(s => s.Weight).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "-") + "/"
                + (showHomes ? homes.Count + ":" + (homes.Count > 0 ? homes[0].Lot.LotIndex : -1) : "-")
                + "@" + natureZoom.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            if (key == natureKey && nature.HasMesh)
            {
                return;
            }

            natureKey = key;
            var b = new MeshBuilder();
            if (showSources)
            {
                foreach (NatureSource s in sources)
                {
                    // 5 m for a normal item; heavy items, merged cells and a far camera make it bigger (NatureLayer.DotSize).
                    float radius = NatureLayer.DotSize(s.Weight, natureZoom) / 2f;
                    Vector3 at = new(s.X, s.Y + NatureLift, s.Z);
                    b.Disc(at, radius + 0.8f * natureZoom, NatureEdge, 8);
                    b.Disc(at + (Vector3.up * 0.05f), radius, NatureFill, 8);
                }
            }
            if (showHomes)
            {
                foreach ((NatureLot lot, NatureBand band) in homes)
                {
                    Color c = band == NatureBand.Low ? Palette.MapRed : Palette.MapGold;
                    c.a = 0.85f;
                    Vector3 at = new(lot.X, lot.Y + NatureLift + 0.3f, lot.Z);
                    b.Disc(at, HomeSize / 2f, Color.white, 16);
                    b.Disc(at + (Vector3.up * 0.05f), (HomeSize / 2f) - 1f, c, 16);
                }
            }
            nature.Set(b);
        }

        public void ClearNature()
        {
            nature.Clear();
            natureKey = null;
            natureOn = false;
            natureSources = new NatureSource[0];
            natureHomes = new (NatureLot, NatureBand)[0];
        }

        /// <summary>The dots grow with the camera height: rebuilds them when the zoom step changes.</summary>
        private void FollowZoom(Camera cam)
        {
            if (!natureOn || !natureShowSources || natureSources.Count == 0)
            {
                return;
            }

            float ground = natureSources[0].Y;
            float zoom = NatureLayer.ZoomScale(cam.transform.position.y - ground);
            if (!Mathf.Approximately(zoom, natureZoom))
            {
                natureZoom = zoom;
                BuildNature();
            }
        }

        /// <summary>
        /// The homes at risk of the game's health alert (SPEC v8.3): red critical, amber warning, blue watch, the same
        /// discs as the homes with little nature. Rebuilt only when the homes change.
        /// </summary>
        public void ShowHealth(IReadOnlyList<HomeAtRisk> homes)
        {
            string key = homes.Count + ":" + (homes.Count > 0 ? homes[0].Home.LotIndex + ":" + homes[homes.Count - 1].Home.LotIndex + ":" + (int)homes[0].Level : "-");
            if (key == healthKey && health.HasMesh)
            {
                return;
            }

            healthKey = key;
            var b = new MeshBuilder();
            foreach (HomeAtRisk h in homes)
            {
                Color c = h.Level == Severity.Critical ? Palette.MapRed : h.Level == Severity.Warning ? Palette.ChipWarning : Palette.ChipWatch;
                c.a = 0.85f;
                Vector3 at = new(h.Home.X, h.Home.Y + NatureLift + 0.3f, h.Home.Z);
                b.Disc(at, HomeSize / 2f, Color.white, 16);
                b.Disc(at + (Vector3.up * 0.05f), (HomeSize / 2f) - 1f, c, 16);
            }
            health.Set(b);
        }

        public void ClearHealth()
        {
            health.Clear();
            healthKey = null;
        }

        /// <summary>Draws the meshes for this frame. Call from LateUpdate.</summary>
        public void Draw(Camera cam)
        {
            if (cam == null || groundMat == null)
            {
                return;
            }

            FollowZoom(cam);
            nature.Draw(groundMat, cam);
            health.Draw(groundMat, cam);
            lines.Draw(groundMat, cam);
        }

        private static Color ColourOf(TransitLine line, float alpha)
        {
            return new Color(line.R, line.G, line.B, alpha);
        }

        private static Material NewMaterial(Shader shader, CompareFunction zTest)
        {
            var mat = new Material(shader) { renderQueue = (int)RenderQueue.Transparent };
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_Cull", (int)CullMode.Off);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_ZTest", (int)zTest);
            mat.color = Color.white;
            return mat;
        }

        private static void DestroyMaterial(ref Material mat)
        {
            if (mat != null)
            {
                Object.Destroy(mat);
                mat = null;
            }
        }

        /// <summary>One mesh and its bounds.</summary>
        private sealed class LayerMesh
        {
            private Mesh mesh;
            private Bounds bounds;

            public bool HasMesh => mesh != null;

            public void Set(MeshBuilder builder)
            {
                Clear();
                mesh = builder.ToMesh(out bounds);
            }

            public void Clear()
            {
                if (mesh != null)
                {
                    Object.Destroy(mesh);
                    mesh = null;
                }
            }

            public void Draw(Material mat, Camera cam)
            {
                if (mesh == null)
                {
                    return;
                }

                var parameters = new RenderParams(mat)
                {
                    camera = cam,
                    worldBounds = bounds,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                };
                Graphics.RenderMesh(parameters, mesh, 0, Matrix4x4.identity);
            }
        }

        /// <summary>Flat shapes on the ground: discs and wide polylines with mitred joints.</summary>
        private sealed class MeshBuilder
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Color> colours = new();
            private readonly List<int> triangles = new();

            public void Disc(Vector3 centre, float radius, Color colour, int segments = 16)
            {
                int start = vertices.Count;
                vertices.Add(centre);
                colours.Add(colour);
                for (int k = 0; k <= segments; k++)
                {
                    float a = Mathf.PI * 2f * k / segments;
                    vertices.Add(centre + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                    colours.Add(colour);
                }
                for (int k = 0; k < segments; k++)
                {
                    triangles.Add(start);
                    triangles.Add(start + 1 + k);
                    triangles.Add(start + 2 + k);
                }
            }

            public void Polyline(IReadOnlyList<MapPoint> points, float width, Color colour, float lift)
            {
                if (points == null || points.Count < 2)
                {
                    return;
                }

                float half = width / 2f;
                int start = vertices.Count;
                for (int i = 0; i < points.Count; i++)
                {
                    Vector2 before = i > 0 ? Dir(points[i - 1], points[i]) : Dir(points[i], points[i + 1]);
                    Vector2 after = i < points.Count - 1 ? Dir(points[i], points[i + 1]) : before;
                    Vector2 normal = Normal(before) + Normal(after);
                    normal = normal.sqrMagnitude < 0.0001f ? Normal(after) : normal.normalized;
                    // Mitre: wider at a turn so the band keeps its width, at most twice (sharp turns).
                    float cos = Mathf.Max(0.5f, Vector2.Dot(normal, Normal(after)));
                    Vector3 offset = new Vector3(normal.x, 0f, normal.y) * (half / cos);
                    Vector3 p = new(points[i].X, points[i].Y + lift, points[i].Z);
                    vertices.Add(p + offset);
                    vertices.Add(p - offset);
                    colours.Add(colour);
                    colours.Add(colour);
                }
                for (int i = 0; i < points.Count - 1; i++)
                {
                    int a = start + (2 * i);
                    triangles.Add(a);
                    triangles.Add(a + 1);
                    triangles.Add(a + 3);
                    triangles.Add(a);
                    triangles.Add(a + 3);
                    triangles.Add(a + 2);
                }
            }

            private static Vector2 Dir(MapPoint a, MapPoint b)
            {
                Vector2 d = new(b.X - a.X, b.Z - a.Z);
                return d.sqrMagnitude < 0.0001f ? Vector2.right : d.normalized;
            }

            private static Vector2 Normal(Vector2 d)
            {
                return new Vector2(-d.y, d.x);
            }

            public Mesh ToMesh(out Bounds bounds)
            {
                bounds = default;
                if (vertices.Count == 0)
                {
                    return null;
                }

                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetColors(colours);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                bounds = mesh.bounds;
                bounds.Expand(50f);
                return mesh;
            }
        }
    }
}
