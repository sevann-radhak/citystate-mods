using System;
using System.Collections.Generic;

namespace CityChallenges.Logic
{
    /// <summary>
    /// One fire of a monument, in metres of its model. A large fire has the strong light and the large flame (it stays
    /// under the roof of a lantern); a small one is a bowl of fire with a small light.
    /// </summary>
    public struct FireSpot
    {
        public readonly float X, Y, Z;
        public readonly bool Large;

        public FireSpot(float x, float y, float z, bool large)
        {
            X = x; Y = y; Z = z; Large = large;
        }
    }

    /// <summary>A lamp of a model in metres of the model: a light at night, with no flame.</summary>
    public struct LampSpot
    {
        public readonly float X, Y, Z;

        public LampSpot(float x, float y, float z)
        {
            X = x; Y = y; Z = z;
        }
    }

    /// <summary>A light of the inside view, in metres of the model. Lumen is the strength; Range is the reach in metres.</summary>
    public struct InsideLamp
    {
        public readonly float X, Y, Z, Lumen, Range;

        public InsideLamp(float x, float y, float z, float lumen, float range)
        {
            X = x; Y = y; Z = z; Lumen = lumen; Range = range;
        }
    }

    /// <summary>
    /// The inside view of a monument: its mesh file, the point the camera looks at (in metres of the model), the distance,
    /// the tilt and the turn (degrees from the model's yaw), and its lamps.
    /// </summary>
    public sealed class InsideSpot
    {
        public readonly string File;
        public readonly float X, Y, Z;
        public readonly float Distance, Tilt, Turn;
        public readonly InsideLamp[] Lamps;

        public InsideSpot(string file, float x, float y, float z, float distance, float tilt, float turn, InsideLamp[] lamps)
        {
            File = file; X = x; Y = y; Z = z; Distance = distance; Tilt = tilt; Turn = turn;
            Lamps = lamps ?? new InsideLamp[0];
        }
    }

    /// <summary>A place where a visitor sits or stands, in metres of the model, and the direction in degrees.</summary>
    public struct SeatSpot
    {
        public readonly float X, Y, Z, Yaw;

        public SeatSpot(float x, float y, float z, float yaw)
        {
            X = x; Y = y; Z = z; Yaw = yaw;
        }
    }

    /// <summary>
    /// The table of the monument models: the folder, the slab in metres, the screen heights of the mesh levels,
    /// the colour of the base and the fires. No Unity types. Keys are the wonder ids of wonders.json.
    /// </summary>
    public sealed class MonumentModel
    {
        public string Id { get; private set; }
        public string Folder { get; private set; }
        public float MinX { get; private set; }
        public float MaxX { get; private set; }
        public float MinZ { get; private set; }
        public float MaxZ { get; private set; }
        public float Height { get; private set; }
        /// <summary>Screen height of the close mesh. Only the last stage has one.</summary>
        public float Close { get; private set; }
        /// <summary>Screen height of the normal mesh.</summary>
        public float Normal { get; private set; }
        /// <summary>Colour of the base, sRGB bytes.</summary>
        public byte Red { get; private set; }
        public byte Green { get; private set; }
        public byte Blue { get; private set; }
        public int Stages { get; private set; }
        /// <summary>True when the model is a slab monument (no real building): the five old ones, Palm House and Arch.</summary>
        public bool OnSlab { get; private set; }
        /// <summary>Fires. Shown only at the last stage.</summary>
        public FireSpot[] Fires { get; private set; }
        /// <summary>Lamps by night, shown at the last stage like the fires. Empty for the old five.</summary>
        public LampSpot[] Lamps { get; private set; } = new LampSpot[0];
        /// <summary>True when the stage files are packed (gzip, names end in .gz.txt). The close file is always packed.</summary>
        public bool Packed { get; private set; }
        /// <summary>The largest height difference in metres under the model's footprint. 0 means no check.</summary>
        public float GroundLimit { get; private set; }
        /// <summary>The seats of the model: where a visitor sits. Empty for the models without seats.</summary>
        public SeatSpot[] Seats { get; private set; } = new SeatSpot[0];
        /// <summary>The inside view. Null for every monument but the Pyramid: a null means the monument has no view.</summary>
        public InsideSpot Inside { get; private set; }

        /// <summary>Half sizes for the text of a free place. The slab mesh uses the exact box.</summary>
        public float HalfX { get { return (MaxX - MinX) / 2f; } }
        public float HalfZ { get { return (MaxZ - MinZ) / 2f; } }

