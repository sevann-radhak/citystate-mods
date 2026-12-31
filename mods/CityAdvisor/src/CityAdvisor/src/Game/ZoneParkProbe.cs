// 2.6.0 B4/B6. Measures only. Compiled only with -p:DefineConstants=PROBE. Remove this file and its links before part E.
// NOT COMPILED HERE (no game DLL in this container). Each measure writes "CA260;" lines to the game log.
// Ctrl+Shift+P (Update in CityAdvisorMod) starts the read; Frame() runs once per frame until it ends.
#if PROBE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CityAdvisor.src.Core.City;
using CityAdvisor.src.Core.Nature;
using CityAdvisor.src.Core.Transit;
using CityAdvisor.src.Core.Zoning;
using UnityEngine;

namespace CityAdvisor.src.Game
{
    public static class ZoneParkProbe
    {
        private static IReadOnlyList<ZoneHome> homes = Array.Empty<ZoneHome>();
        private static IReadOnlyList<RoadSnapshot> roads;
        private static IReadOnlyList<ParkFacts> parks = Array.Empty<ParkFacts>();
        private static GameZoneMapSource source;
        private static ZoneMapReader reader;
        private static readonly Stopwatch total = new();
        private static readonly Stopwatch step = new();
        private static double maxStepMs;
        private static float nextSecond;

        /// <summary>Called after each scan (PROBE only): keeps the homes and roads of that scan for the measures.</summary>
        public static void Remember(IReadOnlyList<ZoneHome> scanHomes, IReadOnlyList<RoadSnapshot> scanRoads)
        {
            homes = scanHomes ?? Array.Empty<ZoneHome>();
            roads = scanRoads;
        }

        private static void Log(string text) => UnityEngine.Debug.Log("CA260;" + text);

        /// <summary>Ctrl+Shift+P: measure 3 and the park numbers now; then starts the map read (measures 1, 2, 5, 6).</summary>
        public static void Hotkey()
        {
            var clock = Stopwatch.StartNew();
            parks = ParkReader.Read(out string error);
            double parkReadMs = clock.Elapsed.TotalMilliseconds;
            Log("probe;parks;count=" + parks.Count + ";error=" + (error ?? "none") + ";ms=" + parkReadMs.ToString("0.0"));
            Measure3(parks);
            foreach (ParkFacts p in parks.Take(5))
            {
                RawArrays(p, p.Have, p.Wanted);
            }

            source = new GameZoneMapSource(homes, roads);
            ZonePoint at = source.Lots.Count > 0 ? Centre(source.Lots[0].Polygon) : default;
            Measure1(source);
            ScaleCheck(source, at);
            reader = new ZoneMapReader();
            reader.Start(source, TaxClass.LowIncome);
            maxStepMs = 0;
            total.Restart();
            Log("probe;map;started;lots=" + source.Lots.Count + ";streets=" + source.Streets.Count + ";homes=" + homes.Count + ";parkMs=" + parkReadMs.ToString("0.0"));
            nextSecond = 0f;
        }

        /// <summary>Once per frame (PROBE only, from Update): runs the map read in steps and logs measures 5 and 6 when it ends.</summary>
        public static void Frame()
        {
            if (reader == null || source == null)
            {
                return;
            }
            step.Restart();
            bool done = reader.Step();
            maxStepMs = Math.Max(maxStepMs, step.Elapsed.TotalMilliseconds);
            if (Time.unscaledTime >= nextSecond)
            {
                nextSecond = Time.unscaledTime + 1f;
                Measure5(source, parks, source.Lots.Count > 0 ? Centre(source.Lots[0].Polygon) : default);
            }
            if (done)
            {
                total.Stop();
                Measure2(reader);
                Measure6(total.Elapsed.TotalMilliseconds, maxStepMs, 0, roads == null ? 0 : roads.Count);
                Log("probe;map;ended;error=" + (reader.FirstError ?? "none"));
                reader = null;
            }
        }

