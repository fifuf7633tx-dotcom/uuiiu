using System;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using WormArena.Core;
using WormArena.Network;
using WormArena.Worm;

namespace WormArena.Tests
{
    public class SimulationTests
    {
        static GameSimulation NewSim(int food = 0) { var cfg = new ServerConfig { foodCount = food, arenaWidth = 200, arenaHeight = 200 }; return new GameSimulation(cfg, 42); }
        static WormSim Put(GameSimulation s, float x, float y, float angle = 0)
        { var w = s.AddWorm(1, "u" + s.worms.Count, "w", 0); w.head = new Vector2(x, y); w.angle = w.targetAngle = angle; w.protectedUntil = 0; w.body.Reset(w.head, w.Dir, w.SegCount); return w; }

        [Test] public void BodySegmentsKeepSpacing()
        {
            var b = new WormBody(); b.Reset(Vector2.zero, Vector2.right, 20);
            for (int i = 0; i < 200; i++) b.Follow(new Vector2(i * .1f, Mathf.Sin(i * .1f)), 20, Vector2.right);
            for (int i = 1; i < b.Seg.Count; i++) Assert.AreEqual(GameConfig.SegmentSpacing, Vector2.Distance(b.Seg[i], b.Seg[i - 1]), 0.01f);
        }

        [Test] public void TurnRateIsLimited_PreventsInstantTurns()
        {
            var s = NewSim(); var w = Put(s, 0, 0, 0); s.time = 10f; s.SetInput(w, 180, false); s.Tick(1f / 30f);
            Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(0, w.angle)), GameConfig.TurnRateDegPerSec / 30f + 0.01f);
        }

        [Test] public void SpeedIsServerControlled()
        {
            var s = NewSim(); var w = Put(s, 0, 0, 0); s.time = 10f; var start = w.head; s.Tick(1f); // 1 second
            Assert.AreEqual(GameConfig.BaseSpeed, Vector2.Distance(start, w.head), 0.05f);
        }

        [Test] public void BoostConsumesMassAndIsFaster()
        {
            var s = NewSim(); var w = Put(s, 0, 0, 0); w.mass = 40f; s.time = 10f; s.SetInput(w, 0, true); var start = w.head; float m0 = w.mass; s.Tick(0.5f);
            Assert.Greater(Vector2.Distance(start, w.head), GameConfig.BaseSpeed * 0.5f + 0.5f); Assert.Less(w.mass, m0);
        }

        [Test] public void BoostStopsWhenMassTooLow()
        {
            var s = NewSim(); var w = Put(s, 0, 0, 0); w.mass = GameConfig.MinBoostMass - 1; s.time = 10f; s.SetInput(w, 0, true); var start = w.head; s.Tick(1f);
            Assert.AreEqual(GameConfig.BaseSpeed, Vector2.Distance(start, w.head), 0.05f);
        }

        [Test] public void EatingFoodGrowsAndScores()
        {
            var s = NewSim(); var w = Put(s, 0, 0, 0); s.AddFood(new Vector2(1f, 0), 0, 1f); float m = w.mass; s.Tick(0.1f);
            Assert.Greater(w.mass, m); Assert.Greater(w.score, 0); Assert.AreEqual(0, s.food.Count);
        }

        [Test] public void HeadIntoEnemyBodyKillsAndDropsFood()
        {
            var s = NewSim(); var victim = Put(s, 0, 0, 0); var killer = Put(s, 5, 6, 90); killer.mass = 40f;
            killer.body.Reset(killer.head, Vector2.up, killer.SegCount); // long vertical body crossing x=5
            victim.head = new Vector2(4.8f, 0); victim.body.Reset(victim.head, Vector2.right, victim.SegCount);
            s.time = 10f; s.Tick(1f / 30f);
            Assert.IsFalse(victim.alive); Assert.IsTrue(killer.alive); Assert.AreEqual(1, killer.kills); Assert.Greater(s.food.Count, 0);
        }

        [Test] public void SpawnProtectionPreventsDeath()
        {
            var s = NewSim(); var a = Put(s, 0, 0, 0); var b = Put(s, 0, 0, 0); a.protectedUntil = 100; s.Tick(1f / 30f);
            Assert.IsTrue(a.alive);
        }

        [Test] public void LeavingArenaKills()
        {
            var s = NewSim(); var w = Put(s, 99.9f, 0, 0); s.time = 10f; s.Tick(0.5f); Assert.IsFalse(w.alive);
        }

        [Test] public void InvalidInputIsRejected()
        {
            var s = NewSim(); var w = Put(s, 0, 0, 0); s.time = 10f; s.SetInput(w, float.NaN, true); Assert.AreEqual(0f, w.targetAngle);
        }

        [Test] public void RespawnResetsAndProtects()
        {
            var s = NewSim(); var w = Put(s, 0, 0, 0); w.alive = false; w.mass = 99; s.Respawn(w);
            Assert.IsTrue(w.alive); Assert.AreEqual(GameConfig.StartMass, w.mass); Assert.Greater(w.protectedUntil, s.time);
        }

        [Test] public void FoodIsRefilledToTarget()
        {
            var s = NewSim(50); for (int i = 0; i < 20; i++) s.Tick(1f / 30f); Assert.AreEqual(50, s.food.Count);
        }

        [Test] public void MaxRoomSizeConstant() { Assert.AreEqual(30, GameConfig.MaxPlayersPerRoom); }
    }

    public class TicketAndSkinTests
    {
        [Test] public void TicketVerification()
        {
            Environment.SetEnvironmentVariable("SERVER_SHARED_SECRET", "0123456789abcdef0123456789abcdef");
            long exp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60; string msg = $"user-1.ABCDE.{exp}";
            using var h = new HMACSHA256(Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef")); var sb = new StringBuilder(); foreach (var b in h.ComputeHash(Encoding.UTF8.GetBytes(msg))) sb.Append(b.ToString("x2"));
            Assert.IsTrue(BackendClient.VerifyTicket(msg + "." + sb, out var uid, out var room)); Assert.AreEqual("user-1", uid); Assert.AreEqual("ABCDE", room);
            Assert.IsFalse(BackendClient.VerifyTicket(msg + ".deadbeef", out _, out _));
            Assert.IsFalse(BackendClient.VerifyTicket($"user-1.ABCDE.{exp - 1000}." + sb, out _, out _));
        }

        [Test] public void AtLeastTwentySkinsWithUniqueIds()
        {
            Assert.GreaterOrEqual(SkinCatalog.All.Length, 20);
            var set = new System.Collections.Generic.HashSet<string>(); foreach (var s in SkinCatalog.All) Assert.IsTrue(set.Add(s.id));
            Assert.AreEqual(0, SkinCatalog.IndexOf("nope"));
        }
    }
}

