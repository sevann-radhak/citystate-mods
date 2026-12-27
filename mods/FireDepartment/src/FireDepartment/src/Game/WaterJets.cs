using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FireDepartment.Game
{
    /// <summary>
    /// The water of the trucks at a fire: a stream from the truck to a wall of the building, and mist where it hits. Each jet has its own
    /// two meshes with a small box around them, because the game draws transparent things in the order of these boxes.
    /// </summary>
    internal sealed class WaterJets
    {
        // The nearest jets to the camera within this distance, and no more than this many.
        private const float ViewMetres = 500f;
        private const float NearMetres = 150f;
        private const int MostJets = 6;

        // Seconds that the crew needs at the fire before the water comes.
        private const float ReadySeconds = 3f;

        // Farther away than this, a jet does not reach the building.
        private const float Reach = 75f;

        private const int Drops = 500, FarDrops = 200;
        private const int Puffs = 120, FarPuffs = 50;
        private const float DropWidth = 0.28f, DropLength = 0.55f;
        private const float PuffSize = 2f, PuffRadius = 2.2f, PuffSeconds = 0.9f;
        private const float Rough = 0.85f; // of the edge of a drop and of its width
        internal static float ByDay = 0.92f, ByNight = 0.65f; // unlit: it does not take the light of the evening

        private static readonly Vector3 Gravity = Vector3.down * 9.81f;
        private static readonly Color Colour = new Color(0.9f, 0.93f, 0.96f);

        // The same numbers for the drops and puffs of all jets.
        private static Vector4[] dropShape; // side, height, width, start in the stream
        private static Vector4[] puffShape; // direction, start in the mist
        private static Texture2D texture;
        private static Material streamMaterial, mistMaterial;

        private readonly Dictionary<TruckObject, Jet> jets = new Dictionary<TruckObject, Jet>();
        private readonly List<(TruckObject Truck, Vector3 From, Vector3 Target, float Metres, float Ready)> wanted =
            new List<(TruckObject, Vector3, Vector3, float, float)>();
        private readonly List<TruckObject> over = new List<TruckObject>();
        private bool failed;
        private bool spraying; // water comes out of a truck in this frame
        private Vector3 pumpAt, waterAt;

        /// <summary>The nearest truck to the camera whose water comes now: where the truck is and where its water hits.</summary>
        internal bool TryGetSpray(out Vector3 pump, out Vector3 water)
        {
            pump = pumpAt;
            water = waterAt;
            return spraying;
        }

        /// <summary>
        /// Water of this truck from <paramref name="from"/> to this place in this frame. A new stream starts after
        /// <paramref name="ready"/> seconds.
        /// </summary>
        internal void Want(TruckObject truck, Vector3 from, Vector3 target, float metresToCamera, float ready = ReadySeconds)
        {
            if (metresToCamera <= ViewMetres) wanted.Add((truck, from, target, metresToCamera, ready));
        }

        /// <summary>Each frame, after all calls of <see cref="Want"/>.</summary>
        internal void Draw()
        {
            spraying = false;
            if (failed || (wanted.Count == 0 && jets.Count == 0)) return;
            try
            {
                wanted.Sort((a, b) => a.Metres.CompareTo(b.Metres));
                float now = Time.time; // game time: the water stops in a pause
                foreach (Jet jet in jets.Values) jet.Wanted = false;
                for (int i = 0; i < wanted.Count && i < MostJets; i++)
                {
                    (TruckObject truck, Vector3 from, Vector3 target, float metres, float ready) = wanted[i];
                    if (Vector3.Distance(from, target) > Reach) continue;
                    // The water comes from another place now (the roof or the tip of the ladder): a new stream.
                    if (jets.TryGetValue(truck, out Jet jet) && (jet.From - from).sqrMagnitude > 1f)
                    {
                        End(truck);
                        jet = null;
                    }
                    if (jet == null)
                    {
                        Prepare();
                        jets[truck] = jet = new Jet(from, target, now + ready);
                    }
                    jet.Wanted = true;
                    jet.Metres = metres;
                    if (!spraying && now >= jet.Start)
                    {
                        spraying = true; // the list is sorted: the first one is the nearest
                        pumpAt = truck.Root.transform.position;
                        waterAt = target;
                    }
                }
                wanted.Clear();

                float bright = Mathf.Lerp(ByDay, ByNight, Daylight.Dusk);
                SetColour(streamMaterial, bright, 0.22f);
                SetColour(mistMaterial, bright, 0.14f);
                Transform view = Metropolis_Camera.cam.transform;
                over.Clear();
                foreach (KeyValuePair<TruckObject, Jet> pair in jets)
                {
                    if (!pair.Value.Update(now, view)) over.Add(pair.Key);
                }
                foreach (TruckObject truck in over) End(truck);
            }
            catch (Exception ex)
            {
                ModLog.Error("Water", ex);
                failed = true; // one error, not one for each frame
                Clear();
            }
        }

        /// <summary>No water any more.</summary>
        internal void Clear()
        {
            spraying = false;
            foreach (Jet jet in jets.Values) jet.Destroy();
            jets.Clear();
            wanted.Clear();
        }

        private void End(TruckObject truck)
        {
            jets[truck].Destroy();
            jets.Remove(truck);
        }

        // ---------- the look ----------

        private static void Prepare()
        {
            if (texture != null) return;

            // A soft spot with a rough edge.
            texture = new Texture2D(32, 64, TextureFormat.RGBA32, true) { name = "Water" };
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x - 15.5f) / 16f, dy = (y - 31.5f) / 32f;
                    float noise = 1f - Rough + Rough * 2f * Mathf.PerlinNoise(x * 0.35f, y * 0.18f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - dx * dx - dy * dy) * noise)));
                }
            }
            texture.Apply(true, true);
            streamMaterial = Transparent("Water stream");
            mistMaterial = Transparent("Water mist");

            // Even spread without a pattern: steps of irrational numbers.
            dropShape = new Vector4[Drops];
            for (int i = 0; i < Drops; i++)
            {
                float angle = i * 2.399963f, radius = Mathf.Sqrt(Mathf.Repeat(i * 0.7548777f, 1f));
                dropShape[i] = new Vector4(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius,
                    DropWidth * (1f - Rough * Mathf.Repeat(i * 0.3819661f, 1f)), Mathf.Repeat(i * 0.61803399f, 1f));
            }
            puffShape = new Vector4[Puffs];
            for (int i = 0; i < Puffs; i++)
            {
                float angle = i * 2.399963f, height = Mathf.Repeat(i * 0.7548777f, 1f) * 2f - 1f, around = Mathf.Sqrt(1f - height * height);
                puffShape[i] = new Vector4(around * Mathf.Cos(angle), height, around * Mathf.Sin(angle), Mathf.Repeat(i * 0.61803399f, 1f));
            }
        }

        private static Material Transparent(string name)
        {
            Shader unlit = TruckModel.FindShader("HDRP/Unlit") ?? throw new InvalidOperationException("The shader HDRP/Unlit is not in the game.");
            var material = new Material(unlit) { name = name };
            material.SetTexture("_UnlitColorMap", texture);
            material.SetFloat("_DoubleSidedEnable", 1f);
            material.SetFloat("_SurfaceType", 1f);
            material.SetFloat("_BlendMode", 0f);
            HDMaterial.ValidateMaterial(material);
            return material;
        }

        private static void SetColour(Material material, float bright, float opacity)
        {
            if (material != null) material.SetColor("_UnlitColor", new Color(Colour.r * bright, Colour.g * bright, Colour.b * bright, opacity));
        }

        private sealed class Jet
        {
            internal bool Wanted;
            internal float Metres; // to the camera
            internal Vector3 From => from;
            internal float Start => start; // game time of the first drop

            private readonly Vector3 from, target;
            private readonly float seconds; // of a drop from the truck to the wall
            private readonly Sheet stream, mist;
            private readonly float start;
            private float stop = float.PositiveInfinity;

            internal Jet(Vector3 from, Vector3 target, float start)
            {
                this.from = from;
                this.target = target;
                this.start = start;
                seconds = Mathf.Clamp(Vector3.Distance(from, target) / 20f, 0.9f, 2.5f);

                var box = new Bounds(from, Vector3.one);
                box.Encapsulate(target);
                box.Encapsulate(new Vector3((from.x + target.x) / 2f, target.y + 8f, (from.z + target.z) / 2f));
                box.Expand(8f);
                stream = new Sheet("Water stream", streamMaterial, Drops, box);
                mist = new Sheet("Water mist", mistMaterial, Puffs, box);
            }

            /// <summary>False when the last drop has fallen.</summary>
            internal bool Update(float now, Transform view)
            {
                if (Wanted) stop = float.PositiveInfinity;
                else if (float.IsPositiveInfinity(stop)) stop = now;
                if (now > stop + seconds + PuffSeconds) return false;

                bool near = Metres <= NearMetres;
                ShowStream(now, view.position, near ? Drops : FarDrops, near ? 1f : 1.6f);
                ShowMist(now, view, near ? Puffs : FarPuffs, near ? 1f : 1.5f);
                return true;
            }

            internal void Destroy()
            {
                stream.Destroy();
                mist.Destroy();
            }

            private void ShowStream(float now, Vector3 eye, int count, float wide)
            {
                // The jet moves slowly over the wall.
                Vector3 across = Vector3.Cross(target - from, Vector3.up).normalized;
                Vector3 aim = target + across * (1.2f * Mathf.Sin(now * 0.7f + from.x)) + Vector3.up * (0.7f * Mathf.Sin(now * 0.43f + from.z));
                Vector3 first = (aim - from) / seconds - Gravity * (seconds / 2f);
                Vector3[] corners = stream.Corners;
                for (int i = 0; i < count; i++)
                {
                    Vector4 shape = dropShape[i];
                    float share = Mathf.Repeat(now / seconds + shape.w, 1f), t = share * seconds;
                    float left = now - t; // when the drop left the truck
                    if (left < start || left > stop)
                    {
                        stream.Hide(i);
                        continue;
                    }
                    Vector3 speed = first + Gravity * t, along = speed.normalized;
                    Vector3 right = Vector3.Cross(along, Vector3.up).normalized, up = Vector3.Cross(right, along);
                    float spread = 0.06f + 1.7f * share * share;
                    Vector3 at = from + first * t + Gravity * (t * t / 2f) + (right * shape.x + up * shape.y) * spread;
                    Vector3 side = Vector3.Cross(along, eye - at).normalized * (shape.z * (0.7f + 1.3f * share) * wide);
                    Vector3 length = along * (DropLength * (1f - 0.33f * share) * wide);
                    int p = i * 4;
                    corners[p] = at - side - length;
                    corners[p + 1] = at + side - length;
                    corners[p + 2] = at - side + length;
                    corners[p + 3] = at + side + length;
                }
                stream.Send(count);
            }

            private void ShowMist(float now, Transform view, int count, float wide)
            {
                Vector3 back = (from - target).normalized * 0.6f, right = view.right, up = view.up;
                Vector3[] corners = mist.Corners;
                for (int i = 0; i < count; i++)
                {
                    Vector4 shape = puffShape[i];
                    float share = Mathf.Repeat(now / PuffSeconds + shape.w, 1f);
                    float left = now - share * PuffSeconds - seconds; // when its water left the truck
                    if (left < start || left > stop)
                    {
                        mist.Hide(i);
                        continue;
                    }
                    Vector3 at = target + (new Vector3(shape.x, shape.y, shape.z) + back) * (PuffRadius * share) + Vector3.down * (3f * share * share);
                    float half = PuffSize * (0.15f + 0.85f * share) / 2f * wide;
                    Vector3 x = right * half, y = up * half;
                    int p = i * 4;
                    corners[p] = at - x - y;
                    corners[p + 1] = at + x - y;
                    corners[p + 2] = at - x + y;
                    corners[p + 3] = at + x + y;
                }
                mist.Send(count);
            }
        }

        /// <summary>A mesh of separate squares that all get a new place in each frame.</summary>
        private sealed class Sheet
        {
            internal readonly Vector3[] Corners;

            private const MeshUpdateFlags Fast = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

            private readonly GameObject host;
            private readonly Mesh mesh;
            private int sent;

            internal Sheet(string name, Material material, int count, Bounds box)
            {
                Corners = new Vector3[count * 4];
                var uv = new Vector2[count * 4];
                var index = new int[count * 6];
                for (int i = 0; i < count; i++)
                {
                    int p = i * 4, t = i * 6;
                    uv[p + 1] = new Vector2(1f, 0f);
                    uv[p + 2] = new Vector2(0f, 1f);
                    uv[p + 3] = new Vector2(1f, 1f);
                    index[t] = p;
                    index[t + 1] = index[t + 4] = p + 1;
                    index[t + 2] = index[t + 3] = p + 2;
                    index[t + 5] = p + 3;
                }
                mesh = new Mesh { name = name };
                mesh.MarkDynamic();
                mesh.vertices = Corners;
                mesh.uv = uv;
                mesh.triangles = index;
                mesh.bounds = box;

                host = new GameObject(name);
                host.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = host.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            internal void Hide(int square)
            {
                int p = square * 4;
                Corners[p] = Corners[p + 1] = Corners[p + 2] = Corners[p + 3] = Vector3.zero;
            }

            /// <summary>Shows the first squares and hides the others.</summary>
            internal void Send(int count)
            {
                for (int i = count; i < sent; i++) Hide(i);
                sent = count;
                mesh.SetVertices(Corners, 0, Corners.Length, Fast);
            }

            internal void Destroy()
            {
                UnityEngine.Object.Destroy(mesh);
                UnityEngine.Object.Destroy(host);
            }
        }
    }
}
