using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using WormArena.Arena;
using WormArena.Core;
using WormArena.Matchmaking;
using WormArena.Network;
using WormArena.Supa;
using WormArena.Utilities;

namespace WormArena.UI
{
    /// <summary>Top-level client flow: auth -> menu -> matchmaking -> lobby -> match -> results.</summary>
    public partial class GameApp : MonoBehaviour
    {
        public static GameApp I { get; private set; }
        Canvas canvas; RectTransform safeRoot, screenLayer, modalLayer, toastLayer;
        public ClientConnection net; WorldView world; HudView hud; GameObject currentScreen, statusOverlay; RectTransform lobbyList; Text lobbyStatus, lobbyCode; Button readyBtn, startBtn; bool ready;
        public ProfileResp Profile; GameObject resultsModal;

        public static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("GameApp"); DontDestroyOnLoad(go); go.AddComponent<GameApp>();
        }

        void Awake() { I = this; }

        async void Start()
        {
            Application.runInBackground = true; Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Settings.ApplyQuality(); AudioManager.Create();
            canvas = UIKit.NewCanvas("UI", 0);
            screenLayer = UIKit.Rect("Screens", canvas.transform); UIKit.Stretch(screenLayer);
            modalLayer = UIKit.Rect("Modals", canvas.transform); UIKit.Stretch(modalLayer);
            toastLayer = UIKit.Rect("Toasts", canvas.transform); UIKit.Stretch(toastLayer);
            net = ClientConnection.Create();
            net.Connected += OnConnected; net.StateChanged += OnState; net.RosterChanged += RefreshLobby; net.ResultReceived += OnResult;
            net.ConnectFailed += r => { HideStatus(); Toast(r); ShowMenu(); }; net.Disconnected += r => OnDisconnected(r);
            net.Chat += (id, idx) => hud?.PushFeed(net.S.NameOf(id) + ": " + new[] { "GG", "Nice!", "Oops", "Help!", "Hi", "Wow", "Go!", "Run!" }[idx % 8]);
            net.Death += (v, k) => { if (k != 0 && hud != null) hud.PushFeed(net.S.NameOf(k) + " eliminated " + net.S.NameOf(v)); };
            ApplySafeArea();
            if (!SupabaseClient.Configured) { ShowAuth(); Toast("Backend not configured: add Resources/supabase_config.json"); return; }
            ShowSplash("Signing in...");
            if (await SupabaseClient.RestoreSession()) { await RefreshProfile(); ShowMenu(); } else ShowAuth();
        }

        void ApplySafeArea()
        {   // keep key controls away from notches/rounded corners
            var sa = Screen.safeArea; var r = (RectTransform)screenLayer;
            Vector2 min = sa.position, max = sa.position + sa.size; min.x /= Screen.width; min.y /= Screen.height; max.x /= Screen.width; max.y /= Screen.height;
            foreach (var l in new[] { screenLayer, modalLayer, toastLayer }) { l.anchorMin = min; l.anchorMax = max; l.offsetMin = l.offsetMax = Vector2.zero; }
        }

