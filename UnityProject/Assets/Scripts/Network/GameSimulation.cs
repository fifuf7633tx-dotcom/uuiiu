using System;
using System.Collections.Generic;
using UnityEngine;
using WormArena.Core;
using WormArena.Worm;

namespace WormArena.Network
{
    public class FoodItem { public int id; public Vector2 pos; public byte type; public float value; }

    public class WormSim
    {
        public int id; public ulong clientId; public string userId, name; public int skin;
        public Vector2 head; public float angle, targetAngle; public bool boost, alive;
        public float mass = GameConfig.StartMass; public int score, kills;
        public float protectedUntil, spawnTime, diedAt, boostDropAcc, lastInputTime; public int inputBudget;
        public bool connected = true; public float disconnectedAt;
        public int maxLength;
        public readonly WormBody body = new WormBody();
        public float Radius => GameConfig.Radius(mass);
        public int SegCount => GameConfig.SegmentCount(mass);
        public Vector2 Dir => new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
    }

    public enum SimEventType : byte { Death = 1, Ate = 2, Spawn = 3 }
    public struct SimEvent { public SimEventType type; public int wormId, otherId; }

    /// <summary>Pure authoritative game simulation (no Netcode dependency, unit-testable).
    /// Clients can only send a desired heading + boost flag; everything else is computed here.</summary>
    public class GameSimulation
    {
        public readonly ServerConfig cfg;
        public readonly Dictionary<int, WormSim> worms = new Dictionary<int, WormSim>();
        public readonly Dictionary<int, FoodItem> food = new Dictionary<int, FoodItem>();
        public readonly List<FoodItem> addedFood = new List<FoodItem>();
        public readonly List<int> removedFood = new List<int>();
        public readonly List<SimEvent> events = new List<SimEvent>();
        public float time;
        readonly System.Random rng;
        int nextWorm = 1, nextFood = 1;
        const float Cell = 8f;
        readonly Dictionary<long, List<FoodItem>> grid = new Dictionary<long, List<FoodItem>>();

        public GameSimulation(ServerConfig cfg, int seed = 0)
        {
            this.cfg = cfg; rng = seed == 0 ? new System.Random() : new System.Random(seed);
        }

        float Rand() => (float)rng.NextDouble();
        public Vector2 ArenaHalf => new Vector2(cfg.arenaWidth, cfg.arenaHeight) * 0.5f;

        public void FillFood() { while (food.Count < cfg.foodCount) SpawnRandomFood(); }

        public WormSim AddWorm(ulong clientId, string userId, string name, int skin)
        {
            var w = new WormSim { id = nextWorm++, clientId = clientId, userId = userId, name = name, skin = skin };
            worms[w.id] = w; Respawn(w); return w;
        }

        public void RemoveWorm(WormSim w, bool dropFood)
        {
            if (w.alive && dropFood) DropFood(w);
            worms.Remove(w.id);
        }

        public void Respawn(WormSim w)
        {
            Vector2 half = ArenaHalf - Vector2.one * 15f;
            Vector2 best = Vector2.zero; float bestD = -1;
            for (int t = 0; t < 8; t++) // pick the spawn point furthest from other worms
            {
                var p = new Vector2((Rand() * 2 - 1) * half.x, (Rand() * 2 - 1) * half.y);
                float d = float.MaxValue;
                foreach (var o in worms.Values) if (o != w && o.alive) d = Mathf.Min(d, (o.head - p).sqrMagnitude);
                if (d > bestD) { bestD = d; best = p; }
            }
            w.head = best; w.angle = w.targetAngle = Rand() * 360f; w.mass = GameConfig.StartMass;
            w.score = 0; w.kills = 0; w.boost = false; w.alive = true; w.maxLength = w.SegCount;
            w.spawnTime = time; w.protectedUntil = time + GameConfig.SpawnProtectionSeconds; w.boostDropAcc = 0;
            w.body.Reset(w.head, w.Dir, w.SegCount);
            events.Add(new SimEvent { type = SimEventType.Spawn, wormId = w.id });
        }

        /// <summary>Validated client input. Rate-limited and NaN-safe.</summary>
        public void SetInput(WormSim w, float angleDeg, bool boost)
        {
            if (!w.alive) return;
            if (float.IsNaN(angleDeg) || float.IsInfinity(angleDeg)) return;
            if (time - w.lastInputTime < 1f / 70f) return; // flood guard
            w.lastInputTime = time;
            w.targetAngle = angleDeg; w.boost = boost;
        }

        public void ResetScores()
        {
            foreach (var w in worms.Values) { w.score = 0; w.kills = 0; w.mass = GameConfig.StartMass; }
            foreach (var w in new List<WormSim>(worms.Values)) Respawn(w);
        }

        // ------------------------------------------------------------------ tick
        public void Tick(float dt)
        {
            time += dt;
            foreach (var w in worms.Values) if (w.alive) Move(w, dt);
            foreach (var w in worms.Values) if (w.alive) CollectFood(w);
            ResolveCollisions();
            int spawn = Mathf.Min(8, cfg.foodCount - food.Count);
            for (int i = 0; i < spawn; i++) SpawnRandomFood();
        }

