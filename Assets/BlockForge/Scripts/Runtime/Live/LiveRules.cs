using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace BlockForge.Live
{
    public enum LiveTrigger { Cadeau, Commentaire, Likes, Abonnement, Partage, Arrivee }

    public enum LiveAct
    {
        Zombie, Horde, Boss, Pnj, Allie, Animal, Arme, PluieArmes, Objet,
        Explosion, Meteores, Foudre, PluieTnt, PluieBlocs, Meteo, Nuit, Jour,
        GraviteLune, Ralenti, Propulsion, Soin, Degats, Tour, Mur, Cage,
        FeuArtifice, Remerciement, ToutSupprimer, TousAuSol, Teleportation, Count
    }

    /// <summary>Une règle « déclencheur → action », entièrement réglable dans le jeu (onglet Live de la montre).</summary>
    [Serializable]
    public sealed class LiveRule
    {
        public bool on = true;
        public LiveTrigger trig;
        public string gift = "";        // nom du cadeau (vide = n'importe lequel)
        public int minValue;            // valeur minimale du cadeau (0 = aucune)
        public string word = "";        // mot-clé du commentaire (vide = n'importe quel commentaire)
        public int likeEvery = 100;     // tous les N likes
        public LiveAct act;
        public string what = "";        // précision : nom du PNJ, de l'animal, de l'arme, de la météo, du bloc… (vide = au hasard)
        public int count = 1;
        public float power = 1f;
        public float duration = 15f;
        public bool combo = true;       // multiplier par le nombre de cadeaux envoyés d'un coup
        public int maxCount = 20;
        public float cooldown;          // délai minimal entre deux déclenchements (toutes personnes)
        public float userCooldown;      // délai minimal par spectateur
        public int chance = 100;        // probabilité (%)
        public bool announce = true;    // grand message « Merci … » devant le joueur
        public bool tag = true;         // pseudo du spectateur au-dessus de ce qui apparaît

        [NonSerialized] public float lastFire = -9999f;
        [NonSerialized] public Dictionary<string, float> lastByUser = new Dictionary<string, float>();
        [NonSerialized] public long likeMark;

        public LiveRule Copy() { var r = (LiveRule)MemberwiseClone(); r.lastByUser = new Dictionary<string, float>(); r.lastFire = -9999f; return r; }
    }

    [Serializable]
    public sealed class LiveConfig
    {
        public List<LiveRule> rules = new List<LiveRule>();
        public int feedMode;            // 0 montre, 1 devant les yeux, 2 masqué
        public int feedLines = 9;
        public float feedSize = 1f;
        public bool showLikes, showJoins = true, showGifts = true, showFollows = true;
        public bool alerts = true, tags = true;
        public int maxNpc = 25;
        public int actionsPerSecond = 4;
        public float spawnMin = 4f, spawnMax = 10f;   // distance d'apparition autour du joueur
        public bool paused;
    }

    /// <summary>Moteur de règles : reçoit les événements du live et déclenche les actions configurées.</summary>
    public static class LiveRules
    {
        public static LiveConfig Cfg = new LiveConfig();
        public static readonly List<string> RecentGifts = new List<string>();
        public static readonly List<string> RecentWords = new List<string>();
        static long _likes;
        static string PathFile => System.IO.Path.Combine(Application.persistentDataPath, "live_rules.json");

        /// <summary>Cadeaux TikTok courants (noms envoyés par TikTok, du moins cher au plus cher).</summary>
        public static readonly string[] CommonGifts =
        {
            "Rose", "TikTok", "GG", "Ice Cream Cone", "Heart Me", "Finger Heart", "Friendship Necklace", "Doughnut",
            "Perfume", "Hand Hearts", "Confetti", "Hand Wave", "Cap", "Corgi", "Sunglasses", "Hat and Mustache",
            "Money Gun", "Swan", "Galaxy", "Fireworks", "Train", "Gaming Chair", "Sports Car", "Interstellar",
            "Rosa Nebula", "Lion", "Universe", "TikTok Universe"
        };

        public static readonly string[] PresetWords =
        {
            "!zombie", "!horde", "!boss", "!pnj", "!ami", "!vache", "!animal", "!arme", "!armes", "!boom", "!meteore",
            "!foudre", "!tnt", "!blocs", "!pluie", "!orage", "!neige", "!soleil", "!nuit", "!jour", "!lune", "!ralenti",
            "!saut", "!soin", "!tour", "!mur", "!cage", "!feu", "!ko", "!teleport", "!merci", "bonjour"
        };

        public static readonly string[] TrigNames = { "Cadeau", "Commentaire", "Likes", "Abonnement", "Partage", "Arrivée" };
        public static readonly string[] ActNames =
        {
            "Zombie", "Horde de zombies", "Boss géant", "PNJ", "Allié", "Animal", "Arme dans la main", "Pluie d'armes", "Objet",
            "Explosion", "Pluie de météores", "Foudre", "Pluie de TNT", "Pluie de blocs", "Météo", "Nuit", "Jour",
            "Gravité lunaire", "Ralenti", "Propulsion", "Soin", "Dégâts au joueur", "Tour de blocs", "Mur de blocs", "Cage",
            "Feu d'artifice", "Remerciement", "Tout supprimer", "Tout le monde au sol", "Téléportation"
        };

        /// <summary>Paramètres utiles pour chaque action (affichage de l'éditeur).</summary>
        public static bool UsesCount(LiveAct a) => a == LiveAct.Zombie || a == LiveAct.Horde || a == LiveAct.Pnj || a == LiveAct.Allie || a == LiveAct.Animal
            || a == LiveAct.PluieArmes || a == LiveAct.Objet || a == LiveAct.Meteores || a == LiveAct.Foudre || a == LiveAct.PluieTnt || a == LiveAct.PluieBlocs
            || a == LiveAct.FeuArtifice || a == LiveAct.Boss || a == LiveAct.Explosion;
        public static bool UsesPower(LiveAct a) => a == LiveAct.Boss || a == LiveAct.Explosion || a == LiveAct.Meteores || a == LiveAct.Foudre || a == LiveAct.Propulsion
            || a == LiveAct.Soin || a == LiveAct.Degats || a == LiveAct.Tour || a == LiveAct.Mur || a == LiveAct.TousAuSol || a == LiveAct.PluieTnt;
        public static bool UsesDuration(LiveAct a) => a == LiveAct.GraviteLune || a == LiveAct.Ralenti || a == LiveAct.Meteo;
        public static bool UsesWhat(LiveAct a) => a == LiveAct.Pnj || a == LiveAct.Allie || a == LiveAct.Animal || a == LiveAct.Arme || a == LiveAct.PluieArmes
            || a == LiveAct.Objet || a == LiveAct.Meteo || a == LiveAct.PluieBlocs || a == LiveAct.Tour || a == LiveAct.Mur || a == LiveAct.Cage;

        // ───────────── sauvegarde ─────────────
        public static void Load()
        {
            try
            {
                if (File.Exists(PathFile))
                {
                    var c = JsonUtility.FromJson<LiveConfig>(File.ReadAllText(PathFile));
                    if (c != null && c.rules != null) { Cfg = c; foreach (var r in Cfg.rules) r.lastByUser = new Dictionary<string, float>(); ApplyDisplay(); return; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Live] Règles illisibles : " + e.Message); }
            Cfg = Defaults();
            ApplyDisplay();
        }

        public static void Save()
        {
            try { File.WriteAllText(PathFile, JsonUtility.ToJson(Cfg, true)); }
            catch (Exception e) { Debug.LogWarning("[Live] Sauvegarde impossible : " + e.Message); }
            ApplyDisplay();
        }

        public static void ResetDefaults() { Cfg = Defaults(); Save(); }

        public static void ApplyDisplay()
        {
            LiveFeed.Mode = Cfg.feedMode; LiveFeed.MaxLines = Mathf.Clamp(Cfg.feedLines, 3, 16); LiveFeed.Size = Mathf.Clamp(Cfg.feedSize, 0.6f, 2f);
            LiveFeed.ShowLikes = Cfg.showLikes; LiveFeed.ShowJoins = Cfg.showJoins; LiveFeed.ShowGifts = Cfg.showGifts; LiveFeed.ShowFollows = Cfg.showFollows;
            LiveFeed.Alerts = Cfg.alerts; LiveFeed.Tags = Cfg.tags;
            LiveActions.Paused = Cfg.paused; LiveActions.MaxNpc = Cfg.maxNpc;
            LiveFeed.Version++;
        }

        static LiveRule G(string gift, LiveAct a, int count = 1, string what = "", float power = 1f, bool combo = true)
            => new LiveRule { trig = LiveTrigger.Cadeau, gift = gift, act = a, count = count, what = what, power = power, combo = combo };
        static LiveRule C(string word, LiveAct a, int count = 1, string what = "", float userCd = 20f, float cd = 3f)
            => new LiveRule { trig = LiveTrigger.Commentaire, word = word, act = a, count = count, what = what, userCooldown = userCd, cooldown = cd, announce = false };

        public static LiveConfig Defaults()
        {
            var c = new LiveConfig();
            var r = c.rules;
            r.Add(G("Rose", LiveAct.Zombie));
            r.Add(G("TikTok", LiveAct.FeuArtifice, 3));
            r.Add(G("GG", LiveAct.Foudre, 1));
            r.Add(G("Ice Cream Cone", LiveAct.Animal, 1));
            r.Add(G("Heart Me", LiveAct.Soin, 1, "", 1f, false));
            r.Add(G("Finger Heart", LiveAct.Horde, 5, "", 1f, false));
            r.Add(G("Doughnut", LiveAct.PluieArmes, 6, "", 1f, false));
            r.Add(G("Perfume", LiveAct.Meteores, 8, "", 1f, false));
            r.Add(G("Hand Hearts", LiveAct.Boss, 1, "", 1.5f, false));
            r.Add(G("Confetti", LiveAct.PluieTnt, 6, "", 1f, false));
            r.Add(G("Corgi", LiveAct.Allie, 2, "Chevalier", 1f, false));
            r.Add(G("Money Gun", LiveAct.Explosion, 3, "", 2f, false));
            r.Add(G("Galaxy", LiveAct.GraviteLune, 1, "", 1f, false));
            r.Add(G("Fireworks", LiveAct.FeuArtifice, 12, "", 1f, false));
            r.Add(G("Lion", LiveAct.Horde, 20, "", 1f, false));
            r.Add(G("Universe", LiveAct.Meteores, 40, "", 2f, false));
            r.Add(G("", LiveAct.Remerciement, 1, "", 1f, false)); // tout cadeau sans règle : merci
            r[r.Count - 1].minValue = 0;
            r.Add(C("!zombie", LiveAct.Zombie));
            r.Add(C("!vache", LiveAct.Animal, 1, "Vache"));
            r.Add(C("!animal", LiveAct.Animal));
            r.Add(C("!pnj", LiveAct.Pnj));
            r.Add(C("!boom", LiveAct.Explosion, 1, "", 45f, 8f));
            r.Add(C("!foudre", LiveAct.Foudre, 1, "", 45f, 8f));
            r.Add(C("!pluie", LiveAct.Meteo, 1, "Pluie", 60f, 30f));
            r.Add(C("!soleil", LiveAct.Meteo, 1, "Ensoleillé", 60f, 30f));
            r.Add(C("!nuit", LiveAct.Nuit, 1, "", 60f, 30f));
            r.Add(C("!jour", LiveAct.Jour, 1, "", 60f, 30f));
            r.Add(C("!saut", LiveAct.Propulsion, 1, "", 60f, 15f));
            r.Add(C("!blocs", LiveAct.PluieBlocs, 5, "", 30f, 5f));
            r.Add(new LiveRule { trig = LiveTrigger.Likes, likeEvery = 200, act = LiveAct.Zombie, count = 2, announce = false, tag = false });
            r.Add(new LiveRule { trig = LiveTrigger.Likes, likeEvery = 1000, act = LiveAct.FeuArtifice, count = 6, announce = true, tag = false });
            r.Add(new LiveRule { trig = LiveTrigger.Abonnement, act = LiveAct.Allie, what = "Chevalier", count = 1 });
            r.Add(new LiveRule { trig = LiveTrigger.Partage, act = LiveAct.FeuArtifice, count = 2 });
            r.Add(new LiveRule { on = false, trig = LiveTrigger.Arrivee, act = LiveAct.Pnj, count = 1, announce = false, userCooldown = 600f });
            return c;
        }

        // ───────────── texte ─────────────
        public static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (var ch in d) if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Trim();
        }

        public static string Describe(LiveRule r)
        {
            string t;
            switch (r.trig)
            {
                case LiveTrigger.Cadeau: t = string.IsNullOrEmpty(r.gift) ? "Tout cadeau" + (r.minValue > 0 ? " ≥" + r.minValue : "") : r.gift; break;
                case LiveTrigger.Commentaire: t = string.IsNullOrEmpty(r.word) ? "Tout commentaire" : "« " + r.word + " »"; break;
                case LiveTrigger.Likes: t = r.likeEvery + " likes"; break;
                default: t = TrigNames[(int)r.trig]; break;
            }
            string a = ActNames[(int)r.act];
            if (UsesWhat(r.act) && !string.IsNullOrEmpty(r.what)) a += " (" + r.what + ")";
            if (UsesCount(r.act) && r.count > 1) a += " x" + r.count;
            return t + "  →  " + a;
        }

        // ───────────── moteur ─────────────
        public static void Handle(LiveMsg m)
        {
            string who = string.IsNullOrEmpty(m.n) ? m.u : m.n;
            string uid = string.IsNullOrEmpty(m.u) ? who : m.u;
            switch (m.t)
            {
                case "gift":
                    Remember(RecentGifts, m.g, 24);
                    FireMatching(r => r.trig == LiveTrigger.Cadeau && GiftMatches(r, m), who, uid, Mathf.Max(1, m.c), "pour " + m.g + (m.c > 1 ? " x" + m.c : ""), true);
                    break;
                case "chat":
                    var words = Norm(m.m).Split(new[] { ' ', ',', '.', '?' }, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length > 0 && words[0].StartsWith("!")) Remember(RecentWords, words[0], 24);
                    FireMatching(r => r.trig == LiveTrigger.Commentaire && WordMatches(r, m.m), who, uid, 1, "", false);
                    break;
                case "like":
                    long before = _likes;
                    _likes = Math.Max(_likes + Math.Max(1, m.c), m.total);
                    foreach (var r in Cfg.rules)
                    {
                        if (!r.on || r.trig != LiveTrigger.Likes || r.likeEvery <= 0) continue;
                        long steps = _likes / r.likeEvery - before / r.likeEvery;
                        for (int k = 0; k < Math.Min(steps, 5); k++) TryFire(r, who, uid, 1, "pour les " + (_likes / r.likeEvery * r.likeEvery) + " likes", false);
                    }
                    break;
                case "follow": FireMatching(r => r.trig == LiveTrigger.Abonnement, who, uid, 1, "pour l'abonnement", false); break;
                case "share": FireMatching(r => r.trig == LiveTrigger.Partage, who, uid, 1, "pour le partage", false); break;
                case "join": FireMatching(r => r.trig == LiveTrigger.Arrivee, who, uid, 1, "", false); break;
            }
        }

        static void Remember(List<string> list, string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return;
            list.Remove(s); list.Insert(0, s);
            while (list.Count > max) list.RemoveAt(list.Count - 1);
        }

        static bool GiftMatches(LiveRule r, LiveMsg m)
        {
            if (string.IsNullOrEmpty(r.gift)) return r.minValue <= 0 || m.d >= r.minValue;
            return Norm(r.gift) == Norm(m.g);
        }

        static bool WordMatches(LiveRule r, string comment)
        {
            if (string.IsNullOrEmpty(r.word)) return true;
            var c = " " + Norm(comment) + " ";
            var w = Norm(r.word);
            if (w.StartsWith("!")) return c.Contains(" " + w + " ") || c.Contains(" " + w);   // commande
            return c.Contains(w);
        }

        /// <summary>Déclenche les règles qui correspondent ; un cadeau sans règle spécifique utilise les règles « tout cadeau ».</summary>
        static void FireMatching(Func<LiveRule, bool> match, string who, string uid, int mult, string why, bool gift)
        {
            bool specific = false;
            if (gift)
                foreach (var r in Cfg.rules) if (r.on && match(r) && !string.IsNullOrEmpty(r.gift)) { specific = true; break; }
            foreach (var r in Cfg.rules)
            {
                if (!r.on || !match(r)) continue;
                if (gift && specific && string.IsNullOrEmpty(r.gift) && r.act == LiveAct.Remerciement) continue;
                TryFire(r, who, uid, mult, why, gift);
            }
        }

        static void TryFire(LiveRule r, string who, string uid, int mult, string why, bool gift)
        {
            float now = Time.unscaledTime;
            if (r.cooldown > 0f && now - r.lastFire < r.cooldown) return;
            if (r.userCooldown > 0f && r.lastByUser.TryGetValue(uid ?? "", out var lu) && now - lu < r.userCooldown) return;
            if (r.chance < 100 && UnityEngine.Random.Range(0, 100) >= r.chance) return;
            r.lastFire = now;
            r.lastByUser[uid ?? ""] = now;
            if (r.lastByUser.Count > 2000) r.lastByUser.Clear();
            int n = Mathf.Max(1, r.count) * (r.combo && gift ? Mathf.Max(1, mult) : 1);
            n = Mathf.Min(n, Mathf.Max(1, r.maxCount));
            LiveActions.Enqueue(r, who, n, why);
        }
    }
}
