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
            // on mesure vraiment les textes, puis on dessine le cadre à leur taille
            var over = VRUI.Label(_root, _m.Over, Vector2.zero, 0.0046f, _m.C); _title = VRUI.Label(_root, _m.Title, Vector2.zero, 0.0098f, Color.white);
            var sub = lines > 0 ? VRUI.Label(_root, _m.Sub, Vector2.zero, 0.0053f, new Color(0.80f, 0.84f, 0.92f), TextAnchor.UpperLeft) : null;
            float need = Mathf.Max(VRUI.Width(over), VRUI.Width(_title)); if (sub != null) need = Mathf.Max(need, VRUI.Width(sub));
            float w = Mathf.Clamp(need + 0.205f, 0.62f, 1.38f), h = 0.178f + lines * 0.0405f, max = w - 0.20f; VRUI.Fit(over, max); VRUI.Fit(_title, max); if (sub != null) VRUI.Fit(sub, max);
            VRUI.Quad(_root, "Liseré", Vector2.zero, new Vector2(w + 0.012f, h + 0.012f), _m.C, -1.5f);
            VRUI.Quad(_root, "Fond", Vector2.zero, new Vector2(w, h), new Color(0.045f, 0.05f, 0.075f), 0f);
            VRUI.Quad(_root, "Pastille", new Vector2(-w / 2f + 0.085f, 0f), new Vector2(0.115f, 0.115f), Color.Lerp(_m.C, Color.black, 0.62f), 1f);
            VRUI.Label(_root, _m.Icon, new Vector2(-w / 2f + 0.085f, 0f), 0.0125f, _m.C, TextAnchor.MiddleCenter, 3f);
            float x = -w / 2f + 0.165f, y = h / 2f - 0.036f; float z = over.transform.localPosition.z;
            over.transform.localPosition = new Vector3(x, y, z); _title.transform.localPosition = new Vector3(x, y - 0.051f, z); if (sub != null) sub.transform.localPosition = new Vector3(x, y - 0.090f, z);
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
