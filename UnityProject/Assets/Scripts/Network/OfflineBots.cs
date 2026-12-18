using UnityEngine;
using WormArena.Core;

namespace WormArena.Network
{
    public class BotBrain { public WormSim w; public float nextThink, interval = 0.2f, aggression = 0.4f; }

    /// <summary>Computer-controlled worms for the OFFLINE practice mode only. Online rooms never use bots.
    /// Bots obey exactly the same rules as players: they can only set a heading + boost flag.</summary>
    public static class OfflineBots
    {
        public static void Think(GameSimulation sim, BotBrain b, System.Random rng)
        {
            var w = b.w; if (!w.alive) return;
            Vector2 half = sim.ArenaHalf, pos = w.head, dir = w.Dir, want = dir; bool boost = false;

            if (Mathf.Abs(pos.x) > half.x - 12f || Mathf.Abs(pos.y) > half.y - 12f)
            { want = (-pos).normalized; Apply(sim, w, want, false); return; }                        // 1) stay inside the arena

            Vector2 repulse = Vector2.zero; float reach = 5f + w.Radius * 2f;                          // 2) avoid other bodies
            foreach (var o in sim.worms.Values)
            {
                if (o == w || !o.alive) continue;
                if ((o.head - pos).sqrMagnitude > (o.body.Seg.Count * GameConfig.SegmentSpacing + reach + 4f) * (o.body.Seg.Count * GameConfig.SegmentSpacing + reach + 4f)) continue;
                var seg = o.body.Seg;
                for (int i = 0; i < seg.Count; i += 2)
                {
                    Vector2 d = seg[i] - pos; float m = d.magnitude;
                    if (m < reach && m > 0.01f && Vector2.Dot(dir, d / m) > 0.15f) repulse -= d / (m * m);
                }
            }
            if (repulse.sqrMagnitude > 1e-6f)
            {
                Vector2 perp = new Vector2(-dir.y, dir.x); if (Vector2.Dot(perp, repulse) < 0) perp = -perp;
                want = (repulse.normalized + perp * 0.6f).normalized; boost = w.mass > 25f && b.aggression > 0.5f;
                Apply(sim, w, want, boost); return;
            }

            FoodItem best = null; float bestScore = float.MaxValue;                                   // 3) hunt the best nearby food
            foreach (var f in sim.food.Values)
            {
                float d = (f.pos - pos).magnitude; if (d > 30f) continue;
                if (Vector2.Dot(dir, (f.pos - pos) / Mathf.Max(d, .01f)) < -0.3f && d > 6f) continue;   // ignore food right behind
                float s = d / (1f + f.value * 0.3f); if (s < bestScore) { bestScore = s; best = f; }
            }
            if (best != null) { want = (best.pos - pos).normalized; boost = best.value >= 8f && w.mass > 30f; }
            else { float a = Mathf.Atan2(dir.y, dir.x) + ((float)rng.NextDouble() - .5f) * 1.4f; want = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); } // 4) wander
            Apply(sim, w, want, boost);
        }

        static void Apply(GameSimulation sim, WormSim w, Vector2 want, bool boost) =>
            sim.SetInput(w, Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg, boost);
    }
}
