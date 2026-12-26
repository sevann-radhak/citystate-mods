using System;
using CityAdvisor.src.Core.Domain;
using CityAdvisor.src.Core.Drawing;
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

        /// <summary>The corner radius of <see cref="Rounded"/> in pixels: also its nine-slice margin.</summary>
        public const float RoundedRadius = 32f;

        /// <summary>
        /// A rounded rectangle for nine-slice drawing: windows, buttons, cards and rows. 2.0.0: a radius of 32 px (it was 8), so a button of
        /// 80 units is a clean pill; with mipmaps, so a small corner is clean too.
        /// </summary>
        public static Sprite Rounded
        {
            get
            {
                if (rounded == null)
                {
                    const int size = 72;
                    const double half = size / 2.0;
                    Texture2D tex = Paint(size, size, (x, y) => Shapes.RoundedBox(x + 0.5 - half, y + 0.5 - half, half, half, RoundedRadius), true, TextureWrapMode.Clamp);
                    rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                        new Vector4(RoundedRadius, RoundedRadius, RoundedRadius, RoundedRadius));
                }

                return rounded;
            }
        }

        // ---------- Gauges (2.0.0): one texture of 1024 px with all the parts, so the canvas can draw them together ----------

        private static Texture2D atlas;
        private static readonly Sprite[] cells = new Sprite[Shapes.Columns * Shapes.Columns];

        /// <summary>The disc of a gauge. White: give it a colour.</summary>
        public static Sprite GaugeDisc => Cell(Shapes.DiscCell);

        /// <summary>The empty line of a gauge: 270 degrees. White.</summary>
        public static Sprite GaugeTrack => Cell(Shapes.TrackCell);

        /// <summary>A whole ring at the edge of the disc. White.</summary>
        public static Sprite GaugeRing => Cell(Shapes.FullRingCell);

        /// <summary>The line of a use from 0 to 1, in steps of 2 %. White.</summary>
        public static Sprite GaugeArc(float share) => Cell(Shapes.ArcCell(share));

        /// <summary>A map marker: the dark disc with its empty line, in one image. It has its own colours: draw it with Color.white.</summary>
        public static Sprite MarkerBase => Cell(Shapes.MarkerCell);

        private static Sprite Cell(int index)
        {
            if (atlas == null)
            {
                Color32 disc32 = Palette.Hex(KindColours.DarkDisc), track32 = Palette.Hex(KindColours.DarkTrack);
                Color32 white = new(255, 255, 255, 255);
                const int size = Shapes.Columns * Shapes.Cell;
                atlas = Paint(size, size, Shapes.Atlas, true, TextureWrapMode.Clamp, (x, y) =>
                {
                    double line = Shapes.MarkerTrackShare(x, y);
                    return line < 0.0 ? white : Color32.Lerp(disc32, track32, (float)line);
                });
                Array.Clear(cells, 0, cells.Length);
            }
            if (cells[index] == null)
            {
                Rect rect = new((index % Shapes.Columns) * Shapes.Cell, (index / Shapes.Columns) * Shapes.Cell, Shapes.Cell, Shapes.Cell);
                cells[index] = Sprite.Create(atlas, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
            return cells[index];
        }

        private static Sprite frieze;

        /// <summary>The size of the tile of <see cref="Frieze"/> in pixels.</summary>
        public const int FriezeTileWidth = 56, FriezeTileHeight = 26;

        /// <summary>The border motif of the game: a tile that repeats. Draw it with Image.Type.Tiled.</summary>
        public static Sprite Frieze
        {
            get
            {
                if (frieze == null)
                {
                    Texture2D tex = Paint(FriezeTileWidth, FriezeTileHeight, Shapes.Frieze, false, TextureWrapMode.Repeat);
                    frieze = Sprite.Create(tex, new Rect(0, 0, FriezeTileWidth, FriezeTileHeight), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                }

                return frieze;
            }
        }

        /// <summary>A texture from the alpha of each pixel (row 0 is the bottom). White, or with the colour of each pixel.</summary>
        private static Texture2D Paint(int w, int h, Func<int, int, double> alpha, bool mips, TextureWrapMode wrap, Func<int, int, Color32> colour = null)
        {
            Texture2D tex = new(w, h, TextureFormat.RGBA32, mips) { wrapMode = wrap, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear };
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color32 c = colour != null ? colour(x, y) : new Color32(255, 255, 255, 255);
                    c.a = (byte)Math.Round(alpha(x, y) * 255.0);
                    px[(y * w) + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(mips, true);
            return tex;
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

        private static Sprite arrowUp, arrowDown, arrowLeft, arrowRight, flat, star;

        /// <summary>2.2.0: an arrow pointing left (the previous household). Drawn by turning the shape, not the transform: its pivot is a corner.</summary>
        public static Sprite ArrowLeft => arrowLeft != null ? arrowLeft : (arrowLeft = MakeSharp(32, (x, y) => Arrow(y, -x)));

        /// <summary>2.2.0: an arrow pointing right (the next household).</summary>
        public static Sprite ArrowRight => arrowRight != null ? arrowRight : (arrowRight = MakeSharp(32, (x, y) => Arrow(y, x)));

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

        private static Sprite close;

        /// <summary>A white X: a cross turned 45 degrees.</summary>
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
