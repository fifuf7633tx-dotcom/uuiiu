using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WormArena.Arena;
using WormArena.Core;
using WormArena.Network;
using WormArena.Player;
using WormArena.Utilities;

namespace WormArena.UI
{
    /// <summary>In-match HUD: joystick, boost, score/length/rank, timer, minimap, mini-leaderboard, chat, connection status, game over.</summary>
    public class HudView : MonoBehaviour
    {
        static readonly string[] Phrases = { "GG", "Nice!", "Oops", "Help!", "Hi", "Wow", "Go!", "Run!" };
        ClientConnection net; ClientState S => net.S; WorldView world; GameApp app;
        Text score, length, rank, timer, players, status, fpsText, board, feed, countdown;
        RectTransform miniRoot; readonly List<Image> dots = new List<Image>(); Image boostBtn; Text boostLabel;
        GameObject chatPanel, gameOver; Text goTitle, goInfo; Button respawnBtn; int lastScore; float lastLen; float miniTimer; float fps; readonly Queue<string> feedLines = new Queue<string>();
        float feedTimer; bool respawnShown;

        public static HudView Create(Transform parent, GameApp app, ClientConnection net, WorldView world)
        {
            var r = UIKit.Rect("HUD", parent); UIKit.Stretch(r); var h = r.gameObject.AddComponent<HudView>(); h.app = app; h.net = net; h.world = world; h.Build(r); return h;
        }

        void Build(RectTransform root)
        {
            // steering: left half of the screen
            var left = UIKit.Rect("JoystickArea", root); left.anchorMin = Vector2.zero; left.anchorMax = new Vector2(.5f, 1f); left.offsetMin = left.offsetMax = Vector2.zero;
            var la = left.gameObject.AddComponent<Image>(); la.color = new Color(0, 0, 0, 0);
            var js = left.gameObject.AddComponent<VirtualJoystick>();
            js.ring = Circle(left, new Color(1, 1, 1, .15f), 200); js.knob = Circle(left, new Color(1, 1, 1, .4f), 90); js.ring.gameObject.SetActive(false);
            js.ring.GetComponent<Image>().raycastTarget = false; js.knob.GetComponent<Image>().raycastTarget = false; js.knob.SetParent(js.ring.parent, false);

            // boost button (right, thumb reach) - safe area margins applied by parent
            var b = UIKit.Rect("Boost", root); UIKit.Corner(b, new Vector2(1, 0), new Vector2(-170, 170), new Vector2(240, 240));
            boostBtn = b.gameObject.AddComponent<Image>(); boostBtn.sprite = ProceduralArt.Circle; boostBtn.color = UIKit.Orange; b.gameObject.AddComponent<HoldButton>();
            boostLabel = UIKit.Label(b, "BOOST", 40); UIKit.Stretch(boostLabel.rectTransform); boostLabel.raycastTarget = false;

            // top-left stats
            var stats = UIKit.Panel(root, new Color(0, 0, 0, .35f), "Stats"); UIKit.Corner(stats.rectTransform, new Vector2(0, 1), new Vector2(30, -30), new Vector2(330, 190));
            var vb = UIKit.VBox(stats.transform, 2, 14, TextAnchor.MiddleLeft); UIKit.Stretch((RectTransform)vb.transform);
            score = Line(vb.transform, 38); length = Line(vb.transform, 30); rank = Line(vb.transform, 30);
            board = UIKit.Label(root, "", 24, TextAnchor.UpperLeft, new Color(1, 1, 1, .9f), FontStyle.Normal); UIKit.Corner(board.rectTransform, new Vector2(0, 1), new Vector2(40, -235), new Vector2(380, 170)); board.rectTransform.pivot = new Vector2(0, 1);

            // top center: timer + players
            timer = UIKit.Label(root, "5:00", 52); UIKit.Anchor(timer.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -20), new Vector2(300, 70));
            players = UIKit.Label(root, "", 28, TextAnchor.MiddleCenter, new Color(1, 1, 1, .85f)); UIKit.Anchor(players.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -88), new Vector2(360, 40));

