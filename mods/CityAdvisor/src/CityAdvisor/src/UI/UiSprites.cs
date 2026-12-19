using System;
using UnityEngine;

namespace CityAdvisor.src.UI
{
    // Round and tree sprites made in code, so the mod needs no image files except icon.png.
    public static class UiSprites
    {
        private static Sprite disc, ring, tree;

        public static Sprite Disc
        {
            get
            {
                if (disc == null)
                {
                    disc = Make(64, (x, y) => Mathf.Clamp01((0.97f - Mathf.Sqrt((x * x) + (y * y))) * 40f));
                }

                return disc;
            }
        }

        public static Sprite Ring
        {
            get
            {
                if (ring == null)
                {
                    ring = Make(64, (x, y) =>
                    {
                        float r = Mathf.Sqrt((x * x) + (y * y));
                        return Mathf.Clamp01((0.97f - r) * 40f) * Mathf.Clamp01((r - 0.78f) * 40f);
                    });
                }
                return ring;
            }
        }

        // A simple tree (round crown and trunk), used for nature and parks: the game has no tree icon in its UI.
        public static Sprite Tree
        {
            get
            {
                if (tree == null)
                {
                    tree = Make(64, (x, y) =>
                    {
                        float dy = y - 0.2f;
                        float crown = Mathf.Clamp01((0.62f - Mathf.Sqrt((x * x) + (dy * dy))) * 40f);
                        float trunk = (Mathf.Abs(x) < 0.13f && y > -0.9f && y < -0.2f) ? 1f : 0f;
                        return Mathf.Max(crown, trunk);
                    });
                }
                return tree;
            }
        }

        // Builds a white sprite whose alpha comes from shape(x, y), with x and y in -1..1.
        private static Sprite gear;

        /// <summary>A simple gear for the options button: a ring with teeth and a hole.</summary>
        public static Sprite Gear
        {
            get
            {
                if (gear == null)
                {
                    gear = Make(64, (x, y) =>
                    {
                        float r = Mathf.Sqrt((x * x) + (y * y));
                        float angle = Mathf.Atan2(y, x);
                        float outer = 0.62f + (Mathf.Cos(8f * angle) > 0.2f ? 0.22f : 0f);
                        return Mathf.Clamp01((outer - r) * 40f) * Mathf.Clamp01((r - 0.26f) * 40f);
                    });
                }

                return gear;
            }
        }

        private static Sprite rounded;

        /// <summary>The corner radius of <see cref="Rounded"/> in pixels, and its nine-slice margin.</summary>
        public const float RoundedRadius = 8f;
        public const float RoundedSlice = 10f;