        // ------------------------------------------------------------------ helpers
        public void Toast(string msg)
        {
            var p = UIKit.Panel(toastLayer, new Color(0, 0, 0, .8f), "Toast"); UIKit.Anchor(p.rectTransform, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 80), new Vector2(1100, 90));
            var t = UIKit.Label(p.transform, msg, 32); UIKit.Stretch(t.rectTransform, 20, 0, 20, 0); Destroy(p.gameObject, 3f);
        }
        GameObject NewScreen(string name, bool backdrop = true)
        {
            if (currentScreen != null) Destroy(currentScreen);
            var r = UIKit.Rect(name, screenLayer); UIKit.Stretch(r); currentScreen = r.gameObject;
            if (backdrop) { var bg = r.gameObject.AddComponent<Image>(); bg.color = new Color(.09f, .10f, .27f); AddBlobs(r); }
            var cg = r.gameObject.AddComponent<CanvasGroup>(); StartCoroutine(FadeIn(cg, r)); return currentScreen;
        }
        IEnumerator FadeIn(CanvasGroup cg, RectTransform rt)
        { float t = 0; while (t < 1 && cg != null) { t += Time.unscaledDeltaTime * 5f; cg.alpha = t; rt.localScale = Vector3.one * (0.97f + 0.03f * Mathf.Clamp01(t)); yield return null; } if (cg != null) { cg.alpha = 1; rt.localScale = Vector3.one; } }
        void AddBlobs(RectTransform parent)
        {
            for (int i = 0; i < 8; i++)
            {
                var b = UIKit.Rect("blob", parent).gameObject.AddComponent<Image>(); b.sprite = ProceduralArt.SoftCircle; b.raycastTarget = false; b.color = Color.HSVToRGB(.55f + i * .06f, .6f, 1f) * new Color(1, 1, 1, .12f);
                var rt = b.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2((i * .137f) % 1f, (i * .31f) % 1f); rt.sizeDelta = Vector2.one * (300 + i * 50); b.gameObject.AddComponent<Bob>().phase = i;
            }
        }
        class Bob : MonoBehaviour { public float phase; Vector2 b; void Start() { b = ((RectTransform)transform).anchoredPosition; } void Update() { ((RectTransform)transform).anchoredPosition = b + new Vector2(Mathf.Sin(Time.time * .3f + phase) * 40, Mathf.Cos(Time.time * .25f + phase) * 30); } }

        RectTransform Modal(string title, float w = 1500, float h = 880, Action onClose = null)
        {
            var dim = UIKit.Panel(modalLayer, new Color(0, 0, 0, .65f), "Modal"); UIKit.Stretch(dim.rectTransform); dim.sprite = null;
            var card = UIKit.Panel(dim.transform, UIKit.Ink, "Card"); UIKit.Anchor(card.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(w, h));
            var t = UIKit.Label(card.transform, title, 54); UIKit.Anchor(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -20), new Vector2(-200, 90));
            var close = UIKit.Btn(card.transform, "X", UIKit.Pink, () => { Destroy(dim.gameObject); onClose?.Invoke(); }, 90, 90, 40); UIKit.Corner((RectTransform)close.transform, new Vector2(1, 1), new Vector2(-25, -25), new Vector2(90, 90)); ((RectTransform)close.transform).pivot = new Vector2(1, 1);
            var content = UIKit.Rect("Content", card.transform); UIKit.Stretch(content, 40, 130, 40, 40); dim.gameObject.name = "Modal_" + title; return content;
        }
        void CloseModal(Transform inner) { var m = inner; while (m != null && m.parent != modalLayer) m = m.parent; if (m != null) Destroy(m.gameObject); }

        void ShowSplash(string msg)
        { var s = NewScreen("Splash"); var l = UIKit.Label(s.transform, "WORM ARENA\n<size=40>" + msg + "</size>", 90); l.supportRichText = true; UIKit.Stretch(l.rectTransform); }

        public void ShowStatus(string msg, Action cancel)
        {
            HideStatus(); var dim = UIKit.Panel(modalLayer, new Color(0, 0, 0, .8f), "Status"); dim.sprite = null; UIKit.Stretch(dim.rectTransform); statusOverlay = dim.gameObject;
            var v = UIKit.VBox(dim.transform, 40, 0, TextAnchor.MiddleCenter); UIKit.Stretch((RectTransform)v.transform);
            var spin = UIKit.Rect("spin", v.transform).gameObject.AddComponent<Image>(); spin.sprite = ProceduralArt.Circle; spin.color = UIKit.Green; UIKit.Size(spin.gameObject, 90, 90); spin.gameObject.AddComponent<Spinner>();
            var t = UIKit.Label(v.transform, msg, 50); t.name = "StatusText"; UIKit.Size(t.gameObject, 1200, 80);
            if (cancel != null) UIKit.Btn(v.transform, "Cancel", UIKit.Pink, () => { HideStatus(); cancel(); }, 380, 100, 40);
        }
        void SetStatus(string msg) { if (statusOverlay != null) statusOverlay.transform.Find("VBox/StatusText")?.GetComponent<Text>()?.SetText(msg); }
        public void HideStatus() { if (statusOverlay != null) Destroy(statusOverlay); statusOverlay = null; }
        class Spinner : MonoBehaviour { RectTransform r; void Awake() { r = (RectTransform)transform; } void Update() { r.localScale = Vector3.one * (1f + .3f * Mathf.Sin(Time.unscaledTime * 6f)); } }

        public async Task RefreshProfile()
        {
            var r = await SupabaseClient.CallFunction("profile", null, "GET");
            if (r.ok) Profile = JsonUtility.FromJson<ProfileResp>(r.raw);
        }
        public SkinDef MySkin => SkinCatalog.Get(Profile?.profile?.selected_skin);

        // ------------------------------------------------------------------ auth
        public void ShowAuth()
        {
            var s = NewScreen("Auth"); var card = UIKit.Panel(s.transform, new Color(.07f, .08f, .22f, .92f), "Card");
            UIKit.Anchor(card.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(900, 1040));
            var v = UIKit.VBox(card.transform, 18, 40, TextAnchor.UpperCenter); UIKit.Stretch((RectTransform)v.transform);
            var logo = UIKit.Label(v.transform, "WORM ARENA", 100); UIKit.Size(logo.gameObject, 0, 120); logo.color = UIKit.Green;
            var sub = UIKit.Label(v.transform, "ONLINE", 44, TextAnchor.MiddleCenter, UIKit.Gold); UIKit.Size(sub.gameObject, 0, 50);
            var email = UIKit.Input(v.transform, "Email", false, 0, 100); var pass = UIKit.Input(v.transform, "Password (6+ chars)", true, 0, 100);
            var msg = UIKit.Label(v.transform, "", 28, TextAnchor.MiddleCenter, UIKit.Gold); UIKit.Size(msg.gameObject, 0, 50);
            async void Do(Func<Task<ApiResult>> f)
            {
                if (!SupabaseClient.Configured) { msg.text = "Backend not configured"; return; }
                msg.text = "Please wait..."; var r = await f(); if (!r.ok) { msg.text = r.error; return; }
                await RefreshProfile(); ShowMenu();
            }
            var row = UIKit.HBox(v.transform, 16); UIKit.Size(row.gameObject, 0, 100);
            UIKit.Btn(row.transform, "Login", UIKit.Green, () => Do(() => SupabaseClient.SignIn(email.text.Trim(), pass.text)), 380, 100, 40);
            UIKit.Btn(row.transform, "Register", UIKit.Blue, () => Do(() => SupabaseClient.SignUp(email.text.Trim(), pass.text)), 380, 100, 40);
            var b1 = UIKit.Btn(v.transform, "Play as Guest", UIKit.Orange, () => Do(SupabaseClient.Guest), 0, 100, 40); UIKit.Size(b1.gameObject, 0, 100);
            var bo = UIKit.Btn(v.transform, "Play Offline (no account)", UIKit.Green, () => ShowOffline(), 0, 100, 38); UIKit.Size(bo.gameObject, 0, 100);
            var b2 = UIKit.Btn(v.transform, "Forgot password?", UIKit.Grey, async () =>
            { if (string.IsNullOrWhiteSpace(email.text)) { msg.text = "Enter your email first"; return; } var r = await SupabaseClient.Recover(email.text.Trim()); msg.text = r.ok ? "Recovery email sent" : r.error; }, 0, 80, 32); UIKit.Size(b2.gameObject, 0, 80);
        }

        // ------------------------------------------------------------------ menu
        public void ShowMenu()
        {
            ResetMatchObjects(); var s = NewScreen("Menu");
            // left: logo + animated worm
            var left = UIKit.VBox(s.transform, 20, 0, TextAnchor.MiddleCenter); var lr = (RectTransform)left.transform; lr.anchorMin = new Vector2(0, 0); lr.anchorMax = new Vector2(.46f, 1); lr.offsetMin = new Vector2(60, 80); lr.offsetMax = new Vector2(0, -140);
            var logo = UIKit.Label(left.transform, "WORM\nARENA", 170); logo.color = UIKit.Green; logo.lineSpacing = .8f; UIKit.Size(logo.gameObject, 0, 360);
            var on = UIKit.Label(left.transform, "O N L I N E", 56, TextAnchor.MiddleCenter, UIKit.Gold); UIKit.Size(on.gameObject, 0, 70);
            var prev = UIKit.SkinPreview(left.transform, MySkin, 100, 10); prev.gameObject.AddComponent<Wave>(); UIKit.Size(prev.gameObject, 0, 140);
            // top bar
            var bar = UIKit.HBox(s.transform, 20, 0, TextAnchor.MiddleLeft); var br = (RectTransform)bar.transform; br.anchorMin = new Vector2(0, 1); br.anchorMax = new Vector2(1, 1); br.pivot = new Vector2(.5f, 1); br.anchoredPosition = new Vector2(0, -30); br.sizeDelta = new Vector2(-120, 100);
            string uname = Profile?.profile?.username ?? "Player"; UIKit.Avatar(bar.transform, uname, 90);
            var nm = UIKit.Label(bar.transform, uname + (Profile != null && Profile.isGuest ? "  (guest)" : ""), 40, TextAnchor.MiddleLeft); UIKit.Size(nm.gameObject, 700, 90);
            var flex = UIKit.Rect("flex", bar.transform); UIKit.Size(flex.gameObject, 10, 10).flexibleWidth = 1;
            var coins = UIKit.Panel(bar.transform, new Color(0, 0, 0, .4f)); UIKit.Size(coins.gameObject, 360, 84); var ct = UIKit.Label(coins.transform, "Coins  " + (Profile?.coins ?? 0), 40, TextAnchor.MiddleCenter, UIKit.Gold); UIKit.Stretch(ct.rectTransform);
            // right: button grid
            var grid = UIKit.Rect("Grid", s.transform); var g = grid.gameObject.AddComponent<GridLayoutGroup>(); g.cellSize = new Vector2(440, 112); g.spacing = new Vector2(24, 18); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2; g.childAlignment = TextAnchor.MiddleCenter;
            grid.anchorMin = new Vector2(.46f, 0); grid.anchorMax = new Vector2(1, 1); grid.offsetMin = new Vector2(0, 40); grid.offsetMax = new Vector2(-40, -150);
            void B(int i, Color c, Action a) => UIKit.Btn(grid, Settings.T(i), c, () => a(), 0, 0, 38);
            B(1, UIKit.Green, StartQuickMatch); B(0, UIKit.Blue, ShowRoomList); B(2, UIKit.Orange, ShowCreateRoom); B(3, UIKit.Purple, ShowJoinRoom);
            B(4, UIKit.Pink, ShowCustomize); B(5, UIKit.Gold, ShowShop); B(6, UIKit.Blue, ShowLeaderboard); B(7, UIKit.Purple, ShowProfile);
            B(8, UIKit.Orange, ShowDaily); B(11, UIKit.Green, ShowOffline); B(9, UIKit.Grey, ShowSettings); B(10, UIKit.Pink, () => { SupabaseClient.SignOut(); Profile = null; ShowAuth(); });
        }
        class Wave : MonoBehaviour { void Update() { for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).localScale = Vector3.one * (1f + .12f * Mathf.Sin(Time.time * 4f - i * .6f)); } }

        void ResetMatchObjects()
        {
            if (hud != null) Destroy(hud.gameObject); if (world != null) Destroy(world.gameObject); hud = null; world = null; ready = false;
            if (resultsModal != null) Destroy(resultsModal); var cam = Camera.main; if (cam != null) cam.backgroundColor = new Color(.05f, .06f, .13f);
        }

        // ------------------------------------------------------------------ matchmaking flows
        async void StartQuickMatch() => await Join(() => MatchmakingService.Quick(), "Searching for a match...");
        async Task Join(Func<Task<(ConnectResp, string)>> f, string msg)
        {
            bool cancelled = false; ShowStatus(msg, () => { cancelled = true; });
            var (c, err) = await f(); if (cancelled) return;
            if (c == null) { HideStatus(); Toast(err); return; }
            SetStatus("Connecting to server..."); net.Connect(c.host, c.port, c.roomCode, c.ticket);
        }
        void ShowCreateRoom()
        {
            var c = Modal("Create Room", 1100, 760); bool priv = true; int max = 10;
            var v = UIKit.VBox(c, 24, 0, TextAnchor.UpperCenter); UIKit.Stretch((RectTransform)v.transform);
            UIKit.Toggle(v.transform, "Private room", priv, x => priv = x, 700, 100);
            var row = UIKit.HBox(v.transform, 20); UIKit.Size(row.gameObject, 0, 100); var lbl = UIKit.Label(row.transform, "Max players: " + max, 42); UIKit.Size(lbl.gameObject, 520, 100);
            UIKit.Btn(row.transform, "-", UIKit.Grey, () => { max = Mathf.Max(2, max - 1); lbl.text = "Max players: " + max; }, 100, 100, 50);
            UIKit.Btn(row.transform, "+", UIKit.Grey, () => { max = Mathf.Min(30, max + 1); lbl.text = "Max players: " + max; }, 100, 100, 50);
            var go = UIKit.Btn(v.transform, "Create & Join", UIKit.Green, async () => { CloseModal(c); await Join(() => MatchmakingService.Create(priv, max), "Creating room..."); }, 700, 120, 46); UIKit.Size(go.gameObject, 700, 120);
        }
        void ShowJoinRoom()
        {
            var c = Modal("Join Room", 1000, 600); var v = UIKit.VBox(c, 30, 0, TextAnchor.UpperCenter); UIKit.Stretch((RectTransform)v.transform);
            var code = UIKit.Input(v.transform, "ROOM CODE", false, 600, 120, 54); code.characterLimit = 5; code.onValueChanged.AddListener(s => { var u = s.ToUpperInvariant(); if (u != s) code.text = u; });
            UIKit.Btn(v.transform, "Join", UIKit.Purple, async () => { if (code.text.Length != 5) { Toast("Enter the 5-character code"); return; } var t = code.text; CloseModal(c); await Join(() => MatchmakingService.Join(t), "Joining room..."); }, 600, 120, 46);
        }
        async void ShowRoomList()
        {
            var c = Modal("Public Rooms", 1200, 840); var scroll = UIKit.Scroll(c.transform); UIKit.Stretch((RectTransform)scroll.parent);
            var r = await SupabaseClient.CallFunction("matchmaking", "{\"action\":\"list\"}"); if (c == null) return;
            var data = r.ok ? JsonUtility.FromJson<RoomListResp>(r.raw) : null;
            if (data?.rooms == null || data.rooms.Length == 0) { var l = UIKit.Label(scroll, "No public rooms right now.\nTry Quick Match to start one!", 40); UIKit.Size(l.gameObject, 0, 200); return; }
            foreach (var room in data.rooms)
            {
                var row = UIKit.Panel(scroll, UIKit.Card, "Row"); UIKit.Size(row.gameObject, 0, 110); var h = UIKit.HBox(row.transform, 20, 20); UIKit.Stretch((RectTransform)h.transform);
                var t = UIKit.Label(h.transform, $"{room.room_code}    {room.current_players}/{room.max_players}   {room.status}", 38, TextAnchor.MiddleLeft); UIKit.Size(t.gameObject, 800, 90);
                string code = room.room_code; UIKit.Btn(h.transform, "Join", UIKit.Green, async () => { CloseModal(c); await Join(() => MatchmakingService.Join(code), "Joining..."); }, 220, 90, 36);
            }
        }
        [Serializable] class RoomRow { public string room_code, status; public int current_players, max_players; }
        [Serializable] class RoomListResp { public RoomRow[] rooms; }

        // ------------------------------------------------------------------ connection events
        void OnConnected() { HideStatus(); AudioManager.I?.Play("start"); ShowLobby(); }
        void OnDisconnected(string reason)
        {
            if (reason.Contains("reconnecting")) { Toast(reason); return; }
            HideStatus(); ShowMenu(); Toast(reason);
        }
        public void LeaveMatch() { Time.timeScale = 1f; net.Leave(); if (SupabaseClient.Session == null && !SupabaseClient.Configured) ShowAuth(); else if (SupabaseClient.Session == null) ShowAuth(); else ShowMenu(); }

        void OnState()
        {
            var S = net.S; RefreshLobby();
            if (S.phase == RoomPhase.Running && world == null && net.InRoom) StartWorld();
            else if (S.phase != RoomPhase.Running && S.phase != RoomPhase.Ended && world != null) { StopWorld(); ShowLobby(); }
            if (S.phase == RoomPhase.Countdown && lobbyStatus != null) AudioManager.I?.Play("click");
        }
        void StartWorld()
        {
            if (currentScreen != null) { Destroy(currentScreen); currentScreen = null; }
            world = WorldView.Create(net); var hudParent = UIKit.Rect("HudRoot", screenLayer); UIKit.Stretch(hudParent);
            hud = HudView.Create(hudParent, this, net, world); currentScreen = hudParent.gameObject; AudioManager.I?.Play("start");
        }
        void StopWorld() { if (world != null) Destroy(world.gameObject); world = null; if (hud != null && hud.transform.parent != null) Destroy(hud.transform.parent.gameObject); hud = null; currentScreen = null; }

        void OnResult()
        {
            AudioManager.I?.Play("end"); var m = net.S.lastResult; if (m == null) return;
            var c = Modal("Match Results", 1300, 880, null); resultsModal = c.parent.parent.gameObject;
            var v = UIKit.VBox(c, 10, 0, TextAnchor.UpperCenter); UIKit.Stretch((RectTransform)v.transform);
            var info = UIKit.Label(v.transform, m.rewarded ? "Rewards verified by the server and sent to your wallet" : net.Offline ? "Offline practice: no rewards. New round starts in 10s." : "No rewards for this match (needs 2+ players, 30s+)", 30, TextAnchor.MiddleCenter, UIKit.Gold); UIKit.Size(info.gameObject, 0, 50);
            foreach (var r in m.rows)
            {
                var row = UIKit.Panel(v.transform, r.wormId == net.S.myId ? UIKit.Card2 : UIKit.Card, "Row"); UIKit.Size(row.gameObject, 0, 76); var h = UIKit.HBox(row.transform, 10, 16); UIKit.Stretch((RectTransform)h.transform);
                UIKit.Size(UIKit.Label(h.transform, "#" + r.rank, 36).gameObject, 90, 60); UIKit.Size(UIKit.Label(h.transform, r.name, 36, TextAnchor.MiddleLeft).gameObject, 480, 60);
                UIKit.Size(UIKit.Label(h.transform, r.score + " pts", 34).gameObject, 220, 60); UIKit.Size(UIKit.Label(h.transform, r.kills + " kills", 34).gameObject, 200, 60); UIKit.Size(UIKit.Label(h.transform, "len " + r.length, 34).gameObject, 200, 60);
                if (v.transform.childCount > 9) break;
            }
            _ = RefreshProfile();
        }

        // ------------------------------------------------------------------ lobby
        void ShowLobby()
        {
            StopWorld(); var s = NewScreen("Lobby"); var S = net.S;
            lobbyCode = UIKit.Label(s.transform, "", 70); UIKit.Anchor(lobbyCode.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -30), new Vector2(1200, 100));
            var copy = UIKit.Btn(s.transform, "Copy code", UIKit.Blue, () => { GUIUtility.systemCopyBuffer = S.welcome?.roomCode ?? ""; Toast("Room code copied"); }, 260, 80, 30); UIKit.Corner((RectTransform)copy.transform, new Vector2(1, 1), new Vector2(-40, -40), new Vector2(260, 80)); ((RectTransform)copy.transform).pivot = new Vector2(1, 1);
            lobbyStatus = UIKit.Label(s.transform, "", 44, TextAnchor.MiddleCenter, UIKit.Gold); UIKit.Anchor(lobbyStatus.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -140), new Vector2(1400, 70));
            var panel = UIKit.Panel(s.transform, new Color(0, 0, 0, .35f), "List"); UIKit.Anchor(panel.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -10), new Vector2(1300, 660));
            lobbyList = UIKit.Scroll(panel.transform); UIKit.Stretch((RectTransform)lobbyList.parent, 10, 10, 10, 10);
            var row = UIKit.HBox(s.transform, 30, 0); var rr = (RectTransform)row.transform; rr.anchorMin = new Vector2(.5f, 0); rr.anchorMax = new Vector2(.5f, 0); rr.pivot = new Vector2(.5f, 0); rr.anchoredPosition = new Vector2(0, 30); rr.sizeDelta = new Vector2(1300, 120);
            readyBtn = UIKit.Btn(row.transform, "Ready", UIKit.Green, () => { ready = !ready; net.SendReady(ready); }, 400, 110, 44);
            startBtn = UIKit.Btn(row.transform, "Start", UIKit.Orange, () => net.SendStart(), 400, 110, 44);
            UIKit.Btn(row.transform, "Leave", UIKit.Pink, () => LeaveMatch(), 400, 110, 44);
            RefreshLobby();
        }
        void RefreshLobby()
        {
            if (lobbyList == null || currentScreen == null || currentScreen.name != "Lobby") return; var S = net.S;
            lobbyCode.text = (S.welcome != null && S.welcome.isPrivate ? "PRIVATE ROOM  " : "ROOM  ") + (S.welcome?.roomCode ?? "");
            string st = S.phase switch
            {
                RoomPhase.Countdown => "Starting in " + Mathf.CeilToInt(S.phaseTimeLeft) + "...",
                RoomPhase.Ended => "Next round soon...",
                _ => S.playerCount < 2 ? "Waiting for players (" + S.playerCount + "/" + (S.welcome?.maxPlayers ?? 30) + ")" : (S.phaseTimeLeft >= 0 ? "Auto-start in " + Mathf.CeilToInt(S.phaseTimeLeft) + "s - or everyone ready" : "Waiting for the host or everyone ready")
            };
            lobbyStatus.text = st; startBtn.gameObject.SetActive(S.AmOwner); UIKit.SetText(readyBtn, ready ? "Not ready" : "Ready");
            UIKit.Clear(lobbyList);
            foreach (var p in S.roster.Values)
            {
                var row = UIKit.Panel(lobbyList, p.wormId == S.myId ? UIKit.Card2 : UIKit.Card, "Player"); UIKit.Size(row.gameObject, 0, 96); var h = UIKit.HBox(row.transform, 16, 12); UIKit.Stretch((RectTransform)h.transform);
                UIKit.Avatar(h.transform, p.name, 70);
                UIKit.Size(UIKit.Label(h.transform, p.name + (p.owner ? "   (host)" : ""), 38, TextAnchor.MiddleLeft).gameObject, 560, 70);
                UIKit.Size(UIKit.SkinPreview(h.transform, SkinCatalog.Get(p.skin), 40, 6).gameObject, 330, 70);
                UIKit.Size(UIKit.Label(h.transform, p.ready ? "READY" : "", 34, TextAnchor.MiddleCenter, UIKit.Green).gameObject, 200, 70);
            }
        }

        // ------------------------------------------------------------------ offline practice
        void ShowOffline()
        {
            var c = Modal("Play Offline", 1100, 900); var v = UIKit.VBox(c, 22, 0, TextAnchor.UpperCenter); UIKit.Stretch((RectTransform)v.transform);
            var note = UIKit.Label(v.transform, "Practice against computer worms.\nNo internet needed. No coins or leaderboard.", 34, TextAnchor.MiddleCenter, UIKit.Gold, FontStyle.Normal); UIKit.Size(note.gameObject, 0, 110);
            var nameIn = UIKit.Input(v.transform, "Your name", false, 640, 90); nameIn.characterLimit = 16; nameIn.text = PlayerPrefs.GetString("off_name", Profile?.profile?.username ?? "Player");
            int skin = PlayerPrefs.GetInt("off_skin", Profile?.profile != null ? SkinCatalog.IndexOf(Profile.profile.selected_skin) : 0);
            var row = UIKit.HBox(v.transform, 20); UIKit.Size(row.gameObject, 0, 120); var holder = UIKit.Rect("prev", row.transform); UIKit.Size(holder.gameObject, 420, 110); var hv = UIKit.VBox(holder, 0, 0, TextAnchor.MiddleCenter); UIKit.Stretch((RectTransform)hv.transform);
            void Redraw() { UIKit.Clear(hv.transform); UIKit.Size(UIKit.Label(hv.transform, SkinCatalog.Get(skin).name, 34).gameObject, 0, 44); UIKit.Size(UIKit.SkinPreview(hv.transform, SkinCatalog.Get(skin), 40, 7).gameObject, 0, 60); }
            var prev = UIKit.Btn(row.transform, "<", UIKit.Grey, () => { skin = (skin + SkinCatalog.All.Length - 1) % SkinCatalog.All.Length; Redraw(); }, 100, 100, 44); prev.transform.SetSiblingIndex(0);
            UIKit.Btn(row.transform, ">", UIKit.Grey, () => { skin = (skin + 1) % SkinCatalog.All.Length; Redraw(); }, 100, 100, 44); Redraw();
            string[] names = { "Easy (8 worms)", "Normal (12 worms)", "Hard (18 worms)" }; Color[] cols = { UIKit.Green, UIKit.Orange, UIKit.Pink };
            for (int i = 0; i < 3; i++)
            {
                int d = i; UIKit.Btn(v.transform, names[i], cols[i], () =>
                {
                    PlayerPrefs.SetString("off_name", nameIn.text.Trim()); PlayerPrefs.SetInt("off_skin", skin); CloseModal(c);
                    net.StartOffline(nameIn.text.Trim(), skin, d);
                }, 640, 100, 40);
            }
        }

        // ------------------------------------------------------------------ pause
        public void ShowPause()
        {
            var c = Modal("Paused", 900, 700, () => Time.timeScale = 1f); if (net.Offline) Time.timeScale = 0f; var v = UIKit.VBox(c, 24, 0, TextAnchor.UpperCenter); UIKit.Stretch((RectTransform)v.transform);
            var n = UIKit.Label(v.transform, net.Offline ? "Game paused." : "The match keeps running online.", 34, TextAnchor.MiddleCenter, UIKit.Gold, FontStyle.Normal); UIKit.Size(n.gameObject, 0, 60);
            UIKit.Btn(v.transform, "Resume", UIKit.Green, () => { Time.timeScale = 1f; CloseModal(c); }, 600, 110, 44);
            UIKit.Btn(v.transform, "Settings", UIKit.Grey, () => ShowSettings(), 600, 110, 44);
            UIKit.Btn(v.transform, "Leave Match", UIKit.Pink, () => { Time.timeScale = 1f; CloseModal(c); LeaveMatch(); }, 600, 110, 44);
        }
    }

    static class TextExt { public static void SetText(this Text t, string s) { t.text = s; } }
}
