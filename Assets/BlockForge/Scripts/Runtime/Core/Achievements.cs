using System;
using System.Collections.Generic;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Succès : des objectifs dans tous les domaines du jeu (combat, construction, exploration, pêche, live TikTok…).
    /// Progression sauvegardée ; une bannière dorée s'affiche devant les yeux quand on en débloque un.
    /// Liste complète dans la montre, onglet « Succès ».
    /// </summary>
    public sealed class Achievements : MonoBehaviour
    {
        public sealed class Def
        {
            public string Id, Name, Info, Cat;
            public int Goal;
            public Func<int> Stat;   // null = compteur d'événements (Add)
        }

        public static readonly string[] Cats = { "Combat", "Construction", "Aventure", "Pêche & nature", "Live TikTok" };
        public static readonly List<Def> All = new List<Def>();
        public static Achievements Instance { get; private set; }

        static readonly Dictionary<string, int> _count = new Dictionary<string, int>();
        static readonly HashSet<string> _done = new HashSet<string>();
        static bool _loaded;
        readonly Queue<Def> _toasts = new Queue<Def>();
        float _nextPoll, _toastEnd;
        GameObject _toast;
        float _swimAcc;

        static void D(string cat, string id, string name, string info, int goal, Func<int> stat = null)
            => All.Add(new Def { Cat = cat, Id = id, Name = name, Info = info, Goal = Mathf.Max(1, goal), Stat = stat });

        static Achievements()
        {
            D("Combat", "kill1", "Premier sang", "Vaincre un ennemi", 1, () => Stats.Kills);
            D("Combat", "kill50", "Guerrier", "Vaincre 50 ennemis", 50, () => Stats.Kills);
            D("Combat", "kill500", "Légende du combat", "Vaincre 500 ennemis", 500, () => Stats.Kills);
            D("Combat", "boom10", "Artificier", "Provoquer 10 explosions", 10, () => Stats.Explosions);
            D("Combat", "boom200", "Démolisseur fou", "Provoquer 200 explosions", 200, () => Stats.Explosions);
            D("Combat", "death", "Ça arrive", "Mourir une première fois", 1, () => Stats.Deaths);
            D("Combat", "parry", "Bretteur", "Frapper 100 fois avec une arme blanche", 100);
            D("Combat", "arrow", "Robin des blocs", "Toucher 25 cibles à l'arc", 25);

            D("Construction", "place100", "Maçon", "Poser 100 blocs", 100, () => Stats.BlocksPlaced);
            D("Construction", "place2000", "Architecte", "Poser 2 000 blocs", 2000, () => Stats.BlocksPlaced);
            D("Construction", "break100", "Mineur", "Casser 100 blocs", 100, () => Stats.BlocksBroken);
            D("Construction", "break3000", "Taupe géante", "Casser 3 000 blocs", 3000, () => Stats.BlocksBroken);
            D("Construction", "spawn100", "Collectionneur", "Faire apparaître 100 objets", 100, () => Stats.ItemsSpawned);

            D("Aventure", "time1h", "Habitué", "Jouer une heure", 60, () => (int)(Stats.PlaySeconds / 60f));
            D("Aventure", "time10h", "Accro", "Jouer dix heures", 600, () => (int)(Stats.PlaySeconds / 60f));
            D("Aventure", "sky", "Tête dans les nuages", "Monter à 58 blocs de haut", 1);
            D("Aventure", "grapple", "Homme-araignée du dimanche", "Se tirer 20 fois au grappin", 20);
            D("Aventure", "boomerang", "Retour à l'envoyeur", "Rattraper 10 fois son boomerang", 10);
            D("Aventure", "swim", "Nageur", "Nager 5 minutes", 300);
            D("Aventure", "eat", "Gourmand", "Manger 30 bouchées", 30);
            D("Aventure", "firework", "14 juillet", "Tirer 25 feux d'artifice", 25);
            D("Aventure", "maps", "Globe-trotter", "Visiter toutes les maps", 7);
            D("Combat", "survie", "Survivant", "Atteindre la vague 5 du mode survie", 5);
            D("Combat", "survie10", "Increvable", "Atteindre la vague 10 du mode survie", 10);

            D("Pêche & nature", "peche", "Premier poisson", "Pêcher un poisson", 1);
            D("Pêche & nature", "peche25", "Pêcheur", "Pêcher 25 poissons", 25);
            D("Pêche & nature", "feed", "Ami des bêtes", "Nourrir 10 animaux ou PNJ à la main", 10);
            D("Pêche & nature", "pet", "Câlins", "Caresser 20 fois un animal", 20);

            D("Live TikTok", "gift1", "Premier cadeau", "Recevoir un cadeau en live", 1);
            D("Live TikTok", "gift100", "Star montante", "Recevoir 100 cadeaux en live", 100);
            D("Live TikTok", "coins10k", "Pluie de pièces", "Recevoir 10 000 pièces en live", 10000);
            D("Live TikTok", "likes10k", "Cœur sur toi", "Recevoir 10 000 likes en live", 10000);
            D("Live TikTok", "pets10", "Refuge", "10 familiers adoptés par les spectateurs", 10, () => Live.LivePets.All.Count);
            D("Live TikTok", "boss", "Tueur de boss", "Vaincre un boss du live", 1);
            D("Live TikTok", "vote", "Démocratie", "Faire voter le chat 5 fois", 5);
        }

        public static void Create()
        {
            if (Instance != null) return;
            Load();
            Instance = new GameObject("Succès").AddComponent<Achievements>();
        }

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            foreach (var d in All)
            {
                _count[d.Id] = PlayerPrefs.GetInt("bfa." + d.Id, 0);
                if (PlayerPrefs.GetInt("bfa.u." + d.Id, 0) == 1) _done.Add(d.Id);
            }
        }

        public static Def Find(string id) { foreach (var d in All) if (d.Id == id) return d; return null; }
        public static bool Done(string id) => _done.Contains(id);
        public static int DoneCount => _done.Count;

        public static int Progress(Def d)
        {
            Load();
            if (d.Stat != null) { try { return d.Stat(); } catch { return 0; } }
            _count.TryGetValue(d.Id, out var c); return c;
        }

        /// <summary>Ajoute à un compteur (« peche » compte aussi pour « peche25 » : même préfixe).</summary>
        public static void Add(string id, int n = 1)
        {
            Load();
            foreach (var d in All)
            {
                if (d.Stat != null) continue;
                if (d.Id != id && !(d.Id.StartsWith(id) && char.IsDigit(d.Id[d.Id.Length - 1]) && !char.IsDigit(id[id.Length - 1]))) continue;
                _count.TryGetValue(d.Id, out var c);
                c += n; _count[d.Id] = c;
                PlayerPrefs.SetInt("bfa." + d.Id, c);
                Check(d);
            }
        }

        /// <summary>Fixe un compteur à une valeur (si elle est plus grande).</summary>
        public static void Set(string id, int v)
        {
            Load();
            var d = Find(id); if (d == null) return;
            _count.TryGetValue(id, out var c);
            if (v <= c) return;
            _count[id] = v; PlayerPrefs.SetInt("bfa." + id, v);
            Check(d);
            if (id == "survie") Set("survie10", v);
        }

        static void Check(Def d)
        {
            if (_done.Contains(d.Id) || Progress(d) < d.Goal) return;
            _done.Add(d.Id);
            PlayerPrefs.SetInt("bfa.u." + d.Id, 1);
            PlayerPrefs.Save();
            if (Instance != null) Instance._toasts.Enqueue(d);
        }

        public static void ResetAll()
        {
            foreach (var d in All) { PlayerPrefs.DeleteKey("bfa." + d.Id); PlayerPrefs.DeleteKey("bfa.u." + d.Id); }
            _count.Clear(); _done.Clear();
            foreach (var d in All) _count[d.Id] = 0;
            PlayerPrefs.Save();
        }

        void Update()
        {
            var rig = VRRig.Instance;
            if (rig != null && rig.InWater) { _swimAcc += Time.deltaTime; if (_swimAcc >= 1f) { _swimAcc -= 1f; Add("swim"); } }
            if (Time.unscaledTime > _nextPoll)
            {
                _nextPoll = Time.unscaledTime + 2f;
                if (rig != null && rig.transform.position.y >= 58f) Set("sky", 1);
                int maps = 0;
                for (int i = 0; i < Settings.MapNames.Length; i++) if (PlayerPrefs.GetInt("bfa.map" + i, 0) == 1) maps++;
                var w = Voxel.VoxelWorld.Instance;
                if (w != null && PlayerPrefs.GetInt("bfa.map" + w.CurrentMap, 0) == 0) { PlayerPrefs.SetInt("bfa.map" + w.CurrentMap, 1); maps++; }
                Set("maps", maps);
                foreach (var d in All) if (d.Stat != null) Check(d);
            }
            UpdateToast(rig);
        }

        void UpdateToast(VRRig rig)
        {
            if (_toast != null && Time.unscaledTime > _toastEnd) { Destroy(_toast); _toast = null; }
            if (_toast == null && _toasts.Count > 0 && rig != null)
            {
                var d = _toasts.Dequeue();
                _toast = new GameObject("Bannière succès");
                var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(bg.GetComponent<Collider>());
                bg.transform.SetParent(_toast.transform, false);
                bg.transform.localScale = new Vector3(0.62f, 0.15f, 1f);
                bg.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.12f, 0.09f, 0.03f));
                var edge = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(edge.GetComponent<Collider>());
                edge.transform.SetParent(_toast.transform, false);
                edge.transform.localPosition = new Vector3(0, 0, 0.002f);
                edge.transform.localScale = new Vector3(0.64f, 0.17f, 1f);
                edge.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(0.95f, 0.75f, 0.2f));
                Txt(_toast.transform, "★ SUCCÈS DÉBLOQUÉ ★", new Vector3(0, 0.045f, -0.002f), 0.0022f, new Color(1f, 0.82f, 0.3f));
                Txt(_toast.transform, d.Name, new Vector3(0, 0.005f, -0.002f), 0.0034f, Color.white);
                Txt(_toast.transform, d.Info, new Vector3(0, -0.04f, -0.002f), 0.0019f, new Color(0.85f, 0.85f, 0.85f));
                _toastEnd = Time.unscaledTime + 4.5f;
                Sfx.Play2D("ui/heart", 0.8f, 1.2f);
                Sfx.Play2D("ui/pop", 0.6f, 0.8f);
                XRInput.Left.Haptic(0.4f, 0.15f); XRInput.Right.Haptic(0.4f, 0.15f);
            }
            if (_toast != null && rig != null)
            {
                var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                var target = rig.Head.position + f * 1.1f + Vector3.up * 0.25f;
                float life = _toastEnd - Time.unscaledTime;
                float s = Mathf.Clamp01((4.5f - life) * 6f) * Mathf.Clamp01(life * 3f);
                _toast.transform.position = Vector3.Lerp(_toast.transform.position == Vector3.zero ? target : _toast.transform.position, target, 0.15f);
                _toast.transform.rotation = Quaternion.LookRotation(f);
                _toast.transform.localScale = Vector3.one * Mathf.Max(0.01f, s);
            }
        }

        static void Txt(Transform p, string s, Vector3 pos, float size, Color c)
        {
            var tm = WristDisplay.MakeText(p, "Texte", size, c, TextAnchor.MiddleCenter);
            tm.transform.localPosition = pos;
            tm.alignment = TextAlignment.Center;
            tm.text = s;
        }
    }
}
