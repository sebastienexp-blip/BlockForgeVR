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
        static readonly string[] LiveSubs = { "Fil", "Règles", "Familiers", "Panneau", "Panthéon", "Stats", "Modér.", "Affich.", "Événem.", "Tests" };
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
                    () => { _sub = idx; _page = 0; _hasSel = false; Rebuild(); }, i == _sub ? Pink * 0.8f : TabOff, 0.0019f);
            }
            switch (_sub)
            {
                case 0: BuildLiveFeed(); break;
                case 1: BuildLiveRules(); break;
                case 2: BuildLivePets(); break;
                case 3: BuildLiveBoard(); break;
                case 4: BuildLivePantheon(); break;
                case 5: BuildLiveStats(); break;
                case 6: BuildLiveModeration(); break;
                case 7: BuildLiveDisplay(); break;
                case 8: BuildLiveEvents(); break;
                case 9: BuildLiveTests(); break;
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
                var bt = VRUI.Button(_root, txt, new Vector2(0.012f, y - i * 0.031f), new Vector2(S - 0.054f, 0.028f), () => { _sel = line; _hasSel = true; Rebuild(); },
                    l.Gift ? new Color(0.35f, 0.27f, 0.08f) : Row, 0.0021f);
                var ph = VRUI.Quad(_root, "Photo", new Vector2(-S / 2f + 0.027f, y - i * 0.031f), new Vector2(0.027f, 0.027f), Color.white, 1f);
                ph.sharedMaterial = LiveAvatars.Get(l.V, m => { if (ph != null) ph.sharedMaterial = m; });
            }
            float by = -S / 2f + 0.032f;
            float bw = (S - 0.02f - Gap * 2) / 3f;
            if (_hasSel)
            {
                // Actions sur la ligne touchée
                var l = _sel;
                float w4 = (S - 0.02f - Gap * 3) / 4f;
                VRUI.Quad(_root, "Sélection", new Vector2(0, by + 0.047f), new Vector2(S - 0.02f, 0.03f), new Color(0.3f, 0.12f, 0.2f), 0.2f);
                VRUI.Label(_root, "Ligne de " + Short(l.Who, 22) + " :", new Vector2(-S / 2f + 0.015f, by + 0.047f), 0.0024f, Pink);
                VRUI.Button(_root, "Créer une règle", new Vector2(-S / 2f + 0.01f + w4 / 2f, by), new Vector2(w4, 0.042f), () => { _hasSel = false; RuleFromLine(l); }, VRUI.On, 0.0023f);
                VRUI.Button(_root, "Remercier", new Vector2(-S / 2f + 0.01f + w4 * 1.5f + Gap, by), new Vector2(w4, 0.042f), () => { _hasSel = false; LiveFeed.Alert(l.V, "Merci " + l.Who + " !", "", new Color(1f, 0.6f, 0.8f)); Rebuild(); }, new Color(0.55f, 0.25f, 0.45f), 0.0023f);
                VRUI.Button(_root, "Bannir", new Vector2(-S / 2f + 0.01f + w4 * 2.5f + Gap * 2, by), new Vector2(w4, 0.042f), () =>
                {
                    _hasSel = false;
                    if (!string.IsNullOrEmpty(l.V.Id) && !Cfg.banned.Contains(l.V.Id)) Cfg.banned.Add(l.V.Id);
                    LiveFeed.Lines.RemoveAll(x => x.V.Id == l.V.Id); LiveFeed.Version++;
                    SaveLive();
                }, VRUI.Danger, 0.0023f);
                VRUI.Button(_root, "Annuler", new Vector2(S / 2f - 0.01f - w4 / 2f, by), new Vector2(w4, 0.042f), () => { _hasSel = false; Rebuild(); }, TabOff, 0.0023f);
                return;
            }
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
        bool FilterOk(LiveRule r)
        {
            switch (_ruleFilter)
            {
                case 1: return r.trig == LiveTrigger.Cadeau;
                case 2: return r.trig == LiveTrigger.Commentaire;
                case 3: return r.trig == LiveTrigger.Likes;
                case 4: return r.trig != LiveTrigger.Cadeau && r.trig != LiveTrigger.Commentaire && r.trig != LiveTrigger.Likes;
                default: return true;
            }
        }

        void BuildLiveRules()
        {
            const int per = 6;
            var idxs = new List<int>();
            for (int i = 0; i < Cfg.rules.Count; i++) if (FilterOk(Cfg.rules[i])) idxs.Add(i);
            int pages = Mathf.Max(1, Mathf.CeilToInt(idxs.Count / (float)per));
            _page = Mathf.Clamp(_page, 0, pages - 1);
            // Filtre + tout activer / tout couper
            float fy = S / 2f - 0.12f;
            float fw = (S - 0.02f - Gap * (RuleFilters.Length + 1)) / (RuleFilters.Length + 2);
            for (int f = 0; f < RuleFilters.Length; f++)
            {
                int ff = f;
                VRUI.Button(_root, RuleFilters[f], new Vector2(-S / 2f + 0.01f + fw / 2f + f * (fw + Gap), fy), new Vector2(fw, 0.028f), () => { _ruleFilter = ff; _page = 0; Rebuild(); }, f == _ruleFilter ? Pink * 0.8f : TabOff, 0.0021f);
            }
            VRUI.Button(_root, "Tout ON", new Vector2(S / 2f - 0.01f - fw * 1.5f - Gap, fy), new Vector2(fw, 0.028f), () => { foreach (var i in idxs) Cfg.rules[i].on = true; SaveLive(); }, VRUI.On, 0.0021f);
            VRUI.Button(_root, "Tout off", new Vector2(S / 2f - 0.01f - fw / 2f, fy), new Vector2(fw, 0.028f), () => { foreach (var i in idxs) Cfg.rules[i].on = false; SaveLive(); }, VRUI.Off, 0.0021f);
            float y = S / 2f - 0.158f;
            for (int k = 0; k < per; k++)
            {
                int pi = _page * per + k;
                if (pi >= idxs.Count) break;
                int i = idxs[pi];
                var r = Cfg.rules[i];
                int idx = i;
                VRUI.Button(_root, r.on ? "ON" : "off", new Vector2(-S / 2f + 0.035f, y - k * 0.038f), new Vector2(0.048f, 0.032f),
                    () => { r.on = !r.on; SaveLive(); }, r.on ? VRUI.On : VRUI.Off, 0.0026f);
                var b = VRUI.Button(_root, Short(LiveRules.Describe(r), 48), new Vector2(0.01f, y - k * 0.038f), new Vector2(S - 0.12f, 0.032f),
                    () => { _editRule = idx; _cat = (int)LiveRules.CatOf(r.act); Rebuild(); }, r.on ? Row : new Color(0.09f, 0.09f, 0.11f), 0.0022f);
                b.Text.color = r.on ? VRUI.Text : VRUI.TextDim;
                // monter / descendre (ordre de priorité)
                VRUI.Button(_root, "▲", new Vector2(S / 2f - 0.024f, y - k * 0.038f + 0.008f), new Vector2(0.028f, 0.015f), () => { if (idx > 0) { var t = Cfg.rules[idx - 1]; Cfg.rules[idx - 1] = Cfg.rules[idx]; Cfg.rules[idx] = t; SaveLive(); } }, TabOff, 0.0022f);
                VRUI.Button(_root, "▼", new Vector2(S / 2f - 0.024f, y - k * 0.038f - 0.008f), new Vector2(0.028f, 0.015f), () => { if (idx < Cfg.rules.Count - 1) { var t = Cfg.rules[idx + 1]; Cfg.rules[idx + 1] = Cfg.rules[idx]; Cfg.rules[idx] = t; SaveLive(); } }, TabOff, 0.0022f);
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
        LiveFeed.Line _sel; bool _hasSel;
        int _cat, _testCat, _ruleFilter;
        static readonly string[] RuleFilters = { "Toutes", "Cadeaux", "Commentaires", "Likes", "Autres" };

        // ───────────── Éditeur de règle ─────────────
        void BuildRuleEditor(LiveRule r)
        {
            float x0 = -S / 2f + 0.015f;
            float y = S / 2f - 0.082f;
            VRUI.Label(_root, "Règle " + (_editRule + 1) + " / " + Cfg.rules.Count, new Vector2(x0, y), 0.0028f, Pink);
            y -= 0.034f;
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
                default: VRUI.Label(_root, "(aucun réglage pour ce déclencheur)", new Vector2(-S / 2f + 0.015f, y), 0.0022f, VRUI.TextDim); y -= 0.03f; break;
            }
            // Action
            _cat = (int)LiveRules.CatOf(r.act);
            Picker("Catégorie", ref y, LiveRules.CatNames[_cat], d =>
            {
                _cat = Wrap(_cat + d, LiveRules.CatNames.Length);
                var list = LiveRules.ActsIn((LiveCat)_cat);
                if (list.Count > 0) { r.act = list[0]; r.what = ""; }
            });
            Picker("Action", ref y, LiveRules.ActNames[(int)r.act], d =>
            {
                var list = LiveRules.ActsIn(LiveRules.CatOf(r.act));
                int k = list.IndexOf(r.act);
                r.act = list[Wrap(k + d, list.Count)]; r.what = "";
            });
            if (LiveRules.UsesWhat(r.act))
            {
                var opts = Merge(new[] { "" }, WhatOptions(r.act));
                Picker("Précision", ref y, string.IsNullOrEmpty(r.what) ? "Au hasard" : r.what, d => r.what = Next(opts, r.what, d));
            }
            else { VRUI.Label(_root, "Précision : —", new Vector2(-S / 2f + 0.015f, y), 0.0024f, VRUI.TextDim); y -= 0.034f; }
            // Réglages numériques (trois colonnes)
            float cw = (S - 0.02f - Gap * 2) / 3f;
            float c1 = -S / 2f + 0.01f + cw / 2f, c2 = 0f, c3 = S / 2f - 0.01f - cw / 2f;
            y += 0.004f;
            Stepper(c1, y, cw, "Nombre", LiveRules.UsesCount(r.act) ? r.count.ToString() : "—", d => r.count = Mathf.Clamp(r.count + d * (r.count >= 10 ? 5 : 1), 1, 60));
            Stepper(c2, y, cw, "Puiss.", LiveRules.UsesPower(r.act) ? "x" + r.power.ToString("0.0") : "—", d => r.power = Mathf.Clamp(Mathf.Round((r.power + d * 0.5f) * 2f) / 2f, 0.5f, 5f));
            Stepper(c3, y, cw, "Durée", LiveRules.UsesDuration(r.act) ? r.duration.ToString("0") + "s" : "—", d => r.duration = Mathf.Clamp(r.duration + d * 5f, 5f, 180f));
            y -= 0.034f;
            var cds = new[] { 0f, 2f, 5f, 10f, 20f, 30f, 60f, 120f, 300f, 600f };
            Stepper(c1, y, cw, "Chance", r.chance + "%", d => r.chance = Mathf.Clamp(r.chance + d * 10, 10, 100));
            Stepper(c2, y, cw, "Délai", r.cooldown <= 0f ? "0" : r.cooldown + "s", d => r.cooldown = cds[Mathf.Clamp(Near(cds, r.cooldown) + d, 0, cds.Length - 1)]);
            Stepper(c3, y, cw, "/pers.", r.userCooldown <= 0f ? "0" : r.userCooldown + "s", d => r.userCooldown = cds[Mathf.Clamp(Near(cds, r.userCooldown) + d, 0, cds.Length - 1)]);
            y -= 0.034f;
            Stepper(c1, y, cw, "Max", r.maxCount.ToString(), d => r.maxCount = Mathf.Clamp(r.maxCount + d * 5, 1, 60));
            if (r.trig == LiveTrigger.Cadeau && string.IsNullOrEmpty(r.gift))
                Stepper(c2, y, cw, "Valeur≥", r.minValue <= 0 ? "toute" : r.minValue.ToString(), d => r.minValue = Mathf.Clamp(r.minValue + d * (r.minValue >= 100 ? 100 : r.minValue >= 10 ? 10 : 1), 0, 30000));
            VRUI.Label(_root, LiveRules.CatNames[(int)LiveRules.CatOf(r.act)], new Vector2(c3, y), 0.0022f, VRUI.TextDim, TextAnchor.MiddleCenter);
            y -= 0.036f;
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
                case LiveAct.Ennemi: return LiveActions.EnemyKinds;
                case LiveAct.Troupeau: case LiveAct.PluieAnimaux: return LiveActions.AnimalNames();
                case LiveAct.GardeDuCorps: return LiveActions.NpcNames();
                case LiveAct.Familier: return new[] { "Chien", "Chat" };
                case LiveAct.Gadget: return new[] { "Grappin", "Canne à pêche", "Boomerang", "Lance-feux d'artifice" };
                default: return LiveActions.BuildBlocks;
            }
        }

        void Picker(string label, ref float y, string value, Action<int> change)
        {
            y += 0.004f;
            VRUI.Label(_root, label, new Vector2(-S / 2f + 0.015f, y), 0.0026f, VRUI.TextDim);
            VRUI.Button(_root, "<", new Vector2(-S / 2f + 0.115f, y), new Vector2(0.045f, 0.029f), () => { change(-1); SaveLive(); }, TabOff, 0.0042f);
            VRUI.Label(_root, Short(value, 30), new Vector2(0.04f, y), 0.0028f, VRUI.Text, TextAnchor.MiddleCenter);
            VRUI.Button(_root, ">", new Vector2(S / 2f - 0.035f, y), new Vector2(0.045f, 0.029f), () => { change(1); SaveLive(); }, TabOff, 0.0042f);
            y -= 0.034f;
        }

        void Stepper(float cx, float y, float w, string label, string value, Action<int> change)
        {
            VRUI.Quad(_root, "Case " + label, new Vector2(cx, y), new Vector2(w, 0.03f), Row, 0.2f);
            VRUI.Label(_root, label, new Vector2(cx - w / 2f + 0.005f, y), 0.002f, VRUI.TextDim);
            bool off = value == "—";
            VRUI.Label(_root, value, new Vector2(cx + w * 0.2f, y), 0.0023f, off ? VRUI.TextDim : VRUI.Text, TextAnchor.MiddleCenter);
            if (off) return;
            VRUI.Button(_root, "-", new Vector2(cx - w * 0.05f, y), new Vector2(0.024f, 0.025f), () => { change(-1); SaveLive(); }, TabOff, 0.0045f);
            VRUI.Button(_root, "+", new Vector2(cx + w / 2f - 0.015f, y), new Vector2(0.024f, 0.025f), () => { change(1); SaveLive(); }, TabOff, 0.0045f);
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
            float y = S / 2f - 0.12f;
            float hw = (S - 0.03f) / 2f;
            float xl = -S / 2f + 0.01f + hw / 2f, xr = S / 2f - 0.01f - hw / 2f;
            var modes = new[] { "Sur la montre", "Devant les yeux", "Masqué" };
            Picker("Fil du live", ref y, modes[Mathf.Clamp(Cfg.feedMode, 0, 2)], d => Cfg.feedMode = Wrap(Cfg.feedMode + d, 3));
            Stepper(xl, y, hw, "Lignes", Cfg.feedLines.ToString(), d => Cfg.feedLines = Mathf.Clamp(Cfg.feedLines + d, 3, 16));
            Stepper(xr, y, hw, "Taille du fil", "x" + Cfg.feedSize.ToString("0.0"), d => Cfg.feedSize = Mathf.Clamp(Cfg.feedSize + d * 0.1f, 0.6f, 2f));
            y -= 0.034f;
            Stepper(xl, y, hw, "Merci affiché", Cfg.alertSeconds.ToString("0.0") + " s", d => Cfg.alertSeconds = Mathf.Clamp(Cfg.alertSeconds + d * 0.5f, 1.5f, 10f));
            Stepper(xr, y, hw, "Taille pseudos", "x" + Cfg.tagScale.ToString("0.0"), d => Cfg.tagScale = Mathf.Clamp(Cfg.tagScale + d * 0.1f, 0.5f, 3f));
            y -= 0.038f;
            float tw = (S - 0.02f - Gap * 2) / 3f;
            float c1 = -S / 2f + 0.01f + tw / 2f, c2 = 0f, c3 = S / 2f - 0.01f - tw / 2f;
            Toggle(c1, y, tw, "Cadeaux", Cfg.showGifts, () => Cfg.showGifts = !Cfg.showGifts);
            Toggle(c2, y, tw, "Likes", Cfg.showLikes, () => Cfg.showLikes = !Cfg.showLikes);
            Toggle(c3, y, tw, "Arrivées", Cfg.showJoins, () => Cfg.showJoins = !Cfg.showJoins);
            y -= 0.038f;
            Toggle(c1, y, tw, "Abonnements", Cfg.showFollows, () => Cfg.showFollows = !Cfg.showFollows);
            Toggle(c2, y, tw, "Actions", Cfg.showActions, () => Cfg.showActions = !Cfg.showActions);
            Toggle(c3, y, tw, "Photos", Cfg.showPhotos, () => Cfg.showPhotos = !Cfg.showPhotos);
            y -= 0.038f;
            Toggle(c1, y, tw, "Merci en grand", Cfg.alerts, () => Cfg.alerts = !Cfg.alerts);
            Toggle(c2, y, tw, "Son du merci", Cfg.alertSound, () => Cfg.alertSound = !Cfg.alertSound);
            Toggle(c3, y, tw, "Pseudos PNJ", Cfg.tags, () => Cfg.tags = !Cfg.tags);
            y -= 0.038f;
            Toggle(c1, y, tw, "Objectif likes", Cfg.likeGoal, () => Cfg.likeGoal = !Cfg.likeGoal);
            y -= 0.042f;
            Stepper(xl, y, hw, "PNJ max", Cfg.maxNpc.ToString(), d => Cfg.maxNpc = Mathf.Clamp(Cfg.maxNpc + d * 5, 5, 80));
            Stepper(xr, y, hw, "Actions/s", Cfg.actionsPerSecond.ToString(), d => Cfg.actionsPerSecond = Mathf.Clamp(Cfg.actionsPerSecond + d, 1, 12));
            y -= 0.034f;
            Stepper(xl, y, hw, "Distance min", Cfg.spawnMin.ToString("0") + " m", d => Cfg.spawnMin = Mathf.Clamp(Cfg.spawnMin + d, 2f, Cfg.spawnMax));
            Stepper(xr, y, hw, "Distance max", Cfg.spawnMax.ToString("0") + " m", d => Cfg.spawnMax = Mathf.Clamp(Cfg.spawnMax + d * 2, Cfg.spawnMin, 40f));
            float by = -S / 2f + 0.03f;
            VRUI.Label(_root, "Pont : " + (LiveLink.Connected ? LiveLink.BridgeHost : "non connecté") + "  ·  réglages gardés dans le casque", new Vector2(-S / 2f + 0.015f, by), 0.0021f, VRUI.TextDim);
        }

        // ───────────── Événements : vote du chat, objectif de pièces ─────────────
        static readonly int[] GoalSteps = { 0, 100, 300, 500, 1000, 2000, 3000, 5000, 10000, 20000, 50000 };
        void BuildLiveEvents()
        {
            float y = S / 2f - 0.12f;
            float hw = (S - 0.03f) / 2f;
            float xl = -S / 2f + 0.01f + hw / 2f, xr = S / 2f - 0.01f - hw / 2f;
            VRUI.Label(_root, "VOTE DU CHAT : 3 actions au hasard sur un grand écran, le chat écrit 1, 2 ou 3", new Vector2(-S / 2f + 0.015f, y), 0.0021f, Gold);
            y -= 0.036f;
            if (LiveEvents.Voting) VRUI.Button(_root, "■ Arrêter le vote", new Vector2(0, y), new Vector2(S - 0.02f, 0.036f), () => { LiveEvents.StopVote(); Rebuild(); }, VRUI.Danger, 0.0028f);
            else VRUI.Button(_root, "▶ Lancer un vote maintenant", new Vector2(0, y), new Vector2(S - 0.02f, 0.036f), () => { LiveEvents.StartVote(); Rebuild(); }, VRUI.On, 0.0028f);
            y -= 0.04f;
            Stepper(xl, y, hw, "Vote auto", Cfg.voteEvery <= 0 ? "non" : "toutes les " + Cfg.voteEvery + " min", d => Cfg.voteEvery = Mathf.Clamp(Cfg.voteEvery + d, 0, 30));
            Stepper(xr, y, hw, "Durée", Cfg.voteSeconds.ToString("0") + " s", d => Cfg.voteSeconds = Mathf.Clamp(Cfg.voteSeconds + d * 5f, 10f, 120f));
            y -= 0.034f;
            Stepper(xl, y, hw, "Choix", Cfg.voteOptions.ToString(), d => Cfg.voteOptions = Mathf.Clamp(Cfg.voteOptions + d, 2, 4));
            y -= 0.05f;
            VRUI.Label(_root, "OBJECTIF DE PIÈCES : une barre qui se remplit avec les cadeaux", new Vector2(-S / 2f + 0.015f, y), 0.0021f, Gold);
            y -= 0.034f;
            int gi = System.Array.IndexOf(GoalSteps, Cfg.goalCoins); if (gi < 0) gi = 0;
            Stepper(xl, y, hw, "Objectif", Cfg.goalCoins <= 0 ? "aucun" : Cfg.goalCoins + " pièces", d => Cfg.goalCoins = GoalSteps[Mathf.Clamp(gi + d, 0, GoalSteps.Length - 1)]);
            Stepper(xr, y, hw, "Déjà", LiveEvents.GoalCoins.ToString(), d => LiveEvents.GoalCoins = System.Math.Max(0, LiveEvents.GoalCoins + d * System.Math.Max(10, Cfg.goalCoins / 10)));
            y -= 0.038f;
            Picker("Récompense", ref y, LiveRules.ActNames[Mathf.Clamp(Cfg.goalAct, 0, (int)LiveAct.Count - 1)], d => Cfg.goalAct = Wrap(Cfg.goalAct + d, (int)LiveAct.Count));
            float tw = (S - 0.02f - Gap) / 2f;
            Toggle(-S / 2f + 0.01f + tw / 2f, y, tw, "Recommencer après", Cfg.goalRepeat, () => Cfg.goalRepeat = !Cfg.goalRepeat);
            VRUI.Button(_root, "Remettre à zéro", new Vector2(S / 2f - 0.01f - tw / 2f, y), new Vector2(tw, 0.034f), () => { LiveEvents.GoalCoins = 0; Rebuild(); }, TabOff, 0.0024f);
            y -= 0.05f;
            VRUI.Label(_root, "BOSS : les boss du live ont maintenant une barre de vie. Les battre = succès !", new Vector2(-S / 2f + 0.015f, y), 0.0021f, VRUI.TextDim);
        }

        // ───────────── Familiers ─────────────
        bool _confirmPets; string _confirmPet;
        void BuildLivePets()
        {
            float y = S / 2f - 0.12f;
            VRUI.Label(_root, LivePets.All.Count + " familiers adoptés  ·  " + LivePets.ActiveCount + " présents  ·  immortels, gardés d'un live à l'autre", new Vector2(-S / 2f + 0.015f, y), 0.0021f, VRUI.TextDim);
            y -= 0.03f;
            float hw = (S - 0.03f) / 2f;
            float xl = -S / 2f + 0.01f + hw / 2f, xr = S / 2f - 0.01f - hw / 2f;
            Stepper(xl, y, hw, "Présents max", Cfg.petsMax.ToString(), d => Cfg.petsMax = Mathf.Clamp(Cfg.petsMax + d * 5, 5, 100));
            Stepper(xr, y, hw, "Au lancement", Cfg.petsAtStart.ToString(), d => Cfg.petsAtStart = Mathf.Clamp(Cfg.petsAtStart + d * 2, 0, 60));
            y -= 0.036f;
            Toggle(0f, y, S - 0.02f, "Le familier revient quand son maître écrit, like ou offre un cadeau", Cfg.petsReturn, () => Cfg.petsReturn = !Cfg.petsReturn);
            y -= 0.04f;
            const int per = 5;
            var list = LivePets.All;
            int pages = Mathf.Max(1, Mathf.CeilToInt(list.Count / (float)per));
            _page = Mathf.Clamp(_page, 0, pages - 1);
            for (int k = 0; k < per; k++)
            {
                int i = list.Count - 1 - (_page * per + k);   // les plus récents d'abord
                if (i < 0) break;
                var p = list[i];
                float ry = y - k * 0.034f;
                bool here = LivePets.IsActive(p.owner);
                VRUI.Quad(_root, "Ligne", new Vector2(-0.045f, ry), new Vector2(S - 0.11f, 0.03f), here ? new Color(0.14f, 0.22f, 0.16f) : Row, 0.2f);
                var ph = VRUI.Quad(_root, "Photo", new Vector2(-S / 2f + 0.027f, ry), new Vector2(0.027f, 0.027f), Color.white, 1f);
                var v = new Viewer(p.name, p.owner, p.av);
                ph.sharedMaterial = LiveAvatars.Get(v, m => { if (ph != null) ph.sharedMaterial = m; });
                VRUI.Label(_root, Short(p.name, 16) + "  ·  " + Short(p.species, 22) + (here ? "  ●" : ""), new Vector2(-S / 2f + 0.046f, ry), 0.0021f, here ? new Color(0.6f, 1f, 0.6f) : VRUI.Text);
                string owner = p.owner;
                VRUI.Button(_root, here ? "Ranger" : "Appeler", new Vector2(S / 2f - 0.085f, ry), new Vector2(0.05f, 0.028f), () => { if (LivePets.IsActive(owner)) LivePets.Stow(owner); else LivePets.Summon(owner); Rebuild(); }, TabOff, 0.002f);
                VRUI.Button(_root, _confirmPet == owner ? "Sûr ?" : "✗", new Vector2(S / 2f - 0.03f, ry), new Vector2(0.045f, 0.028f), () =>
                {
                    if (_confirmPet == owner) { LivePets.Remove(owner); _confirmPet = null; } else _confirmPet = owner;
                    Rebuild();
                }, VRUI.Danger, 0.0024f);
            }
            if (list.Count == 0) VRUI.Label(_root, "Aucun familier : un abonnement (ou « !familier ») en fait adopter un.", new Vector2(-S / 2f + 0.015f, y), 0.0021f, VRUI.TextDim);
            float by = -S / 2f + 0.032f;
            if (pages > 1)
            {
                VRUI.Button(_root, "<", new Vector2(-S / 2f + 0.035f, by + 0.045f), new Vector2(0.045f, 0.03f), () => { _page = (_page - 1 + pages) % pages; Rebuild(); }, TabOff, 0.004f);
                VRUI.Label(_root, (_page + 1) + "/" + pages, new Vector2(-S / 2f + 0.085f, by + 0.045f), 0.0026f, VRUI.TextDim, TextAnchor.MiddleCenter);
                VRUI.Button(_root, ">", new Vector2(-S / 2f + 0.135f, by + 0.045f), new Vector2(0.045f, 0.03f), () => { _page = (_page + 1) % pages; Rebuild(); }, TabOff, 0.004f);
            }
            float bw = (S - 0.02f - Gap * 3) / 4f;
            VRUI.Button(_root, "Tous près de moi", new Vector2(-S / 2f + 0.01f + bw / 2f, by), new Vector2(bw, 0.04f), () => LivePets.CallAll(), VRUI.On, 0.0022f);
            VRUI.Button(_root, "Ranger tous", new Vector2(-S / 2f + 0.01f + bw * 1.5f + Gap, by), new Vector2(bw, 0.04f), () => { LivePets.StowAll(); Rebuild(); }, TabOff, 0.0022f);
            VRUI.Button(_root, "Test : adopter", new Vector2(-S / 2f + 0.01f + bw * 2.5f + Gap * 2, by), new Vector2(bw, 0.04f),
                () => { LivePets.Adopt(new Viewer("Spectateur" + UnityEngine.Random.Range(10, 99), "test" + UnityEngine.Random.Range(0, 99999), ""), ""); Rebuild(); }, Row, 0.0022f);
            VRUI.Button(_root, _confirmPets ? "Sûr ? Re-toucher" : "Supprimer tous", new Vector2(S / 2f - 0.01f - bw / 2f, by), new Vector2(bw, 0.04f), () =>
            {
                if (_confirmPets) { LivePets.RemoveAll(); _confirmPets = false; } else _confirmPets = true;
                Rebuild();
            }, VRUI.Danger, 0.0022f);
        }

        // ───────────── Panneau des cadeaux ─────────────
        void BuildLiveBoard()
        {
            float y = S / 2f - 0.125f;
            float tw = (S - 0.02f - Gap) / 2f;
            float c1 = -S / 2f + 0.01f + tw / 2f, c2 = S / 2f - 0.01f - tw / 2f;
            Toggle(c1, y, tw, "Afficher le panneau", Cfg.boardShow, () => Cfg.boardShow = !Cfg.boardShow);
            VRUI.Button(_root, "Placer devant moi", new Vector2(c2, y), new Vector2(tw, 0.034f), () => { LiveBoard.PlaceInFront(); Cfg.boardShow = true; SaveLive(); }, VRUI.On, 0.0025f);
            y -= 0.042f;
            Stepper(c1, y, tw, "Taille", "x" + Cfg.boardScale.ToString("0.0"), d => Cfg.boardScale = Mathf.Clamp(Cfg.boardScale + d * 0.1f, 0.4f, 3f));
            Stepper(c2, y, tw, "Hauteur", "", d => Cfg.boardY += d * 0.25f);
            y -= 0.036f;
            Stepper(c1, y, tw, "Tourner", Mathf.RoundToInt(Cfg.boardYaw) + "°", d => Cfg.boardYaw = Mathf.Repeat(Cfg.boardYaw + d * 15f, 360f));
            Stepper(c2, y, tw, "Distance", "", d =>
            {
                var rig = BlockForge.Player.VRRig.Instance; if (rig == null) return;
                var p = new Vector3(Cfg.boardX, rig.transform.position.y, Cfg.boardZ);
                var dir = (p - rig.transform.position); dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) return;
                p += dir.normalized * d * 0.5f;
                Cfg.boardX = p.x; Cfg.boardZ = p.z;
            });
            y -= 0.042f;
            float w3 = (S - 0.02f - Gap * 2) / 3f;
            Toggle(-S / 2f + 0.01f + w3 / 2f, y, w3, "Prix en pièces", Cfg.boardCoins, () => Cfg.boardCoins = !Cfg.boardCoins);
            Toggle(0f, y, w3, "Commandes du chat", Cfg.boardCommands, () => Cfg.boardCommands = !Cfg.boardCommands);
            Toggle(S / 2f - 0.01f - w3 / 2f, y, w3, "Objectifs de likes", Cfg.boardLikes, () => Cfg.boardLikes = !Cfg.boardLikes);
            y -= 0.045f;
            // Aperçu des prix
            VRUI.Label(_root, "Cadeaux du panneau (prix appris pendant les lives) :", new Vector2(-S / 2f + 0.015f, y), 0.0023f, Gold);
            y -= 0.028f;
            int shown = 0;
            foreach (var r in Cfg.rules)
            {
                if (!r.on || r.trig != LiveTrigger.Cadeau || string.IsNullOrEmpty(r.gift) || shown >= 8) continue;
                float cx = shown % 2 == 0 ? c1 : c2;
                float ry = y - (shown / 2) * 0.026f;
                var coin = VRUI.Quad(_root, "Pièce", new Vector2(cx - tw / 2f + 0.012f, ry), new Vector2(0.018f, 0.018f), Color.white, 1f);
                coin.sharedMaterial = LiveBoard.CoinMat();
                int price = LiveRules.PriceOf(r.gift);
                VRUI.Label(_root, (price > 0 ? price.ToString() : "?") + "  " + Short(r.gift, 18), new Vector2(cx - tw / 2f + 0.026f, ry), 0.0021f, VRUI.Text);
                shown++;
            }
        }

        // ───────────── Panthéon ─────────────
        bool _confirmHall;
        void BuildLivePantheon()
        {
            float y = S / 2f - 0.125f;
            float tw = (S - 0.02f - Gap) / 2f;
            float c1 = -S / 2f + 0.01f + tw / 2f, c2 = S / 2f - 0.01f - tw / 2f;
            Toggle(c1, y, tw, "Afficher le Panthéon", LivePantheon.Show, () => { LivePantheon.Show = !LivePantheon.Show; PlayerPrefs.SetInt("bf_panth", LivePantheon.Show ? 1 : 0); });
            Toggle(c2, y, tw, "Pièces sur les plaques", LivePantheon.ShowCoins, () => { LivePantheon.ShowCoins = !LivePantheon.ShowCoins; PlayerPrefs.SetInt("bf_panthcoins", LivePantheon.ShowCoins ? 1 : 0); LivePantheon.Version++; });
            y -= 0.04f;
            float w3 = (S - 0.02f - Gap * 2) / 3f;
            VRUI.Button(_root, "Construire devant moi", new Vector2(-S / 2f + 0.01f + w3 / 2f, y), new Vector2(w3, 0.034f), () => LivePantheon.PlaceHere(), VRUI.On, 0.0022f);
            VRUI.Button(_root, "Tourner de 90°", new Vector2(0f, y), new Vector2(w3, 0.034f), () => LivePantheon.Rotate(90f), TabOff, 0.0022f);
            VRUI.Button(_root, "Place par défaut", new Vector2(S / 2f - 0.01f - w3 / 2f, y), new Vector2(w3, 0.034f), () => LivePantheon.AutoPlace(), TabOff, 0.0022f);
            y -= 0.04f;
            VRUI.Label(_root, "Légendes de tous les temps (un par map, place gardée pour chaque map)", new Vector2(-S / 2f + 0.015f, y), 0.0022f, Gold);
            y -= 0.028f;
            var top = LivePantheon.Top(10);
            for (int i = 0; i < top.Count; i++)
            {
                var l = top[i];
                float cx = i < 5 ? c1 : c2;
                float ry = y - (i % 5) * 0.03f;
                VRUI.Quad(_root, "Rang", new Vector2(cx, ry), new Vector2(tw, 0.027f), i == 0 ? new Color(0.35f, 0.27f, 0.08f) : Row, 0.2f);
                var ph = VRUI.Quad(_root, "Photo", new Vector2(cx - tw / 2f + 0.03f, ry), new Vector2(0.024f, 0.024f), Color.white, 1f);
                ph.sharedMaterial = LiveAvatars.Get(new Viewer(l.name, l.id, l.av), m => { if (ph != null) ph.sharedMaterial = m; });
                VRUI.Label(_root, (i + 1) + "", new Vector2(cx - tw / 2f + 0.006f, ry), 0.0024f, i < 3 ? Gold : VRUI.TextDim);
                VRUI.Label(_root, Short(l.name, 13) + "  " + l.coins + " p. · " + l.lives + " lives", new Vector2(cx - tw / 2f + 0.046f, ry), 0.002f, VRUI.Text);
            }
            if (top.Count == 0) VRUI.Label(_root, "Vide : le premier cadeau ouvre le Panthéon !", new Vector2(-S / 2f + 0.015f, y), 0.0022f, VRUI.TextDim);
            float by = -S / 2f + 0.032f;
            VRUI.Label(_root, "Statuts : Bronze 100 · Argent 1 000 · Or 5 000 · Diamant 20 000 pièces · Fidèle 5 lives · Pilier 10 lives",
                new Vector2(-S / 2f + 0.015f, by + 0.042f), 0.0018f, VRUI.TextDim);
            VRUI.Button(_root, _confirmHall ? "Sûr ? Tout effacer" : "Remettre le Panthéon à zéro", new Vector2(S / 2f - 0.1f, by), new Vector2(0.18f, 0.036f), () =>
            {
                if (_confirmHall) { LivePantheon.ResetAll(); _confirmHall = false; } else _confirmHall = true;
                Rebuild();
            }, VRUI.Danger, 0.0021f);
        }

        // ───────────── Stats ─────────────
        void BuildLiveStats()
        {
            float y = S / 2f - 0.12f;
            VRUI.Label(_root, "Durée " + LiveStats.Duration() + "   ♥ " + LiveFeed.LikeTotal + "   ★ " + LiveFeed.GiftCount + "   com. " + LiveFeed.CommentCount
                + "   abonnés +" + LiveStats.Follows + "   partages " + LiveStats.Shares, new Vector2(-S / 2f + 0.015f, y), 0.0022f, VRUI.Text);
            y -= 0.03f;
            VRUI.Label(_root, "Meilleurs soutiens", new Vector2(-S / 2f + 0.015f, y), 0.0026f, Gold);
            var top = LiveStats.Top(8);
            y -= 0.03f;
            if (top.Count == 0) VRUI.Label(_root, "Personne pour l'instant.", new Vector2(-S / 2f + 0.015f, y), 0.0022f, VRUI.TextDim);
            for (int i = 0; i < top.Count; i++)
            {
                var f = top[i];
                float ry = y - i * 0.029f;
                VRUI.Quad(_root, "Rang", new Vector2(-0.04f, ry), new Vector2(S * 0.6f, 0.026f), i == 0 ? new Color(0.35f, 0.27f, 0.08f) : Row, 0.2f);
                VRUI.Label(_root, (i + 1).ToString(), new Vector2(-S / 2f + 0.02f, ry), 0.0026f, i < 3 ? Gold : VRUI.TextDim);
                var ph = VRUI.Quad(_root, "Photo", new Vector2(-S / 2f + 0.045f, ry), new Vector2(0.024f, 0.024f), Color.white, 1f);
                ph.sharedMaterial = LiveAvatars.Get(f.V, m => { if (ph != null) ph.sharedMaterial = m; });
                VRUI.Label(_root, Short(f.V.Name, 16) + "   ★" + f.Gifts + "  ♥" + f.Likes + "  com." + f.Comments, new Vector2(-S / 2f + 0.062f, ry), 0.0021f, VRUI.Text);
            }
            // Cadeaux reçus
            float gx = S / 2f - 0.13f, gy = S / 2f - 0.18f;
            VRUI.Label(_root, "Cadeaux reçus", new Vector2(gx, gy), 0.0024f, Gold);
            var gifts = new List<KeyValuePair<string, int>>(LiveStats.GiftsByName);
            gifts.Sort((a2, b2) => b2.Value.CompareTo(a2.Value));
            for (int i = 0; i < Mathf.Min(8, gifts.Count); i++)
                VRUI.Label(_root, Short(gifts[i].Key, 14) + " x" + gifts[i].Value, new Vector2(gx, gy - 0.026f * (i + 1)), 0.0021f, VRUI.Text);
            // Actions les plus jouées
            int best = -1, bestN = 0, total = 0;
            for (int i = 0; i < LiveStats.ActionsByType.Length; i++) { total += LiveStats.ActionsByType[i]; if (LiveStats.ActionsByType[i] > bestN) { bestN = LiveStats.ActionsByType[i]; best = i; } }
            float by = -S / 2f + 0.032f;
            VRUI.Label(_root, "Actions jouées : " + total + (best >= 0 ? "   (la plus jouée : " + LiveRules.ActNames[best] + " x" + bestN + ")" : ""), new Vector2(-S / 2f + 0.015f, by + 0.04f), 0.0021f, VRUI.TextDim);
            VRUI.Button(_root, _confirmReset ? "Sûr ? Re-toucher" : "Remettre les stats à zéro", new Vector2(S / 2f - 0.09f, by), new Vector2(0.16f, 0.036f), () =>
            {
                if (_confirmReset) { LiveStats.Reset(); _confirmReset = false; } else _confirmReset = true;
                Rebuild();
            }, VRUI.Danger, 0.0022f);
        }

        // ───────────── Modération ─────────────
        void BuildLiveModeration()
        {
            float y = S / 2f - 0.12f;
            float tw = (S - 0.02f - Gap) / 2f;
            float c1 = -S / 2f + 0.01f + tw / 2f, c2 = S / 2f - 0.01f - tw / 2f;
            Toggle(c1, y, tw, "Me protéger (dégâts, téléport…)", Cfg.protectPlayer, () => Cfg.protectPlayer = !Cfg.protectPlayer);
            Toggle(c2, y, tw, "Filtrer les gros mots", Cfg.filterWords, () => Cfg.filterWords = !Cfg.filterWords);
            y -= 0.038f;
            Toggle(c1, y, tw, "Mode calme (moitié moins)", Cfg.calm, () => Cfg.calm = !Cfg.calm);
            Toggle(c2, y, tw, "Commandes : soutiens seulement", Cfg.followersOnly, () => Cfg.followersOnly = !Cfg.followersOnly);
            y -= 0.04f;
            var gcd = new[] { 0f, 0.5f, 1f, 2f, 3f, 5f, 10f };
            Stepper(c1, y, tw, "Délai global", Cfg.globalCooldown <= 0f ? "aucun" : Cfg.globalCooldown + " s", d => Cfg.globalCooldown = gcd[Mathf.Clamp(Near(gcd, Cfg.globalCooldown) + d, 0, gcd.Length - 1)]);
            Stepper(c2, y, tw, "File d'attente", Cfg.maxQueue.ToString(), d => Cfg.maxQueue = Mathf.Clamp(Cfg.maxQueue + d * 10, 10, 200));
            y -= 0.04f;
            // Profils de règles
            VRUI.Label(_root, "Profils (règles + réglages)", new Vector2(-S / 2f + 0.015f, y), 0.0025f, Gold);
            y -= 0.032f;
            float pw3 = (S - 0.02f - Gap * 2) / 3f;
            for (int i = 0; i < 3; i++)
            {
                int slot = i + 1;
                float cx = -S / 2f + 0.01f + pw3 / 2f + i * (pw3 + Gap);
                VRUI.Button(_root, "Sauver " + slot, new Vector2(cx - pw3 / 4f - 0.002f, y), new Vector2(pw3 / 2f - 0.004f, 0.03f), () => { LiveRules.SaveProfile(slot); Rebuild(); }, TabOff, 0.0022f);
                bool ex = LiveRules.ProfileExists(slot);
                VRUI.Button(_root, ex ? "Charger " + slot : "(vide)", new Vector2(cx + pw3 / 4f + 0.002f, y), new Vector2(pw3 / 2f - 0.004f, 0.03f), () => { if (ex) { LiveRules.LoadProfile(slot); Rebuild(); } }, ex ? VRUI.On : new Color(0.15f, 0.15f, 0.18f), 0.0022f);
            }
            y -= 0.04f;
            // Bannis
            VRUI.Label(_root, "Bannis (" + Cfg.banned.Count + ") — toucher pour débannir", new Vector2(-S / 2f + 0.015f, y), 0.0025f, Gold);
            y -= 0.03f;
            for (int i = 0; i < Mathf.Min(6, Cfg.banned.Count); i++)
            {
                int bi = Cfg.banned.Count - 1 - i;
                string id = Cfg.banned[bi];
                float cx = i % 2 == 0 ? c1 : c2;
                VRUI.Button(_root, "✗ " + Short(id, 22), new Vector2(cx, y - (i / 2) * 0.032f), new Vector2(tw, 0.028f), () => { Cfg.banned.Remove(id); SaveLive(); }, new Color(0.3f, 0.1f, 0.12f), 0.0022f);
            }
            float by = -S / 2f + 0.032f;
            float bw = (S - 0.02f - Gap * 2) / 3f;
            VRUI.Button(_root, "Tout redevient normal", new Vector2(-S / 2f + 0.01f + bw / 2f, by), new Vector2(bw, 0.04f), () => LiveActions.Test(LiveAct.ToutNormal), new Color(0.2f, 0.42f, 0.7f), 0.0022f);
            VRUI.Button(_root, "Supprimer les apparitions", new Vector2(0f, by), new Vector2(bw, 0.04f), () => LiveActions.Test(LiveAct.ToutSupprimer), VRUI.Danger, 0.0021f);
            VRUI.Button(_root, LiveActions.Paused ? "▶ Reprendre" : "⏸ Pause", new Vector2(S / 2f - 0.01f - bw / 2f, by), new Vector2(bw, 0.04f),
                () => { Cfg.paused = !Cfg.paused; SaveLive(); }, LiveActions.Paused ? VRUI.On : new Color(0.55f, 0.4f, 0.12f), 0.0024f);
        }

        // ───────────── Tests ─────────────
        void BuildLiveTests()
        {
            float y = S / 2f - 0.12f;
            Picker("Catégorie", ref y, LiveRules.CatNames[_testCat], d => _testCat = Wrap(_testCat + d, LiveRules.CatNames.Length));
            var acts = LiveRules.ActsIn((LiveCat)_testCat);
            int cols = 3;
            float bw = (S - 0.02f - Gap * (cols - 1)) / cols;
            for (int i = 0; i < acts.Count; i++)
            {
                var a = acts[i];
                int cx = i % cols, cy = i / cols;
                VRUI.Button(_root, Short(LiveRules.ActNames[(int)a], 22), new Vector2(-S / 2f + 0.01f + bw / 2f + cx * (bw + Gap), y - cy * 0.036f), new Vector2(bw, 0.032f),
                    () => LiveActions.Test(a, "", LiveRules.UsesCount(a) ? (a == LiveAct.Invasion || a == LiveAct.Horde ? 8 : 5) : 1), Row, 0.0022f);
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
