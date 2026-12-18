using System;
using UnityEngine;

namespace WormArena.Utilities
{
    /// <summary>Original synthesized sound effects + a looping chiptune-style music bed (no audio files needed).</summary>
    public static class ProceduralAudio
    {
        const int SR = 22050;
        public static AudioClip Tone(string name, float f0, float f1, float dur, float vol = .5f, int wave = 0, float decay = 4f)
        {
            int n = (int)(SR * dur); var d = new float[n]; float ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n, f = Mathf.Lerp(f0, f1, t); ph += f / SR;
                float s = wave == 0 ? Mathf.Sin(ph * 2 * Mathf.PI) : wave == 1 ? Mathf.Sign(Mathf.Sin(ph * 2 * Mathf.PI)) * .6f : (ph % 1f) * 2 - 1;
                d[i] = s * vol * Mathf.Exp(-decay * t) * Mathf.Min(1f, i / 200f);
            }
            var c = AudioClip.Create(name, n, 1, SR, false); c.SetData(d, 0); return c;
        }
        public static AudioClip Seq(string name, float[] freqs, float noteDur, float vol = .5f, int wave = 0)
        {
            int per = (int)(SR * noteDur); var d = new float[per * freqs.Length]; float ph = 0;
            for (int k = 0; k < freqs.Length; k++) for (int i = 0; i < per; i++)
            {
                ph += freqs[k] / SR; float t = i / (float)per;
                float s = wave == 0 ? Mathf.Sin(ph * 2 * Mathf.PI) : Mathf.Sign(Mathf.Sin(ph * 2 * Mathf.PI)) * .5f;
                d[k * per + i] = s * vol * Mathf.Exp(-3f * t) * Mathf.Min(1f, i / 150f);
            }
            var c = AudioClip.Create(name, d.Length, 1, SR, false); c.SetData(d, 0); return c;
        }
        public static AudioClip Music()
        {
            float[] scale = { 261.6f, 329.6f, 392f, 523.3f, 392f, 329.6f, 293.7f, 349.2f, 440f, 587.3f, 440f, 349.2f, 261.6f, 392f, 523.3f, 392f };
            return Seq("music", scale, 0.22f, .18f, 1);
        }
        public static AudioClip Noise(string name, float dur, float vol = .4f)
        {
            int n = (int)(SR * dur); var d = new float[n]; var r = new System.Random(7);
            for (int i = 0; i < n; i++) { float t = i / (float)n; d[i] = ((float)r.NextDouble() * 2 - 1) * vol * Mathf.Exp(-5f * t); }
            var c = AudioClip.Create(name, n, 1, SR, false); c.SetData(d, 0); return c;
        }
    }
}