        private MonumentModel() { }

        private static readonly MonumentModel[] Rows =
        {
            new MonumentModel
            {
                Id = "obelisk", Folder = "Obelisk",
                MinX = -6f, MaxX = 6f, MinZ = -6f, MaxZ = 6f,
                Height = 26.8f, Close = 0.23f, Normal = 0.045f,
                Red = 90, Green = 79, Blue = 65, Stages = 1, OnSlab = true,
                Fires = new[]
                {
                    new FireSpot(-4.5f, 1.88f, -4.5f, false),
                    new FireSpot(4.5f, 1.88f, -4.5f, false),
                    new FireSpot(4.5f, 1.88f, 4.5f, false),
                    new FireSpot(-4.5f, 1.88f, 4.5f, false)
                }
            },
            new MonumentModel
            {
                Id = "stonehenge", Folder = "Stonehenge",
                MinX = -20f, MaxX = 20f, MinZ = -20f, MaxZ = 20f,
                Height = 7.6f, Close = 0.40f, Normal = 0.08f,
                Red = 85, Green = 97, Blue = 54, Stages = 1, OnSlab = true,
                Fires = new FireSpot[0]
            },
            new MonumentModel
            {
                Id = "moai", Folder = "Moai",
                MinX = -11.6f, MaxX = 11.6f, MinZ = -7f, MaxZ = 7f,
                Height = 8.53f, Close = 0.30f, Normal = 0.06f,
                Red = 98, Green = 90, Blue = 76, Stages = 1, OnSlab = true,
                Fires = new FireSpot[0]
            },
            new MonumentModel
            {
                Id = "pisa", Folder = "Pisa",
                MinX = -17f, MaxX = 17f, MinZ = -17f, MaxZ = 17f,
                Height = 57.23f, Close = 0.40f, Normal = 0.08f,
                Red = 146, Green = 137, Blue = 120, Stages = 1, OnSlab = true,
                Fires = new FireSpot[0]
            },
            new MonumentModel
            {
                Id = "lighthouse", Folder = "Lighthouse",
                MinX = -30.4f, MaxX = 30.4f, MinZ = -35.0f, MaxZ = 35.4f,
                Height = 100f, Close = 0.45f, Normal = 0.10f,
                Red = 208, Green = 193, Blue = 170, Stages = 4, OnSlab = true,
                Fires = new[]
                {
                    new FireSpot(0f, 89.4f, 5f, true),
                    new FireSpot(-4.6f, 7.2f, -12.2f, false),
                    new FireSpot(4.6f, 7.2f, -12.2f, false),
                    new FireSpot(-5.6f, 1.9f, -34.2f, false),
                    new FireSpot(5.6f, 1.9f, -34.2f, false)
                },
                Seats = LighthouseSeats()
            },
            new MonumentModel
            {
                Id = "factory", Folder = "Factory",
                MinX = -24f, MaxX = 24f, MinZ = -18f, MaxZ = 18f,
                Height = 38f, Close = 0.300f, Normal = 0.060f,
                Red = 132, Green = 118, Blue = 100, Stages = 2, OnSlab = false,
                Fires = new FireSpot[0],
                Lamps = new[] { new LampSpot(-15f, 3.6f, -17.8f), new LampSpot(-11.4f, 3.6f, -17.8f), new LampSpot(11f, 3.4f, -17.9f) },
            },
            new MonumentModel
            {
                Id = "market", Folder = "Market",
                MinX = -24f, MaxX = 24f, MinZ = -18f, MaxZ = 18f,
                Height = 20f, Close = 0.200f, Normal = 0.040f,
                Red = 150, Green = 142, Blue = 130, Stages = 2, OnSlab = false,
                Fires = new FireSpot[0],
                Lamps = new[] { new LampSpot(-4.5f, 5.2f, -16.6f), new LampSpot(4.5f, 5.2f, -16.6f), new LampSpot(23.6f, 4.2f, 1.7f) },
            },
            new MonumentModel
            {
                Id = "offices", Folder = "Offices",
                MinX = -18f, MaxX = 18f, MinZ = -18f, MaxZ = 18f,
                Height = 41f, Close = 0.340f, Normal = 0.065f,
                Red = 142, Green = 100, Blue = 82, Stages = 2, OnSlab = false,
                Fires = new FireSpot[0],
                Lamps = new[] { new LampSpot(-2.2f, 3.6f, -17.8f), new LampSpot(2.2f, 3.6f, -17.8f) },
            },
            new MonumentModel
            {
                Id = "palmhouse", Folder = "PalmHouse",
                MinX = -38f, MaxX = 38f, MinZ = -19f, MaxZ = 19f,
                Height = 20f, Close = 0.200f, Normal = 0.040f,
                Red = 170, Green = 160, Blue = 138, Stages = 2, OnSlab = true,
                Fires = new FireSpot[0],
                Lamps = new[] { new LampSpot(-3.6f, 4f, -16.4f), new LampSpot(3.6f, 4f, -16.4f) },
            },
            new MonumentModel
            {
                Id = "library", Folder = "Library",
                MinX = -18f, MaxX = 18f, MinZ = -18f, MaxZ = 18f,
                Height = 40f, Close = 0.340f, Normal = 0.065f,
                Red = 176, Green = 150, Blue = 108, Stages = 2, OnSlab = false,
                Fires = new FireSpot[0],
                Lamps = new[] { new LampSpot(0f, 5f, -15.2f), new LampSpot(-10.8f, 5f, -10.8f), new LampSpot(10.8f, 5f, -10.8f) },
            },
            new MonumentModel
            {
                Id = "arch", Folder = "Arch",
                MinX = -26f, MaxX = 26f, MinZ = -15f, MaxZ = 15f,
                Height = 50f, Close = 0.380f, Normal = 0.075f,
                Red = 176, Green = 164, Blue = 140, Stages = 2, OnSlab = true,
                Fires = new FireSpot[0],
                Lamps = new[] { new LampSpot(-9f, 3f, -11.5f), new LampSpot(9f, 3f, -11.5f) },
            },
            new MonumentModel
            {
                Id = "pyramid", Folder = "Pyramid",
                MinX = -85f, MaxX = 85f, MinZ = -102.5f, MaxZ = 102.5f,
                Height = 95.8f, Close = 0.90f, Normal = 0.20f,
                Red = 190, Green = 172, Blue = 138, Stages = 5, OnSlab = true,
                Packed = true, GroundLimit = 10f,
                Fires = PyramidFires(),
                Lamps = new[] { new LampSpot(-57.5f, 5.3f, -77f) },
                Seats = PyramidSeats(),
                Inside = PyramidInside()
            }
        };