            // top-right: minimap, pause, chat, status
            var mm = UIKit.Panel(root, new Color(0, 0, 0, .45f), "Minimap"); miniRoot = mm.rectTransform; UIKit.Corner(miniRoot, new Vector2(1, 1), new Vector2(-30, -30), new Vector2(230, 230)); miniRoot.pivot = new Vector2(1, 1);
            var pb = UIKit.Btn(root, "II", UIKit.Grey, () => app.ShowPause(), 96, 96, 40); UIKit.Corner((RectTransform)pb.transform, new Vector2(1, 1), new Vector2(-280, -30), new Vector2(96, 96)); ((RectTransform)pb.transform).pivot = new Vector2(1, 1);
            var cb = UIKit.Btn(root, "Chat", UIKit.Blue, () => chatPanel.SetActive(!chatPanel.activeSelf), 150, 96, 32); UIKit.Corner((RectTransform)cb.transform, new Vector2(1, 1), new Vector2(-390, -30), new Vector2(150, 96)); ((RectTransform)cb.transform).pivot = new Vector2(1, 1);
            status = UIKit.Label(root, "", 26, TextAnchor.UpperRight); UIKit.Corner(status.rectTransform, new Vector2(1, 1), new Vector2(-30, -270), new Vector2(520, 160)); status.rectTransform.pivot = new Vector2(1, 1);
            fpsText = UIKit.Label(root, "", 22, TextAnchor.UpperLeft, new Color(1, 1, 1, .7f)); UIKit.Corner(fpsText.rectTransform, new Vector2(0, 0), new Vector2(20, 60), new Vector2(240, 40));

