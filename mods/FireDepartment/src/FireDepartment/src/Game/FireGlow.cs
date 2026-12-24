using System;
using System.Runtime.CompilerServices;
using FireDepartment.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace FireDepartment.Game
{
    /// <summary>The light of one fire on the walls and the ground: one light at each side of the building. Off by day, when nobody can see it.</summary>
    internal sealed class FireGlow : MonoBehaviour
    {
        private const float DistanceToWall = 4f;
        private const float HeightShare = 0.7f; // of the building
        private const float LumenPerRangeSquared = 120f;
        private const float FlickerSpeed = 5f;
        private const float AtNight = 0.4f; // share of the light: the camera takes more light at night

        private static readonly Vector3[] Sides = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        private static readonly Color FireColor = new Color(1f, 0.45f, 0.12f);

        private readonly HDAdditionalLightData[] lights = new HDAdditionalLightData[Sides.Length];
        private bool shining = true;

        /// <summary>Intensity of the fire, 0 to 1.</summary>
        internal float Intensity { get; set; }

        internal static FireGlow Create(Transform parent, Bounds building, float ground)
        {
            var glow = new GameObject("Fire light").AddComponent<FireGlow>();
            glow.transform.SetParent(parent, false);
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
                HDAdditionalLightData light = place.AddHDLight(HDLightTypeAndShape.Point);
                light.color = FireColor;
                light.range = range;
                light.SetIntensity(LumenPerRangeSquared * range * range, LightUnit.Lumen);
                glow.lights[i] = light;
            }
            glow.Flicker();
            return glow;
        }

        private void Update()
        {
            try
            {
                Flicker();
            }
            catch (Exception ex)
            {
                ModLog.Error("Light of the fire", ex);
                enabled = false; // one error, not one for each frame
            }
        }

        private void Flicker()
        {
            float strength = Intensity * Daylight.Dusk * Mathf.Lerp(1f, AtNight, Daylight.Night);
            bool shine = strength > 0.01f;
            if (shine != shining)
            {
                shining = shine;
                foreach (HDAdditionalLightData light in lights) light.gameObject.SetActive(shine);
            }
            if (!shine) return;
            for (int i = 0; i < lights.Length; i++)
            {
                lights[i].lightDimmer = strength * (0.65f + 0.35f * Mathf.PerlinNoise(Time.time * FlickerSpeed, i * 10f));
            }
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
