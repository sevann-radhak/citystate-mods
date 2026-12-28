using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CityChallenges.Logic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace CityChallenges.Game
{
    /// <summary>
    /// The flames of the monuments: our own copy of the flame plumes of the game's smoke, with the same buffers and fields.
    /// Only flames: no smoke, no steam. Each fire has a light, on only in the evening and at night: the large fire a strong one, a small fire a small one.
    /// Lives on the wonder host. If the game's smoke has another form, or an error comes, there are no flames and one line is logged.
    /// </summary>
    internal sealed class WonderFire : MonoBehaviour
    {
        /// <summary>
        /// One fire or lamp in world places. A large fire has the strong light and the large flame; a small one the small light.
        /// A lamp has a light and no flame (no outlet), and its light does not flicker.
        /// </summary>
        internal struct Spot
        {
            public readonly Vector3 At;
            public readonly bool Large;
            public readonly bool Lamp;
            /// <summary>The slab of the monument. When it is gone (the player removed the monument), the fire goes with it.</summary>
            public readonly GameObject Holder;

            public Spot(Vector3 at, bool large, GameObject holder, bool lamp = false)
            {
                At = at;
                Large = large;
                Holder = holder;
                Lamp = lamp;
            }
        }

        /// <summary>The two plumes: the index is the plume of the outlet.</summary>
        internal enum Plume { Small = 0, Large = 1 }

        private const int PuffsPerOutlet = 64; // as the game's Smoke.PUFFS
        private const int IndicesPerPuff = 6;
        private const float LongAgo = -1e9f; // a fire that is there when the list is set burns at its full length
        private const float DarkestSky = 0.1f;
        private const float LightRange = 40f;
        private const float LightLumen = 60000f;
        private const float SmallLightRange = 9f;
        private const float SmallLightLumen = 6000f;
        private const float SmallLightHeight = 0.6f;
        private const float LampRange = 9f;
        private const float LampLumen = 6000f;
        private static readonly Color LampColour = new Color(1f, 0.72f, 0.42f);
        private const float NightLimit = 0.01f;

        /// <summary>The own light of a flame, in the unit of the light of the sky.</summary>
        private const float OwnLight = 23f;

        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 100000f);

        // The large flame, with the strong light: low enough to stay under the roof of a lantern (less than 2 m).
        private static readonly PlumeGpu LargeFlame = new PlumeGpu
            {
                color = new Vector3(9f, 1.8f, 0.12f), // above 1: it shines
                opacity = 2.5f,
                startSize = 1.5f,
                endSize = 0.5f,
                riseSpeed = 1.1f,
                riseSeconds = 0.5f,
                buoyancy = 0.4f,
                lifetime = 1.0f,
                fadeStart = 0.3f,
                puffs = 24f,
                outletPuffs = 0f,
                outletSeconds = 1f,
                meander = 0.1f,
                flipbookRate = 20f,
                maxDistance = 4000f,
            };

        // The small flame: a bowl of fire, with a small light.
        private static readonly PlumeGpu SmallFlame = new PlumeGpu
            {
                color = new Vector3(9f, 1.8f, 0.12f),
                opacity = 2.5f,
                startSize = 0.6f,
                endSize = 0.25f,
                riseSpeed = 1.6f,
                riseSeconds = 0.5f,
                buoyancy = 0.8f,
                lifetime = 0.9f,
                fadeStart = 0.3f,
                puffs = 24f,
                outletPuffs = 0f,
                outletSeconds = 1f,
                meander = 0.15f,
                flipbookRate = 20f,
                maxDistance = 1500f,
            };

        private static readonly PlumeGpu[] Plumes = { SmallFlame, LargeFlame };

        /// <summary>The component on the host. Null when there is none: then there are no fires.</summary>
        internal static WonderFire Instance { get; private set; }

        private readonly List<Outlet> outlets = new List<Outlet>();
        private readonly List<Spot> current = new List<Spot>();
        private readonly List<HDAdditionalLightData> lights = new List<HDAdditionalLightData>();
        private readonly List<bool> flickers = new List<bool>();
        private readonly List<GameObject> lightObjects = new List<GameObject>();
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private int outletsId, plumesId, timeId, windId, cycleId;
        private GraphicsBuffer outletBuffer, plumeBuffer, indices;
        private Vector3 shine;
        private bool changed;
        private bool broken;
        private bool lightBroken;

        /// <summary>Adds the flames to the host. Null when the game's smoke has another form in this version.</summary>
        internal static WonderFire Create(GameObject host)
        {
            WonderFire fire = null;
            bool ready = ModLog.Try("Monument flames", () =>
            {
                Check("Outlet", typeof(OutletGpu));
                Check("PlumeGPU", typeof(PlumeGpu));
                fire = host.AddComponent<WonderFire>();
                fire.Prepare();
                Instance = fire;
            });
            if (ready && fire != null) return fire;
            if (fire != null) Destroy(fire);
            ModLog.Warning("City Challenges: the flames of the monuments are off in this version of the game.");
            return null;
        }

        /// <summary>
        /// The fires of the city now. The same list as before changes nothing: a new start each month would make the flames jump.
        /// </summary>
        internal static void Refresh(List<Spot> places)
        {
            if (Instance != null) Instance.Set(places);
        }

        private void Set(List<Spot> places)
        {
            if (SameAs(current, places)) return;
            current.Clear();
            current.AddRange(places);

            outlets.Clear();
            foreach (Spot spot in places)
            {
                if (spot.Lamp) continue;
                outlets.Add(new Outlet { Place = spot.At, Plume = spot.Large ? Plume.Large : Plume.Small, IsOpen = true, Since = LongAgo });
            }
            changed = true;
            SetLights(places);
        }

        private static bool SameAs(List<Spot> a, List<Spot> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Large != b[i].Large || a[i].Lamp != b[i].Lamp || a[i].Holder != b[i].Holder || (a[i].At - b[i].At).sqrMagnitude > 0.0001f) return false;
            }
            return true;
        }

        private void SetLights(List<Spot> places)
        {
            foreach (GameObject light in lightObjects)
            {
                if (light != null) Destroy(light);
            }
            lightObjects.Clear();
            lights.Clear();
            flickers.Clear();

            foreach (Spot spot in places)
            {
                ModLog.Try("Monument light", () =>
                {
                    var light = new GameObject("CC monument light");
                    if (spot.Lamp) light.transform.position = spot.At;
                    else light.transform.position = spot.Large ? spot.At : spot.At + Vector3.up * SmallLightHeight;
                    HDAdditionalLightData data = light.AddHDLight(HDLightTypeAndShape.Point);
                    if (spot.Lamp)
                    {
                        data.color = LampColour;
                        data.SetRange(LampRange);
                        data.SetIntensity(LampLumen, LightUnit.Lumen);
                    }
                    else
                    {
                        data.color = new Color(1f, 0.55f, 0.2f);
                        data.SetRange(spot.Large ? LightRange : SmallLightRange);
                        data.SetIntensity(spot.Large ? LightLumen : SmallLightLumen, LightUnit.Lumen);
                    }
                    Light native = light.GetComponent<Light>();
                    if (native != null) native.shadows = LightShadows.None;
                    lightObjects.Add(light);
                    lights.Add(data);
                    flickers.Add(!spot.Lamp);
                });
            }
        }

        private void Update()
        {
            // The monument was removed: its flames and light go now, not at the next month.
            bool gone = false;
            for (int i = 0; i < current.Count; i++)
            {
                if (current[i].Holder == null)
                {
                    gone = true;
                    break;
                }
            }
            if (gone)
            {
                var rest = new List<Spot>();
                foreach (Spot spot in current)
                {
                    if (spot.Holder != null) rest.Add(spot);
                }
                Set(rest);
            }

            if (lights.Count == 0 || lightBroken) return;
            try
            {
                float dusk = WonderDusk.Of(Sun._.hour, Sun._.maxHour);
                for (int i = 0; i < lights.Count; i++)
                {
                    if (lights[i] == null) continue;
                    bool on = dusk >= NightLimit;
                    lights[i].gameObject.SetActive(on);
                    // A flicker of its own for each flame light: the index is the seed. A lamp does not flicker.
                    lights[i].lightDimmer = flickers[i] ? dusk * (0.65f + 0.35f * Mathf.PerlinNoise(Time.time * 3f, i)) : dusk;
                }
            }
            catch (Exception error)
            {
                // Only the light stops: the flames keep burning.
                ModLog.Error("Monument light", error);
                lightBroken = true;
                foreach (HDAdditionalLightData light in lights)
                {
                    if (light != null) light.gameObject.SetActive(false);
                }
            }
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
            if (broken || outlets.Count == 0) return;
            try
            {
                if (changed) SendOutlets();
                SendPlumes(Shine());
                Draw(Time.time);
            }
            catch (Exception ex)
            {
                // One error, not one for each frame: no flames until the scene unloads.
                broken = true;
                ModLog.Error("Monument flames", ex);
            }
        }

        // The shader takes only the light of the sun and the sky, but a flame has its own light: the darker the sky, the stronger the colour.
        private static Vector3 Shine()
        {
            SphericalHarmonicsL2 sky = RenderSettings.ambientProbe;
            return new Vector3(ShineOf(sky[0, 0]), ShineOf(sky[1, 0]), ShineOf(sky[2, 0]));
        }

        private static float ShineOf(float skyLight) => 1f + OwnLight / Mathf.Max(skyLight, DarkestSky);

        private void SendPlumes(Vector3 newShine)
        {
            bool sameShine = (newShine - shine).sqrMagnitude < 0.0004f * newShine.sqrMagnitude;
            if (sameShine) return;
            shine = newShine;
            var data = (PlumeGpu[])Plumes.Clone();
            for (int i = 0; i < data.Length; i++) data[i].color.Scale(shine);
            plumeBuffer.SetData(data);
        }

        private void SendOutlets()
        {
            changed = false;
            OutletGpu[] data = outlets.OrderBy(o => o.Plume).Select(o => o.ToGpu()).ToArray();
            if (outletBuffer == null || outletBuffer.count < data.Length)
            {
                outletBuffer?.Release();
                outletBuffer = NewBuffer<OutletGpu>(Math.Max(4, data.Length * 2));
                properties.SetBuffer(outletsId, outletBuffer);
            }
            outletBuffer.SetData(data);
        }

        // As the game's Smoke.LateUpdate, without the pauses.
        private void Draw(float now)
        {
            Smoke game = Smoke._;
            float wind = VPIGFloraManager._.windDirection * Mathf.Deg2Rad;
            properties.SetFloat(timeId, now);
            properties.SetVector(windId, new Vector4(Mathf.Cos(wind) * game.windSpeed, Mathf.Sin(wind) * game.windSpeed));
            properties.SetVector(cycleId, new Vector4(game.cycleSeconds, 0f, game.lodDistance));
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
            if (Instance == this) Instance = null;
            outletBuffer?.Release();
            plumeBuffer?.Release();
            indices?.Release();
            foreach (GameObject light in lightObjects)
            {
                if (light != null) Destroy(light);
            }
            lightObjects.Clear();
        }

        // ---------- the form of the flames in the game ----------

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
