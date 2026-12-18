using System.Collections.Generic;
using UnityEngine;
using WormArena.Core;
using WormArena.Utilities;
using WormArena.Worm;

namespace WormArena.Arena
{
    /// <summary>Renders one worm: pooled body circles, eyes, glow, name tag.</summary>
    public class WormView : MonoBehaviour
    {
        public WormBody body = new WormBody(); public Vector2 headPos; public float angle;
        readonly List<SpriteRenderer> segs = new List<SpriteRenderer>(); SpriteRenderer glow, eyeL, eyeR; TextMesh label;
        ObjectPool<SpriteRenderer> pool; SkinDef skin; public bool isLocal;
        Transform segRoot;

        public static WormView Create(Transform parent, ObjectPool<SpriteRenderer> pool, string name, SkinDef skin, bool local)
        {
            var go = new GameObject("Worm_" + name); go.transform.SetParent(parent, false);
            var v = go.AddComponent<WormView>(); v.pool = pool; v.skin = skin; v.isLocal = local;
            v.segRoot = go.transform;
            v.glow = Spr(go.transform, "glow", ProceduralArt.SoftCircle, 900); v.glow.gameObject.SetActive(Settings.Effects && skin.effect != SkinEffect.None);
            v.eyeL = Spr(go.transform, "eyeL", ProceduralArt.Eye, 1002); v.eyeR = Spr(go.transform, "eyeR", ProceduralArt.Eye, 1002);
            var t = new GameObject("name"); t.transform.SetParent(go.transform, false);
            v.label = t.AddComponent<TextMesh>(); v.label.text = name; v.label.characterSize = 0.12f; v.label.fontSize = 48; v.label.anchor = TextAnchor.LowerCenter;
            v.label.alignment = TextAlignment.Center; v.label.font = WormArena.UI.UIKit.Font; v.label.color = new Color(1, 1, 1, .9f);
            var mr = t.GetComponent<MeshRenderer>(); mr.material = v.label.font.material; mr.sortingOrder = 1100;
            return v;
        }
        static SpriteRenderer Spr(Transform p, string n, Sprite s, int order)
        { var g = new GameObject(n); g.transform.SetParent(p, false); var r = g.AddComponent<SpriteRenderer>(); r.sprite = s; r.sortingOrder = order; return r; }

        public void Render(Vector2 head, float angleDeg, int count, float radius, bool boosting, bool prot, float t)
        {
            headPos = head; angle = angleDeg; Vector2 dir = new Vector2(Mathf.Cos(angleDeg * Mathf.Deg2Rad), Mathf.Sin(angleDeg * Mathf.Deg2Rad));
            body.Follow(head, count, dir);
            while (segs.Count < count) { var s = pool.Get(); s.transform.SetParent(segRoot, false); segs.Add(s); }
            while (segs.Count > count) { pool.Release(segs[segs.Count - 1]); segs.RemoveAt(segs.Count - 1); }
            float alpha = prot ? 0.45f + 0.35f * Mathf.Sin(t * 14f) : 1f;
            float pulse = boosting ? 1f + 0.08f * Mathf.Sin(t * 30f) : 1f;
            for (int i = 0; i < segs.Count; i++)
            {
                var s = segs[i]; float taper = i == 0 ? 1.1f : Mathf.Lerp(1f, 0.7f, i / (float)Mathf.Max(1, count));
                s.transform.position = new Vector3(body.Seg[i].x, body.Seg[i].y, 0);
                s.transform.localScale = Vector3.one * (radius * 2f * taper * pulse);
                var c = skin.ColorAt(i, t); if (boosting) c = Color.Lerp(c, Color.white, 0.25f); c.a = alpha; s.color = c;
                s.sortingOrder = 1000 - Mathf.Min(i, 990);
            }
            Vector2 perp = new Vector2(-dir.y, dir.x); float es = radius * (skin.eyes == EyeStyle.Big ? 1.0f : 0.78f);
            eyeL.transform.position = head + dir * radius * .35f + perp * radius * .5f; eyeR.transform.position = head + dir * radius * .35f - perp * radius * .5f;
            eyeL.transform.localScale = eyeR.transform.localScale = Vector3.one * es;
            var ec = skin.eyes == EyeStyle.Angry ? new Color(1f, .75f, .75f, alpha) : skin.eyes == EyeStyle.Sleepy ? new Color(.8f, .8f, .95f, alpha) : new Color(1, 1, 1, alpha);
            eyeL.color = eyeR.color = ec;
            if (glow.gameObject.activeSelf)
            {
                glow.transform.position = head; glow.transform.localScale = Vector3.one * radius * (5f + Mathf.Sin(t * 3f));
                var gc = skin.effect == SkinEffect.Rainbow ? Color.HSVToRGB(Mathf.Repeat(t * .3f, 1f), .6f, 1f) : skin.a; gc.a = .28f; glow.color = gc;
            }
            label.transform.position = head + Vector2.up * (radius + 0.9f);
            label.gameObject.SetActive(!isLocal);
        }

        public void ReleaseAll() { foreach (var s in segs) pool.Release(s); segs.Clear(); }
    }
}
