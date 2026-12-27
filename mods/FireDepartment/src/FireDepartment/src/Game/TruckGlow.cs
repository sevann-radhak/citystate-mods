using System;
using System.Collections.Generic;
using FireDepartment.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace FireDepartment.Game
{
    /// <summary>
    /// The coloured light of the flashing lights of the nearest fire trucks, on the road and the walls around them. Only at dusk.
    /// A small pool of point lights: one for each of the nearest trucks, up to <see cref="Lights"/> within <see cref="MetresMax"/>.
    /// </summary>
    internal sealed class TruckGlow : MonoBehaviour
    {
        // The pool: one light for each of the nearest trucks, and no truck farther away than this.
        private const int Lights = 4;
        private const float MetresMax = 300f;

        // Below this dusk, the lights are off.
        private const float DuskOff = 0.01f;

        /// <summary>Light of each square metre of range, in lumen.</summary>
        internal static float LumenPerRangeSquared = 100f;

        /// <summary>Range of each light in metres.</summary>
        internal static float Range = 18f;

        private readonly HDAdditionalLightData[] lights = new HDAdditionalLightData[Lights];
        private bool shining;
        private int lit; // lights switched on by the last Show

        internal static TruckGlow Create(Transform parent)
        {
            var glow = new GameObject("Truck lights").AddComponent<TruckGlow>();
            glow.transform.SetParent(parent, false);
            for (int i = 0; i < Lights; i++)
            {
                var place = new GameObject("Truck light " + i);
                place.transform.SetParent(glow.transform, false);
                HDAdditionalLightData light = place.AddHDLight(HDLightTypeAndShape.Point);
                light.GetComponent<Light>().shadows = LightShadows.None;
                glow.lights[i] = light;
                place.SetActive(false);
            }
            return glow;
        }

        /// <summary>
        /// Lights the nearest trucks. <paramref name="spots"/> is sorted by distance: where the truck is, its distance from the camera and
        /// its lit beam (Off: both beams are off now, the light is dark) and the colour of that beam from the truck's model.
        /// No spot within the distance, or no dusk: all lights are off.
        /// </summary>
        internal void Show(List<(Vector3 At, float Metres, Beam Lit, Color Colour)> spots)
        {
            float dusk = Daylight.Dusk;
            int count = 0;
            while (count < Lights && count < spots.Count && spots[count].Metres <= MetresMax) count++;
            SetShining(dusk > DuskOff && count > 0);
            lit = count;
            if (!shining) return;

            for (int i = 0; i < Lights; i++)
            {
                HDAdditionalLightData light = lights[i];
                if (i >= count)
                {
                    light.lightDimmer = 0f;
                    continue;
                }

                var (at, _, lit, colour) = spots[i];
                light.transform.position = at;
                light.color = colour;
                light.range = Range;
                light.SetIntensity(LumenPerRangeSquared * Range * Range * Even(colour), LightUnit.Lumen);
                light.lightDimmer = lit == Beam.Off ? 0f : dusk;
            }
        }

        // The eye sees red darker than white: more light for a dark colour and less for a bright one.
        private static float Even(Color colour) => Mathf.Sqrt(0.5f / Mathf.Max(0.05f, 0.2126f * colour.r + 0.7152f * colour.g + 0.0722f * colour.b));

        /// <summary>Truck lights that are switched on now: the fire budget counts them. Zero when all are off.</summary>
        internal int Switched => shining ? lit : 0;

        /// <summary>All lights off: no trucks with lights on, or the fire trucks are gone.</summary>
        internal void Clear() => SetShining(false);

        private void SetShining(bool shine)
        {
            if (shine == shining) return;
            shining = shine;
            foreach (HDAdditionalLightData light in lights) light.gameObject.SetActive(shine);
        }

        // The lights are children of this object: they are destroyed with it.
        private void OnDestroy()
        {
            foreach (HDAdditionalLightData light in lights)
            {
                if (light != null) Destroy(light.gameObject);
            }
        }
    }
}