        /// <summary>The twelve seats on the Lighthouse terrace, turned to the -Z side of the model.</summary>
        private static SeatSpot[] LighthouseSeats()
        {
            var seats = new SeatSpot[12];
            for (int i = 0; i < seats.Length; i++)
            {
                seats[i] = new SeatSpot(-20f + 3.6f * i, 0.35f, -22f, 180f);
            }
            return seats;
        }

        /// <summary>The eight small fires along the two sides of the way to the entrance.</summary>
        private static FireSpot[] PyramidFires()
        {
            float[] zs = { -64f, -73f, -82f, -91f };
            var fires = new FireSpot[8];
            for (int i = 0; i < zs.Length; i++)
            {
                fires[2 * i] = new FireSpot(-12f, 2.7f, zs[i], false);
                fires[2 * i + 1] = new FireSpot(12f, 2.7f, zs[i], false);
            }
            return fires;
        }

        /// <summary>
        /// The inside view of the Pyramid: the file, the look-at point, distance, tilt, turn and the ten lamps.
        /// The file is not in StageFiles: a missing inside file never takes away the whole model.
        /// </summary>
        private static InsideSpot PyramidInside()
        {
            return new InsideSpot("inside_close.gz.txt", 0f, 36f, -2f, 135f, 8f, 90f, new[]
            {
                new InsideLamp(1.3f, 11.6f, -36.0f, 5400f, 10.7f),
                new InsideLamp(1.1f, 23.0f, -15.0f, 21100f, 21.0f),
                new InsideLamp(1.0f, 28.9f, -5.0f, 30100f, 25.1f),
                new InsideLamp(1.0f, 33.9f, 5.0f, 30100f, 25.1f),
                new InsideLamp(1.0f, 38.9f, 15.0f, 30100f, 25.1f),
                new InsideLamp(1.5f, 38.4f, 21.0f, 2500f, 7.3f),
                new InsideLamp(3.0f, 40.4f, 25.5f, 15900f, 18.2f),
                new InsideLamp(3.0f, 40.4f, 32.5f, 15900f, 18.2f),
                new InsideLamp(1.9f, 23.0f, 20.5f, 32000f, 25.9f),
                new InsideLamp(0.9f, 2.3f, -16.0f, 4700f, 9.9f),
            });
        }

