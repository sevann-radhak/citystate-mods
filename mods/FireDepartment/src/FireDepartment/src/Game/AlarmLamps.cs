using System;
using System.Collections.Generic;
using FireDepartment.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace FireDepartment.Game
{
    /// <summary>
    /// The flashing red lamps above the garage doors that trucks leave. A small box that shines, not a light. Only what is seen:
    /// nothing of it is saved. The owner calls <see cref="Update"/> each frame.
    /// </summary>
    internal sealed class AlarmLamps
    {
        private const float Width = 0.8f, Height = 0.35f, Depth = 0.3f;

        // One mesh and one material for all lamps of the launch.
        private static Mesh mesh;
        private static Material material;

        private readonly List<Lamp> lamps = new List<Lamp>();
        private readonly Transform parent;

        internal AlarmLamps(Transform parent) => this.parent = parent;

        /// <summary>A new lamp above the door of this garage.</summary>
        internal void Add(StationFleet.Parked garage)
        {
            Prepare();
            RoadPoint at = AlarmLamp.PlaceOf(garage.Place, garage.Direction, garage.Type.Length);

            var host = new GameObject("Station alarm lamp");
            host.transform.SetParent(parent, false);
            host.transform.SetPositionAndRotation(new Vector3((float)at.X, (float)at.Y, (float)at.Z),
                Quaternion.LookRotation(new Vector3((float)garage.Direction.X, 0f, (float)garage.Direction.Z), Vector3.up));
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            lamps.Add(new Lamp { Host = host, Renderer = renderer });
        }

        /// <summary>Flashes the lamps and takes away the old ones. In a pause nothing changes.</summary>
        internal void Update()
        {
            float seconds = Time.deltaTime; // game time: 0 in a pause
            if (seconds <= 0f || lamps.Count == 0) return;
            for (int i = lamps.Count - 1; i >= 0; i--)
            {
                Lamp lamp = lamps[i];
                lamp.Age += seconds;
                lamp.Flash += Time.unscaledDeltaTime; // the flashes are not faster in a fast game
                if (lamp.Host == null || AlarmLamp.Over(lamp.Age))
                {
                    if (lamp.Host != null) Object.Destroy(lamp.Host);
                    lamps.RemoveAt(i);
                    continue;
                }
                lamp.Renderer.enabled = AlarmLamp.Lit(lamp.Flash);
                lamps[i] = lamp;
            }
        }

        /// <summary>All lamps go.</summary>
        internal void Clear()
        {
            for (int i = 0; i < lamps.Count; i++)
            {
                if (lamps[i].Host != null) Object.Destroy(lamps[i].Host);
            }
            lamps.Clear();
        }

        private static void Prepare()
        {
            if (mesh == null) mesh = Box(new Vector3(Width, Height, Depth) / 2f);
            if (material != null) return;

            // As the lights of the trucks: unlit and glowing, without a picture.
            Shader unlit = TruckModel.FindShader("HDRP/Unlit") ?? throw new InvalidOperationException("The shader HDRP/Unlit is not in the game.");
            var red = new Color(1f, 0.05f, 0.03f);
            var made = new Material(unlit) { name = "Station alarm lamp" };
            made.SetColor("_UnlitColor", red);
            made.SetColor("_EmissiveColor", red * 2f);
            made.SetFloat("_EmissiveExposureWeight", 0f);
            HDMaterial.ValidateMaterial(made);
            material = made;
        }

        // A box around the origin: four corners for each of the six sides.
        private static Mesh Box(Vector3 half)
        {
            var normals = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var vertices = new Vector3[normals.Length * 4];
            var triangles = new int[normals.Length * 6];
            for (int side = 0; side < normals.Length; side++)
            {
                Vector3 n = normals[side];
                Vector3 u = new Vector3(n.y, n.z, n.x), v = Vector3.Cross(n, u); // u x v = n: the side faces out
                int p = side * 4, t = side * 6;
                vertices[p] = Vector3.Scale(n - u - v, half);
                vertices[p + 1] = Vector3.Scale(n + u - v, half);
                vertices[p + 2] = Vector3.Scale(n + u + v, half);
                vertices[p + 3] = Vector3.Scale(n - u + v, half);
                triangles[t] = triangles[t + 3] = p;
                triangles[t + 1] = p + 1;
                triangles[t + 2] = triangles[t + 4] = p + 2;
                triangles[t + 5] = p + 3;
            }
            var box = new Mesh { name = "Station alarm lamp" };
            box.vertices = vertices;
            box.triangles = triangles;
            box.RecalculateBounds();
            return box;
        }

        private struct Lamp
        {
            internal GameObject Host;
            internal MeshRenderer Renderer;
            internal float Age; // game seconds
            internal float Flash; // real seconds
        }
    }
}
