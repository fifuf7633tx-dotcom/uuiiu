using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WormArena.Core;
using WormArena.Shop;
using WormArena.Supa;
using WormArena.Utilities;

namespace WormArena.UI
{
    public partial class GameApp
    {
        // ------------------------------------------------------------------ customize (owned skins)
        async void ShowCustomize()
        {
            var c = Modal("Customize", 1500, 880, () => { if (currentScreen != null && currentScreen.name == "Menu") ShowMenu(); });
            await RefreshProfile(); if (c == null || Profile == null) return;
            var left = UIKit.VBox(c, 16, 0, TextAnchor.UpperCenter); var lr = (RectTransform)left.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = new Vector2(.36f, 1); lr.offsetMin = lr.offsetMax = Vector2.zero;
            var name = UIKit.Label(left.transform, MySkin.name, 52, TextAnchor.MiddleCenter, UIKit.Gold); UIKit.Size(name.gameObject, 0, 70);
            var prev = UIKit.SkinPreview(left.transform, MySkin, 62, 7); UIKit.Size(prev.gameObject, 0, 100);
            var fx = UIKit.Label(left.transform, $"Pattern: {MySkin.pattern}\nEyes: {MySkin.eyes}\nEffect: {MySkin.effect}", 32, TextAnchor.MiddleCenter, Color.white, FontStyle.Normal); UIKit.Size(fx.gameObject, 0, 150);
            var gridHost = UIKit.Panel(c, new Color(0, 0, 0, .3f), "GridHost"); var gr = gridHost.rectTransform; gr.anchorMin = new Vector2(.38f, 0); gr.anchorMax = Vector2.one; gr.offsetMin = gr.offsetMax = Vector2.zero;
            var scroll = UIKit.Scroll(gridHost.transform); UIKit.Stretch((RectTransform)scroll.parent, 8, 8, 8, 8);
            foreach (var id in Profile.inventory)
            {
                var skin = SkinCatalog.Get(id); bool sel = id == Profile.profile.selected_skin;
                var row = UIKit.Panel(scroll, sel ? UIKit.Green : UIKit.Card, "Skin"); UIKit.Size(row.gameObject, 0, 100); var h = UIKit.HBox(row.transform, 16, 14); UIKit.Stretch((RectTransform)h.transform);
                UIKit.Size(UIKit.SkinPreview(h.transform, skin, 44, 6).gameObject, 280, 70); UIKit.Size(UIKit.Label(h.transform, skin.name, 36, TextAnchor.MiddleLeft).gameObject, 360, 70);
                string sid = id; UIKit.Btn(h.transform, sel ? "Selected" : "Select", sel ? UIKit.Grey : UIKit.Blue, async () =>
                {
                    var r = await SupabaseClient.CallFunction("profile", "{\"action\":\"update\",\"selected_skin\":\"" + sid + "\"}");
                    if (!r.ok) { Toast(r.error); return; }
                    AudioManager.I?.Play("reward"); Profile = JsonUtility.FromJson<ProfileResp>(r.raw); CloseModal(c); ShowCustomize();
                }, 200, 70, 30);
            }
        }

