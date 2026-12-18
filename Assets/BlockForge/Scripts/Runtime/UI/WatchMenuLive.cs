using System;
using System.Collections.Generic;
using BlockForge.Live;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>
    /// Onglet « Live » de la montre : tout le paramétrage du mode TikTok se fait ici, dans le casque
    /// (le pont Termux ne fait que relayer le live). Sous-onglets : Fil, Règles, Affichage, Tests.
    /// </summary>
    public sealed partial class WatchMenu
    {
        static readonly string[] LiveSubs = { "Fil", "Règles", "Affichage", "Tests" };
        int _editRule = -1;
        int _feedSeen = -1;
        float _nextFeedRefresh;
        static readonly Color Row = new Color(0.12f, 0.14f, 0.19f);
        static readonly Color Pink = new Color(1f, 0.3f, 0.5f);

        LiveConfig Cfg => LiveRules.Cfg;

        /// <summary>Pour les captures : ouvre l'éditeur d'une règle.</summary>
        public static void ShowRuleEditor(int i) { ShowTab(5, 1); if (Instance == null) return; Instance._editRule = i; Instance.Rebuild(); }
        void SaveLive() { LiveRules.Save(); Rebuild(); }

        void LiveTick()
        {
            // Le fil se met à jour tout seul quand il est affiché
            if (_tab == 5 && _sub == 0 && _editRule < 0 && LiveFeed.Version != _feedSeen && Time.unscaledTime > _nextFeedRefresh)
            {
                _nextFeedRefresh = Time.unscaledTime + 0.8f;
                Rebuild();
            }
        }

        void BuildLive()
        {
            if (_editRule >= 0 && _editRule < Cfg.rules.Count) { BuildRuleEditor(Cfg.rules[_editRule]); return; }
            _editRule = -1;
            _sub = Mathf.Clamp(_sub, 0, LiveSubs.Length - 1);
            float w = (S - 0.02f - Gap * (LiveSubs.Length - 1)) / LiveSubs.Length;
            for (int i = 0; i < LiveSubs.Length; i++)
            {
                int idx = i;
                VRUI.Button(_root, LiveSubs[i], new Vector2(-S / 2f + 0.01f + w / 2f + i * (w + Gap), S / 2f - 0.082f), new Vector2(w, 0.03f),
                    () => { _sub = idx; _page = 0; Rebuild(); }, i == _sub ? Pink * 0.8f : TabOff, 0.0028f);
            }
            switch (_sub)
            {
                case 0: BuildLiveFeed(); break;
                case 1: BuildLiveRules(); break;
                case 2: BuildLiveDisplay(); break;
                case 3: BuildLiveTests(); break;
            }
        }

        // ───────────── Fil ─────────────
        void BuildLiveFeed()
        {
            _feedSeen = LiveFeed.Version;
            float top = S / 2f - 0.118f;
            string st = (LiveLink.Connected ? "● Connecté" : "○ " + LiveLink.Status);
            VRUI.Label(_root, Short(st, 58), new Vector2(-S / 2f + 0.015f, top), 0.0024f, LiveLink.Connected ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.7f, 0.4f));
            VRUI.Label(_root, "TikTok : " + (string.IsNullOrEmpty(LiveLink.TikTokStatus) ? "—" : Short(LiveLink.TikTokStatus, 30)) + "    ♥ " + LiveFeed.LikeTotal + "   ★ " + LiveFeed.GiftCount + "   com. " + LiveFeed.CommentCount,
                new Vector2(-S / 2f + 0.015f, top - 0.022f), 0.0021f, VRUI.TextDim);
            // Dernières lignes : toucher un commentaire = créer une règle avec son premier mot
            var lines = LiveFeed.Lines;
            int n = Mathf.Min(8, lines.Count);
            float y = top - 0.052f;
            if (n == 0) VRUI.Label(_root, "Aucun message pour l'instant. Lance « bfl » dans Termux (même Wi-Fi que le casque).", new Vector2(-S / 2f + 0.015f, y), 0.0021f, VRUI.TextDim);
            for (int i = 0; i < n; i++)
            {
                var l = lines[lines.Count - n + i];
                string txt = Short(l.Who, 14) + " : " + Short(l.Text, 40);
                var line = l;
                var bt = VRUI.Button(_root, txt, new Vector2(0.012f, y - i * 0.031f), new Vector2(S - 0.054f, 0.028f), () => RuleFromLine(line),
                    l.Gift ? new Color(0.35f, 0.27f, 0.08f) : Row, 0.0021f);
                var ph = VRUI.Quad(_root, "Photo", new Vector2(-S / 2f + 0.027f, y - i * 0.031f), new Vector2(0.027f, 0.027f), Color.white, 1f);
                ph.sharedMaterial = LiveAvatars.Get(l.V, m => { if (ph != null) ph.sharedMaterial = m; });
            }
            float by = -S / 2f + 0.032f;
            float bw = (S - 0.02f - Gap * 2) / 3f;
            VRUI.Button(_root, LiveActions.Paused ? "▶ Reprendre les actions" : "⏸ Pause des actions", new Vector2(-S / 2f + 0.01f + bw / 2f, by), new Vector2(bw, 0.042f),
                () => { Cfg.paused = !Cfg.paused; SaveLive(); }, LiveActions.Paused ? VRUI.On : new Color(0.55f, 0.4f, 0.12f), 0.0024f);
            VRUI.Button(_root, Settings.LiveEnabled ? "Mode Live : activé" : "Mode Live : coupé", new Vector2(0, by), new Vector2(bw, 0.042f),
                () => { Settings.LiveEnabled = !Settings.LiveEnabled; Settings.Save(); Rebuild(); }, Settings.LiveEnabled ? VRUI.On : VRUI.Off, 0.0024f);
            VRUI.Button(_root, "Effacer le fil", new Vector2(S / 2f - 0.01f - bw / 2f, by), new Vector2(bw, 0.042f),
                () => { LiveFeed.Lines.Clear(); LiveFeed.Version++; Rebuild(); }, TabOff, 0.0024f);
        }

        void RuleFromLine(LiveFeed.Line l)
        {
            var r = new LiveRule { act = LiveAct.Zombie, userCooldown = 20f, cooldown = 3f, announce = false };
            if (l.Gift)
            {
                r.trig = LiveTrigger.Cadeau;
                var g = l.Text.TrimStart('★', ' ');
                int x = g.LastIndexOf(" x", StringComparison.Ordinal);
                r.gift = x > 0 ? g.Substring(0, x) : g;
                r.announce = true; r.cooldown = 0f; r.userCooldown = 0f;
            }
            else
            {
                r.trig = LiveTrigger.Commentaire;
                var parts = LiveRules.Norm(l.Text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                r.word = parts.Length > 0 ? parts[0] : "";
            }
            Cfg.rules.Insert(0, r);
            LiveRules.Save();
            _editRule = 0;
            Rebuild();
        }

        // ───────────── Règles ─────────────
        void BuildLiveRules()
        {
            const int per = 7;
            int pages = Mathf.Max(1, Mathf.CeilToInt(Cfg.rules.Count / (float)per));
            _page = Mathf.Clamp(_page, 0, pages - 1);
            float y = S / 2f - 0.122f;
            for (int k = 0; k < per; k++)
            {
                int i = _page * per + k;
                if (i >= Cfg.rules.Count) break;
                var r = Cfg.rules[i];
                int idx = i;
                VRUI.Button(_root, r.on ? "ON" : "off", new Vector2(-S / 2f + 0.035f, y - k * 0.038f), new Vector2(0.048f, 0.032f),
                    () => { r.on = !r.on; SaveLive(); }, r.on ? VRUI.On : VRUI.Off, 0.0026f);
                var b = VRUI.Button(_root, Short(LiveRules.Describe(r), 52), new Vector2(0.028f, y - k * 0.038f), new Vector2(S - 0.085f, 0.032f),
                    () => { _editRule = idx; Rebuild(); }, r.on ? Row : new Color(0.09f, 0.09f, 0.11f), 0.0022f);
                b.Text.color = r.on ? VRUI.Text : VRUI.TextDim;
            }
            float by = -S / 2f + 0.032f;
            VRUI.Quad(_root, "Bas", new Vector2(0, by), new Vector2(S - 0.02f, 0.05f), Frame, 0.3f);
            if (pages > 1)
            {
                VRUI.Button(_root, "<", new Vector2(-S / 2f + 0.04f, by), new Vector2(0.05f, 0.04f), () => { _page = (_page - 1 + pages) % pages; Rebuild(); }, TabOff, 0.0045f);
                VRUI.Label(_root, (_page + 1) + "/" + pages, new Vector2(-S / 2f + 0.093f, by), 0.003f, VRUI.TextDim, TextAnchor.MiddleCenter);
                VRUI.Button(_root, ">", new Vector2(-S / 2f + 0.146f, by), new Vector2(0.05f, 0.04f), () => { _page = (_page + 1) % pages; Rebuild(); }, TabOff, 0.0045f);
            }
            VRUI.Button(_root, "+ Nouvelle règle", new Vector2(0.05f, by), new Vector2(0.13f, 0.04f), () =>
            {
                Cfg.rules.Insert(0, new LiveRule { trig = LiveTrigger.Cadeau, gift = LiveRules.RecentGifts.Count > 0 ? LiveRules.RecentGifts[0] : "Rose", act = LiveAct.Zombie });
                LiveRules.Save(); _editRule = 0; Rebuild();
            }, VRUI.On, 0.0026f);
            VRUI.Button(_root, _confirmReset ? "Sûr ? Re-toucher" : "Par défaut", new Vector2(S / 2f - 0.055f, by), new Vector2(0.09f, 0.04f), () =>
            {
                if (_confirmReset) { LiveRules.ResetDefaults(); _confirmReset = false; }
                else _confirmReset = true;
                Rebuild();
            }, VRUI.Danger, 0.0022f);
        }
        bool _confirmReset;

        // ───────────── Éditeur de règle ─────────────
        void BuildRuleEditor(LiveRule r)
        {
            float x0 = -S / 2f + 0.015f;
            float y = S / 2f - 0.088f;
            VRUI.Label(_root, "Règle " + (_editRule + 1) + " / " + Cfg.rules.Count, new Vector2(x0, y), 0.0028f, Pink);
            y -= 0.038f;
            // Déclencheur
            Picker("Quand", ref y, LiveRules.TrigNames[(int)r.trig], d => { r.trig = (LiveTrigger)Wrap((int)r.trig + d, LiveRules.TrigNames.Length); });
            switch (r.trig)
            {
                case LiveTrigger.Cadeau:
                {
                    var opts = Merge(new[] { "" }, LiveRules.RecentGifts, LiveRules.CommonGifts);
                    Picker("Cadeau", ref y, string.IsNullOrEmpty(r.gift) ? "N'importe lequel" : r.gift, d => r.gift = Next(opts, r.gift, d));
                    break;
                }
                case LiveTrigger.Commentaire:
                {
                    var opts = Merge(new[] { "" }, LiveRules.RecentWords, LiveRules.PresetWords);
                    Picker("Mot-clé", ref y, string.IsNullOrEmpty(r.word) ? "Tout commentaire" : r.word, d => r.word = Next(opts, r.word, d));
                    break;
                }
                case LiveTrigger.Likes:
                {
                    var steps = new[] { 10, 25, 50, 100, 200, 300, 500, 1000, 2000, 5000, 10000 };
                    Picker("Tous les", ref y, r.likeEvery + " likes", d => r.likeEvery = steps[Wrap(Array.IndexOf(steps, r.likeEvery) + d, steps.Length)]);
                    break;
                }
                default: y -= 0.04f; break;
            }
            // Action
            Picker("Action", ref y, LiveRules.ActNames[(int)r.act], d => { r.act = (LiveAct)Wrap((int)r.act + d, (int)LiveAct.Count); r.what = ""; });
            if (LiveRules.UsesWhat(r.act))
            {
                var opts = Merge(new[] { "" }, WhatOptions(r.act));
                Picker("Précision", ref y, string.IsNullOrEmpty(r.what) ? "Au hasard" : r.what, d => r.what = Next(opts, r.what, d));
            }
            else y -= 0.04f;
            // Réglages numériques (deux colonnes)
            float hw = (S - 0.03f) / 2f;
            float xl = -S / 2f + 0.01f + hw / 2f, xr = S / 2f - 0.01f - hw / 2f;
            Stepper(xl, y, hw, "Nombre", LiveRules.UsesCount(r.act) ? r.count.ToString() : "—", d => r.count = Mathf.Clamp(r.count + d * (r.count >= 10 ? 5 : 1), 1, 60));
            Stepper(xr, y, hw, "Puissance", LiveRules.UsesPower(r.act) ? "x" + r.power.ToString("0.0") : "—", d => r.power = Mathf.Clamp(Mathf.Round((r.power + d * 0.5f) * 2f) / 2f, 0.5f, 5f));
            y -= 0.04f;
            Stepper(xl, y, hw, "Durée", LiveRules.UsesDuration(r.act) ? r.duration.ToString("0") + " s" : "—", d => r.duration = Mathf.Clamp(r.duration + d * 5f, 5f, 180f));
            Stepper(xr, y, hw, "Chance", r.chance + " %", d => r.chance = Mathf.Clamp(r.chance + d * 10, 10, 100));
            y -= 0.04f;
            var cds = new[] { 0f, 2f, 5f, 10f, 20f, 30f, 60f, 120f, 300f, 600f };
            Stepper(xl, y, hw, "Délai", r.cooldown <= 0f ? "aucun" : r.cooldown + " s", d => r.cooldown = cds[Mathf.Clamp(Near(cds, r.cooldown) + d, 0, cds.Length - 1)]);
            Stepper(xr, y, hw, "Par pers.", r.userCooldown <= 0f ? "aucun" : r.userCooldown + " s", d => r.userCooldown = cds[Mathf.Clamp(Near(cds, r.userCooldown) + d, 0, cds.Length - 1)]);
            y -= 0.04f;
            Stepper(xl, y, hw, "Maximum", r.maxCount.ToString(), d => r.maxCount = Mathf.Clamp(r.maxCount + d * 5, 1, 60));
            if (r.trig == LiveTrigger.Cadeau && string.IsNullOrEmpty(r.gift))
                Stepper(xr, y, hw, "Valeur ≥", r.minValue <= 0 ? "toute" : r.minValue.ToString(), d => r.minValue = Mathf.Clamp(r.minValue + d * (r.minValue >= 100 ? 100 : r.minValue >= 10 ? 10 : 1), 0, 30000));
            y -= 0.04f;
            // Interrupteurs
            float tw = (S - 0.02f - Gap * 3) / 4f;
            Toggle(-S / 2f + 0.01f + tw / 2f, y, tw, "Activée", r.on, () => r.on = !r.on);
            Toggle(-S / 2f + 0.01f + tw * 1.5f + Gap, y, tw, "x combo", r.combo, () => r.combo = !r.combo);
            Toggle(-S / 2f + 0.01f + tw * 2.5f + Gap * 2, y, tw, "Annonce", r.announce, () => r.announce = !r.announce);
            Toggle(-S / 2f + 0.01f + tw * 3.5f + Gap * 3, y, tw, "Pseudo", r.tag, () => r.tag = !r.tag);
            // Bas
            float by = -S / 2f + 0.032f;
            float bw = (S - 0.02f - Gap * 3) / 4f;
            VRUI.Button(_root, "Tester", new Vector2(-S / 2f + 0.01f + bw / 2f, by), new Vector2(bw, 0.04f), () => LiveActions.Test(r.act, r.what, r.count, r.power), new Color(0.2f, 0.42f, 0.7f), 0.003f);
            VRUI.Button(_root, "Dupliquer", new Vector2(-S / 2f + 0.01f + bw * 1.5f + Gap, by), new Vector2(bw, 0.04f), () => { Cfg.rules.Insert(_editRule + 1, r.Copy()); _editRule++; SaveLive(); }, TabOff, 0.0028f);
            VRUI.Button(_root, _confirmDelete ? "Sûr ?" : "Supprimer", new Vector2(-S / 2f + 0.01f + bw * 2.5f + Gap * 2, by), new Vector2(bw, 0.04f), () =>
            {
                if (!_confirmDelete) { _confirmDelete = true; Rebuild(); return; }
                _confirmDelete = false; Cfg.rules.RemoveAt(_editRule); _editRule = -1; SaveLive();
            }, VRUI.Danger, 0.0028f);
            VRUI.Button(_root, "OK", new Vector2(S / 2f - 0.01f - bw / 2f, by), new Vector2(bw, 0.04f), () => { _editRule = -1; _confirmDelete = false; SaveLive(); }, VRUI.On, 0.0034f);
        }
        bool _confirmDelete;

        static string[] WhatOptions(LiveAct a)
        {
            switch (a)
            {
                case LiveAct.Pnj: case LiveAct.Allie: return LiveActions.NpcNames();
                case LiveAct.Animal: return LiveActions.AnimalNames();
                case LiveAct.Arme: case LiveAct.PluieArmes: return LiveActions.ItemNames(true);
                case LiveAct.Objet: return LiveActions.ItemNames(false);
                case LiveAct.Meteo: return WeatherSystem.Names;
                default: return LiveActions.BuildBlocks;
            }
        }

        void Picker(string label, ref float y, string value, Action<int> change)
        {
            VRUI.Label(_root, label, new Vector2(-S / 2f + 0.015f, y), 0.0026f, VRUI.TextDim);
            VRUI.Button(_root, "<", new Vector2(-S / 2f + 0.115f, y), new Vector2(0.045f, 0.033f), () => { change(-1); SaveLive(); }, TabOff, 0.0042f);
            VRUI.Label(_root, Short(value, 30), new Vector2(0.04f, y), 0.0028f, VRUI.Text, TextAnchor.MiddleCenter);
            VRUI.Button(_root, ">", new Vector2(S / 2f - 0.035f, y), new Vector2(0.045f, 0.033f), () => { change(1); SaveLive(); }, TabOff, 0.0042f);
            y -= 0.04f;
        }

        void Stepper(float cx, float y, float w, string label, string value, Action<int> change)
        {
            VRUI.Quad(_root, "Case " + label, new Vector2(cx, y), new Vector2(w, 0.034f), Row, 0.2f);
            VRUI.Label(_root, label, new Vector2(cx - w / 2f + 0.006f, y), 0.0022f, VRUI.TextDim);
            bool off = value == "—";
            VRUI.Label(_root, value, new Vector2(cx + w * 0.12f, y), 0.0026f, off ? VRUI.TextDim : VRUI.Text, TextAnchor.MiddleCenter);
            if (off) return;
            VRUI.Button(_root, "-", new Vector2(cx - w * 0.12f, y), new Vector2(0.03f, 0.028f), () => { change(-1); SaveLive(); }, TabOff, 0.0045f);
            VRUI.Button(_root, "+", new Vector2(cx + w / 2f - 0.019f, y), new Vector2(0.03f, 0.028f), () => { change(1); SaveLive(); }, TabOff, 0.0045f);
        }

        void Toggle(float cx, float y, float w, string label, bool on, Action flip)
        {
            VRUI.Button(_root, (on ? "✓ " : "✗ ") + label, new Vector2(cx, y), new Vector2(w, 0.034f), () => { flip(); SaveLive(); }, on ? VRUI.On * 0.85f : new Color(0.2f, 0.2f, 0.24f), 0.0024f);
        }

        static int Wrap(int i, int n) => ((i % n) + n) % n;
        static int Near(float[] arr, float v) { int best = 0; for (int i = 1; i < arr.Length; i++) if (Mathf.Abs(arr[i] - v) < Mathf.Abs(arr[best] - v)) best = i; return best; }

        static string[] Merge(params IEnumerable<string>[] lists)
        {
            var l = new List<string>();
            foreach (var li in lists) foreach (var s in li) if (s != null && !l.Contains(s)) l.Add(s);
            return l.ToArray();
        }

        static string Next(string[] opts, string cur, int d)
        {
            int i = Array.IndexOf(opts, cur ?? "");
            if (i < 0) { i = 0; for (int k = 0; k < opts.Length; k++) if (LiveRules.Norm(opts[k]) == LiveRules.Norm(cur)) { i = k; break; } }
            return opts[Wrap(i + d, opts.Length)];
        }

        // ───────────── Affichage ─────────────
        void BuildLiveDisplay()
        {
            float y = S / 2f - 0.125f;
            float hw = (S - 0.03f) / 2f;
            float xl = -S / 2f + 0.01f + hw / 2f, xr = S / 2f - 0.01f - hw / 2f;
            var modes = new[] { "Sur la montre", "Devant les yeux", "Masqué" };
            Picker("Fil du live", ref y, modes[Mathf.Clamp(Cfg.feedMode, 0, 2)], d => Cfg.feedMode = Wrap(Cfg.feedMode + d, 3));
            Stepper(xl, y, hw, "Lignes", Cfg.feedLines.ToString(), d => Cfg.feedLines = Mathf.Clamp(Cfg.feedLines + d, 3, 16));
            Stepper(xr, y, hw, "Taille", "x" + Cfg.feedSize.ToString("0.0"), d => Cfg.feedSize = Mathf.Clamp(Cfg.feedSize + d * 0.1f, 0.6f, 2f));
            y -= 0.042f;
            float tw = (S - 0.02f - Gap * 2) / 3f;
            float c1 = -S / 2f + 0.01f + tw / 2f, c2 = 0f, c3 = S / 2f - 0.01f - tw / 2f;
            Toggle(c1, y, tw, "Cadeaux", Cfg.showGifts, () => Cfg.showGifts = !Cfg.showGifts);
            Toggle(c2, y, tw, "Likes", Cfg.showLikes, () => Cfg.showLikes = !Cfg.showLikes);
            Toggle(c3, y, tw, "Arrivées", Cfg.showJoins, () => Cfg.showJoins = !Cfg.showJoins);
            y -= 0.04f;
            Toggle(c1, y, tw, "Abonnements", Cfg.showFollows, () => Cfg.showFollows = !Cfg.showFollows);
            Toggle(c2, y, tw, "Merci en grand", Cfg.alerts, () => Cfg.alerts = !Cfg.alerts);
            Toggle(c3, y, tw, "Pseudos PNJ", Cfg.tags, () => Cfg.tags = !Cfg.tags);
            y -= 0.05f;
            VRUI.Label(_root, "Limites et apparition", new Vector2(-S / 2f + 0.015f, y), 0.0026f, Gold);
            y -= 0.036f;
            Stepper(xl, y, hw, "PNJ max", Cfg.maxNpc.ToString(), d => Cfg.maxNpc = Mathf.Clamp(Cfg.maxNpc + d * 5, 5, 80));
            Stepper(xr, y, hw, "Actions/s", Cfg.actionsPerSecond.ToString(), d => Cfg.actionsPerSecond = Mathf.Clamp(Cfg.actionsPerSecond + d, 1, 12));
            y -= 0.04f;
            Stepper(xl, y, hw, "Distance min", Cfg.spawnMin.ToString("0") + " m", d => Cfg.spawnMin = Mathf.Clamp(Cfg.spawnMin + d, 2f, Cfg.spawnMax));
            Stepper(xr, y, hw, "Distance max", Cfg.spawnMax.ToString("0") + " m", d => Cfg.spawnMax = Mathf.Clamp(Cfg.spawnMax + d * 2, Cfg.spawnMin, 40f));
            y -= 0.05f;
            VRUI.Label(_root, "Pont : " + (LiveLink.Connected ? LiveLink.BridgeHost : "non connecté") + "   ·   les règles sont gardées dans le casque", new Vector2(-S / 2f + 0.015f, y), 0.0021f, VRUI.TextDim);
            Footer(null, 0, 0);
        }

        // ───────────── Tests ─────────────
        void BuildLiveTests()
        {
            int cols = 5;
            float bw = (S - 0.02f - Gap * (cols - 1)) / cols;
            float y0 = S / 2f - 0.122f;
            for (int i = 0; i < (int)LiveAct.Count; i++)
            {
                var a = (LiveAct)i;
                int cx = i % cols, cy = i / cols;
                VRUI.Button(_root, Wrap(LiveRules.ActNames[i], 12), new Vector2(-S / 2f + 0.01f + bw / 2f + cx * (bw + Gap), y0 - cy * 0.042f), new Vector2(bw, 0.037f),
                    () => LiveActions.Test(a, "", a == LiveAct.Horde ? 5 : a == LiveAct.Meteores || a == LiveAct.PluieArmes || a == LiveAct.FeuArtifice ? 6 : 1), Row, 0.0021f);
            }
            float by = -S / 2f + 0.032f;
            float w4 = (S - 0.02f - Gap * 3) / 4f;
            VRUI.Button(_root, "Simuler Rose", new Vector2(-S / 2f + 0.01f + w4 / 2f, by), new Vector2(w4, 0.04f),
                () => LiveLink.Inject(new LiveMsg { t = "gift", n = "Spectateur", u = "test", g = "Rose", c = 3, d = 1 }), new Color(0.35f, 0.27f, 0.08f), 0.0024f);
            VRUI.Button(_root, "Simuler « !zombie »", new Vector2(-S / 2f + 0.01f + w4 * 1.5f + Gap, by), new Vector2(w4, 0.04f),
                () => LiveLink.Inject(new LiveMsg { t = "chat", n = "Spectateur", u = "test" + UnityEngine.Random.Range(0, 999), m = "!zombie" }), Row, 0.0022f);
            VRUI.Button(_root, "Simuler 200 likes", new Vector2(-S / 2f + 0.01f + w4 * 2.5f + Gap * 2, by), new Vector2(w4, 0.04f),
                () => LiveLink.Inject(new LiveMsg { t = "like", n = "Spectateur", u = "test", c = 200 }), Row, 0.0022f);
            VRUI.Button(_root, "Simuler abonnement", new Vector2(S / 2f - 0.01f - w4 / 2f, by), new Vector2(w4, 0.04f),
                () => LiveLink.Inject(new LiveMsg { t = "follow", n = "Spectateur", u = "test" }), Row, 0.0022f);
        }
    }
}
