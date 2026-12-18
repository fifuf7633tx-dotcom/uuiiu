using System.Collections.Generic;
using UnityEngine;
using WormArena.Core;
using WormArena.Network;
using WormArena.Player;
using WormArena.Utilities;

namespace WormArena.Arena
{
    /// <summary>Renders the replicated game: arena, food (culled), worms, effects, camera. Applies client-side prediction for the local worm.</summary>
    public class WorldView : MonoBehaviour
    {
        ClientConnection net; ClientState S => net.S; Camera cam; Transform root;
        ObjectPool<SpriteRenderer> segPool, foodPool, fxPool;
        readonly Dictionary<int, WormView> views = new Dictionary<int, WormView>();
        readonly Dictionary<int, SpriteRenderer> foodViews = new Dictionary<int, SpriteRenderer>();
        readonly List<int> tmp = new List<int>(); readonly List<Fx> fx = new List<Fx>();
        Vector2 predPos, predDir; float predAngle; bool predInit; float camSize = 9f;
        static readonly Color[] FoodColors = { new Color(1f, .3f, .35f), new Color(.35f, .95f, .4f), new Color(.35f, .6f, 1f), new Color(1f, .9f, .3f), new Color(.75f, .4f, 1f), new Color(1f, .65f, .2f), new Color(.6f, 1f, 1f) };
        class Fx { public SpriteRenderer r; public float t, life, size; public Vector2 vel; public Color col; }
        public Vector2 LocalHead => predPos; public float CamSize => camSize;

        public static WorldView Create(ClientConnection net)
        {
            var go = new GameObject("World"); var w = go.AddComponent<WorldView>(); w.Init(net); return w;
        }

        void Init(ClientConnection n)
        {
            net = n; root = transform;
            cam = Camera.main; if (cam == null) { var c = new GameObject("Main Camera") { tag = "MainCamera" }; cam = c.AddComponent<Camera>(); c.AddComponent<AudioListener>(); }
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.05f, .06f, .13f); cam.orthographicSize = camSize;
            segPool = new ObjectPool<SpriteRenderer>(() => MakeSprite("seg", ProceduralArt.Circle), root);
            foodPool = new ObjectPool<SpriteRenderer>(() => MakeSprite("food", ProceduralArt.Circle), root);
            fxPool = new ObjectPool<SpriteRenderer>(() => MakeSprite("fx", ProceduralArt.SoftCircle), root);
            float aw = S.welcome != null ? S.welcome.arenaW : 160f, ah = S.welcome != null ? S.welcome.arenaH : 160f;
            BuildArena(aw, ah);
            net.Death += OnDeath; net.Ate += OnAte;
        }

        SpriteRenderer MakeSprite(string n, Sprite s)
        { var g = new GameObject(n); g.transform.SetParent(root, false); var r = g.AddComponent<SpriteRenderer>(); r.sprite = s; return r; }

        void BuildArena(float w, float h)
        {
            var bg = MakeSprite("floor", ProceduralArt.Background); bg.drawMode = SpriteDrawMode.Tiled; bg.size = new Vector2(w, h); bg.sortingOrder = -100;
            var rnd = new System.Random(S.welcome != null ? S.welcome.roomCode.GetHashCode() : 1);
            int decor = Settings.Quality == 0 ? 40 : 140;
            for (int i = 0; i < decor; i++)
            {
                var d = MakeSprite("decor", ProceduralArt.SoftCircle); d.sortingOrder = -90;
                d.transform.position = new Vector3((float)(rnd.NextDouble() - .5) * w, (float)(rnd.NextDouble() - .5) * h, 0);
                d.transform.localScale = Vector3.one * (2f + (float)rnd.NextDouble() * 7f);
                d.color = Color.HSVToRGB((float)rnd.NextDouble(), .5f, .9f) * new Color(1, 1, 1, .07f);
            }
            Color wall = new Color(1f, .25f, .35f, .9f); float th = 3f;
            Wall(new Vector2(0, h / 2 + th / 2), new Vector2(w + th * 2, th), wall); Wall(new Vector2(0, -h / 2 - th / 2), new Vector2(w + th * 2, th), wall);
            Wall(new Vector2(w / 2 + th / 2, 0), new Vector2(th, h), wall); Wall(new Vector2(-w / 2 - th / 2, 0), new Vector2(th, h), wall);
        }
        void Wall(Vector2 p, Vector2 size, Color c)
        { var r = MakeSprite("wall", ProceduralArt.White); r.transform.position = p; r.transform.localScale = size; r.color = c; r.sortingOrder = -50; }