        // ------------------------------------------------------------------ shop
        async void ShowShop()
        {
            var c = Modal("Worm Shop", 1500, 880, () => { if (currentScreen != null && currentScreen.name == "Menu") ShowMenu(); });
            var r = await ShopService.Load(); if (c == null) return; if (r == null) { Toast("Shop unavailable"); return; }
            var top = UIKit.HBox(c, 20, 0, TextAnchor.MiddleLeft); var tr = (RectTransform)top.transform; tr.anchorMin = new Vector2(0, 1); tr.anchorMax = Vector2.one; tr.pivot = new Vector2(.5f, 1); tr.sizeDelta = new Vector2(0, 80); tr.anchoredPosition = Vector2.zero;
            var bal = UIKit.Label(top.transform, "Coins  " + r.coins, 44, TextAnchor.MiddleLeft, UIKit.Gold); UIKit.Size(bal.gameObject, 520, 80);
            bool history = false; var host = UIKit.Panel(c, new Color(0, 0, 0, .3f), "Host"); var hr = host.rectTransform; hr.anchorMin = Vector2.zero; hr.anchorMax = Vector2.one; hr.offsetMin = Vector2.zero; hr.offsetMax = new Vector2(0, -95);
            var scroll = UIKit.Scroll(host.transform); UIKit.Stretch((RectTransform)scroll.parent, 8, 8, 8, 8);
            void Fill()
            {
                UIKit.Clear(scroll); bal.text = "Coins  " + r.coins;
                if (history)
                {
                    foreach (var t in r.transactions) { var l = UIKit.Label(scroll, $"{(t.amount > 0 ? "+" : "")}{t.amount}   {t.reason}   {t.created_at?.Substring(0, Math.Min(10, t.created_at.Length))}", 34, TextAnchor.MiddleLeft, t.amount > 0 ? UIKit.Green : UIKit.Pink); UIKit.Size(l.gameObject, 0, 60); }
                    return;
                }
                var owned = new HashSet<string>(r.owned);
                foreach (var s in r.skins)
                {
                    bool has = owned.Contains(s.id); var skin = SkinCatalog.Get(s.id);
                    var row = UIKit.Panel(scroll, UIKit.Card, "Skin"); UIKit.Size(row.gameObject, 0, 104); var h = UIKit.HBox(row.transform, 16, 14); UIKit.Stretch((RectTransform)h.transform);
                    UIKit.Size(UIKit.SkinPreview(h.transform, skin, 44, 6).gameObject, 280, 70); UIKit.Size(UIKit.Label(h.transform, skin.name, 36, TextAnchor.MiddleLeft).gameObject, 340, 70);
                    UIKit.Size(UIKit.Label(h.transform, s.rarity, 30, TextAnchor.MiddleCenter, s.rarity == "legendary" ? UIKit.Gold : s.rarity == "epic" ? UIKit.Purple : s.rarity == "rare" ? UIKit.Blue : Color.white).gameObject, 200, 70);
                    var sk = s; var b = UIKit.Btn(h.transform, has ? "Owned" : sk.price + " coins", has ? UIKit.Grey : (r.coins >= sk.price ? UIKit.Green : UIKit.Orange), () => { if (!has) Confirm($"Buy {skin.name} for {sk.price} coins?", async () => { var res = await ShopService.Purchase(sk.id); if (res == null) { Toast("Purchase failed"); return; } r = res; AudioManager.I?.Play("reward"); Toast("Unlocked " + skin.name); Fill(); }); }, 260, 70, 30);
                }
            }
            Fill();
            var hb = UIKit.Btn(top.transform, "History", UIKit.Blue, () => { history = !history; Fill(); }, 240, 70, 30);
        }
        void Confirm(string msg, Action yes)
        {
            var c = Modal("Confirm", 900, 520); var v = UIKit.VBox(c, 30, 0, TextAnchor.UpperCenter); UIKit.Stretch((RectTransform)v.transform);
            UIKit.Size(UIKit.Label(v.transform, msg, 40).gameObject, 0, 160); var h = UIKit.HBox(v.transform, 30); UIKit.Size(h.gameObject, 0, 110);
            UIKit.Btn(h.transform, "Confirm", UIKit.Green, () => { CloseModal(c); yes(); }, 330, 100, 40); UIKit.Btn(h.transform, "Cancel", UIKit.Pink, () => CloseModal(c), 330, 100, 40);
        }

