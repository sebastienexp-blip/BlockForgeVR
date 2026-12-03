using System;
using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>Un choix proposé par le sélecteur (nom, couleur, aperçu 3D d'un bloc).</summary>
    public struct PickItem
    {
        public string Label;
        public Color Color;
        public Block Preview;
        public PickItem(string label, Color color, Block preview = Block.Air) { Label = label; Color = color; Preview = preview; }
    }

    /// <summary>
    /// Sélecteur « à la main » : on maintient un bouton, les choix s'affichent autour de la main (en roue s'il y en a peu,
    /// en grille sinon) ; on déplace la main vers celui qu'on veut (il grossit et la manette vibre), on relâche :
    /// c'est choisi. Pas de cases à compter ni de numéros. Un appui bref garde l'ancienne action (case suivante…).
    /// </summary>
    public sealed class HandPicker : MonoBehaviour
    {
        public static HandPicker Current { get; private set; }
        public static bool IsOpen => Current != null;
        /// <summary>Captures : garde le sélecteur ouvert sans bouton.</summary>
        public static bool KeepOpen;

        XRController _ctrl;
        PhysicsHand _hand;
        List<PickItem> _items;
        Action<int> _onPick;
        Action _onTap;
        bool _secondary;
        readonly List<Transform> _tiles = new List<Transform>();
        readonly List<Renderer> _bgs = new List<Renderer>();
        readonly List<Vector2> _pos = new List<Vector2>();
        TextMesh _title;
        string _titleText;
        int _hover = -1, _current;
        float _openTime, _cell;
        bool _ring;

        /// <summary>Ouvre le sélecteur ; secondary = bouton B/Y (sinon A/X) à maintenir.</summary>
        public static HandPicker Open(XRController ctrl, PhysicsHand hand, bool secondary, List<PickItem> items, int current, string title, Action<int> onPick, Action onTap)
        {
            if (Current != null) Destroy(Current.gameObject);
            var rig = VRRig.Instance;
            var go = new GameObject("Selecteur");
            var p = go.AddComponent<HandPicker>();
            Current = p;
            p._ctrl = ctrl; p._hand = hand; p._items = items; p._onPick = onPick; p._onTap = onTap; p._secondary = secondary;
            p._current = current; p._titleText = title; p._openTime = Time.unscaledTime;
            // Panneau centré sur la main, tourné vers les yeux
            var center = hand.transform.position;
            var toEye = rig.Head.position - center;
            go.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-toEye.normalized, Vector3.up));
            p.Build();
            Sfx.Play2D("ui/open", 0.35f);
            return p;
        }

        void Build()
        {
            int n = _items.Count;
            _ring = n <= 12;
            if (_ring)
            {
                float r = n <= 6 ? 0.085f : 0.11f;
                _cell = Mathf.Min(0.075f, 2f * Mathf.PI * r / n * 0.92f);
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.PI * 0.5f - i * Mathf.PI * 2f / n; // 1er en haut, puis sens horaire
                    _pos.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
                VRUI.Quad(transform, "Centre", Vector2.zero, new Vector2(0.03f, 0.03f), new Color(0.3f, 0.32f, 0.38f), 0.5f);
            }
            else
            {
                int cols = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(n * 1.6f)), 4, 9);
                int rows = Mathf.CeilToInt(n / (float)cols);
                _cell = 0.068f;
                for (int i = 0; i < n; i++)
                {
                    int c = i % cols, rr = i / cols;
                    _pos.Add(new Vector2((c - (cols - 1) * 0.5f) * _cell, ((rows - 1) * 0.5f - rr) * _cell));
                }
                VRUI.Quad(transform, "Fond", Vector2.zero, new Vector2(cols * _cell + 0.02f, rows * _cell + 0.02f), new Color(0.05f, 0.06f, 0.1f), 0f);
            }
            for (int i = 0; i < n; i++)
            {
                var t = new GameObject("Choix " + i).transform;
                t.SetParent(transform, false);
                t.localPosition = new Vector3(_pos[i].x, _pos[i].y, 0f);
                var it = _items[i];
                bool cur = i == _current;
                var bg = VRUI.Quad(t, "Bg", Vector2.zero, new Vector2(_cell * 0.92f, _cell * 0.92f), cur ? Color.Lerp(it.Color, VRUI.Accent, 0.45f) : it.Color, 1f);
                _bgs.Add(bg);
                if (it.Preview != Block.Air)
                {
                    var pv = new GameObject("Apercu");
                    pv.transform.SetParent(t, false);
                    pv.transform.localPosition = new Vector3(0f, _cell * 0.1f, -0.012f);
                    pv.transform.localScale = Vector3.one * _cell * 0.38f;
                    pv.transform.localRotation = Quaternion.Euler(-20f, 35f, 0f);
                    pv.AddComponent<MeshFilter>().sharedMesh = BlockMesh.Get(it.Preview);
                    var mr = pv.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = Mats.Voxel(TextureAtlas.Build());
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    pv.layer = Layers.UI;
                    VRUI.Label(t, Short(it.Label, 11), new Vector2(0f, -_cell * 0.3f), 0.0014f, VRUI.Text, TextAnchor.MiddleCenter, 3f);
                }
                else VRUI.Label(t, Wrap(it.Label), Vector2.zero, 0.0017f, VRUI.Text, TextAnchor.MiddleCenter, 3f);
                _tiles.Add(t);
            }
            float top = 0f; foreach (var p in _pos) top = Mathf.Max(top, p.y);
            _title = VRUI.Label(transform, _titleText, new Vector2(0f, top + _cell * 0.85f), 0.0024f, VRUI.Accent, TextAnchor.MiddleCenter, 3f);
        }

        static string Short(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";
        static string Wrap(string s)
        {
            if (s.Length <= 9) return s;
            int sp = s.IndexOf(' ', Mathf.Min(s.Length - 1, 4));
            if (sp > 0 && sp < s.Length - 1) return Short(s.Substring(0, sp), 11) + "\n" + Short(s.Substring(sp + 1), 11);
            return Short(s, 11);
        }

        void Update()
        {
            if (_hand == null || VRRig.Instance == null) { Close(false); return; }
            // Tourne vers les yeux tout en restant au même endroit
            var toEye = VRRig.Instance.Head.position - transform.position;
            if (toEye.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-toEye.normalized, Vector3.up), Time.unscaledDeltaTime * 4f);
            var lp = transform.InverseTransformPoint(_hand.transform.position);
            var p2 = new Vector2(lp.x, lp.y);
            int h = -1;
            if (_ring)
            {
                if (p2.magnitude > 0.032f)
                {
                    float best = float.MaxValue;
                    for (int i = 0; i < _pos.Count; i++) { float d = Vector2.Angle(p2, _pos[i]); if (d < best) { best = d; h = i; } }
                }
            }
            else
            {
                float best = _cell * 0.75f;
                for (int i = 0; i < _pos.Count; i++) { float d = (p2 - _pos[i]).magnitude; if (d < best) { best = d; h = i; } }
            }
            if (h != _hover)
            {
                if (_hover >= 0) { _tiles[_hover].localScale = Vector3.one; _bgs[_hover].sharedMaterial = Mats.Unlit(_hover == _current ? Color.Lerp(_items[_hover].Color, VRUI.Accent, 0.45f) : _items[_hover].Color); }
                _hover = h;
                if (_hover >= 0)
                {
                    _tiles[_hover].localScale = Vector3.one * 1.28f;
                    _tiles[_hover].localPosition = new Vector3(_pos[_hover].x, _pos[_hover].y, -0.01f);
                    _bgs[_hover].sharedMaterial = Mats.Unlit(VRUI.Accent);
                    _ctrl.Haptic(0.25f, 0.02f);
                    Sfx.Play2D("ui/click", 0.2f);
                    _title.text = _items[_hover].Label;
                }
                else _title.text = _titleText;
            }
            bool held = _secondary ? _ctrl.Secondary : _ctrl.Primary;
            if (!held && !KeepOpen) Close(true);
        }

        public static void CloseAll() { if (Current != null) Current.Close(false); }

        void Close(bool apply)
        {
            if (Current == this) Current = null;
            if (apply)
            {
                if (_hover >= 0) { _onPick?.Invoke(_hover); _ctrl.Haptic(0.5f, 0.05f); Sfx.Play2D("ui/pop", 0.4f); }
                else if (Time.unscaledTime - _openTime < 0.28f) _onTap?.Invoke();
            }
            Destroy(gameObject);
        }
    }
}
