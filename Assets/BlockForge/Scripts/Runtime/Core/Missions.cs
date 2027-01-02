using System;
using System.Collections.Generic;
using BlockForge.UI;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Missions : une aventure qui fait découvrir tout le jeu, étape par étape, et trois missions du jour tirées au sort.
    /// Chaque mission rapporte des crédits (◆) à dépenser à la station orbitale. Affichées dans la montre, onglet Succès.
    /// </summary>
    public sealed class Missions : MonoBehaviour
    {
        public sealed class M { public string Ev, Title, Info; public int Goal, Pay; public Func<int> Stat; }
        static M N(string ev, string t, string i, int g, int p, Func<int> s = null) => new M { Ev = ev, Title = t, Info = i, Goal = g, Pay = p, Stat = s };

        public static readonly M[] Story =
        {
            N("fly", "Premier envol", "Appuie deux fois sur A pour t'envoler", 1, 30),
            N("space", "Vers les étoiles", "Monte en volant jusqu'à l'espace", 1, 60),
            N("asteroid", "Mineur de l'espace", "Détruis 3 astéroïdes (armes, pouvoirs ou vaisseau)", 3, 80),
            N("station", "Escale en orbite", "Pose-toi dans la station orbitale (montre → Espace)", 1, 80),
            N("buy", "Équipe-toi", "Achète quelque chose à la station", 1, 50),
            N("moon", "Un petit pas", "Marche sur la Lune", 1, 100),
            N("ship", "Aux commandes", "Appelle ton vaisseau et monte à bord", 1, 60),
            N("pirate", "Chasseur de pirates", "Abats 3 vaisseaux pirates", 3, 120),
            N("planet", "Explorateur", "Découvre 3 nouvelles planètes", 3, 150),
            N("pet", "Ami des bêtes", "Caresse 5 fois une créature", 5, 60),
            N("wreck", "Signal de détresse", "Suis un rayon rouge sur une planète et fouille l'épave", 1, 90),
            N("guardian", "Le temple ancien", "Suis un rayon violet sur une planète, descends et vaincs le gardien", 1, 250),
            N("peche", "Partie de pêche", "Attrape 5 poissons", 5, 80),
            N("warp", "Hyperespace", "Saute vers un autre système solaire", 1, 200),
            N("survie", "Tiens bon", "Atteins la vague 5 du mode survie", 5, 150),
            N("crystal", "Chasse aux cristaux", "Détruis 5 astéroïdes à cristaux", 5, 200),
            N("planet", "Cartographe", "Découvre 10 nouvelles planètes", 10, 400),
            N("pirate", "Terreur des pirates", "Abats 25 vaisseaux pirates", 25, 500),
            N("speeder", "Le Frelon", "Appelle la moto volante (montre → Espace) et enfourche-la", 1, 60),
            N("parade", "Escrimeur", "Pare 10 attaques avec ton arme ou ton bouclier", 10, 150),
            N("guardian", "Chasseur de gardiens", "Vaincs 3 gardiens anciens", 3, 500),
        };
        static readonly M[] Pool =
        {
            N("kill", "Bagarre", "Vaincs 10 ennemis", 10, 60, () => Stats.Kills), N("place", "Bâtisseur", "Pose 60 blocs", 60, 40, () => Stats.BlocksPlaced), N("break", "Terrassier", "Casse 80 blocs", 80, 40, () => Stats.BlocksBroken), N("boom", "Boum !", "Provoque 5 explosions", 5, 40, () => Stats.Explosions),
            N("peche", "Pêche du jour", "Attrape 4 poissons", 4, 50), N("asteroid", "Cailloux de l'espace", "Détruis 6 astéroïdes", 6, 80), N("pirate", "Police galactique", "Abats 3 pirates", 3, 90), N("planet", "Terre inconnue", "Découvre une nouvelle planète", 1, 80),
            N("pet", "Câlins", "Caresse 5 fois un animal", 5, 30), N("firework", "Artificier", "Tire 5 feux d'artifice", 5, 30), N("boomerang", "Aller-retour", "Rattrape 3 fois ton boomerang", 3, 30), N("grapple", "Voltige", "Tire-toi 5 fois au grappin", 5, 40), N("survie", "Trois vagues", "Atteins la vague 3 du mode survie", 3, 70), N("eat", "Petite faim", "Mange 5 bouchées", 5, 30),
            N("parade", "Fine lame", "Pare 5 attaques", 5, 50), N("bones", "Coups durs", "Brise 5 os en combat", 5, 40, () => Stats.Bones), N("speeder", "Balade", "Fais un tour en moto volante", 1, 30),
        };

        static int _step, _prog, _base, _day; static readonly int[] _pick = new int[3], _dp = new int[3], _db = new int[3]; static bool _loaded; static Missions _inst; float _next;

        public static void Create() { if (_inst == null) { Load(); _inst = new GameObject("Missions").AddComponent<Missions>(); } }

        static void Load()
        {
            if (_loaded) return; _loaded = true; _step = PlayerPrefs.GetInt("bfm.step", 0); _prog = PlayerPrefs.GetInt("bfm.p", 0); _base = PlayerPrefs.GetInt("bfm.b", 0); _day = PlayerPrefs.GetInt("bfm.day", 0);
            for (int i = 0; i < 3; i++) { _pick[i] = PlayerPrefs.GetInt("bfm.k" + i, 0); _dp[i] = PlayerPrefs.GetInt("bfm.dp" + i, 0); _db[i] = PlayerPrefs.GetInt("bfm.db" + i, 0); } NewDay();
        }
        static void Save() { PlayerPrefs.SetInt("bfm.step", _step); PlayerPrefs.SetInt("bfm.p", _prog); PlayerPrefs.SetInt("bfm.b", _base); PlayerPrefs.SetInt("bfm.day", _day); for (int i = 0; i < 3; i++) { PlayerPrefs.SetInt("bfm.k" + i, _pick[i]); PlayerPrefs.SetInt("bfm.dp" + i, _dp[i]); PlayerPrefs.SetInt("bfm.db" + i, _db[i]); } }

        static void NewDay()
        {
            var n = DateTime.Now; int day = n.Year * 10000 + n.Month * 100 + n.Day; if (day == _day) return; _day = day; var rng = new System.Random(day); var l = new List<int>(); for (int i = 0; i < Pool.Length; i++) l.Add(i);
            for (int i = 0; i < 3; i++) { int k = rng.Next(l.Count); _pick[i] = l[k]; l.RemoveAt(k); _dp[i] = 0; var m = Pool[_pick[i]]; _db[i] = m.Stat != null ? m.Stat() : 0; } Save();
        }

        public static M Current { get { Load(); return _step < Story.Length ? Story[_step] : null; } }
        public static int Step { get { Load(); return _step; } }
        public static int Progress => Current == null ? 0 : Mathf.Min(_prog, Current.Goal);
        public static M Daily(int i, out int prog, out bool done) { Load(); var m = Pool[Mathf.Clamp(_pick[i], 0, Pool.Length - 1)]; done = _dp[i] < 0; prog = done ? m.Goal : Mathf.Min(_dp[i], m.Goal); return m; }

        /// <summary>Quelque chose s'est passé (même identifiant que les succès). max : la valeur est un palier, pas un ajout.</summary>
        public static void Event(string ev, int n = 1, bool max = false)
        {
            if (!_loaded) return; bool ch = false; var c = Current;
            if (c != null && c.Ev == ev) { int p = max ? Mathf.Max(_prog, n) : _prog + n; if (p != _prog) { _prog = p; ch = true; } if (_prog >= c.Goal) Finish(c, true); }
            for (int i = 0; i < 3; i++) { var m = Pool[_pick[i]]; if (_dp[i] < 0 || m.Ev != ev || m.Stat != null) continue; int p = max ? Mathf.Max(_dp[i], n) : _dp[i] + n; if (p != _dp[i]) { _dp[i] = p; ch = true; } if (_dp[i] >= m.Goal) { _dp[i] = -1; Finish(m, false); } }
            if (ch) Save();
        }

        static void Finish(M m, bool story)
        {
            if (story) { _step++; _prog = 0; }
            Save(); Credits.Add(m.Pay); var nx = story ? Current : null;
            Toast.Show(story ? "MISSION ACCOMPLIE" : "MISSION DU JOUR", m.Title + "   +" + m.Pay + " ◆", nx != null ? "Suivante : " + nx.Title + "\n" + nx.Info : m.Info, new Color(0.45f, 0.95f, 0.75f), 5.5f, "✓", "ui/mission");
        }

        void Update()
        {
            if (Time.unscaledTime < _next) return; _next = Time.unscaledTime + 1f; NewDay();
            if (Time.timeSinceLevelLoad > 8f && PlayerPrefs.GetInt("bf_news", 0) < 30 && !GameMenu.AnyOpen)
            {
                PlayerPrefs.SetInt("bf_news", 30);
                Toast.Show("NOUVEAU", "Duels, os brisés et moto volante", "Montre → Espace → Moto volante : enfourche le « Frelon » avec A\nCombat : pare les coups, frappe du tranchant, tords un bras ou une nuque\nArène : les spectateurs du live ont leur place dans les gradins", new Color(0.45f, 0.8f, 1f), 13f, "✦", "ui/discover");
            }
            for (int i = 0; i < 3; i++) { var m = Pool[_pick[i]]; if (_dp[i] < 0 || m.Stat == null) continue; int p = m.Stat() - _db[i]; if (p < 0) { _db[i] = m.Stat(); p = 0; } if (p != _dp[i]) _dp[i] = p; if (p >= m.Goal) { _dp[i] = -1; Finish(m, false); } }
        }
    }
}
