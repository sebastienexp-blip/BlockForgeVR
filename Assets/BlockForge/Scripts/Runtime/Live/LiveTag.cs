using BlockForge.Enemies;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>
    /// Plaque au-dessus de ce qu'un spectateur a fait apparaître : sa photo de profil ronde + son pseudo,
    /// toujours tournée vers le joueur, taille constante à l'écran, disparaît à la mort du PNJ / de l'animal.
    /// </summary>
    public sealed class LiveTag : MonoBehaviour
    {
        Transform _follow, _content;
        RagdollEnemy _npc;
        Animal _animal;
        float _height;
        Renderer _photo;
        // Boss : barre de vie
        Transform _hpFill; float _maxHp, _barW; bool _boss, _bossDead; string _label; Viewer _who;

        float _max = 3f;
        /// <summary>max : agrandissement maximal de loin (spectateurs des gradins).</summary>
        public static void Attach(GameObject target, Viewer v, string label, Color c, float max = 3f)
        {
            if (target == null) return;
            var go = new GameObject("Pseudo " + label);
            var t = go.AddComponent<LiveTag>(); t._max = max;
            t._follow = target.transform;
            t._npc = target.GetComponent<RagdollEnemy>();
            t._animal = target.GetComponent<Animal>();
            var b = new Bounds(target.transform.position, Vector3.zero);
            foreach (var r in target.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            t._height = Mathf.Max(0.6f, b.max.y - target.transform.position.y) + 0.3f;
            t._content = new GameObject("Plaque").transform;
            t._content.SetParent(go.transform, false);
            string txt = label.Length > 18 ? label.Substring(0, 17) + "…" : label;
            string title = LivePantheon.TitleOf(v.Id);
            if (!string.IsNullOrEmpty(title)) txt = title + "\n" + txt;
            // Fond arrondi (bandeau) derrière photo + pseudo
            int longest = 0; foreach (var line in txt.Split('\n')) longest = Mathf.Max(longest, line.Length);
            float w = 0.13f + longest * 0.0105f;
            UI.VRUI.Quad(t._content, "Fond", new Vector2(w / 2f - 0.07f, 0f), new Vector2(w, txt.Contains("\n") ? 0.17f : 0.13f), LiveAvatars.Background, 0f);
            UI.VRUI.Quad(t._content, "Liseré", new Vector2(w / 2f - 0.07f, -0.062f), new Vector2(w, 0.008f), c, 0.5f);
            t._photo = UI.VRUI.Quad(t._content, "Photo", new Vector2(-0.005f, 0f), new Vector2(0.11f, 0.11f), Color.white, 1f);
            t._photo.sharedMaterial = LiveAvatars.Get(v, m => { if (t != null && t._photo != null) t._photo.sharedMaterial = m; });
            var tm = UI.VRUI.Label(t._content, txt, new Vector2(0.06f, 0f), 0.0085f, c, TextAnchor.MiddleLeft, 2f);
            if (label.StartsWith("BOSS ") && t._npc != null)
            {
                t._boss = true; t._maxHp = Mathf.Max(1f, t._npc.Health); t._label = label; t._who = v;
                t._barW = Mathf.Max(0.4f, w);
                UI.VRUI.Quad(t._content, "Vie fond", new Vector2(w / 2f - 0.07f, -0.11f), new Vector2(t._barW + 0.01f, 0.045f), new Color(0.05f, 0.02f, 0.02f), 0f);
                t._hpFill = UI.VRUI.Quad(t._content, "Vie", new Vector2(w / 2f - 0.07f, -0.11f), new Vector2(t._barW, 0.035f), new Color(0.9f, 0.12f, 0.1f), 0.5f).transform;
            }
            // centrer la plaque sur le personnage
            t._content.localPosition = new Vector3(-(w / 2f - 0.07f), 0f, 0f);
        }

        void LateUpdate()
        {
            if (_follow == null) { Destroy(gameObject); return; }
            Vector3 p = _npc != null ? _npc.HeadPosition + Vector3.up * 0.5f : _follow.position + Vector3.up * _height;
            transform.position = p;
            var rig = VRRig.Instance;
            if (rig == null) return;
            var d = p - rig.Head.position;
            transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            float dist = d.magnitude;
            transform.localScale = Vector3.one * Mathf.Clamp(dist / (_max > 3f ? 3.2f : 5f), 0.6f, _max) * Mathf.Clamp(LiveRules.Cfg.tagScale, 0.5f, 3f);
            bool alive = (_npc == null || _npc.Alive) && (_animal == null || !_animal.IsDead);
            if (_boss && _hpFill != null)
            {
                float f = Mathf.Clamp01(_npc.Health / _maxHp);
                var s = _hpFill.localScale; s.x = Mathf.Max(0.001f, _barW * f); _hpFill.localScale = s;
                var lp = _hpFill.localPosition; lp.x = (_barW > 0 ? -_barW / 2f + s.x / 2f : 0f) + (_content.localPosition.x < 0 ? -_content.localPosition.x : 0f); _hpFill.localPosition = lp;
                if (!alive && !_bossDead)
                {
                    _bossDead = true;
                    Achievements.Add("boss");
                    LiveFeed.Add(_who, "BOSS VAINCU ! Bravo !", new Color(1f, 0.85f, 0.2f));
                    Sfx.Cheer();
                    for (int i = 0; i < 4; i++) Items.Rocket.Launch(_follow.position + Vector3.up, Vector3.up + Random.insideUnitSphere * 0.4f, Color.HSVToRGB(Random.value, 0.8f, 1f));
                }
            }
            bool show = LiveFeed.Tags && dist < 50f && alive;
            if (_content.gameObject.activeSelf != show) _content.gameObject.SetActive(show);
        }
    }
}
