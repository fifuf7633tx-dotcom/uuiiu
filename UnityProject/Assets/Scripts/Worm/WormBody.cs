using System.Collections.Generic;
using UnityEngine;
using WormArena.Core;

namespace WormArena.Worm
{
    /// <summary>Follow-the-leader segment chain. Identical maths on server and client so bodies match
    /// without sending every segment over the network.</summary>
    public class WormBody
    {
        public readonly List<Vector2> Seg = new List<Vector2>(64);

        public void Reset(Vector2 head, Vector2 dir, int count)
        {
            Seg.Clear();
            for (int i = 0; i < count; i++) Seg.Add(head - dir * (GameConfig.SegmentSpacing * i));
        }

        public void Follow(Vector2 head, int count, Vector2 fallbackDir)
        {
            if (Seg.Count == 0) { Reset(head, fallbackDir, count); return; }
            Seg[0] = head;
            while (Seg.Count < count) Seg.Add(Seg[Seg.Count - 1]);
            if (Seg.Count > count) Seg.RemoveRange(count, Seg.Count - count);
            float sp = GameConfig.SegmentSpacing;
            for (int i = 1; i < Seg.Count; i++)
            {
                Vector2 prev = Seg[i - 1];
                Vector2 d = Seg[i] - prev;
                float m = d.magnitude;
                Seg[i] = m < 1e-4f ? prev - fallbackDir * sp : prev + d * (sp / m);
            }
        }
    }
}
