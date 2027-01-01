using System.Collections.Generic;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>
    /// Bannières du jeu (succès, découverte d'une planète, zones, vagues…) : un panneau arrondi qui glisse devant le
    /// regard, avec une icône, un titre, un texte et un liseré de couleur. Une seule à la fois, les autres attendent.
    /// </summary>
    public sealed class Toast : MonoBehaviour
    {
        struct Msg { public string Icon, Over, Title, Sub; public Color C; public float Dur; public string Sound; }
        static Toast _inst;
        readonly Queue<Msg> _q = new Queue<Msg>();
        Transform _root; float _t, _dur; Msg _m; Vector3 _pos; bool _placed; TextMesh _title; 

        public static void Show(string over, string title, string sub, Color c, float seconds = 4.5f, string icon = "★", string sound = "ui/open")
        {
            if (_inst == null) _inst = new GameObject("Bannières").AddComponent<Toast>();
            if (_inst._q.Count > 6) return;
            _inst._q.Enqueue(new Msg { Icon = icon, Over = over, Title = title, Sub = sub, C = c, Dur = seconds, Sound = sound });
        }

        public static void Clear() { if (_inst == null) return; _inst._q.Clear(); _inst._t = _inst._dur; }

        void Build()
        {
            _root = new GameObject("Bannière").transform;
            _root.SetParent(transform, false);
            int lines = string.IsNullOrEmpty(_m.Sub) ? 0 : _m.Sub.Split('\n').Length;
            int longest = Mathf.Max(_m.Title.Length * 2, _m.Over.Length + 4);
            foreach (var l in (_m.Sub ?? "").Split('\n')) longest = Mathf.Max(longest, Mathf.RoundToInt(l.Length * 1.12f));
            float w = Mathf.Clamp(0.24f + longest * 0.0112f, 0.62f, 1.25f), h = 0.175f + lines * 0.036f;
            VRUI.Quad(_root, "Liseré", Vector2.zero, new Vector2(w + 0.012f, h + 0.012f), _m.C, -1.5f);
            VRUI.Quad(_root, "Fond", Vector2.zero, new Vector2(w, h), new Color(0.045f, 0.05f, 0.075f), 0f);
            VRUI.Quad(_root, "Pastille", new Vector2(-w / 2f + 0.085f, 0f), new Vector2(0.115f, 0.115f), Color.Lerp(_m.C, Color.black, 0.62f), 1f);
            VRUI.Label(_root, _m.Icon, new Vector2(-w / 2f + 0.085f, 0f), 0.0125f, _m.C, TextAnchor.MiddleCenter, 3f);
            float x = -w / 2f + 0.165f, y = h / 2f - 0.036f;
            VRUI.Label(_root, _m.Over, new Vector2(x, y), 0.0043f, _m.C);
            _title = VRUI.Label(_root, _m.Title, new Vector2(x, y - 0.05f), 0.0092f, Color.white);
            float max = w - 0.19f; // le titre ne déborde jamais
            var b = _title.GetComponent<MeshRenderer>().bounds.size; float tw = Mathf.Max(b.x, b.z);
            if (tw > max && tw > 0.01f) _title.characterSize *= max / tw;
            if (lines > 0) VRUI.Label(_root, _m.Sub, new Vector2(x, y - 0.088f), 0.0048f, new Color(0.78f, 0.82f, 0.9f), TextAnchor.UpperLeft);
        }

        void Update()
        {
            var rig = VRRig.Instance; if (rig == null) return;
            if (_root == null)
            {
                if (_q.Count == 0) return;
                _m = _q.Dequeue(); _t = 0f; _dur = _m.Dur; _placed = false;
                Build();
                if (!string.IsNullOrEmpty(_m.Sound)) Sfx.Play2D(_m.Sound, 0.6f, 0.9f);
                XRInput.Left.Haptic(0.25f, 0.08f); XRInput.Right.Haptic(0.25f, 0.08f);
            }
            _t += Time.unscaledDeltaTime;
            if (_t >= _dur) { Destroy(_root.gameObject); _root = null; return; }
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            float inn = Mathf.Clamp01(_t / 0.35f), outt = Mathf.Clamp01((_dur - _t) / 0.3f);
            float e = 1f - Mathf.Pow(1f - inn, 3f);
            var want = rig.Head.position + f * 1.55f + Vector3.up * (0.60f + (1f - e) * 0.14f);
            bool far = (rig.Head.position - _pos).sqrMagnitude > 9f;
            _pos = !_placed || far ? want : Vector3.Lerp(_pos, want, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 5f));
            _placed = true;
            _root.position = _pos;
            _root.rotation = Quaternion.LookRotation(_pos - rig.Head.position);
            _root.localScale = Vector3.one * Mathf.Max(0.001f, e * outt);
        }
    }
}