        void OnDeath(int victim, int killer)
        {
            if (views.TryGetValue(victim, out var v))
            {
                var c = SkinCatalog.Get(S.SkinOf(victim)).a; int n = Settings.Effects ? 24 : 8;
                for (int i = 0; i < n; i++) SpawnFx(v.headPos + Random.insideUnitCircle * 0.6f, Random.insideUnitCircle * 6f, c, .7f, .8f);
            }
            if (victim == S.myId) { AudioManager.I?.Play("death"); AudioManager.Vibrate(); }
            else if (killer == S.myId) AudioManager.I?.Play("pop", 1.4f);
        }
        void OnAte(byte type) { AudioManager.I?.Play("eat", 0.9f + Random.value * 0.4f); }

        void SpawnFx(Vector2 p, Vector2 vel, Color c, float size, float life)
        {
            var r = fxPool.Get(); r.transform.position = p; r.sortingOrder = 1200; r.color = c;
            fx.Add(new Fx { r = r, t = 0, life = life, size = size, vel = vel, col = c });
        }

        void Update()
        {
            if (net == null) return; float dt = Time.deltaTime, t = Time.time;
            UpdateLocalPrediction(dt);
            // remote worms smoothing + view sync
            foreach (var w in S.worms.Values)
            {
                if (w.id != S.myId)
                {
                    Vector2 dir = new Vector2(Mathf.Cos(w.serverAngle * Mathf.Deg2Rad), Mathf.Sin(w.serverAngle * Mathf.Deg2Rad));
                    Vector2 target = w.serverPos + dir * (w.Boosting ? GameConfig.BoostSpeed : GameConfig.BaseSpeed) * 0.05f;
                    float k = 1f - Mathf.Exp(-dt * 14f);
                    if ((w.pos - target).sqrMagnitude > 100f) w.pos = target; else w.pos = Vector2.Lerp(w.pos, target, k);
                    w.angle = Mathf.LerpAngle(w.angle, w.serverAngle, k);
                }
                if (!views.TryGetValue(w.id, out var v))
                { v = WormView.Create(root, segPool, S.NameOf(w.id), SkinCatalog.Get(S.SkinOf(w.id)), w.id == S.myId); views[w.id] = v; }
                Vector2 head = w.id == S.myId ? predPos : w.pos; float ang = w.id == S.myId ? predAngle : w.angle;
                v.Render(head, ang, GameConfig.SegmentCount(w.mass), GameConfig.Radius(w.mass), w.Boosting, w.Protected, t);
            }
            tmp.Clear(); foreach (var id in views.Keys) if (!S.worms.ContainsKey(id)) tmp.Add(id);
            foreach (var id in tmp) { views[id].ReleaseAll(); Destroy(views[id].gameObject); views.Remove(id); }
            UpdateFood(t); UpdateFx(dt); UpdateCamera(dt);
        }

