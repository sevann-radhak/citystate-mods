using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace FireDepartment.Game
{
    /// <summary>
    /// Draws the smoke and the flames of all fires with the smoke material of the game. The smoke of the game itself (class
    /// Smoke) is for chimneys: each outlet stops for a part of each minute, and the shader draws no other plumes than the
    /// six of the game. So the fires have their own buffers here, with the same fields.
    /// </summary>
    internal sealed class FireSmoke : MonoBehaviour
    {
        /// <summary>Number of the plume in <see cref="Plumes"/>. A higher number is drawn in front.</summary>
        internal enum Plume { Smoke, Flames }

        private const int PuffsPerOutlet = 64; // Smoke.PUFFS
        private const int IndicesPerPuff = 6;
        private const float LongestLife = 1.1f; // of the lifetime of a plume, as in the game
        private const float LongAgo = -1e9f;
        private const float DarkestSky = 0.1f;

        /// <summary>The own light of a flame, in the unit of the light of the sky: the sky gives about 1700 by day and 1 at night.</summary>
        internal static float OwnLight = 23f;

        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 100000f);

        private static readonly PlumeGpu[] Plumes =
        {
            new PlumeGpu
            {
                color = new Vector3(0.012f, 0.011f, 0.010f),
                opacity = 2.2f,
                startSize = 3.5f,
                endSize = 34f,
                riseSpeed = 9f,
                riseSeconds = 3.5f,
                buoyancy = 2f,
                lifetime = 30f,
                fadeStart = 0.35f,
                puffs = 48f,
                outletPuffs = 16f,
                outletSeconds = 3f,
                meander = 1f,
                flipbookRate = 1.5f,
                maxDistance = 8000f,
            },
            new PlumeGpu
            {
                color = new Vector3(9f, 1.8f, 0.12f), // above 1: it shines
                opacity = 2.5f,
                startSize = 3.2f,
                endSize = 1.2f,
                riseSpeed = 5f,
                riseSeconds = 0.8f,
                buoyancy = 2.5f,
                lifetime = 1.6f,
                fadeStart = 0.3f,
                puffs = 24f,
                outletPuffs = 0f,
                outletSeconds = 1f,
                meander = 0.5f,
                flipbookRate = 20f,
                maxDistance = 4000f,
            },
        };

        private readonly List<Outlet> outlets = new List<Outlet>();
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private int outletsId, plumesId, timeId, windId, cycleId;
        private GraphicsBuffer outletBuffer, plumeBuffer, indices;
        private Vector3 shine; // of the flames, as the graphics card has it now
        private bool changed;

        /// <summary>Null when the smoke of the game has another form in this version. Fires then have no smoke.</summary>
        internal static FireSmoke Create(GameObject owner)
        {
            FireSmoke smoke = null;
            bool ready = ModLog.Try("Smoke and flames", () =>
            {
                Check("Outlet", typeof(OutletGpu));
                Check("PlumeGPU", typeof(PlumeGpu));
                smoke = owner.AddComponent<FireSmoke>();
                smoke.Prepare();
            });
            if (ready) return smoke;
            if (smoke != null) Destroy(smoke);
            return null;
        }

        /// <summary>A new source of smoke or flames. It starts small, or with its full length when the city loads.</summary>
        internal Outlet Open(Vector3 place, Plume plume)
        {
            var outlet = new Outlet { Place = place, Plume = plume, IsOpen = true, Since = World.cityWarmingUp ? LongAgo : Time.time };
            outlets.Add(outlet);
            changed = true;
            return outlet;
        }

        /// <summary>No new smoke from this outlet. The smoke in the air stays until its end.</summary>
        internal void Close(Outlet outlet)
        {
            outlet.IsOpen = false;
            outlet.Since = Time.time;
            changed = true;
        }

        private void Prepare()
        {
            outletsId = GameId("OutletsId");
            plumesId = GameId("PlumesId");
            timeId = GameId("TimeId");
            windId = GameId("WindId");
            cycleId = GameId("CycleId");

            var corners = new int[PuffsPerOutlet * IndicesPerPuff];
            for (int puff = 0; puff < PuffsPerOutlet; puff++)
            {
                int i = puff * IndicesPerPuff, corner = puff * 4;
                corners[i] = corner;
                corners[i + 1] = corners[i + 4] = corner + 1;
                corners[i + 2] = corners[i + 3] = corner + 2;
                corners[i + 5] = corner + 3;
            }
            indices = new GraphicsBuffer(GraphicsBuffer.Target.Index, corners.Length, sizeof(int));
            indices.SetData(corners);
            plumeBuffer = NewBuffer<PlumeGpu>(Plumes.Length);
            properties.SetBuffer(plumesId, plumeBuffer);
        }

        private void LateUpdate()
        {
            if (outlets.Count == 0) return;
            try
            {
                float now = Time.time; // game time: the smoke stops in a pause
                RemoveOld(now);
                if (outlets.Count == 0) return;
                if (changed) SendOutlets();
                SendPlumes(Shine());
                Draw(now);
            }
            catch (Exception ex)
            {
                ModLog.Error("Smoke and flames", ex);
                enabled = false; // one error, not one for each frame
            }
        }

        private void RemoveOld(float now)
        {
            for (int i = outlets.Count - 1; i >= 0; i--)
            {
                Outlet outlet = outlets[i];
                if (outlet.IsOpen || now <= outlet.Since + Plumes[(int)outlet.Plume].lifetime * LongestLife) continue;
                outlets.RemoveAt(i);
                changed = true;
            }
        }

        // The shader takes only the light of the sun and the sky, but a flame has its own light: the darker the sky, the stronger the colour.
        private static Vector3 Shine()
        {
            SphericalHarmonicsL2 sky = RenderSettings.ambientProbe;
            return new Vector3(Shine(sky[0, 0]), Shine(sky[1, 0]), Shine(sky[2, 0]));
        }

        private static float Shine(float skyLight) => 1f + OwnLight / Mathf.Max(skyLight, DarkestSky);

        private void SendPlumes(Vector3 newShine)
        {
            if ((newShine - shine).sqrMagnitude < 0.0004f * newShine.sqrMagnitude) return; // less than 2 percent
            shine = newShine;
            var data = (PlumeGpu[])Plumes.Clone();
            data[(int)Plume.Flames].color.Scale(shine);
            plumeBuffer.SetData(data);
        }

        private void SendOutlets()
        {
            changed = false;
            OutletGpu[] data = outlets.OrderBy(o => o.Plume).Select(o => o.ToGpu()).ToArray();
            if (outletBuffer == null || outletBuffer.count < data.Length)
            {
                outletBuffer?.Release();
                outletBuffer = NewBuffer<OutletGpu>(data.Length * 2);
                properties.SetBuffer(outletsId, outletBuffer);
            }
            outletBuffer.SetData(data);
        }

        // As Smoke.LateUpdate in the game, without the pauses.
        private void Draw(float now)
        {
            Smoke game = Smoke._;
            float wind = VPIGFloraManager._.windDirection * Mathf.Deg2Rad;
            properties.SetFloat(timeId, now);
            properties.SetVector(windId, new Vector4(Mathf.Cos(wind) * game.windSpeed, Mathf.Sin(wind) * game.windSpeed));
            properties.SetVector(cycleId, new Vector4(game.cycleSeconds, 0f, game.lodDistance)); // 0: no pause
            var draw = new RenderParams(game.material)
            {
                worldBounds = Everywhere,
                matProps = properties,
                camera = Metropolis_Camera.cam,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
            };
            Graphics.RenderPrimitivesIndexed(draw, MeshTopology.Triangles, indices, indices.count, 0, outlets.Count);
        }

        private void OnDestroy()
        {
            outletBuffer?.Release();
            plumeBuffer?.Release();
            indices?.Release();
        }

        // ---------- the form of the smoke in the game ----------

        private static GraphicsBuffer NewBuffer<T>(int count) where T : unmanaged
        {
            return new GraphicsBuffer(GraphicsBuffer.Target.Structured, count, System.Runtime.InteropServices.Marshal.SizeOf<T>());
        }

        private static int GameId(string name)
        {
            FieldInfo field = typeof(Smoke).GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new MissingFieldException("this version of the game has no Smoke." + name);
            return (int)field.GetValue(null);
        }

        private static void Check(string gameType, Type ours)
        {
            Type theirs = typeof(Smoke).GetNestedType(gameType, BindingFlags.NonPublic | BindingFlags.Public);
            if (theirs == null || !Fields(theirs).SequenceEqual(Fields(ours))) throw new NotSupportedException("Smoke." + gameType + " has another form in this version of the game");
        }

        private static IEnumerable<string> Fields(Type type)
        {
            return type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Select(f => f.FieldType.Name + " " + f.Name);
        }

        internal sealed class Outlet
        {
            internal Vector3 Place;
            internal Plume Plume;
            internal bool IsOpen;
            internal float Since;

            internal OutletGpu ToGpu() => new OutletGpu
            {
                position = Place,
                since = Since,
                before = IsOpen && Since != LongAgo ? 0f : 1f,
                after = IsOpen ? 1f : 0f,
                plume = (uint)Plume,
                seed = (uint)Place.GetHashCode(),
            };
        }

        // Smoke.Outlet and Smoke.PlumeGPU of the game: the same fields in the same order.
        internal struct OutletGpu
        {
            public Vector3 position;
            public float since;
            public float before;
            public float after;
            public uint plume;
            public uint seed;
        }

        internal struct PlumeGpu
        {
            public Vector3 color;
            public float opacity;
            public float startSize;
            public float endSize;
            public float riseSpeed;
            public float riseSeconds;
            public float buoyancy;
            public float lifetime;
            public float fadeStart;
            public float puffs;
            public float outletPuffs;
            public float outletSeconds;
            public float meander;
            public float flipbookRate;
            public float maxDistance;
        }
    }
}