        void Move(WormSim w, float dt)
        {
            float diff = Mathf.DeltaAngle(w.angle, w.targetAngle);
            float step = GameConfig.TurnRateDegPerSec * dt;
            w.angle += Mathf.Clamp(diff, -step, step);
            bool boosting = w.boost && w.mass > GameConfig.MinBoostMass;
            float speed = boosting ? GameConfig.BoostSpeed : GameConfig.BaseSpeed;
            if (boosting)
            {
                float cost = GameConfig.BoostMassPerSec * dt; w.mass -= cost; w.boostDropAcc += cost;
                if (w.boostDropAcc >= 1.5f)
                {
                    w.boostDropAcc -= 1.5f;
                    var tail = w.body.Seg.Count > 0 ? w.body.Seg[w.body.Seg.Count - 1] : w.head;
                    AddFood(tail, (byte)rng.Next(0, 5), 1f);
                }
            }
            w.head += w.Dir * (speed * dt);
            w.body.Follow(w.head, w.SegCount, w.Dir);
            if (w.SegCount > w.maxLength) w.maxLength = w.SegCount;
        }

        void CollectFood(WormSim w)
        {
            float r = w.Radius + 0.9f; float r2 = r * r;
            int cx = Mathf.FloorToInt(w.head.x / Cell), cy = Mathf.FloorToInt(w.head.y / Cell);
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    if (grid.TryGetValue(Key(x, y), out var list))
                        for (int i = list.Count - 1; i >= 0; i--)
                        {
                            var f = list[i];
                            if ((f.pos - w.head).sqrMagnitude > r2) continue;
                            w.mass += f.value; w.score += Mathf.RoundToInt(f.value * 10f);
                            events.Add(new SimEvent { type = SimEventType.Ate, wormId = w.id, otherId = f.type });
                            RemoveFood(f);
                        }
        }

        void ResolveCollisions()
        {
            List<(WormSim victim, WormSim killer)> deaths = null;
            Vector2 half = ArenaHalf;
            foreach (var a in worms.Values)
            {
                if (!a.alive || time < a.protectedUntil) continue;
                if (Mathf.Abs(a.head.x) > half.x || Mathf.Abs(a.head.y) > half.y)
                { (deaths ??= new List<(WormSim, WormSim)>()).Add((a, null)); continue; }
                foreach (var b in worms.Values)
                {
                    if (b == a || !b.alive || time < b.protectedUntil) continue;
                    float reach = b.body.Seg.Count * GameConfig.SegmentSpacing + a.Radius + b.Radius;
                    if ((a.head - b.head).sqrMagnitude > reach * reach) continue;
                    float rr = (a.Radius + b.Radius) * 0.85f; rr *= rr;
                    var seg = b.body.Seg; bool hit = false;
                    for (int i = 0; i < seg.Count; i++) if ((seg[i] - a.head).sqrMagnitude < rr) { hit = true; break; }
                    if (hit) { (deaths ??= new List<(WormSim, WormSim)>()).Add((a, b)); break; }
                }
            }
            if (deaths == null) return;
            foreach (var (victim, killer) in deaths)
            {
                if (!victim.alive) continue;
                victim.alive = false; victim.diedAt = time; victim.boost = false;
                if (killer != null) { killer.kills++; killer.score += GameConfig.KillBonusScore; }
                events.Add(new SimEvent { type = SimEventType.Death, wormId = victim.id, otherId = killer?.id ?? 0 });
                DropFood(victim);
            }
        }

        void DropFood(WormSim w)
        {
            var seg = w.body.Seg; if (seg.Count == 0) return;
            int drops = Mathf.Min(seg.Count, 120);
            float per = Mathf.Max(1f, w.mass * 0.7f / drops);
            for (int i = 0; i < drops; i++)
            {
                var p = seg[Mathf.Min(seg.Count - 1, i * seg.Count / drops)] + new Vector2(Rand() - .5f, Rand() - .5f) * 0.6f;
                AddFood(p, (byte)(w.skin % 5), per);
            }
        }

        // ------------------------------------------------------------------ food
        static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;
        void SpawnRandomFood()
        {
            Vector2 half = ArenaHalf - Vector2.one * 2f;
            var p = new Vector2((Rand() * 2 - 1) * half.x, (Rand() * 2 - 1) * half.y);
            float r = Rand();
            byte type = r < 0.01f ? (byte)6 : r < 0.06f ? (byte)5 : (byte)rng.Next(0, 5);
            AddFood(p, type, GameConfig.FoodValue(type));
        }
        public FoodItem AddFood(Vector2 p, byte type, float value)
        {
            var f = new FoodItem { id = nextFood++, pos = p, type = type, value = value };
            food[f.id] = f; addedFood.Add(f);
            long k = Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell));
            if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<FoodItem>();
            l.Add(f); return f;
        }
        void RemoveFood(FoodItem f)
        {
            food.Remove(f.id); removedFood.Add(f.id);
            if (grid.TryGetValue(Key(Mathf.FloorToInt(f.pos.x / Cell), Mathf.FloorToInt(f.pos.y / Cell)), out var l)) l.Remove(f);
        }

        public List<WormSim> Ranking()
        {
            var l = new List<WormSim>(worms.Values); l.Sort((a, b) => b.score.CompareTo(a.score)); return l;
        }
    }
}
