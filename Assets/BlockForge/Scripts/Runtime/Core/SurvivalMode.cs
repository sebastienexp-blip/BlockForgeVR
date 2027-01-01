using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Mode survie : des vagues d'ennemis de plus en plus nombreuses et variées (zombies, bandits, squelettes archers,
    /// un golem boss toutes les 5 vagues). Une caisse de récompense tombe du ciel entre deux vagues.
    /// Score et meilleure vague sauvegardés. Lancement : montre → onglet Joueur → « Mode survie ».
    /// </summary>
    public sealed class SurvivalMode : MonoBehaviour
    {
        public static SurvivalMode Instance { get; private set; }
        public static bool Running => Instance != null && Instance._running;
        public static int Wave => Instance != null ? Instance._wave : 0;
        public static int Score => Instance != null ? Instance._score : 0;
        public static int BestWave => PlayerPrefs.GetInt("bf_surv_best", 0);
        public static int BestScore => PlayerPrefs.GetInt("bf_surv_bestscore", 0);

        bool _running;
        int _wave, _score, _deaths0, _toSpawn;
        float _breakUntil, _nextSpawn;
        readonly List<RagdollEnemy> _alive = new List<RagdollEnemy>();
        TextMesh _hud;
        Transform _hudRoot;

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Mode survie").AddComponent<SurvivalMode>();
        }

        public static void Toggle() { if (Instance == null) Create(); if (Running) Instance.Stop(false); else Instance.Begin(); }

        void Begin()
        {
            _running = true; _wave = 0; _score = 0; _deaths0 = Stats.Deaths;
            _alive.Clear();
            VRRig.Instance?.Heal();
            _breakUntil = Time.time + 5f;
            Banner("MODE SURVIE", "Tiens bon le plus longtemps possible !");
            Sfx.Play2D("power/summon", 0.7f, 0.8f);
        }

        void Stop(bool died)
        {
            _running = false;
            foreach (var e in _alive) if (e != null && e.Alive) { FX.Poof(e.HeadPosition, Color.gray, 10); Destroy(e.gameObject); }
            _alive.Clear();
            if (_wave > BestWave) PlayerPrefs.SetInt("bf_surv_best", _wave);
            if (_score > BestScore) PlayerPrefs.SetInt("bf_surv_bestscore", _score);
            PlayerPrefs.Save();
            Banner(died ? "PARTIE TERMINÉE" : "SURVIE ARRÊTÉE", "Vague " + _wave + "  ·  " + _score + " points  ·  record : vague " + BestWave);
        }

        void StartWave()
        {
            _wave++;
            _toSpawn = 3 + _wave * 2;
            _nextSpawn = Time.time + 0.5f;
            Banner("VAGUE " + _wave, _wave % 5 == 0 ? "Un GOLEM arrive !" : _toSpawn + " ennemis");
            Sfx.Play2D("ambience/thunder", 0.5f, 1.2f);
            Achievements.Set("survie", _wave);
        }

        void Update()
        {
            UpdateHud();
            if (!_running) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            if (Stats.Deaths > _deaths0) { Stop(true); return; }
            _alive.RemoveAll(e => e == null || !e.Alive);
            if (_breakUntil > 0f)
            {
                if (Time.time >= _breakUntil) { _breakUntil = 0f; StartWave(); }
                return;
            }
            if (_toSpawn > 0 && Time.time >= _nextSpawn && _alive.Count < 14)
            {
                _nextSpawn = Time.time + Mathf.Max(0.35f, 1.4f - _wave * 0.08f);
                _toSpawn--;
                string k = "Zombie";
                float r = Random.value;
                if (_wave >= 3 && r < 0.25f) k = "Bandit";
                else if (_wave >= 4 && r < 0.4f) k = "Squelette";
                if (_toSpawn == 0 && _wave % 5 == 0) k = "Golem";
                var p = SpawnPoint(rig);
                var e = Live.LiveActions.SpawnEnemy(k, p);
                if (e != null)
                {
                    if (k == "Golem") e.SetHealth(e.Health * (1.5f + _wave * 0.15f));
                    _alive.Add(e);
                    FX.Poof(p + Vector3.up, new Color(0.35f, 0.3f, 0.3f), 14);
                }
            }
            else if (_toSpawn == 0 && _alive.Count == 0)
            {
                // vague terminée
                _score += 50 * _wave;
                Banner("VAGUE " + _wave + " TERMINÉE", "+" + (50 * _wave) + " points  ·  une caisse de récompense tombe !");
                Sfx.Cheer();
                DropReward(rig);
                rig.HealBy(35f);
                _breakUntil = Time.time + 9f;
            }
        }

        /// <summary>Un ennemi du mode survie vient de mourir (appelé à chaque vaincu).</summary>
        public static void OnKill() { if (Running) Instance._score += 10 + Instance._wave * 2; }

        static Vector3 SpawnPoint(VRRig rig)
        {
            var c = rig.transform.position;
            var w = VoxelWorld.Instance;
            for (int i = 0; i < 8; i++)
            {
                var p = c + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(12f, 20f);
                p.x = Mathf.Clamp(p.x, 2f, VoxelWorld.SizeX - 2f); p.z = Mathf.Clamp(p.z, 2f, VoxelWorld.SizeZ - 2f);
                if (w == null) return p;
                var f = w.FeetAt(p + Vector3.up * 2f, c.y, 3);
                if (!w.IsWater(f + Vector3.up * 0.5f)) return f;
            }
            return c + rig.Head.forward * 10f;
        }

        static void DropReward(VRRig rig)
        {
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var p = rig.transform.position + f * 2.5f + Vector3.up * 8f;
            var pool = new[] { ItemKind.RKatana, ItemKind.RBattleAxe, ItemKind.RShotgun, ItemKind.RRifle, ItemKind.RSpear, ItemKind.Grapple, ItemKind.FireworkLauncher, ItemKind.Bread, ItemKind.Apple, ItemKind.Salmon, ItemKind.Tnt, ItemKind.RBow };
            for (int i = 0; i < 3; i++)
            {
                var go = ItemFactory.Spawn(pool[Random.Range(0, pool.Length)], p + Random.insideUnitSphere * 0.6f, Random.rotation);
                Stats.ItemsSpawned++;
            }
            FX.Poof(p, new Color(1f, 0.85f, 0.3f), 20);
        }

        // ───────── Affichage ─────────
        void Banner(string title, string sub)
        {
            Live.LiveFeed.Add(new Live.Viewer("Survie", "survie", ""), title + " — " + sub, new Color(1f, 0.55f, 0.3f));
            _bannerTitle = title; _bannerSub = sub; _bannerUntil = Time.time + 3.5f;
        }
        string _bannerTitle, _bannerSub; float _bannerUntil;

        void UpdateHud()
        {
            var rig = VRRig.Instance;
            bool show = rig != null && (_running || Time.time < _bannerUntil);
            if (_hudRoot == null)
            {
                if (!show) return;
                _hudRoot = new GameObject("HUD survie").transform;
                _hud = Player.WristDisplay.MakeText(_hudRoot, "Texte", 0.0045f, Color.white, TextAnchor.MiddleCenter);
                _hud.alignment = TextAlignment.Center;
            }
            _hudRoot.gameObject.SetActive(show);
            if (!show) return;
            var head = rig.Head;
            _hudRoot.position = head.position + head.forward * 1.5f + head.up * 0.42f;
            _hudRoot.rotation = Quaternion.LookRotation(head.forward, head.up);
            bool banner = Time.time < _bannerUntil;
            if (banner) { _hud.characterSize = 0.007f; _hud.text = _bannerTitle + "\n<size=40>" + _bannerSub + "</size>"; _hud.color = new Color(1f, 0.8f, 0.35f); }
            else
            {
                _hud.characterSize = 0.0035f;
                int left = _toSpawn + _alive.Count;
                _hud.text = _breakUntil > 0f ? "Vague " + (_wave + 1) + " dans " + Mathf.CeilToInt(_breakUntil - Time.time) + " s   ·   " + _score + " pts"
                                             : "VAGUE " + _wave + "   ·   " + left + " ennemis   ·   " + _score + " pts";
                _hud.color = Color.white;
            }
        }
    }
}
