using System;
using System.Runtime.CompilerServices;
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
            float strength = Intensity * Daylight.Dusk;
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

    /// <summary>The evening of the game: the sun goes down from 16:00 and stops at the end of dusk (Sun.maxHour, 17:09).</summary>
    internal static class Daylight
    {
        private const float DuskBegins = 16f;

        /// <summary>0 by day, 1 at the darkest moment.</summary>
        internal static float Dusk
        {
            [MethodImpl(MethodImplOptions.NoInlining)] // an error of a missing game field stays in the try of the caller
            get => Mathf.InverseLerp(DuskBegins, Sun._.maxHour, Sun._.hour);
        }
    }
}
