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
        public const float DimWidth = 3f;            // The other lines while one line is chosen
        public const float DimOpacity = 0.22f;
        public const float FocusWidth = 7f;          // The chosen line, over a white edge
        public const float FocusEdgeWidth = 12f;
        public const float ThinWidth = 2f;           // 2.3.0 §3.2: the chosen line while the lane editor is open (lanes are 3.5 m)
        public const float ThinEdgeWidth = 3.5f;
        public const float FocusStopSize = 13f;
        public const float LineOpacity = 0.8f;
        public const float StopSize = 9f;
        public const float HomeSize = 9f;

        private const float LineLift = 1.2f;
        private const float StopLift = 1.6f;
        private const float FocusLift = LineLift + 0.4f;
        private const float NatureLift = 1.0f;

        private Material groundMat;

        /// <summary>2.4.0: for the ferry lines. The game's water is transparent and drawn after groundMat, so it covered them.</summary>
        private Material waterMat;
        private const int OverWaterQueue = (int)RenderQueue.Transparent + 100;

        /// <summary>2.5.1: the discs of the cable car stations, drawn over the roofs (CompareFunction.Always): a station is seen from above.</summary>
        private Material overAllMat;
        private readonly LayerMesh lines = new(), ferryLines = new(), cableStops = new(), nature = new(), health = new(), route = new(), jams = new(), guides = new();
        private string linesKey, natureKey, healthKey;

        // The last nature content, so the dots can be rebuilt at another size when the camera height changes.
        private IReadOnlyList<NatureSource> natureSources = new NatureSource[0];
        private IReadOnlyList<(NatureLot Lot, NatureBand Band)> natureHomes = new (NatureLot, NatureBand)[0];
        private bool natureShowSources, natureShowHomes, natureOn;
        private IReadOnlyList<ParkSnapshot> natureParks = new ParkSnapshot[0];

        /// <summary>Most parks drawn on the Nature layer.</summary>
        public const int MaxParks = 200;

        /// <summary>Diameter of the disc of a park, in metres at the nearest zoom.</summary>
        public const float ParkMeters = 24f;
        private float natureZoom = 1f;

        // Strong green with a dark green edge: it reads on grass and trees, also from far.
        private static readonly Color NatureFill = new(0.36f, 1f, 0.22f, 0.95f);
        private static readonly Color NatureEdge = new(0.02f, 0.22f, 0.06f, 0.9f);
        private static readonly Color HomeEdge = new(0.1f, 0.08f, 0.05f, 0.9f);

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
            waterMat = NewMaterial(shader, CompareFunction.LessEqual);
            waterMat.renderQueue = OverWaterQueue;
            overAllMat = NewMaterial(shader, CompareFunction.Always);
            overAllMat.renderQueue = OverWaterQueue;
        }

        public void Destroy()
        {
            ClearTransit();
            ClearNature();
            ClearHealth();
            ClearJams();
            ClearGuides();
            ClearRoute();
            DestroyMaterial(ref groundMat);
            DestroyMaterial(ref waterMat);
            DestroyMaterial(ref overAllMat);
        }

        /// <summary>Lines and stops of the shown modes. Rebuilt only when a route, a choice or the highlight changes.</summary>
        /// <param name="force">2.3.0 §3.1: draw the chosen line even when the lines layer is off (its card asks for it).</param>
        /// <param name="thin">2.3.0 §3.2: draw the chosen line thin, so the lanes under it stay readable.</param>
        public void ShowLines(IReadOnlyList<TransitLine> shown, System.Func<TransitMode, TransitLayerSettings> settingsOf, int highlightId, bool force = false, bool thin = false)
        {
            string key = string.Join("|", shown.Select(l =>
            {
                TransitLayerSettings s = settingsOf(l.Mode);
                return l.ShapeKey + (s.showLines ? "L" : "") + (s.showStops ? "S" : "") + (l.Id == highlightId ? "H" : "");
            })) + "#" + highlightId + (force ? "F" : "") + (thin ? "T" : "");   // The chosen id too: the other lines change (dim) when one is chosen
            if (key == linesKey && (lines.HasMesh || ferryLines.HasMesh || cableStops.HasMesh))
            {
                return;
            }

            linesKey = key;
            var land = new MeshBuilder();
            var water = new MeshBuilder();
            var cableDiscs = new MeshBuilder();
            bool focused = highlightId >= 0 && shown.Any(l => l.Id == highlightId);

            // Without a chosen line: every line the same, with all its stops. With one: the others are thin and faint, with
            // no stops, and the chosen line is drawn last (on top) in full colour over a white edge, with bigger stops.
            foreach (TransitLine line in shown)
            {
                if (settingsOf(line.Mode).showLines && !(focused && line.Id == highlightId))
                {
                    (line.Mode == TransitMode.Ferry ? water : land).Polyline(line.Points, focused ? DimWidth : LineWidth, ColourOf(line, focused ? DimOpacity : LineOpacity), LineLift);
                }
            }

            // One disc per stop place: a stop shared by lines is drawn once, in the colour of the first line.
            // 2.5.1: a cable car station has its own set, so a stop of another line on the same spot does not hide it.
            HashSet<(int, int)> placed = new(), placedCable = new();
            foreach (TransitLine line in shown)
            {
                if (focused || !settingsOf(line.Mode).showStops)
                {
                    continue;
                }

                bool cable = line.Mode == TransitMode.CableCar;
                MeshBuilder b = cable ? cableDiscs : line.Mode == TransitMode.Ferry ? water : land;
                HashSet<(int, int)> seen = cable ? placedCable : placed;
                foreach (MapPoint stop in line.Stops)
                {
                    if (seen.Add(((int)Mathf.Round(stop.X), (int)Mathf.Round(stop.Z))))
                    {
                        Vector3 at = new(stop.X, stop.Y + StopLift, stop.Z);
                        b.Disc(at, StopSize / 2f, Color.white);
                        b.Disc(at + (Vector3.up * 0.05f), (StopSize / 2f) - 0.9f, ColourOf(line, 1f));
                    }
                }
            }

            TransitLine chosen = focused ? shown.First(l => l.Id == highlightId) : null;
            if (chosen != null)
            {
                MeshBuilder b = chosen.Mode == TransitMode.Ferry ? water : land;
                if (force || settingsOf(chosen.Mode).showLines)
                {
                    b.Polyline(chosen.Points, thin ? ThinEdgeWidth : FocusEdgeWidth, new Color(1f, 1f, 1f, 0.9f), FocusLift);
                    b.Polyline(chosen.Points, thin ? ThinWidth : FocusWidth, ColourOf(chosen, 1f), FocusLift + 0.1f);
                }
                if (settingsOf(chosen.Mode).showStops)
                {
                    MeshBuilder discs = chosen.Mode == TransitMode.CableCar ? cableDiscs : b;   // 2.5.1: a chosen cable car's stations over the roofs
                    foreach (MapPoint stop in chosen.Stops)
                    {
                        Vector3 at = new(stop.X, stop.Y + StopLift + 0.4f, stop.Z);
                        discs.Disc(at, FocusStopSize / 2f, Color.white);
                        discs.Disc(at + (Vector3.up * 0.05f), (FocusStopSize / 2f) - 1.5f, ColourOf(chosen, 1f));
                    }
                }
            }
            lines.Set(land);
            ferryLines.Set(water);
            cableStops.Set(cableDiscs);
        }

        /// <summary>Width of the jammed streets, in metres at the nearest zoom. It grows with the camera height, like the vehicle route.</summary>
        public const float JamWidth = 12f;

        /// <summary>Dark edge around the band, in metres more than the band, so it reads on roads, grass and a transit line.</summary>
        public const float JamEdgeExtra = 5f;

        /// <summary>#E53935: a jam that is a warning.</summary>
        public static readonly Color JamWarningColour = new(0.8980f, 0.2235f, 0.2078f, 1f);

        /// <summary>#FB8C00: a jam that is information.</summary>
        public static readonly Color JamInfoColour = new(0.9843f, 0.5490f, 0f, 1f);

        /// <summary>1.5.0 P5: the new way of a detour (green), the old way is <see cref="JamWarningColour"/> (red).</summary>
        public static readonly Color JamOkColour = new(0.1804f, 0.6196f, 0.3098f, 1f);

        /// <summary>Almost black edge of the jam bands.</summary>
        public static readonly Color JamEdgeColour = new(0.0784f, 0.0314f, 0.1020f, 1f);
        public static readonly Color ZoneEdgeColour = new(0.0431f, 0.1569f, 0.0784f, 1f);   // CD3i: the edge of the zone streets (green, not violet)

        private const float JamLift = LineLift + 0.25f;   // Above the roads and the transit lines, below a chosen line
        private string jamsKey;
        private IReadOnlyList<CongestedRoad> jamRoads;
        private float jamZoom = 1f;

        /// <summary>
        /// The streets of the "jammed streets" card: an opaque band (red #E53935 for a warning, orange #FB8C00 for information) on a
        /// dark edge, above the roads. The band grows with the camera height. A road is drawn through its start, middle and end.
        /// Rebuilt only when the streets or the zoom step change.
        /// </summary>
        public void ShowJams(IReadOnlyList<CongestedRoad> roads)
        {
            if (roads == null || roads.Count == 0)
            {
                ClearJams();
                return;
            }

            System.Text.StringBuilder key = new();
            for (int i = 0; i < roads.Count; i++)
            {
                _ = key.Append(roads[i].RoadIndex).Append(':').Append((int)roads[i].Severity).Append('|');
            }
            string text = key.ToString();
            if (text == jamsKey && jams.HasMesh)
            {
                return;
            }

            jamsKey = text;
            jamRoads = roads;
            BuildJams();
        }

        private void BuildJams()
        {
            IReadOnlyList<CongestedRoad> roads = jamRoads;
            float zoom = Mathf.Max(1f, jamZoom);
            var b = new MeshBuilder();
            for (int i = 0; i < roads.Count; i++)
            {
                b.Polyline(roads[i].Points, (JamWidth + JamEdgeExtra) * zoom, roads[i].Severity == Severity.Ok ? ZoneEdgeColour : JamEdgeColour, JamLift);
            }
            for (int i = 0; i < roads.Count; i++)
            {
                b.Polyline(roads[i].Points, JamWidth * zoom, roads[i].Severity == Severity.Warning ? JamWarningColour : roads[i].Severity == Severity.Ok ? JamOkColour : JamInfoColour, JamLift + 0.1f);
            }
            jams.Set(b);
        }

        private void FollowJamZoom(Camera cam)
        {
            if (jamRoads == null || jamRoads.Count == 0 || !jams.HasMesh)
            {
                return;
            }

            float zoom = NatureLayer.ZoomScale(cam.transform.position.y - jamRoads[0].Points[0].Y);
            if (!Mathf.Approximately(zoom, jamZoom))
            {
                jamZoom = zoom;
                BuildJams();
            }
        }

        // Guide lines of the stop proposals: a thin dashed straight line from a suggested stop to the nearest point of its bus line, or to
        // its job pin. Dark blue on a white edge; the dashes grow with the zoom like the other drawings.
        public static readonly Color GuideColour = new(0.0824f, 0.3961f, 0.7529f, 1f);   // #1565C0, the colour of the stop pins
        public static readonly Color GuideEdgeColour = new(1f, 1f, 1f, 0.95f);
        public const float GuideWidth = 3f;
        public const float GuideDash = 22f;
        public const float GuideGap = 14f;
        private const float GuideLift = LineLift + 0.35f;
        private string guidesKey;
        private IReadOnlyList<(MapPoint From, MapPoint To)> guideSegments;
        private float guideZoom = 1f;

        /// <summary>Dashed straight guides. Rebuilt only when the segments or the zoom step change. Null or empty clears them.</summary>
        public void ShowGuides(IReadOnlyList<(MapPoint From, MapPoint To)> segments)
        {
            if (segments == null || segments.Count == 0)
            {
                ClearGuides();
                return;
            }

            System.Text.StringBuilder key = new();
            foreach ((MapPoint from, MapPoint to) in segments)
            {
                _ = key.Append(Mathf.RoundToInt(from.X)).Append(',').Append(Mathf.RoundToInt(from.Z)).Append('>')
                    .Append(Mathf.RoundToInt(to.X)).Append(',').Append(Mathf.RoundToInt(to.Z)).Append('|');
            }
            string text = key.ToString();
            if (text == guidesKey && guides.HasMesh)
            {
                return;
            }

            guidesKey = text;
            guideSegments = segments;
            BuildGuides();
        }

        private void BuildGuides()
        {
            float zoom = Mathf.Max(1f, guideZoom);
            var b = new MeshBuilder();
            foreach ((MapPoint from, MapPoint to) in guideSegments)
            {
                float length = from.GroundDistance(to);
                if (length < 1f)
                {
                    continue;
                }

                float step = (GuideDash + GuideGap) * zoom;
                float dash = GuideDash * zoom;
                for (float at = 0f; at < length; at += step)
                {
                    float end = Mathf.Min(length, at + dash);
                    MapPoint a = Along(from, to, at / length);
                    MapPoint c = Along(from, to, end / length);
                    b.Polyline(new[] { a, c }, (GuideWidth + 2f) * zoom, GuideEdgeColour, GuideLift);
                    b.Polyline(new[] { a, c }, GuideWidth * zoom, GuideColour, GuideLift + 0.1f);
                }
            }
            guides.Set(b);
        }

        private static MapPoint Along(MapPoint a, MapPoint b, float t)
        {
            return new MapPoint(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t), a.Z + ((b.Z - a.Z) * t));
        }

        private void FollowGuideZoom(Camera cam)
        {
            if (guideSegments == null || guideSegments.Count == 0 || !guides.HasMesh)
            {
                return;
            }

            float zoom = NatureLayer.ZoomScale(cam.transform.position.y - guideSegments[0].From.Y);
            if (!Mathf.Approximately(zoom, guideZoom))
            {
                guideZoom = zoom;
                BuildGuides();
            }
        }

        public void ClearGuides()
        {
            guides.Clear();
            guidesKey = null;
            guideSegments = null;
        }

        public void ClearJams()
        {
            jams.Clear();
            jamsKey = null;
            jamRoads = null;
        }

        public void ClearTransit()
        {
            lines.Clear();
            ferryLines.Clear();
            cableStops.Clear();
            linesKey = null;
        }

        /// <summary>Green dots on the nature sources (size by weight) and an orange or yellow disc on the homes with little nature.</summary>
        public void ShowNature(IReadOnlyList<NatureSource> sources, IReadOnlyList<(NatureLot Lot, NatureBand Band)> homes,
            bool showSources, bool showHomes, IReadOnlyList<ParkSnapshot> parks = null)
        {
            natureParks = parks ?? new ParkSnapshot[0];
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
            int parkCount = Mathf.Min(natureParks.Count, MaxParks);
            string key = "p" + parkCount + (parkCount > 0 ? ":" + natureParks[0].LotIndex : string.Empty) + "/" + (showSources ? sources.Count + ":" + sources.Sum(s => s.Weight).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "-") + "/"
                + (showHomes ? homes.Count + ":" + CityAdvisor.src.Core.Pipeline.DotKey.Of(homes.Select(h => (h.Lot.LotIndex, (int)h.Band))) : "-")   // 2.7.0 CA-8: every home and its colour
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
            // One green disc per park lot (ServiceType.Park), with the Nature layer on.
            for (int i = 0; i < parkCount; i++)
            {
                ParkSnapshot park = natureParks[i];
                Vector3 at = new(park.X, park.Y + NatureLift + 0.2f, park.Z);
                float radius = ParkMeters * Mathf.Max(1f, natureZoom) / 2f;
                b.Disc(at, radius + (1.2f * natureZoom), NatureEdge, 16);
                b.Disc(at + (Vector3.up * 0.05f), radius, NatureFill, 16);
            }
            if (showHomes)
            {
                // SPEC v8.8.1: bigger and stronger, in alert colours: orange for little nature (Low), yellow for fair.
                // A dark edge and a white ring keep them clear on grass, roofs and roads, also from far.
                float radius = NatureLayer.HomeSize(natureZoom) / 2f;
                float edge = 1.2f * natureZoom;
                foreach ((NatureLot lot, NatureBand band) in homes)
                {
                    Color c = band == NatureBand.Low ? Palette.ChipWarning : Palette.MapGold;
                    c.a = 0.95f;
                    Vector3 at = new(lot.X, lot.Y + NatureLift + 0.3f, lot.Z);
                    b.Disc(at, radius + edge, HomeEdge, 20);
                    b.Disc(at + (Vector3.up * 0.03f), radius, Color.white, 20);
                    b.Disc(at + (Vector3.up * 0.06f), radius - edge, c, 20);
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
            natureParks = new ParkSnapshot[0];
        }

        /// <summary>The dots grow with the camera height: rebuilds them when the zoom step changes.</summary>
        private void FollowZoom(Camera cam)
        {
            bool sources = natureShowSources && natureSources.Count > 0;
            bool homes = natureShowHomes && natureHomes.Count > 0;
            bool parks = natureParks.Count > 0;
            if (!natureOn || (!sources && !homes && !parks))
            {
                return;
            }

            float ground = sources ? natureSources[0].Y : homes ? natureHomes[0].Lot.Y : natureParks[0].Y;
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
            string key = homes.Count + ":" + CityAdvisor.src.Core.Pipeline.DotKey.Of(homes.Select(h => (h.Home.LotIndex, (int)h.Level)));   // 2.7.0 CA-8: every home and its colour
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

        /// <summary>Width of the route of the chosen vehicle, in metres at the nearest zoom. It grows with the zoom.</summary>
        public const float RouteWidth = 7f;

        /// <summary>Width of the dark edge under the route, in metres at the nearest zoom.</summary>
        public const float RouteEdgeWidth = 13f;

        /// <summary>Opacity of the route of the chosen vehicle.</summary>
        public const float RouteOpacity = 1f;

        /// <summary>Magenta: no other drawing of the mod uses it, so the route is never mistaken for a line or a layer.</summary>
        public static readonly Color RouteColour = new(1f, 0.1686f, 0.8392f, RouteOpacity);   // #FF2BD6

        /// <summary>Almost black edge: the route reads on roads and on grass, also without colour (colour blindness).</summary>
        public static readonly Color RouteEdgeColour = new(0.0784f, 0.0314f, 0.1020f, 1f);   // #14081A

        private string routeKey;
        private IReadOnlyList<MapPoint> routePoints;
        private float routeZoom = 1f;

        /// <summary>
        /// The route of the chosen vehicle: a magenta band on a dark edge, above the transit lines. Rebuilt when the key
        /// (route) changes, and when the zoom step changes (the band grows with the camera height).
        /// </summary>
        public void ShowRoute(IReadOnlyList<MapPoint> points, string key)
        {
            if (points == null || points.Count < 2)
            {
                ClearRoute();
                return;
            }
            if (key == routeKey && route.HasMesh)
            {
                return;
            }

            routeKey = key;
            routePoints = new List<MapPoint>(points);
            BuildRoute();
        }

        private void BuildRoute()
        {
            IReadOnlyList<MapPoint> points = routePoints;
            float zoom = Mathf.Max(1f, routeZoom);
            var b = new MeshBuilder();
            b.Polyline(points, RouteEdgeWidth * zoom, RouteEdgeColour, LineLift + 0.3f);
            b.Polyline(points, RouteWidth * zoom, RouteColour, LineLift + 0.4f);
            MapPoint end = points[points.Count - 1];
            Vector3 at = new(end.X, end.Y + StopLift + 0.4f, end.Z);
            b.Disc(at, 11f * zoom, RouteEdgeColour);
            b.Disc(at + (Vector3.up * 0.05f), 8f * zoom, RouteColour);
            b.Disc(at + (Vector3.up * 0.1f), 3f * zoom, Color.white);
            route.Set(b);
        }

        /// <summary>The route grows with the camera height, in the same steps as the nature dots.</summary>
        private void FollowRouteZoom(Camera cam)
        {
            if (routePoints == null || routePoints.Count < 2 || !route.HasMesh)
            {
                return;
            }

            float zoom = NatureLayer.ZoomScale(cam.transform.position.y - routePoints[0].Y);
            if (!Mathf.Approximately(zoom, routeZoom))
            {
                routeZoom = zoom;
                BuildRoute();
            }
        }

        public void ClearRoute()
        {
            route.Clear();
            routeKey = null;
            routePoints = null;
        }

        /// <summary>Draws the meshes for this frame. Call from LateUpdate.</summary>
        public void Draw(Camera cam)
        {
            if (cam == null || groundMat == null)
            {
                return;
            }

            FollowZoom(cam);
            FollowRouteZoom(cam);
            FollowJamZoom(cam);
            FollowGuideZoom(cam);
            nature.Draw(groundMat, cam);
            health.Draw(groundMat, cam);
            lines.Draw(groundMat, cam);
            ferryLines.Draw(waterMat, cam);
            cableStops.Draw(overAllMat, cam);
            jams.Draw(groundMat, cam);
            guides.Draw(groundMat, cam);
            route.Draw(groundMat, cam);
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
