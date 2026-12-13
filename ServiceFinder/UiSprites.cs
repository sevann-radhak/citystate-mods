using System;
using UnityEngine;

namespace ServiceFinder
{
    // Round and tree sprites made in code, so the mod needs no image files except icon.png.
    public static class UiSprites
    {
        private static Sprite _disc, _ring, _tree;

        public static Sprite Disc
        {
            get
            {
                if (_disc == null)
                {
                    _disc = Make(64, (x, y) => Mathf.Clamp01((0.97f - Mathf.Sqrt((x * x) + (y * y))) * 40f));
                }

                return _disc;
            }
        }

        public static Sprite Ring
        {
            get
            {
                if (_ring == null)
                {
                    _ring = Make(64, (x, y) =>
                    {
                        float r = Mathf.Sqrt((x * x) + (y * y));
                        return Mathf.Clamp01((0.97f - r) * 40f) * Mathf.Clamp01((r - 0.78f) * 40f);
                    });
                }

                return _ring;
            }
        }

        // A simple tree (round crown and trunk), used for parks: the game has no park icon in its UI.
        public static Sprite Tree
        {
            get
            {
                if (_tree == null)
                {
                    _tree = Make(64, (x, y) =>
                    {
                        float dy = y - 0.2f;
                        float crown = Mathf.Clamp01((0.62f - Mathf.Sqrt((x * x) + (dy * dy))) * 40f);
                        float trunk = (Mathf.Abs(x) < 0.13f && y > -0.9f && y < -0.2f) ? 1f : 0f;
                        return Mathf.Max(crown, trunk);
                    });
                }

                return _tree;
            }
        }

        // Builds a white sprite whose alpha comes from shape(x, y), with x and y in -1..1.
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