            // quick chat panel
            chatPanel = UIKit.Panel(root, new Color(0, 0, 0, .6f), "ChatPanel").gameObject; var cr = (RectTransform)chatPanel.transform; UIKit.Corner(cr, new Vector2(1, 1), new Vector2(-30, -140), new Vector2(660, 120)); cr.pivot = new Vector2(1, 1);
            var hb = UIKit.HBox(chatPanel.transform, 8, 10); UIKit.Stretch((RectTransform)hb.transform);
            for (int i = 0; i < 6; i++) { byte idx = (byte)i; UIKit.Btn(hb.transform, Phrases[i], UIKit.Card2, () => { net.SendChat(idx); chatPanel.SetActive(false); }, 98, 100, 28); }
            chatPanel.SetActive(false);
            feed = UIKit.Label(root, "", 26, TextAnchor.LowerCenter, new Color(1, 1, 1, .9f)); UIKit.Anchor(feed.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 30), new Vector2(700, 180));
            countdown = UIKit.Label(root, "", 160); UIKit.Anchor(countdown.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(800, 300));

            // game over
            var go = UIKit.Panel(root, new Color(0, 0, 0, .7f), "GameOver"); gameOver = go.gameObject; UIKit.Stretch(go.rectTransform);
            var card = UIKit.Panel(go.transform, UIKit.Ink, "Card"); UIKit.Anchor(card.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(900, 560));
            var gv = UIKit.VBox(card.transform, 24, 40, TextAnchor.MiddleCenter); UIKit.Stretch((RectTransform)gv.transform);
            goTitle = UIKit.Label(gv.transform, "GAME OVER", 80); UIKit.Size(goTitle.gameObject, 0, 110);
            goInfo = UIKit.Label(gv.transform, "", 36, TextAnchor.MiddleCenter, Color.white, FontStyle.Normal); UIKit.Size(goInfo.gameObject, 0, 130);
            var row = UIKit.HBox(gv.transform, 30, 0); UIKit.Size(row.gameObject, 0, 120);
            respawnBtn = UIKit.Btn(row.transform, "Respawn", UIKit.Green, () => { net.SendRespawn(); AudioManager.I?.Play("respawn"); }, 360, 110, 44);
            UIKit.Btn(row.transform, "Leave", UIKit.Pink, () => app.LeaveMatch(), 300, 110, 44);
            gameOver.SetActive(false);
        }

        static Text Line(Transform p, int size) { var t = UIKit.Label(p, "", size, TextAnchor.MiddleLeft); UIKit.Size(t.gameObject, 0, size + 14); return t; }
        static RectTransform Circle(RectTransform parent, Color c, float size)
        { var r = UIKit.Rect("circle", parent); var i = r.gameObject.AddComponent<Image>(); i.sprite = ProceduralArt.Circle; i.color = c; r.sizeDelta = Vector2.one * size; r.anchorMin = r.anchorMax = Vector2.one * .5f; r.pivot = new Vector2(.5f, .5f); return r; }

        void Update()
        {
            if (net == null) return; var me = S.Me; fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, .0001f), .05f);
            LocalInput.Poll(world != null ? world.HeadScreen() : Vector2.zero);
            net.SendInput(LocalInput.HasTarget ? LocalInput.TargetAngle : 0f, LocalInput.Boost);
            if (me != null) { lastScore = me.score; lastLen = GameConfig.SegmentCount(me.mass); }
            score.text = "Score  " + lastScore; length.text = "Length  " + lastLen; rank.text = "Rank  #" + (S.myId != 0 ? S.RankOf(S.myId) : 0) + " / " + Mathf.Max(1, S.worms.Count);
            int t = Mathf.CeilToInt(S.phase == RoomPhase.Running ? S.phaseTimeLeft : 0); timer.text = S.phase == RoomPhase.Running ? $"{t / 60}:{t % 60:00}" : "--:--";
            players.text = S.playerCount + " players";
            bool canBoost = me != null && me.mass > GameConfig.MinBoostMass; boostBtn.color = LocalInput.BoostHeld && canBoost ? UIKit.Gold : (canBoost ? UIKit.Orange : UIKit.Grey);
            boostLabel.text = canBoost ? "BOOST" : "LOW"; boostBtn.transform.localScale = Vector3.one * (LocalInput.BoostHeld ? 0.92f : 1f);
            countdown.text = S.phase == RoomPhase.Countdown ? Mathf.CeilToInt(S.phaseTimeLeft).ToString() : "";

            string net1 = net.Offline ? "<color=#7fb2ff>OFFLINE</color>" : !net.InRoom ? "<color=#ff6666>Reconnecting...</color>" : S.pingMs < 80 ? $"<color=#66ff88>● {S.pingMs} ms</color>" : S.pingMs < 160 ? $"<color=#ffe066>● {S.pingMs} ms</color>" : $"<color=#ff6666>● {S.pingMs} ms</color>";
            status.supportRichText = true;
            status.text = net1 + (Settings.NetDiag ? $"\nworms {S.worms.Count}  food {S.food.Count}\nserver t={S.serverTime:0.0}s  room {S.welcome?.roomCode}" : "");
            fpsText.text = Settings.ShowFps ? $"{fps:0} FPS" : "";

            miniTimer += Time.unscaledDeltaTime;
            if (miniTimer > .1f) { miniTimer = 0; UpdateBoard(); UpdateMinimap(); }
            if (feedLines.Count > 0) { feedTimer += Time.unscaledDeltaTime; if (feedTimer > 3f) { feedLines.Dequeue(); feedTimer = 0; RefreshFeed(); } }

            bool dead = S.phase == RoomPhase.Running && !S.localAlive && S.myId != 0 && Time.time - S.localDeathTime > 0.8f && S.localDeathTime > 0;
            if (dead != gameOver.activeSelf)
            {
                gameOver.SetActive(dead);
                if (dead) { string by = S.killerId != 0 ? "Eliminated by " + S.NameOf(S.killerId) : "You hit the wall"; goInfo.text = by + "\nScore " + lastScore + "   Length " + lastLen; }
            }
        }

        void UpdateBoard()
        {
            var list = new List<NetWorm>(S.worms.Values); list.Sort((a, b) => b.score.CompareTo(a.score)); var sb = new System.Text.StringBuilder();
            for (int i = 0; i < Mathf.Min(5, list.Count); i++) sb.Append(i + 1).Append(". ").Append(S.NameOf(list[i].id)).Append("  ").Append(list[i].score).Append(list[i].id == S.myId ? "  <" : "").Append('\n');
            board.text = sb.ToString();
        }

        void UpdateMinimap()
        {
            if (S.welcome == null) return; float w = S.welcome.arenaW, h = S.welcome.arenaH; float size = miniRoot.rect.width; int i = 0;
            foreach (var wm in S.worms.Values)
            {
                while (dots.Count <= i) { var d = UIKit.Rect("dot", miniRoot).gameObject.AddComponent<Image>(); d.sprite = ProceduralArt.Circle; d.raycastTarget = false; d.rectTransform.anchorMin = d.rectTransform.anchorMax = Vector2.zero; dots.Add(d); }
                var dot = dots[i++]; dot.gameObject.SetActive(true); bool me = wm.id == S.myId; var pos = me ? world.LocalHead : wm.pos;
                dot.rectTransform.anchoredPosition = new Vector2((pos.x / w + .5f) * size, (pos.y / h + .5f) * size);
                dot.rectTransform.sizeDelta = Vector2.one * (me ? 16 : 9); dot.color = me ? Color.white : SkinCatalog.Get(S.SkinOf(wm.id)).a;
            }
            for (; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
        }

        public void PushFeed(string line) { feedLines.Enqueue(line); while (feedLines.Count > 4) feedLines.Dequeue(); feedTimer = 0; RefreshFeed(); }
        void RefreshFeed() => feed.text = string.Join("\n", feedLines);
    }
}
