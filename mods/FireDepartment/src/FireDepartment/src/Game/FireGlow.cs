using System;
using System.Runtime.CompilerServices;
using FireDepartment.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace FireDepartment.Game
{
    /// <summary>
    /// The light of one fire on the walls and the ground: one light at each side of the building. Off by day, when nobody can see it.
    /// The owner (<see cref="FireRunner"/>) chooses each frame whether this glow shines, see <see cref="Shine"/>.
    /// </summary>
    internal sealed class FireGlow : MonoBehaviour
    {
        private const float DistanceToWall = 4f;
        private const float HeightShare = 0.7f; // of the building
        private const float LumenPerRangeSquared = 120f;
        private const float FlickerSpeed = 5f;
        private const float AtNight = 0.4f; // share of the light: the camera takes more light at night
        private const int SidesLit = 2; // of the four sides, the ones nearest to the camera

        private static readonly Vector3[] Sides = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        private static readonly Color FireColor = new Color(1f, 0.45f, 0.12f);

        private readonly HDAdditionalLightData[] lights = new HDAdditionalLightData[Sides.Length];
        private readonly Vector3[] places = new Vector3[Sides.Length];
        private readonly bool[] sideOn = new bool[Sides.Length];

        /// <summary>Intensity of the fire, 0 to 1.</summary>
        internal float Intensity { get; set; }

        /// <summary>The middle of the building: where the fire is.</summary>
        internal Vector3 Center { get; private set; }

        /// <summary>True when the owner chose this glow in the last frame.</summary>
        internal bool Chosen { get; private set; }

        internal static FireGlow Create(Transform parent, Bounds building, float ground)
        {
            var glow = new GameObject("Fire light").AddComponent<FireGlow>();
            glow.transform.SetParent(parent, false);
            glow.Center = building.center;
            float height = building.max.y - ground;
            float range = 10f + 1.5f * Mathf.Max(height, building.size.x, building.size.z);
            for (int i = 0; i < Sides.Length; i++)
            {
                var place = new GameObject("Side");
                place.transform.SetParent(glow.transform, false);
                place.transform.position = new Vector3(
                    building.center.x + Sides[i].x * (building.extents.x + DistanceToWall),
                    ground + height * HeightShare,
                    building.center.z + Sides[i].z * (building.extents.z + DistanceToWall));
                glow.places[i] = place.transform.position;
                HDAdditionalLightData light = place.AddHDLight(HDLightTypeAndShape.Point);
                light.GetComponent<Light>().shadows = LightShadows.None;
                light.color = FireColor;
                light.range = range;
                light.SetIntensity(LumenPerRangeSquared * range * range, LightUnit.Lumen);
                glow.lights[i] = light;
                place.SetActive(false); // off until the owner chooses it
            }
            return glow;
        }

        /// <summary>A factor on the light of this fire: 1 normally, more during an explosion (see Explosions).</summary>
        internal float Boost = 1f;

        /// <summary>
        /// The lights of this frame. Not chosen, or no dusk: all sides are off. Chosen: only the sides nearest to <paramref name="eye"/>
        /// shine, and the others are off. Nothing is allocated.
        /// </summary>
        internal void Shine(bool chosen, Vector3 eye)
        {
            Chosen = chosen;
            float strength = Intensity * Daylight.Dusk * Mathf.Lerp(1f, AtNight, Daylight.Night);
            bool shine = chosen && strength > 0.01f;
            for (int i = 0; i < lights.Length; i++)
            {
                bool on = shine && NearerSides(i, eye) < SidesLit;
                if (on != sideOn[i])
                {
                    sideOn[i] = on;
                    lights[i].gameObject.SetActive(on);
                }
                if (on) lights[i].lightDimmer = strength * Boost * (0.65f + 0.35f * Mathf.PerlinNoise(Time.time * FlickerSpeed, i * 10f));
            }
        }

        // How many sides are nearer to the eye than side i.
        private int NearerSides(int i, Vector3 eye)
        {
            float mine = (places[i] - eye).sqrMagnitude;
            int nearer = 0;
            for (int j = 0; j < places.Length; j++)
            {
                if (j != i && (places[j] - eye).sqrMagnitude < mine) nearer++;
            }
            return nearer;
        }
    }

    /// <summary>The light of the day now, see <see cref="Darkness"/>.</summary>
    internal static class Daylight
    {
        /// <summary>0 by day, 1 at night.</summary>
        internal static float Dusk
        {
            [MethodImpl(MethodImplOptions.NoInlining)] // an error of a missing game field stays in the try of the caller
            get => (float)Darkness.Dusk(Sun._.hour, Sun._.maxHour);
        }

        /// <summary>0 by day and at dusk, 1 when the last light of the sun is gone.</summary>
        internal static float Night
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get => (float)Darkness.Night(Sun._.hour, Sun._.maxHour);
        }
    }
}