        void UpdateLocalPrediction(float dt)
        {
            var me = S.Me;
            if (me == null || !me.Alive) { predInit = false; return; }
            if (!predInit) { predPos = me.serverPos; predAngle = me.serverAngle; predInit = true; }
            if (LocalInput.HasTarget) predAngle += Mathf.Clamp(Mathf.DeltaAngle(predAngle, LocalInput.TargetAngle), -GameConfig.TurnRateDegPerSec * dt, GameConfig.TurnRateDegPerSec * dt);
            predDir = new Vector2(Mathf.Cos(predAngle * Mathf.Deg2Rad), Mathf.Sin(predAngle * Mathf.Deg2Rad));
            bool boosting = LocalInput.Boost && me.mass > GameConfig.MinBoostMass;
            predPos += predDir * ((boosting ? GameConfig.BoostSpeed : GameConfig.BaseSpeed) * dt);
            // reconcile against the authoritative position (extrapolated by half RTT)
            Vector2 sd = new Vector2(Mathf.Cos(me.serverAngle * Mathf.Deg2Rad), Mathf.Sin(me.serverAngle * Mathf.Deg2Rad));
            Vector2 auth = me.serverPos + sd * ((me.Boosting ? GameConfig.BoostSpeed : GameConfig.BaseSpeed) * (S.pingMs * 0.0005f));
            Vector2 err = auth - predPos;
            if (err.sqrMagnitude > 25f) predPos = auth; else predPos += err * Mathf.Clamp01(dt * 5f);
            if (Mathf.Abs(Mathf.DeltaAngle(predAngle, me.serverAngle)) > 90f && !LocalInput.HasTarget) predAngle = me.serverAngle;
        }

        void UpdateFood(float t)
        {
            float hh = camSize + 3f, hw = hh * cam.aspect; Vector2 c = cam.transform.position;
            foreach (var f in S.food.Values)
            {
                bool vis = Mathf.Abs(f.pos.x - c.x) < hw && Mathf.Abs(f.pos.y - c.y) < hh;
                if (vis)
                {
                    if (!foodViews.TryGetValue(f.id, out var r))
                    {
                        r = foodPool.Get(); foodViews[f.id] = r; r.sprite = f.type >= 5 ? ProceduralArt.Star : ProceduralArt.Circle;
                        r.color = FoodColors[Mathf.Min(f.type, 6)]; r.sortingOrder = 10; r.transform.position = f.pos;
                    }
                    float baseS = f.type == 5 ? 1.5f : f.type == 6 ? 1.3f : (0.28f + Mathf.Min(f.value, 6f) * 0.05f);
                    r.transform.localScale = Vector3.one * baseS * (1f + 0.12f * Mathf.Sin(t * 4f + f.id));
                }
            }
            tmp.Clear();
            foreach (var kv in foodViews)
            {
                if (!S.food.TryGetValue(kv.Key, out var f)) { tmp.Add(kv.Key); if (Settings.Effects && kv.Value != null && (kv.Value.transform.position - (Vector3)predPos).sqrMagnitude < 25f) SpawnFx(kv.Value.transform.position, ((Vector2)predPos - (Vector2)kv.Value.transform.position) * 6f, kv.Value.color, .35f, .2f); }
                else if (Mathf.Abs(f.pos.x - c.x) > hw + 4 || Mathf.Abs(f.pos.y - c.y) > hh + 4) tmp.Add(kv.Key);
            }
            foreach (var id in tmp) { foodPool.Release(foodViews[id]); foodViews.Remove(id); }
        }

        void UpdateFx(float dt)
        {
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                var f = fx[i]; f.t += dt; float k = f.t / f.life;
                if (k >= 1f) { fxPool.Release(f.r); fx.RemoveAt(i); continue; }
                f.r.transform.position += (Vector3)(f.vel * dt); f.r.transform.localScale = Vector3.one * f.size * (1f + k);
                var c = f.col; c.a = (1f - k) * .9f; f.r.color = c;
            }
        }

        void UpdateCamera(float dt)
        {
            var me = S.Me; Vector2 target = predInit ? predPos : (Vector2)cam.transform.position;
            float mass = me != null ? me.mass : GameConfig.StartMass;
            float size = 9f + Mathf.Min(mass, 400f) * 0.012f; camSize = Mathf.Lerp(camSize, size, 1f - Mathf.Exp(-dt * 1.5f)); cam.orthographicSize = camSize;
            var p = Vector2.Lerp(cam.transform.position, target, 1f - Mathf.Exp(-dt * 10f)); cam.transform.position = new Vector3(p.x, p.y, -10f);
        }

        public Vector2 HeadScreen() => cam.WorldToScreenPoint(predPos);

        void OnDestroy() { if (net != null) { net.Death -= OnDeath; net.Ate -= OnAte; } }
    }
}