namespace WormArena.Tests
{
    public class OfflineBotTests
    {
        static GameSimulation Sim() => new GameSimulation(new ServerConfig { foodCount = 0, arenaWidth = 140, arenaHeight = 140 }, 7);

        [NUnit.Framework.Test] public void BotTurnsAwayFromWall()
        {
            var s = Sim(); var w = s.AddWorm(1, "b", "bot", 0); w.head = new Vector2(66f, 0); w.angle = w.targetAngle = 0; s.time = 10f;
            OfflineBots.Think(s, new BotBrain { w = w }, new System.Random(1));
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(0, w.targetAngle)), 90f);
        }

        [NUnit.Framework.Test] public void BotSeeksNearbyFood()
        {
            var s = Sim(); var w = s.AddWorm(1, "b", "bot", 0); w.head = Vector2.zero; w.angle = w.targetAngle = 0; s.time = 10f;
            s.AddFood(new Vector2(0, 10), 2, 3f);
            OfflineBots.Think(s, new BotBrain { w = w }, new System.Random(1));
            Assert.AreEqual(90f, Mathf.Repeat(w.targetAngle, 360f), 1f);
        }

        [NUnit.Framework.Test] public void BotAvoidsEnemyBodyAhead()
        {
            var s = Sim(); var w = s.AddWorm(1, "b", "bot", 0); var o = s.AddWorm(2, "o", "other", 0);
            w.head = Vector2.zero; w.angle = w.targetAngle = 0; o.mass = 40f; o.head = new Vector2(3f, 8f); o.body.Reset(o.head, Vector2.up, o.SegCount); s.time = 10f;
            OfflineBots.Think(s, new BotBrain { w = w }, new System.Random(1));
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(0, w.targetAngle)), 20f);
        }
    }
}
