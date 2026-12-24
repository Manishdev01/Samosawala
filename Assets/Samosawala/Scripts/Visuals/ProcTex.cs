using UnityEngine;

namespace Samosawala
{
    /// <summary>
    /// Small procedural texture generator, so the prototype gets surface detail
    /// (wood grain, plaster, asphalt, tiles, stripes, crust) without any image files.
    /// The scene builder saves these as PNGs; the runtime uses SoftDot for particles.
    /// </summary>
    public static class ProcTex
    {
        static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x * freq + 13.7f * i, y * freq + 7.3f * i);
                freq *= 2f;
                amp *= 0.5f;
            }
            return sum;
        }

        static Texture2D New(int size, string name, bool mips = true)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, mips) { name = name, wrapMode = TextureWrapMode.Repeat };
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            return t;
        }

        static Texture2D Fill(int size, string name, System.Func<float, float, Color> f, bool mips = true)
        {
            var t = New(size, name, mips);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = f(x / (float)size, y / (float)size);
            t.SetPixels(px);
            t.Apply(mips);
            return t;
        }

        /// <summary>Greyscale-ish detail maps meant to be tinted by the material colour.</summary>
        public static Texture2D WoodGrain(int size = 256) => Fill(size, "WoodGrain", (u, v) =>
        {
            float warp = Fbm(u * 3f, v * 3f, 3) * 2.5f;
            float rings = Mathf.Sin((v * 18f + warp) * Mathf.PI);
            float g = 0.78f + 0.12f * rings + 0.12f * (Fbm(u * 40f, v * 4f, 2) - 0.5f);
            float plank = Mathf.Abs(Mathf.Repeat(u * 4f, 1f) - 0.5f) > 0.485f ? 0.55f : 1f; // plank seams
            g *= plank;
            return new Color(g, g * 0.97f, g * 0.93f, 1f);
        });

        public static Texture2D Plaster(int size = 256) => Fill(size, "Plaster", (u, v) =>
        {
            float n = Fbm(u * 8f, v * 8f, 4);
            float stain = Mathf.Clamp01((Fbm(u * 2f + 5f, v * 2f, 3) - 0.45f) * 3f);
            float g = 0.82f + 0.2f * (n - 0.5f) - 0.12f * stain * (1f - v);
            return new Color(g, g, g, 1f);
        });

        public static Texture2D Asphalt(int size = 256) => Fill(size, "Asphalt", (u, v) =>
        {
            float n = Fbm(u * 30f, v * 30f, 3);
            float speck = Mathf.PerlinNoise(u * 180f, v * 180f) > 0.78f ? 0.15f : 0f;
            float crack = Mathf.Abs(Fbm(u * 4f, v * 4f, 4) - 0.5f) < 0.008f ? -0.25f : 0f;
            float g = 0.75f + 0.25f * (n - 0.5f) + speck + crack;
            return new Color(g, g, g, 1f);
        });

        /// <summary>Square paving tiles with grout lines and dirt.</summary>
        public static Texture2D Pavement(int size = 256) => Fill(size, "Pavement", (u, v) =>
        {
            float tu = Mathf.Repeat(u * 4f, 1f), tv = Mathf.Repeat(v * 4f, 1f);
            bool grout = tu < 0.04f || tv < 0.04f;
            float tileShade = 0.9f + 0.1f * Mathf.PerlinNoise(Mathf.Floor(u * 4f) * 3.1f, Mathf.Floor(v * 4f) * 1.7f);
            float n = Fbm(u * 20f, v * 20f, 3);
            float g = grout ? 0.55f : tileShade * (0.85f + 0.25f * (n - 0.5f));
            return new Color(g, g * 0.98f, g * 0.95f, 1f);
        });

        /// <summary>Two-colour awning stripes (already coloured, use with a white material).</summary>
        public static Texture2D Stripes(Color a, Color b, int size = 128) => Fill(size, "Stripes", (u, v) =>
        {
            bool stripe = Mathf.Repeat(u * 6f, 1f) < 0.5f;
            float n = 0.92f + 0.08f * Mathf.PerlinNoise(u * 60f, v * 60f);
            Color c = stripe ? a : b;
            return new Color(c.r * n, c.g * n, c.b * n, 1f);
        });

        /// <summary>Fried pastry crust: bumps, blisters and darker speckles.</summary>
        public static Texture2D Crust(int size = 128) => Fill(size, "Crust", (u, v) =>
        {
            float n = Fbm(u * 10f, v * 10f, 4);
            float blister = Mathf.Clamp01((Mathf.PerlinNoise(u * 26f, v * 26f) - 0.62f) * 5f);
            float speck = Mathf.PerlinNoise(u * 90f + 3f, v * 90f) > 0.8f ? 0.18f : 0f;
            float g = 0.82f + 0.22f * (n - 0.5f) + 0.18f * blister - speck;
            return new Color(g, g, g, 1f);
        });

        /// <summary>Building facade: wall with a grid of windows (alpha unused).</summary>
        public static Texture2D Facade(int size = 256) => Fill(size, "Facade", (u, v) =>
        {
            float wu = Mathf.Repeat(u * 3f, 1f), wv = Mathf.Repeat(v * 3f, 1f);
            bool window = wu > 0.25f && wu < 0.75f && wv > 0.3f && wv < 0.8f;
            bool frame = !window && wu > 0.21f && wu < 0.79f && wv > 0.26f && wv < 0.84f;
            float n = Fbm(u * 12f, v * 12f, 3);
            if (window)
            {
                float lit = Mathf.PerlinNoise(Mathf.Floor(u * 3f) * 4.3f, Mathf.Floor(v * 3f) * 2.9f);
                return lit > 0.55f ? new Color(1f, 0.85f, 0.55f, 1f) : new Color(0.18f, 0.22f, 0.28f, 1f);
            }
            if (frame) return new Color(0.35f, 0.3f, 0.26f, 1f);
            float g = 0.85f + 0.2f * (n - 0.5f);
            return new Color(g, g, g, 1f);
        });

        /// <summary>Emission mask for the facade: only the lit windows glow.</summary>
        public static Texture2D FacadeGlow(int size = 256) => Fill(size, "FacadeGlow", (u, v) =>
        {
            float wu = Mathf.Repeat(u * 3f, 1f), wv = Mathf.Repeat(v * 3f, 1f);
            bool window = wu > 0.25f && wu < 0.75f && wv > 0.3f && wv < 0.8f;
            if (!window) return Color.black;
            float lit = Mathf.PerlinNoise(Mathf.Floor(u * 3f) * 4.3f, Mathf.Floor(v * 3f) * 2.9f);
            return lit > 0.55f ? new Color(1f, 0.75f, 0.4f, 1f) : Color.black;
        });

        /// <summary>Soft round dot with alpha falloff, for particles and blob shadows.</summary>
        public static Texture2D SoftDot(int size = 64) => Fill(size, "SoftDot", (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - d);
            a = a * a * (3f - 2f * a);
            return new Color(1f, 1f, 1f, a);
        }, false);

        /// <summary>Rounded rectangle for HUD panels (white, alpha mask).</summary>
        public static Texture2D RoundedRect(int size = 32, float radius = 10f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "RoundedRect", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0f, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f));
                }
            t.SetPixels(px);
            t.Apply(false);
            return t;
        }
    }
}