        /// <summary>
        /// The 24 seats of the Pyramid's front: twelve x positions, each with a seat facing the front (yaw 180)
        /// and one facing the pyramid (yaw 0).
        /// </summary>
        private static SeatSpot[] PyramidSeats()
        {
            float[] xs = { -33.8f, -33f, -32.2f, -22.8f, -22f, -21.2f, 21.2f, 22f, 22.8f, 32.2f, 33f, 33.8f };
            var seats = new SeatSpot[xs.Length * 2];
            for (int i = 0; i < xs.Length; i++)
            {
                seats[2 * i] = new SeatSpot(xs[i], 0.35f, -59.25f, 180f);
                seats[2 * i + 1] = new SeatSpot(xs[i], 0.35f, -95.25f, 0f);
            }
            return seats;
        }

        /// <summary>All the rows, in the order of the table.</summary>
        public static IReadOnlyList<MonumentModel> All { get { return Rows; } }

        /// <summary>The row of a wonder id, or null for an unknown id.</summary>
        public static MonumentModel Find(string id)
        {
            foreach (MonumentModel row in Rows)
            {
                if (row.Id == id) return row;
            }
            return null;
        }

        /// <summary>
        /// The slab mesh: a box from y 0 to 0.3 over the slab. Visible: 12 triangles. Not visible: the same 12 triangles
        /// with three equal corners each, so nothing is drawn but the slab keeps its size for the game.
        /// </summary>
        public MeshData SlabMesh(bool visible)
        {
            var box = new MeshBuilder();
            box.Box(MinX, MaxX, 0f, 0.3f, MinZ, MaxZ);
            MeshData mesh = box.Build();
            if (!visible)
            {
                for (int t = 0; t < mesh.Triangles.Length; t += 3)
                {
                    int first = mesh.Triangles[t];
                    mesh.Triangles[t + 1] = first;
                    mesh.Triangles[t + 2] = first;
                }
            }
            return mesh;
        }

        /// <summary>Metres of the foot picture from one edge to the next. The picture repeats, so a stone is never stretched.</summary>
        public const float FootMetres = 4f;

        /// <summary>The lowest point of the foot, in metres below the slab.</summary>
        public const float FootBottom = -3.0f;

        /// <summary>
        /// The base: a box from y -3.0 to 0.25, 0.02 m inside the slab on each side, with no bottom. On the sides the UV is
        /// the distance in metres divided by 4 (u along the side, v = y / 4), so the foot picture keeps its scale.
        /// </summary>
        public MeshData BaseMesh()
        {
            var box = new MeshBuilder();
            box.Box(MinX + 0.02f, MaxX - 0.02f, FootBottom, 0.25f, MinZ + 0.02f, MaxZ - 0.02f, withBottom: false, worldUv: true);
            return box.Build();
        }

        /// <summary>The base colour as sRGB values from 0 to 1. Used only when the foot picture is missing.</summary>
        public float[] BaseColour()
        {
            return new[] { Red / 255f, Green / 255f, Blue / 255f };
        }

        /// <summary>The names of the files of the model that the game reads, for its last stage and all stages.</summary>
        public IEnumerable<string> StageFiles(int stage)
        {
            string ending = Packed ? ".gz.txt" : ".txt";
            yield return "stage" + stage + ending;
            yield return "stage" + stage + "_far" + ending;
            if (stage == Stages) yield return "stage" + stage + "_close.gz.txt";
        }
    }

    /// <summary>A triangle mesh in plain arrays: 3 numbers a position, 3 a normal, 4 a tangent, 2 a UV, 3 indices a triangle.</summary>
    public sealed class MeshData
    {
        public float[] Positions;
        public float[] Normals;
        public float[] Tangents;
        public float[] Uvs;
        public int[] Triangles;

        public int VertexCount { get { return Positions.Length / 3; } }
    }

    /// <summary>Builds a box with one normal, one tangent and one UV set for each of its 24 corners.</summary>
    internal sealed class MeshBuilder
    {
        private readonly List<float> positions = new List<float>();
        private readonly List<float> normals = new List<float>();
        private readonly List<float> tangents = new List<float>();
        private readonly List<float> uvs = new List<float>();
        private readonly List<int> triangles = new List<int>();

