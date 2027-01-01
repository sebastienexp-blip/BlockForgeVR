using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Bande originale (composée pour le jeu) : exploration, nuit, espace, planètes, combat. Le morceau change tout seul
    /// selon ce qui se passe, avec des fondus, et laisse des moments de silence pendant l'exploration.
    /// </summary>
    public sealed class Music : MonoBehaviour
    {
        AudioSource _a, _b; string _cur = ""; float _next, _fightUntil, _fightT, _quietUntil, _playUntil, _duck = 1f; bool _ready;
        public static string Current => _i != null ? _i._cur : ""; static Music _i;
        public static void Create() { if (_i == null) _i = new GameObject("Musique").AddComponent<Music>(); }

        void Start() { _a = Src(); _b = Src(); _next = Time.unscaledTime + 4f; }
        AudioSource Src() { var s = gameObject.AddComponent<AudioSource>(); s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f; s.priority = 10; return s; }

        string Want(VRRig rig)
        {
            var w = VoxelWorld.Instance; if (w == null) return "";
            // combat : mode survie, pirates, ou ennemis hostiles tout près pendant plus de deux secondes
            int foes = 0; foreach (var e in Enemies.RagdollEnemy.All) if (e != null && e.Alive && e.IsHostile && (e.HeadPosition - rig.Head.position).sqrMagnitude < 15f * 15f) foes++;
            bool fight = SurvivalMode.Running || Cosmos.Pirate.Count > 0 || (foes >= 2 && Settings.EnemiesAttack);
            _fightT = fight ? _fightT + 0.5f : 0f; if (_fightT >= 2f) _fightUntil = Time.time + 7f;
            if (Time.time < _fightUntil) return "combat";
            if (EnvironmentController.Space > 0.55f) return "espace";
            if (w.IsPlanet) return "planete";
            return EnvironmentController.Night > 0.62f ? "nuit" : "exploration";
        }

        void Update()
        {
            var rig = VRRig.Instance; if (rig == null || _a == null) return; float dt = Time.unscaledDeltaTime, vol = Settings.MusicVolume;
            if (Time.unscaledTime > _next)
            {
                _next = Time.unscaledTime + 0.5f; string want = vol > 0.005f ? Want(rig) : "";
                bool calm = want == "exploration" || want == "nuit" || want == "planete";
                if (calm && want == _cur && Time.time > _playUntil) { _quietUntil = Time.time + Random.Range(45f, 100f); want = ""; }
                else if (calm && Time.time < _quietUntil) want = "";
                if (want != _cur)
                {
                    _cur = want; var t = _a; _a = _b; _b = t;      // _a = nouveau morceau, _b = l'ancien qui s'éteint
                    if (want != "") { var c = Resources.Load<AudioClip>("Music/" + want); if (c != null) { _a.clip = c; _a.time = 0f; _a.volume = 0f; _a.Play(); _playUntil = Time.time + c.length * 2f - 6f; } } else { _a.Stop(); _a.clip = null; }
                }
            }
            bool hush = rig.HeadUnderwater; _duck = Mathf.MoveTowards(_duck, hush ? 0.45f : 1f, dt);
            float up = _cur == "combat" ? 1.2f : 0.35f; if (_a.clip != null) _a.volume = Mathf.MoveTowards(_a.volume, vol * _duck * (_cur == "combat" ? 0.9f : 0.75f), dt * up * Mathf.Max(0.2f, vol));
            if (_b.isPlaying) { _b.volume = Mathf.MoveTowards(_b.volume, 0f, dt * 0.45f * Mathf.Max(0.2f, vol)); if (_b.volume <= 0.001f) { _b.Stop(); _b.clip = null; } }
        }
    }
}