        // ------------------------------------------------------------------ leaderboard
        void ShowLeaderboard()
        {
            var c = Modal("Leaderboard", 1500, 900); string[] ps = { "global", "daily", "weekly", "monthly", "friends" }; string[] names = { "Global", "Daily", "Weekly", "Monthly", "Friends" };
            var tabs = UIKit.HBox(c, 10, 0); var tr = (RectTransform)tabs.transform; tr.anchorMin = new Vector2(0, 1); tr.anchorMax = Vector2.one; tr.pivot = new Vector2(.5f, 1); tr.sizeDelta = new Vector2(0, 90); tr.anchoredPosition = Vector2.zero;
            var host = UIKit.Panel(c, new Color(0, 0, 0, .3f), "Host"); var hr = host.rectTransform; hr.anchorMin = Vector2.zero; hr.anchorMax = Vector2.one; hr.offsetMin = Vector2.zero; hr.offsetMax = new Vector2(0, -105);
            var scroll = UIKit.Scroll(host.transform); UIKit.Stretch((RectTransform)scroll.parent, 8, 8, 8, 8);
            async void Load2(string p)
            {
                UIKit.Clear(scroll); var l0 = UIKit.Label(scroll, "Loading...", 36); UIKit.Size(l0.gameObject, 0, 80);
                var r = await SupabaseClient.CallFunction("leaderboard?period=" + p, null, "GET"); if (scroll == null) return; UIKit.Clear(scroll);
                var d = r.ok ? JsonUtility.FromJson<LbResp>(r.raw) : null;
                if (d?.entries == null || d.entries.Length == 0) { var e = UIKit.Label(scroll, p == "friends" ? "No friends on the board yet." : "No verified matches yet.\nPlay a match with 2+ players!", 38); UIKit.Size(e.gameObject, 0, 200); return; }
                foreach (var e in d.entries)
                {
                    bool me = e.user_id == SupabaseClient.Session?.userId; var row = UIKit.Panel(scroll, me ? UIKit.Card2 : UIKit.Card, "Row"); UIKit.Size(row.gameObject, 0, 88); var h = UIKit.HBox(row.transform, 14, 14); UIKit.Stretch((RectTransform)h.transform);
                    UIKit.Size(UIKit.Label(h.transform, "#" + e.rank, 38, TextAnchor.MiddleCenter, e.rank <= 3 ? UIKit.Gold : Color.white).gameObject, 110, 70); UIKit.Avatar(h.transform, e.username, 64);
                    UIKit.Size(UIKit.Label(h.transform, e.username, 36, TextAnchor.MiddleLeft).gameObject, 520, 70); UIKit.Size(UIKit.Label(h.transform, e.score + " pts", 36).gameObject, 260, 70); UIKit.Size(UIKit.Label(h.transform, "len " + e.worm_length, 34).gameObject, 220, 70);
                }
            }
            for (int i = 0; i < ps.Length; i++) { string p = ps[i]; UIKit.Btn(tabs.transform, names[i], UIKit.Blue, () => Load2(p), 270, 80, 32); }
            Load2("global");
        }

        // ------------------------------------------------------------------ daily
        async void ShowDaily()
        {
            var c = Modal("Daily Rewards", 1000, 640); var v = UIKit.VBox(c, 30, 0, TextAnchor.UpperCenter); UIKit.Stretch((RectTransform)v.transform);
            var info = UIKit.Label(v.transform, "Loading...", 44); UIKit.Size(info.gameObject, 0, 160);
            var r = await SupabaseClient.CallFunction("rewards", "{\"action\":\"daily_status\"}"); if (info == null) return; var d = r.ok ? JsonUtility.FromJson<DailyResp>(r.raw) : null;
            if (d == null) { info.text = "Unavailable"; return; }
            if (d.claimedToday) { info.text = "Already claimed today.\nCome back tomorrow - streaks pay more (up to 110)!"; return; }
            info.text = "Today's reward: " + d.nextAmount + " coins";
            var btn = UIKit.Btn(v.transform, "Claim", UIKit.Green, null, 520, 120, 50);
            btn.onClick.AddListener(async () =>
            {
                btn.interactable = false; var cr = await SupabaseClient.CallFunction("rewards", "{\"action\":\"daily_claim\"}");
                if (!cr.ok) { Toast(cr.error); btn.interactable = true; return; }
                var dd = JsonUtility.FromJson<DailyResp>(cr.raw); AudioManager.I?.Play("reward"); info.text = "+" + dd.amount + " coins!  Balance " + dd.balance; Destroy(btn.gameObject); await RefreshProfile();
            });
        }