        /// <summary>A box between the given bounds. Triangles face outward: the cross product of each one points along its normal.</summary>
        public void Box(float minX, float maxX, float minY, float maxY, float minZ, float maxZ, bool withBottom = true, bool worldUv = false)
        {
            // Each face: four corners and the normal. The corners are ordered so the face's triangles point outward.
            Face(new[] { new[] { minX, minY, minZ }, new[] { maxX, minY, minZ }, new[] { maxX, maxY, minZ }, new[] { minX, maxY, minZ } }, new[] { 0f, 0f, -1f }, worldUv);
            Face(new[] { new[] { minX, minY, maxZ }, new[] { maxX, minY, maxZ }, new[] { maxX, maxY, maxZ }, new[] { minX, maxY, maxZ } }, new[] { 0f, 0f, 1f }, worldUv);
            Face(new[] { new[] { minX, minY, minZ }, new[] { minX, maxY, minZ }, new[] { minX, maxY, maxZ }, new[] { minX, minY, maxZ } }, new[] { -1f, 0f, 0f }, worldUv);
            Face(new[] { new[] { maxX, minY, minZ }, new[] { maxX, maxY, minZ }, new[] { maxX, maxY, maxZ }, new[] { maxX, minY, maxZ } }, new[] { 1f, 0f, 0f }, worldUv);
            Face(new[] { new[] { minX, maxY, minZ }, new[] { maxX, maxY, minZ }, new[] { maxX, maxY, maxZ }, new[] { minX, maxY, maxZ } }, new[] { 0f, 1f, 0f }, worldUv);
            if (withBottom)
            {
                Face(new[] { new[] { minX, minY, minZ }, new[] { maxX, minY, minZ }, new[] { maxX, minY, maxZ }, new[] { minX, minY, maxZ } }, new[] { 0f, -1f, 0f }, worldUv);
            }
        }

        private void Face(float[][] corners, float[] normal, bool worldUv)
        {
            // Flip the order when the first triangle points inward.
            float ax = corners[1][0] - corners[0][0], ay = corners[1][1] - corners[0][1], az = corners[1][2] - corners[0][2];
            float bx = corners[2][0] - corners[0][0], by = corners[2][1] - corners[0][1], bz = corners[2][2] - corners[0][2];
            float cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
            if (cx * normal[0] + cy * normal[1] + cz * normal[2] < 0f)
            {
                corners = new[] { corners[3], corners[2], corners[1], corners[0] };
            }

            float[] tangent = Tangent(normal);
            int first = positions.Count / 3;
            float[][] uv = { new[] { 0f, 0f }, new[] { 1f, 0f }, new[] { 1f, 1f }, new[] { 0f, 1f } };
            for (int i = 0; i < 4; i++)
            {
                positions.AddRange(corners[i]);
                normals.AddRange(normal);
                tangents.AddRange(new[] { tangent[0], tangent[1], tangent[2], 1f });
                if (worldUv)
                {
                    // Metres on the face, divided by the picture's metres: a side runs along its horizontal axis and up.
                    float[] at = corners[i];
                    if (normal[0] != 0f) uvs.AddRange(new[] { at[2] / MonumentModel.FootMetres, at[1] / MonumentModel.FootMetres });
                    else if (normal[2] != 0f) uvs.AddRange(new[] { at[0] / MonumentModel.FootMetres, at[1] / MonumentModel.FootMetres });
                    else uvs.AddRange(new[] { at[0] / MonumentModel.FootMetres, at[2] / MonumentModel.FootMetres });
                }
                else
                {
                    uvs.AddRange(uv[i]);
                }
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        /// <summary>A unit vector at a right angle to the normal.</summary>
        private static float[] Tangent(float[] n)
        {
            // Cross with the axis that is least parallel to the normal.
            float[] axis = Math.Abs(n[1]) < 0.9f ? new[] { 0f, 1f, 0f } : new[] { 1f, 0f, 0f };
            float x = n[1] * axis[2] - n[2] * axis[1];
            float y = n[2] * axis[0] - n[0] * axis[2];
            float z = n[0] * axis[1] - n[1] * axis[0];
            float length = (float)Math.Sqrt(x * x + y * y + z * z);
            return new[] { x / length, y / length, z / length };
        }

        public MeshData Build()
        {
            return new MeshData
            {
                Positions = positions.ToArray(),
                Normals = normals.ToArray(),
                Tangents = tangents.ToArray(),
                Uvs = uvs.ToArray(),
                Triangles = triangles.ToArray()
            };
        }
    }
}
