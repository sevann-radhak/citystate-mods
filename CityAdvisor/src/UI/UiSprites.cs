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

        // A simple tree (round crown and trunk), used for parks: the game has no park icon in its UI.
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