        // ------------------------------------------------------------------ profile
        async void ShowProfile()
        {
            var c = Modal("Player Profile", 1500, 880); await RefreshProfile(); if (c == null || Profile == null) return; var p = Profile.profile; var st = Profile.stats ?? new StatsDto();
            var left = UIKit.VBox(c, 14, 0, TextAnchor.UpperCenter); var lr = (RectTransform)left.transform; lr.anchorMin = Vector2.zero; lr.anchorMax = new Vector2(.45f, 1); lr.offsetMin = lr.offsetMax = Vector2.zero;
            UIKit.Avatar(left.transform, p.username, 150);
            var nameIn = UIKit.Input(left.transform, "Username", false, 560, 90); nameIn.text = p.username; nameIn.characterLimit = 16;
            UIKit.Btn(left.transform, "Save name", UIKit.Blue, async () =>
            {
                var r = await SupabaseClient.CallFunction("profile", "{\"action\":\"update\",\"username\":\"" + nameIn.text.Trim() + "\"}");
                Toast(r.ok ? "Saved" : (r.error == "username_taken" ? "Name taken" : r.error == "invalid_username" ? "3-16 letters, digits or _" : r.error)); if (r.ok) Profile = JsonUtility.FromJson<ProfileResp>(r.raw);
            }, 560, 80, 34);
            var id = UIKit.Label(left.transform, "Player ID  " + p.id.Substring(0, 8), 30, TextAnchor.MiddleCenter, new Color(1, 1, 1, .7f)); UIKit.Size(id.gameObject, 0, 50);
            UIKit.Size(UIKit.SkinPreview(left.transform, MySkin, 46, 7).gameObject, 0, 80);
            if (Profile.isGuest)
            {
                var em = UIKit.Input(left.transform, "Email to keep progress", false, 560, 80, 28); var pw = UIKit.Input(left.transform, "Password", true, 560, 80, 28);
                UIKit.Btn(left.transform, "Upgrade guest account", UIKit.Orange, async () => { var r = await SupabaseClient.UpgradeGuest(em.text.Trim(), pw.text); Toast(r.ok ? "Account upgraded! Check your email if confirmation is on." : r.error); if (r.ok) await RefreshProfile(); }, 560, 80, 28);
            }
            var right = UIKit.VBox(c, 12, 0, TextAnchor.UpperLeft); var rr = (RectTransform)right.transform; rr.anchorMin = new Vector2(.48f, 0); rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            string[] lines = { "Total matches   " + st.total_matches, "Eliminations   " + st.total_kills, "Highest score   " + st.highest_score, "Longest worm   " + st.longest_worm, "Best rank   " + (st.best_rank > 0 ? "#" + st.best_rank : "-"), "Playtime   " + st.total_playtime / 60 + " min", "Coins   " + Profile.coins };
            foreach (var l in lines) { var t = UIKit.Label(right.transform, l, 44, TextAnchor.MiddleLeft); UIKit.Size(t.gameObject, 0, 80); }
        }

        // ------------------------------------------------------------------ settings
        void ShowSettings()
        {
            var c = Modal("Settings", 1500, 900); var g = UIKit.Rect("Grid", c); UIKit.Stretch(g); var gl = g.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(640, 100); gl.spacing = new Vector2(30, 18); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2; gl.childAlignment = TextAnchor.UpperCenter;
            UIKit.Toggle(g, "Music", Settings.MusicOn, v => Settings.MusicOn = v); UIKit.Toggle(g, "Sound", Settings.SoundOn, v => Settings.SoundOn = v);
            UIKit.Toggle(g, "Vibration", Settings.Vibration, v => Settings.Vibration = v); UIKit.Toggle(g, "Show FPS", Settings.ShowFps, v => Settings.ShowFps = v);
            UIKit.Toggle(g, "Network diagnostics", Settings.NetDiag, v => Settings.NetDiag = v);
            string[] q = { "Low", "Medium", "High" }; Button qb = null; qb = UIKit.Btn(g, "Graphics: " + q[Settings.Quality], UIKit.Blue, () => { Settings.Quality = (Settings.Quality + 1) % 3; UIKit.SetText(qb, "Graphics: " + q[Settings.Quality]); }, 0, 0, 32);
            Button lb = null; lb = UIKit.Btn(g, "Language: " + Settings.Language.ToUpper(), UIKit.Purple, () => { Settings.Language = Settings.Language == "en" ? "es" : "en"; UIKit.SetText(lb, "Language: " + Settings.Language.ToUpper()); if (currentScreen != null && currentScreen.name == "Menu") { CloseModal(c); ShowMenu(); } }, 0, 0, 32);
            Slider(g, "Music volume", Settings.MusicVol, v => Settings.MusicVol = v); Slider(g, "Sound volume", Settings.SoundVol, v => { Settings.SoundVol = v; });
            Slider(g, "Control sensitivity", Mathf.InverseLerp(.5f, 2f, Settings.Sensitivity), v => Settings.Sensitivity = Mathf.Lerp(.5f, 2f, v));
        }
        void Slider(Transform parent, string label, float v, Action<float> on)
        {
            var p = UIKit.Panel(parent, UIKit.Card, "Slider"); var h = UIKit.VBox(p.transform, 0, 10, TextAnchor.MiddleCenter); UIKit.Stretch((RectTransform)h.transform);
            UIKit.Size(UIKit.Label(h.transform, label, 28).gameObject, 0, 36); UIKit.SliderBar(h.transform, v, on, 560, 44);
        }
    }
}
