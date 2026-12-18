using UnityEngine;

namespace WormArena.Core
{
    public enum SkinPattern { Solid, Stripes, Dots }
    public enum SkinEffect { None, Glow, Sparkle, Rainbow }
    public enum EyeStyle { Round, Angry, Sleepy, Big }

    public class SkinDef
    {
        public string id, name; public Color a, b; public SkinPattern pattern; public SkinEffect effect; public EyeStyle eyes;
        public Color ColorAt(int i, float t)
        {
            Color c = pattern switch
            {
                SkinPattern.Stripes => (i / 3) % 2 == 0 ? a : b,
                SkinPattern.Dots => i % 4 == 0 ? b : a,
                _ => Color.Lerp(a, b, Mathf.PingPong(i * 0.03f, 1f) * 0.35f)
            };
            if (effect == SkinEffect.Rainbow) c = Color.HSVToRGB(Mathf.Repeat(i * 0.04f - t * 0.4f, 1f), 0.65f, 1f);
            if (effect == SkinEffect.Sparkle && (i + Mathf.FloorToInt(t * 6f)) % 9 == 0) c = Color.Lerp(c, Color.white, 0.7f);
            return c;
        }
    }

    /// <summary>24 original skins. Ids/order match Supabase seed migration (skin_01..skin_24). Visuals are drawn procedurally.</summary>
    public static class SkinCatalog
    {
        public static readonly SkinDef[] All = Build();
        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        static SkinDef[] Build()
        {
            (string n, string a, string b, SkinPattern p, SkinEffect e, EyeStyle ey)[] d =
            {
                ("Lime Zest","#7CFC3A","#4CC417",SkinPattern.Solid,SkinEffect.None,EyeStyle.Round),
                ("Sunset","#FF8A3D","#FF3D6E",SkinPattern.Solid,SkinEffect.None,EyeStyle.Round),
                ("Ocean","#3DA5FF","#1E5BFF",SkinPattern.Solid,SkinEffect.None,EyeStyle.Big),
                ("Berry","#C43DFF","#7A1FD1",SkinPattern.Solid,SkinEffect.None,EyeStyle.Round),
                ("Midnight","#2B2F6B","#4B54C9",SkinPattern.Solid,SkinEffect.None,EyeStyle.Sleepy),
                ("Cotton Candy","#FFB6E6","#9FE8FF",SkinPattern.Stripes,SkinEffect.None,EyeStyle.Big),
                ("Tiger","#FF9A1F","#2A1A0E",SkinPattern.Stripes,SkinEffect.None,EyeStyle.Angry),
                ("Mint Stripe","#5CFFC4","#FFFFFF",SkinPattern.Stripes,SkinEffect.None,EyeStyle.Round),
                ("Polka Pop","#FF4F7B","#FFF27A",SkinPattern.Dots,SkinEffect.None,EyeStyle.Big),
                ("Volcano","#FF4B1F","#FFD23D",SkinPattern.Dots,SkinEffect.None,EyeStyle.Angry),
                ("Aurora","#35F5B2","#8B5CFF",SkinPattern.Stripes,SkinEffect.Glow,EyeStyle.Round),
                ("Bubblegum","#FF7AC8","#FFD0EE",SkinPattern.Dots,SkinEffect.None,EyeStyle.Big),
                ("Forest","#2E9E4F","#1B5E34",SkinPattern.Stripes,SkinEffect.None,EyeStyle.Sleepy),
                ("Gold Rush","#FFD43D","#FF9F1F",SkinPattern.Stripes,SkinEffect.Sparkle,EyeStyle.Round),
                ("Neon Pulse","#00F0FF","#FF00E6",SkinPattern.Stripes,SkinEffect.Glow,EyeStyle.Angry),
                ("Ice","#BDEBFF","#7CC8FF",SkinPattern.Solid,SkinEffect.Sparkle,EyeStyle.Sleepy),
                ("Candy Cane","#FF2D4F","#FFFFFF",SkinPattern.Stripes,SkinEffect.None,EyeStyle.Big),
                ("Galaxy","#1A0B4D","#B06BFF",SkinPattern.Dots,SkinEffect.Sparkle,EyeStyle.Big),
                ("Lava","#FF3B00","#2B0A00",SkinPattern.Dots,SkinEffect.Glow,EyeStyle.Angry),
                ("Rainbow","#FFFFFF","#FFFFFF",SkinPattern.Solid,SkinEffect.Rainbow,EyeStyle.Big),
                ("Shadow","#262626","#5A5A5A",SkinPattern.Solid,SkinEffect.Glow,EyeStyle.Angry),
                ("Sakura","#FFC2D9","#FF86B3",SkinPattern.Dots,SkinEffect.Sparkle,EyeStyle.Sleepy),
                ("Toxic","#B6FF00","#3D0F5C",SkinPattern.Stripes,SkinEffect.Glow,EyeStyle.Angry),
                ("Royal","#6A2BFF","#FFD43D",SkinPattern.Stripes,SkinEffect.Sparkle,EyeStyle.Round),
            };
            var list = new SkinDef[d.Length];
            for (int i = 0; i < d.Length; i++)
                list[i] = new SkinDef { id = $"skin_{i + 1:00}", name = d[i].n, a = C(d[i].a), b = C(d[i].b), pattern = d[i].p, effect = d[i].e, eyes = d[i].ey };
            return list;
        }
        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].id == id) return i;
            return 0;
        }
        public static SkinDef Get(int index) => All[Mathf.Clamp(index, 0, All.Length - 1)];
        public static SkinDef Get(string id) => All[IndexOf(id)];
    }
}
