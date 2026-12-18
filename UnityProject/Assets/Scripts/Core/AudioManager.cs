using System.Collections.Generic;
using UnityEngine;
using WormArena.Utilities;

namespace WormArena.Core
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }
        AudioSource music, sfx; readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        public static AudioManager Create()
        {
            var go = new GameObject("Audio"); DontDestroyOnLoad(go); return go.AddComponent<AudioManager>();
        }
        void Awake()
        {
            I = this; music = gameObject.AddComponent<AudioSource>(); sfx = gameObject.AddComponent<AudioSource>();
            music.loop = true; music.clip = ProceduralAudio.Music();
            clips["eat"] = ProceduralAudio.Tone("eat", 600, 1100, .09f, .45f);
            clips["boost"] = ProceduralAudio.Tone("boost", 200, 520, .25f, .35f, 2, 2.5f);
            clips["death"] = ProceduralAudio.Tone("death", 420, 60, .6f, .5f, 1, 3f);
            clips["respawn"] = ProceduralAudio.Seq("respawn", new[] { 392f, 523f, 659f }, .08f, .45f);
            clips["click"] = ProceduralAudio.Tone("click", 900, 700, .05f, .35f, 1, 8f);
            clips["start"] = ProceduralAudio.Seq("start", new[] { 330f, 440f, 554f, 660f }, .12f, .5f);
            clips["end"] = ProceduralAudio.Seq("end", new[] { 660f, 554f, 440f, 330f }, .15f, .5f);
            clips["reward"] = ProceduralAudio.Seq("reward", new[] { 523f, 659f, 784f, 1046f, 1318f }, .09f, .5f);
            clips["pop"] = ProceduralAudio.Noise("pop", .1f, .25f);
            Refresh();
        }
        public void Refresh()
        {
            if (music == null) return;
            music.volume = Settings.MusicVol * .5f;
            if (Settings.MusicOn && !music.isPlaying) music.Play(); else if (!Settings.MusicOn && music.isPlaying) music.Pause();
        }
        public void Play(string name, float pitch = 1f)
        {
            if (!Settings.SoundOn || !clips.TryGetValue(name, out var c)) return;
            sfx.pitch = pitch; sfx.PlayOneShot(c, Settings.SoundVol);
        }
        public static void Vibrate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Settings.Vibration) Handheld.Vibrate();
#endif
        }
    }
}
