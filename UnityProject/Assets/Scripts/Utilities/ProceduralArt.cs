using UnityEngine;

namespace WormArena.Utilities
{
    /// <summary>All art is original and generated at runtime (no copyrighted assets, no binary files needed).</summary>
    public static class ProceduralArt
    {
        static Sprite circle, ring, rounded, bg, eye, star, white;
        public static Sprite White => white ??= Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(.5f, .5f), Texture2D.whiteTexture.width);
        public static Sprite Circle => circle ??= MakeCircle(64, 0f);
        public static Sprite SoftCircle => ring ??= MakeCircle(64, 0.45f);
        public static Sprite Eye => eye ??= MakeEye();
        public static Sprite Star => star ??= MakeStar();

        public static Sprite MakeCircle(int size, float softness)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size]; float r = size / 2f;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(r, r)) / r;
                float a = softness <= 0 ? Mathf.Clamp01((1f - d) * r * 0.5f) : Mathf.Clamp01(1f - Mathf.Pow(d, 1f + softness * 3f));
                px[y * size + x] = new Color(1, 1, 1, a);
            }
            t.SetPixels32(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
        }

        static Sprite MakeEye()
        {
            int s = 32; var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                Color c = d > 1f ? Color.clear : d > 0.45f ? Color.white : new Color(0.08f, 0.08f, 0.12f, 1f);
                if (d > 0.92f && d <= 1f) c.a = (1f - d) / 0.08f;
                t.SetPixel(x, y, c);
            }
            t.Apply(false, true); return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), s);
        }

        static Sprite MakeStar()
        {
            int s = 32; var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
            {
                float dx = Mathf.Abs(x + .5f - s / 2f) / (s / 2f), dy = Mathf.Abs(y + .5f - s / 2f) / (s / 2f);
                float a = Mathf.Clamp01(1f - Mathf.Pow(dx, .5f) - Mathf.Pow(dy, .5f) + 1f);
                a = Mathf.Clamp01(1f - (Mathf.Sqrt(dx) + Mathf.Sqrt(dy)));
                t.SetPixel(x, y, new Color(1, 1, 1, a * 1.5f));
            }
            t.Apply(false, true); return Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), s);
        }

        /// <summary>9-sliced rounded rectangle for uGUI panels and buttons.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (rounded != null) return rounded;
                int s = 64, rad = 24; var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float cx = Mathf.Clamp(x + .5f, rad, s - rad), cy = Mathf.Clamp(y + .5f, rad, s - rad);
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy));
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(rad - d + .5f)));
                }
                t.Apply(false, true);
                return rounded = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(rad, rad, rad, rad));
            }
        }

        /// <summary>Tileable arena floor: soft honeycomb-like dots on a gradient.</summary>
        public static Sprite Background
        {
            get
            {
                if (bg != null) return bg;
                int s = 128; var t = new Texture2D(s, s, TextureFormat.RGBA32, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
                var baseC = new Color(0.10f, 0.13f, 0.27f); var dot = new Color(0.16f, 0.20f, 0.38f);
                for (int y = 0; y < s; y++) for (int x = 0; x < s; x++)
                {
                    float fx = (x % 64) / 64f - .5f, fy = (y % 64) / 64f - .5f;
                    float d = Mathf.Sqrt(fx * fx + fy * fy);
                    t.SetPixel(x, y, Color.Lerp(baseC, dot, Mathf.SmoothStep(0.34f, 0.28f, d)));
                }
                t.Apply(true, true);
                return bg = Sprite.Create(t, new Rect(0, 0, s, s), new Vector2(.5f, .5f), 16f, 0, SpriteMeshType.FullRect);
            }
        }
    }
}
