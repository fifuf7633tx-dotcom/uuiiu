using UnityEngine;

namespace WormArena.Core
{
    /// <summary>Local preferences (PlayerPrefs).</summary>
    public static class Settings
    {
        public static bool MusicOn { get => PlayerPrefs.GetInt("music", 1) == 1; set { PlayerPrefs.SetInt("music", value ? 1 : 0); AudioManager.I?.Refresh(); } }
        public static bool SoundOn { get => PlayerPrefs.GetInt("sound", 1) == 1; set => PlayerPrefs.SetInt("sound", value ? 1 : 0); }
        public static float MusicVol { get => PlayerPrefs.GetFloat("musicVol", .6f); set { PlayerPrefs.SetFloat("musicVol", value); AudioManager.I?.Refresh(); } }
        public static float SoundVol { get => PlayerPrefs.GetFloat("soundVol", .9f); set => PlayerPrefs.SetFloat("soundVol", value); }
        public static bool Vibration { get => PlayerPrefs.GetInt("vib", 1) == 1; set => PlayerPrefs.SetInt("vib", value ? 1 : 0); }
        public static bool ShowFps { get => PlayerPrefs.GetInt("fps", 0) == 1; set => PlayerPrefs.SetInt("fps", value ? 1 : 0); }
        public static bool NetDiag { get => PlayerPrefs.GetInt("netdiag", 0) == 1; set => PlayerPrefs.SetInt("netdiag", value ? 1 : 0); }
        public static float Sensitivity { get => PlayerPrefs.GetFloat("sens", 1f); set => PlayerPrefs.SetFloat("sens", value); }
        public static string Language { get => PlayerPrefs.GetString("lang", "en"); set => PlayerPrefs.SetString("lang", value); }
        public static int Quality { get => PlayerPrefs.GetInt("quality", 1); set { PlayerPrefs.SetInt("quality", value); ApplyQuality(); } }
        public static bool LightTheme { get => PlayerPrefs.GetInt("light", 0) == 1; set => PlayerPrefs.SetInt("light", value ? 1 : 0); }

        /// <summary>0 = Low (30 fps cap, fewer effects), 1 = Medium, 2 = High (60 fps, glow + particles).</summary>
        public static void ApplyQuality()
        {
            int q = Quality; Application.targetFrameRate = q == 0 ? 30 : 60;
            QualitySettings.vSyncCount = 0; QualitySettings.antiAliasing = q == 2 ? 4 : 0;
        }
        public static bool Effects => Quality >= 1;
        public static bool Glow => Quality >= 2;

        static readonly string[] en = { "Play Online", "Quick Match", "Create Room", "Join Room", "Customize", "Worm Shop", "Leaderboard", "Profile", "Daily Rewards", "Settings", "Logout", "Play Offline" };
        static readonly string[] es = { "Jugar en línea", "Partida rápida", "Crear sala", "Unirse a sala", "Personalizar", "Tienda", "Clasificación", "Perfil", "Premio diario", "Ajustes", "Cerrar sesión", "Jugar sin conexión" };
        public static string T(int i) => (Language == "es" ? es : en)[i];
    }
}