        /// <summary>A rounded rectangle for nine-slice drawing: buttons, cards and rows.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (rounded == null)
                {
                    const int size = 32;
                    const float half = size / 2f;
                    Texture2D tex = new(size, size, TextureFormat.RGBA32, false)
                    {
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear
                    };
                    Color32[] px = new Color32[size * size];
                    for (int py = 0; py < size; py++)
                    {
                        for (int px0 = 0; px0 < size; px0++)
                        {
                            // Signed distance to the rounded rectangle, in pixels. The straight sides are fully opaque up to the edge.
                            float dx = Mathf.Abs(px0 + 0.5f - half) - (half - RoundedRadius);
                            float dy = Mathf.Abs(py + 0.5f - half) - (half - RoundedRadius);
                            float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
                            float d = Mathf.Sqrt((ox * ox) + (oy * oy)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - RoundedRadius;
                            px[(py * size) + px0] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(0.5f - d) * 255f));
                        }
                    }
                    tex.SetPixels32(px);
                    tex.Apply();
                    rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                        new Vector4(RoundedSlice, RoundedSlice, RoundedSlice, RoundedSlice));
                }

                return rounded;
            }
        }

        private static Sprite moon, sun;

        /// <summary>A crescent: a disc less a second disc moved up and right. The theme button in the light theme.</summary>
        public static Sprite Moon
        {
            get
            {
                if (moon == null)
                {
                    moon = Make(64, (x, y) =>
                    {
                        float dx = x - 0.38f, dy = y - 0.22f;
                        return Mathf.Clamp01((0.8f - Mathf.Sqrt((x * x) + (y * y))) * 40f)
                            * Mathf.Clamp01((Mathf.Sqrt((dx * dx) + (dy * dy)) - 0.64f) * 40f);
                    });
                }

                return moon;
            }
        }

        /// <summary>A sun: a disc and eight separate rays. The theme button in the dark theme.</summary>
        public static Sprite Sun
        {
            get
            {
                if (sun == null)
                {
                    sun = Make(64, (x, y) =>
                    {
                        float r = Mathf.Sqrt((x * x) + (y * y));
                        float core = Mathf.Clamp01((0.42f - r) * 40f);

                        // The nearest of the eight rays, turned to point right: a short thick line outside the disc.
                        const float step = Mathf.PI / 4f;
                        float angle = Mathf.Atan2(y, x);
                        angle -= Mathf.Round(angle / step) * step;
                        float ray = Line(r * Mathf.Cos(angle), r * Mathf.Sin(angle), 0.66f, 0f, 0.86f, 0f);
                        return Mathf.Max(core, Mathf.Clamp01((0.085f - ray) * 40f));
                    });
                }

                return sun;
            }
        }

        private static Sprite check;

        /// <summary>A check mark: the sign of a chosen card or button, so colour is not the only sign.</summary>
        public static Sprite Check
        {
            get
            {
                if (check == null)
                {
                    check = Make(64, (x, y) =>
                    {
                        float d = Mathf.Min(Line(x, y, -0.65f, 0f, -0.18f, -0.5f), Line(x, y, -0.18f, -0.5f, 0.68f, 0.5f));
                        return Mathf.Clamp01((0.17f - d) * 40f);
                    });
                }

                return check;
            }
        }

        private static Sprite arrowUp, arrowDown, flat, star;

        /// <summary>A trend arrow pointing up. Drawn at 32 px with 4 x 4 samples, so it is sharp at 24 to 30 px.</summary>
        public static Sprite ArrowUp => arrowUp != null ? arrowUp : (arrowUp = MakeSharp(32, (x, y) => Arrow(x, y)));

        /// <summary>A trend arrow pointing down.</summary>
        public static Sprite ArrowDown => arrowDown != null ? arrowDown : (arrowDown = MakeSharp(32, (x, y) => Arrow(x, -y)));

        /// <summary>A flat bar: no change.</summary>
        public static Sprite Flat => flat != null ? flat : (flat = MakeSharp(32, (x, y) =>
            Mathf.Clamp01((0.7f - Mathf.Abs(x)) * 40f) * Mathf.Clamp01((0.18f - Mathf.Abs(y)) * 40f)));

        /// <summary>A five-point star, one point up.</summary>
        public static Sprite Star => star != null ? star : (star = MakeSharp(32, (x, y) =>
        {
            float r = Mathf.Sqrt((x * x) + (y * y));
            float a = Mathf.Atan2(y, x) - (Mathf.PI / 2f);
            float outer = 0.42f + (0.53f * Mathf.Pow((Mathf.Cos(5f * a) + 1f) / 2f, 3f));
            return Mathf.Clamp01((outer - r) * 40f);
        }));

        /// <summary>Arrow up: a triangle head over a stem, in -1..1 with y up.</summary>
        private static float Arrow(float x, float y)
        {
            float head = y > 0.8f ? 0f : Mathf.Clamp01((((0.8f - y) * 0.6f) - Mathf.Abs(x)) * 40f) * Mathf.Clamp01((y + 0.7f) * 40f);
            return head;
        }

        /// <summary>Distance to a line segment.</summary>
        private static float Line(float x, float y, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay;
            float t = Mathf.Clamp01((((x - ax) * dx) + ((y - ay) * dy)) / ((dx * dx) + (dy * dy)));
            float ex = x - ax - (t * dx), ey = y - ay - (t * dy);
            return Mathf.Sqrt((ex * ex) + (ey * ey));
        }

        private static Sprite cross, shield, cap;

        /// <summary>Health: a white cross.</summary>
        public static Sprite Cross
        {
            get
            {
                if (cross == null)
                {
                    cross = Make(64, (x, y) =>
                    {
                        float horizontal = Mathf.Max(Mathf.Abs(x) - 0.26f, Mathf.Abs(y) - 0.8f);
                        float vertical = Mathf.Max(Mathf.Abs(y) - 0.26f, Mathf.Abs(x) - 0.8f);
                        return Mathf.Clamp01(0.5f - (Mathf.Min(horizontal, vertical) * 40f));
                    });
                }

                return cross;
            }
        }

        private static Sprite close;

        /// <summary>A white X: the cross turned 45 degrees.</summary>
        public static Sprite Close
        {
            get
            {
                if (close == null)
                {
                    close = Make(64, (x, y) =>
                    {
                        float u = (x + y) * 0.7071f;
                        float v = (x - y) * 0.7071f;
                        float horizontal = Mathf.Max(Mathf.Abs(u) - 0.26f, Mathf.Abs(v) - 0.8f);
                        float vertical = Mathf.Max(Mathf.Abs(v) - 0.26f, Mathf.Abs(u) - 0.8f);
                        return Mathf.Clamp01(0.5f - (Mathf.Min(horizontal, vertical) * 40f));
                    });
                }

                return close;
            }
        }

        /// <summary>Security: a white shield.</summary>
        public static Sprite Shield
        {
            get
            {
                if (shield == null)
                {
                    shield = Make(64, (x, y) =>
                    {
                        const float top = -0.8f, tip = 0.9f;
                        float halfWidth = y < 0.1f ? 0.62f : 0.62f * (tip - y) / (tip - 0.1f);
                        float d = Mathf.Max(Mathf.Abs(x) - halfWidth, Mathf.Max(top - y, y - tip));
                        return Mathf.Clamp01(0.5f - (d * 40f));
                    });
                }

                return shield;
            }
        }

        /// <summary>Education: a white graduation cap (board, body and tassel).</summary>
        public static Sprite Cap
        {
            get
            {
                if (cap == null)
                {
                    cap = Make(64, (x, y) =>
                    {
                        // Signed distances, negative inside. The board is a flat diamond above the cap body.
                        float yb = y + 0.25f;
                        float board = (Mathf.Abs(x) / 0.85f + Mathf.Abs(yb) / 0.27f - 1f) * 0.2f;
                        float body = Box(x, y, 0f, 0.22f, 0.36f, 0.22f);
                        float tassel = Mathf.Min(Box(x, y, 0.72f, -0.02f, 0.03f, 0.3f), Box(x, y, 0.72f, 0.3f, 0.07f, 0.07f));
                        return Mathf.Clamp01(0.5f - Mathf.Min(board, Mathf.Min(body, tassel)) * 40f);
                    });
                }

                return cap;
            }
        }

        /// <summary>Signed distance to an axis-aligned box (negative inside).</summary>
        private static float Box(float x, float y, float cx, float cy, float hx, float hy)
        {
            return Mathf.Max(Mathf.Abs(x - cx) - hx, Mathf.Abs(y - cy) - hy);
        }

        /// <summary>Like <see cref="Make"/> but each pixel is the average of 4 x 4 samples: small icons stay sharp when shown at their size.</summary>
        private static Sprite MakeSharp(int size, Func<float, float, float> shape)
        {
            const int n = 4;
            Texture2D tex = new(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color32[] px = new Color32[size * size];
            for (int py = 0; py < size; py++)
            {
                for (int px0 = 0; px0 < size; px0++)
                {
                    float sum = 0f;
                    for (int sy = 0; sy < n; sy++)
                    {
                        for (int sx = 0; sx < n; sx++)
                        {
                            float nx = ((px0 + ((sx + 0.5f) / n)) / size * 2f) - 1f;
                            float ny = ((py + ((sy + 0.5f) / n)) / size * 2f) - 1f;
                            sum += Mathf.Clamp01(shape(nx, ny));
                        }
                    }
                    px[(py * size) + px0] = new Color32(255, 255, 255, (byte)(sum / (n * n) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite Make(int size, Func<float, float, float> shape)
        {
            Texture2D tex = new(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color32[] px = new Color32[size * size];
            for (int py = 0; py < size; py++)
            {
                for (int px0 = 0; px0 < size; px0++)
                {
                    float nx = ((px0 + 0.5f) / size * 2f) - 1f;
                    float ny = ((py + 0.5f) / size * 2f) - 1f;
                    float a = Mathf.Clamp01(shape(nx, ny));
                    px[(py * size) + px0] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
