// 2.6.0 B2 adapter, corrected in B8. NOT COMPILED AND NOT RUN here (no game DLL in this container). Names come from
// Assembly-CSharp.dll metadata read on 2026-12-30 (PC1). "Por confirmar" marks what the PC1 compile or measures must check.
// B8: game members are looked up once (not per cell), and a side without zoningPointsLeft/Right is not proposed.
using System;
using System.Collections.Generic;
using System.Reflection;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Zoning;
using UnityEngine;

namespace CityAdvisor.src.Game
{
    public sealed class GameZoneMapSource : IZoneMapSource
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        // Same table as GameReader.Sweep: the six business estates in the order of DemandMath.SectorOf.
        private static readonly EstateType[] Sectors = { EstateType.BR, EstateType.BO, EstateType.BI, EstateType.AR, EstateType.AO, EstateType.AI };

        private readonly List<ZoneLotInfo> lots = new();
        private readonly List<LotUnit> units = new();
        private readonly List<ZoneStreetInfo> streets = new();
        private readonly IReadOnlyList<ZoneHome> homes;

        // B8: the game members are looked up once. Null when the game does not have them (then the reader reports it).
        private readonly FieldInfo sweepsField;
        private readonly object overlays;
        private readonly MethodInfo underWater;
        private readonly MethodInfo inPark;
        private readonly object parksInstance;
        private readonly object terrainMask;

        /// <param name="homes">The homes of the last scan (the wealth and need data). Built by the mod, not here.</param>
        /// <param name="roads">The roads of the last scan (RoadReader). Freeways and pedestrian streets are left out here.</param>
        public GameZoneMapSource(IReadOnlyList<ZoneHome> homes, IReadOnlyList<RoadSnapshot> roads)
        {
            this.homes = homes ?? Array.Empty<ZoneHome>();
            Type overlaysType = GameType("Overlays");   // por confirmar: nombre de la clase (en el PC1 no se vio como tipo)
            overlays = overlaysType == null ? null : Instance(overlaysType);
            sweepsField = overlaysType?.GetField("vegetationSweeps", Any);   // por confirmar: tipo del campo
            Type mask = GameType("TerrainMaskMap");
            terrainMask = mask == null || mask.GetMethod("UnderWater", Any)?.IsStatic == true ? null : Instance(mask);
            underWater = mask?.GetMethod("UnderWater", Any);
            inPark = typeof(Parks).GetMethod("InBorder", Any);
            parksInstance = inPark != null && !inPark.IsStatic ? Instance(typeof(Parks)) : null;
            ReadLots();
            ReadStreets(roads);
        }

        public int VegetationSweeps
        {
            get
            {
                return overlays == null || sweepsField == null ? 0 : Convert.ToInt32(sweepsField.GetValue(overlays));
            }
        }

        public bool WarmingUp => World.cityWarmingUp;

        public IReadOnlyList<ZoneLotInfo> Lots => lots;

        public IReadOnlyList<ZoneStreetInfo> Streets => streets;

        public IReadOnlyList<ZoneHome> Homes => homes;

        public ClassLand LandRule(TaxClass c)
        {
            EstateData data = LotManager._.estateData[(int)EstateOf(c)];
            return new ClassLand(data.minLandValue, data.minLandValueBracket, data.maxLandValueBracket);
        }

        public ZoneCause? EmptyCause(int lot, TaxClass c)
        {
            LotUnit lu = lot >= 0 && lot < units.Count ? units[lot] : null;
            if (lu == null || lu.data == null || lu.data.state != LotState.Vacant)
            {
                return null;
            }
            return LotCheckReader.CauseOf(lu, EstateOf(c));
        }

        public float LandAt(ZonePoint p) => Area(p).r * 100f;

        public float AirAt(ZonePoint p) => Area(p).g * 100f;

        public float SecurityAt(ZonePoint p) => Area(p).b * 100f;

        public float QuietAt(ZonePoint p) => Area(p).a * 100f;

        // Por confirmar: escala 0 a 100 (measure 1 and 5 check it).
        public float NatureAt(ZonePoint p) => World._.GetEnvironmentBilinear(Point(p));

        public bool UnderWater(ZonePoint p) => CallBool(underWater, underWater == null || underWater.IsStatic ? null : terrainMask, "UnderWater", Point(p));

        public bool InPark(ZonePoint p) => CallBool(inPark, inPark == null || inPark.IsStatic ? null : parksInstance, "Parks.InBorder", Point(p));

        private void ReadLots()
        {
            LotUnit[] all = LotManager.lots;
            if (all == null)
            {
                return;
            }
            foreach (LotUnit lu in all)
            {
                units.Add(lu);
                var info = new ZoneLotInfo { Polygon = new List<ZonePoint>(), Land = 0f };
                if (lu != null && lu.data != null)
                {
                    info.Land = LandOf(lu);   // B10: the area sample, not realtime.landValue
                    BezierPoint[] corners = lu.data.bezierPoints;   // BezierPoint es un struct con position (Vector3)
                    if (corners != null)
                    {
                        foreach (BezierPoint bp in corners)
                        {
                            ((List<ZonePoint>)info.Polygon).Add(new ZonePoint(bp.position.x, bp.position.z));
                        }
                    }
                }
                lots.Add(info);
            }
        }