        /// <summary>Measure 1: land value of the game's lot against the map value at its centre, for up to 20 lots (correct if 18 of 20 within 3).</summary>
        public static void Measure1(IZoneMapSource source)
        {
            int within = 0, n = 0;
            foreach (ZoneLotInfo lot in source.Lots.Take(20))
            {
                ZonePoint c = Centre(lot.Polygon);
                float map = source.LandAt(c);
                bool ok = Math.Abs(map - lot.Land) <= 3f;
                within += ok ? 1 : 0;
                n++;
                Log($"m1;lot;game={lot.Land};map={map};ok={ok}");
            }
            Log($"m1;total;within3={within};of={n}");
        }

        /// <summary>Measure 2: the places of a read. Ten per city, in two cities (correct if 16 or more can be drawn). The drawing is done by hand.</summary>
        public static void Measure2(ZoneMapReader r)
        {
            ZoneAnswer a = r.Answer;
            if (a == null)
            {
                Log("m2;no answer");
                return;
            }
            Log($"m2;state={a.State};missing={a.Missing};freeChecked={a.FreeChecked};places={a.Places.Count}");
            foreach (ZonePlace p in a.Places)
            {
                Log($"m2;place;street={p.Side.StreetId};left={p.Side.Left};x={p.Side.At.X};z={p.Side.At.Z}");
            }
        }

        /// <summary>Measure 3: the calculated score and the game's score, with the parts, for up to 5 parks (correct if within 1 point).</summary>
        public static void Measure3(IReadOnlyList<ParkFacts> parkList)
        {
            foreach (ParkFacts p in parkList.Take(5))
            {
                ParkCard card = ParkRules.Evaluate(p, 0, false);
                Log($"m3;cells={p.Cells};calc={card.Calculated:0.00};game={p.GameScore};exact={card.Exact};canReach={card.CanReach}");
            }
        }

        /// <summary>Measure 4 is done by hand on one park without a monument (see STEPS). This line marks the start.</summary>
        public static void Measure4Mark(float promised, float before)
        {
            Log($"m4;promised={promised};before={before}");
        }

        /// <summary>Measure 5: once a second while the city loads: sweeps, park scores and the map value at a point.</summary>
        public static void Measure5(IZoneMapSource source, IReadOnlyList<ParkFacts> parkList, ZonePoint probe)
        {
            Log($"m5;sweeps={source.VegetationSweeps};warming={source.WarmingUp};parks={parkList.Count};map={source.LandAt(probe)}");
        }

        /// <summary>Measure 6: the time of the whole read, the longest step and the time of the park read.</summary>
        public static void Measure6(double totalMs, double maxStepMs, double parkReadMs, int streetCount)
        {
            Log($"m6;totalMs={totalMs:0.0};maxStepMs={maxStepMs:0.00};parkReadMs={parkReadMs:0.0};streets={streetCount}");
        }

        /// <summary>Open reading 1 (measure 3): the raw have and wanted arrays of one park, to see which index is which part.</summary>
        public static void RawArrays(ParkFacts p, float[] rawHave, float[] rawWanted)
        {
            Log("m3raw;have=" + string.Join(",", rawHave) + ";wanted=" + string.Join(",", rawWanted));
        }

        /// <summary>Open reading 2 (measure 1 and 5): the scale of the map at a point. Land, air, quiet, security, nature.</summary>
        public static void ScaleCheck(IZoneMapSource source, ZonePoint p)
        {
            Log($"scale;land={source.LandAt(p)};air={source.AirAt(p)};quiet={source.QuietAt(p)};security={source.SecurityAt(p)};nature={source.NatureAt(p)}");
        }

        private static ZonePoint Centre(IReadOnlyList<ZonePoint> poly)
        {
            if (poly == null || poly.Count == 0)
            {
                return default;
            }
            return new ZonePoint(poly.Average(p => p.X), poly.Average(p => p.Z));
        }
    }
}
#endif
