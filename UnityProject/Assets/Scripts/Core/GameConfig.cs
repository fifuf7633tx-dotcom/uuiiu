using System;
using UnityEngine;

namespace WormArena.Core
{
    /// <summary>Gameplay constants shared by server simulation and client prediction.</summary>
    public static class GameConfig
    {
        public const int MaxPlayersPerRoom = 30;
        public const float ServerTickRate = 30f;
        public const float SnapshotRate = 20f;
        public const float BaseSpeed = 6f;
        public const float BoostSpeed = 11f;
        public const float TurnRateDegPerSec = 420f;
        public const float SegmentSpacing = 0.55f;
        public const float StartMass = 10f;
        public const float MinBoostMass = 14f;
        public const float BoostMassPerSec = 3f;
        public const float SpawnProtectionSeconds = 3f;
        public const int MaxSegments = 400;
        public const int FoodTypeCount = 7; // 0-4 colours, 5 large bonus, 6 rare special
        public const int KillBonusScore = 50;

        public static int SegmentCount(float mass) =>
            Mathf.Clamp(8 + Mathf.FloorToInt((mass - StartMass) * 0.5f), 8, MaxSegments);
        public static float Radius(float mass) => Mathf.Min(0.5f + (mass - StartMass) * 0.002f, 1.2f);
        public static float FoodValue(byte type) => type switch { 0 => 1f, 1 => 1f, 2 => 2f, 3 => 2f, 4 => 3f, 5 => 8f, 6 => 25f, _ => 1f };
    }

    /// <summary>Server tunables, loaded from server.json (see DedicatedServer/Config).</summary>
    [Serializable]
    public class ServerConfig
    {
        public int port = 7777;
        public float arenaWidth = 160f;
        public float arenaHeight = 160f;
        public int foodCount = 650;
        public int matchSeconds = 300;
        public int intermissionSeconds = 12;
        public int countdownSeconds = 5;
        public int autoStartSeconds = 15;
        public int maxRooms = 20;
        public int reconnectGraceSeconds = 15;
        public int backendTimeoutSeconds = 10;

        public static ServerConfig Load()
        {
            var cfg = new ServerConfig();
            try
            {
                string path = Environment.GetEnvironmentVariable("CONFIG_PATH");
                if (string.IsNullOrEmpty(path)) path = System.IO.Path.Combine(AppContext.BaseDirectory, "server.json");
                if (System.IO.File.Exists(path)) JsonUtility.FromJsonOverwrite(System.IO.File.ReadAllText(path), cfg);
                string p = Environment.GetEnvironmentVariable("PORT");
                if (int.TryParse(p, out int port)) cfg.port = port;
            }
            catch (Exception e) { Debug.LogWarning("server.json load failed, using defaults: " + e.Message); }
            return cfg;
        }
    }
}