        private void ReadStreets(IReadOnlyList<RoadSnapshot> snapshots)
        {
            SplineComputer[] roads = RoadManager.allRoads;
            if (roads == null || snapshots == null)
            {
                return;
            }
            foreach (RoadSnapshot snap in snapshots)
            {
                int i = snap.Index;
                // Freeways and pedestrian streets are not zoned: the same flags as the road reader.
                if (snap.IsHighway || snap.IsPedestrian || i < 0 || i >= roads.Length)
                {
                    continue;
                }
                SplineComputer road = roads[i];
                if (road == null || road.roadData == null || road.roadData.tunnelSpan || road.pointCount < 2)
                {
                    continue;
                }
                Utils.SplineToBezierPoints(road, out Vector3 p0, out Vector3 p1, out Vector3 p2, out Vector3 p3);
                var line = new List<ZonePoint>(9);
                Vector3 mid = Vector3.zero;
                for (int k = 0; k <= 8; k++)
                {
                    Vector3 v = Utils.GetPositionAlongBezierCurve(p0, p1, p2, p3, k / 8f);
                    line.Add(new ZonePoint(v.x, v.z));
                    if (k == 4)
                    {
                        mid = v;
                    }
                }
                streets.Add(new ZoneStreetInfo
                {
                    Id = i,
                    CentreLine = line,
                    HalfWidth = road.roadData.halfSize,   // por confirmar: tipo numérico (WideningReader lo usa como int)
                    Flow = snap.Flow,                     // TrafficNetwork.roadFlows, read by RoadReader
                    Y = mid.y,
                    // The game's left is the mod's right and the other way round (PC2, 31-12-2026).
                    ZonedLeft = ZonePointsOn(road, "zoningPointsRight"),
                    ZonedRight = ZonePointsOn(road, "zoningPointsLeft"),
                });
            }
        }

        /// <summary>
        /// B10: the land of a lot from its area sample (LotData.areaSample.r, the same map as the rest, times 100). Round 2 (PC2): the
        /// realtime value lags behind the map and is 0 on 50 to 58 lots. Reserve: when the game has no area sample, the realtime value.
        /// </summary>
        private static float LandOf(LotUnit lu)
        {
            if (AreaSample != null && lu.data != null && AreaSample.GetValue(lu.data) is Color sample)
            {
                return sample.r * 100f;
            }
            return lu.realtime.landValue;   // LotRealtime es un struct: sin comparación con null
        }

        private static readonly FieldInfo AreaSample = typeof(LotData).GetField("areaSample", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        private static EstateType EstateOf(TaxClass c)
        {
            if (ZoneRank.IsHome(c))
            {
                // The three home estates of the game: LC, MC and UC (there is no HC).
                return c == TaxClass.LowIncome ? EstateType.LC : c == TaxClass.MiddleIncome ? EstateType.MC : EstateType.UC;
            }
            return Sectors[DemandMath.SectorOf(c)];
        }

        private static Color Area(ZonePoint p) => World._.GetAreaDataBilinear(Point(p));

        // Por confirmar: la altura. Se usa 0; si el mapa necesita la altura real, leerla aquí.
        private static Vector3 Point(ZonePoint p) => new Vector3((float)p.X, 0f, (float)p.Z);

        /// <summary>A game class by its name (the assembly of the game). Null when the game has no such class.</summary>
        private static Type GameType(string name) => typeof(World).Assembly.GetType(name);

        private static object Instance(Type type)
        {
            FieldInfo f = type.GetField("_", Any);
            return f?.GetValue(null);
        }

        /// <summary>
        /// True when the road has zone points on one side (B8). The members are public instance fields of SplineComputer. Not found: false, so no side is proposed without zone points.
        /// </summary>
        private static bool ZonePointsOn(SplineComputer road, string member)
        {
            object[] owners = { road, road.roadData };   // confirmed on SplineComputer (PC2)
            foreach (object owner in owners)
            {
                if (owner == null)
                {
                    continue;
                }
                MemberInfo info = (MemberInfo)owner.GetType().GetField(member, Any) ?? owner.GetType().GetProperty(member, Any);
                if (info == null)
                {
                    continue;
                }
                object value = info is FieldInfo fi ? fi.GetValue(owner) : ((PropertyInfo)info).GetValue(owner, null);
                return value is System.Collections.ICollection c ? c.Count > 0 : value is System.Collections.IEnumerable e && e.GetEnumerator().MoveNext();
            }
            return false;
        }

        /// <summary>Calls a bool method with one argument. Looked up once in the constructor; a missing member fails the read.</summary>
        private static bool CallBool(MethodInfo m, object target, string name, object arg)
        {
            if (m == null)
            {
                throw new MissingMethodException(name);
            }
            return m.Invoke(target, new[] { arg }) is bool b && b;
        }
    }
}
