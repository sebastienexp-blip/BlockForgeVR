using System;
using System.Collections.Generic;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>Élément d'interface visable au laser (bouton, curseur…).</summary>
    public abstract class UIWidget : MonoBehaviour
    {
        public virtual void Hover(bool on) { }
        public virtual void Press(Vector3 local) { }
        public virtual void Drag(Vector3 local) { }
        public virtual void Release() { }
    }

    /// <summary>Outils de construction d'interface 3D (panneaux, textes, boutons, curseurs) pour la VR.</summary>
    public static class VRUI
    {
        public static readonly Color Bg = new Color(0.07f, 0.08f, 0.12f);
        public static readonly Color Panel = new Color(0.12f, 0.14f, 0.2f);
        public static readonly Color Btn = new Color(0.2f, 0.24f, 0.34f);
        public static readonly Color BtnHover = new Color(0.3f, 0.38f, 0.55f);
        public static readonly Color Accent = new Color(0.25f, 0.6f, 1f);
        public static readonly Color On = new Color(0.22f, 0.65f, 0.3f);
        public static readonly Color Off = new Color(0.6f, 0.22f, 0.22f);
        public static readonly Color Danger = new Color(0.7f, 0.25f, 0.15f);
        public static readonly Color Text = new Color(0.95f, 0.96f, 1f);
        public static readonly Color TextDim = new Color(0.65f, 0.7f, 0.8f);
        public const float Z = 0.0015f; // décalage entre couches (vers l'avant = z négatif)

        public static Renderer Quad(Transform parent, string name, Vector2 pos, Vector2 size, Color c, float layer = 0f)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = name;
            q.layer = Layers.UI;
            q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(pos.x, pos.y, -layer * Z);
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var r = q.GetComponent<Renderer>();
            q.GetComponent<MeshFilter>().sharedMesh = Rounded(size);
            r.sharedMaterial = Mats.Ui(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        static readonly System.Collections.Generic.Dictionary<long, Mesh> _round = new System.Collections.Generic.Dictionary<long, Mesh>();

        /// <summary>Rectangle 1×1 aux coins arrondis (arrondi calculé pour la taille voulue), avec un léger dégradé et un bord plus clair.</summary>
        public static Mesh Rounded(Vector2 size)
        {
            int kw = Mathf.RoundToInt(Mathf.Abs(size.x) * 2000f), kh = Mathf.RoundToInt(Mathf.Abs(size.y) * 2000f);
            long key = ((long)kw << 32) | (uint)kh;
            if (_round.TryGetValue(key, out var m) && m != null) return m;
            float w = Mathf.Max(0.0005f, Mathf.Abs(size.x)), h = Mathf.Max(0.0005f, Mathf.Abs(size.y)), mn = Mathf.Min(w, h), mx = Mathf.Max(w, h);
            float r = Mathf.Min(mn * 0.30f, mx * 0.03f + 0.004f), edge = Mathf.Min(mn * 0.06f, 0.0016f + mx * 0.0015f);
            const int cs = 6;
            var v = new System.Collections.Generic.List<Vector3>(); var c = new System.Collections.Generic.List<Color>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            void P(float x, float y, float k) { v.Add(new Vector3(x / w, y / h, 0f)); uv.Add(new Vector2(x / w + 0.5f, y / h + 0.5f)); float g = Mathf.Lerp(0.80f, 1.10f, y / h + 0.5f) * k; c.Add(new Color(g, g, g, 1f)); }
            P(0f, 0f, 1f);
            int n = (cs + 1) * 4;
            for (int ring = 0; ring < 2; ring++)
            {
                float ins = ring == 0 ? edge : 0f, rr = Mathf.Max(0f, r - ins);
                for (int q = 0; q < 4; q++)
                    for (int s = 0; s <= cs; s++)
                    {
                        float a = (q + s / (float)cs) * Mathf.PI * 0.5f;
                        float sx = q == 0 || q == 3 ? 1f : -1f, sy = q < 2 ? 1f : -1f;
                        P(sx * (w / 2f - r) + Mathf.Cos(a) * rr, sy * (h / 2f - r) + Mathf.Sin(a) * rr, ring == 0 ? 1f : 1.45f);
                    }
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                t.Add(0); t.Add(1 + j); t.Add(1 + i);
                int a = 1 + i, b = 1 + j, d = 1 + n + i, e = 1 + n + j;
                t.Add(a); t.Add(b); t.Add(d); t.Add(b); t.Add(e); t.Add(d);
            }
            m = new Mesh { name = "Panneau arrondi" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            if (_round.Count > 1500) _round.Clear();
            _round[key] = m;
            return m;
        }

        static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("<.*?>");

        /// <summary>Largeur réelle d'un texte (ligne la plus longue), dans les unités du panneau.</summary>
        public static float Width(TextMesh t)
        {
            if (t == null || t.font == null || string.IsNullOrEmpty(t.text)) return 0f;
            string s = t.text.IndexOf('<') >= 0 ? Tags.Replace(t.text, "") : t.text; t.font.RequestCharactersInTexture(s, t.fontSize, t.fontStyle); float w = 0f, best = 0f;
            foreach (char ch in s) { if (ch == '\n') { best = Mathf.Max(best, w); w = 0f; continue; } if (t.font.GetCharacterInfo(ch, out var ci, t.fontSize, t.fontStyle)) w += ci.advance; }
            return Mathf.Max(best, w) * t.characterSize * 0.1f;
        }

        /// <summary>Réduit le texte s'il déborde de la largeur donnée.</summary>
        public static TextMesh Fit(TextMesh t, float maxW) { float w = Width(t); if (w > maxW && w > 0f) t.characterSize *= Mathf.Max(0.5f, maxW / w); return t; }

        /// <summary>
        /// Finitions d'un écran : aucun texte ne dépasse du panneau, et les boutons d'une même rangée ont la même taille d'écriture
        /// (un libellé long ne se retrouve plus minuscule à côté de voisins plus gros).
        /// </summary>
        public static void Tidy(Transform root, float width, int first = 0, float margin = 0.012f)
        {
            float lim = width * 0.5f - margin; var rows = new Dictionary<(int y, int w, int h), List<UIButton>>();
            for (int i = first; i < root.childCount; i++)
            {
                var c = root.GetChild(i); if (!c.gameObject.activeSelf) continue;
                var t = c.GetComponent<TextMesh>();
                if (t != null)
                {
                    float w = Width(t); if (w <= 0f) continue; float x = c.localPosition.x; var a = t.anchor; bool mid = a == TextAnchor.MiddleCenter || a == TextAnchor.UpperCenter || a == TextAnchor.LowerCenter, right = a == TextAnchor.MiddleRight || a == TextAnchor.UpperRight || a == TextAnchor.LowerRight;
                    float room = mid ? 2f * (lim - Mathf.Abs(x)) : right ? x + lim : lim - x; if (room > 0.02f && w > room) t.characterSize *= Mathf.Max(0.55f, room / w);
                    continue;
                }
                var b = c.GetComponent<UIButton>(); if (b == null || b.Text == null || b.Text.text.Length < 2) continue; var box = c.GetComponent<BoxCollider>(); if (box == null) continue;
                var key = (Mathf.RoundToInt(c.localPosition.y * 500f), Mathf.RoundToInt(box.size.x * 500f), Mathf.RoundToInt(box.size.y * 500f)); if (!rows.TryGetValue(key, out var l)) rows[key] = l = new List<UIButton>(); l.Add(b);
            }
            foreach (var l in rows.Values)
            {
                if (l.Count < 4) continue; float lo = float.MaxValue, hi = 0f; foreach (var b in l) { lo = Mathf.Min(lo, b.Text.characterSize); hi = Mathf.Max(hi, b.Text.characterSize); }
                if (hi < lo * 1.06f) continue;
                // la rangée garde sa largeur : chaque bouton prend la place de son libellé
                l.Sort((p, q) => p.transform.localPosition.x.CompareTo(q.transform.localPosition.x)); var first0 = l[0].GetComponent<BoxCollider>().size; float w0 = first0.x, h0 = first0.y, x0 = l[0].transform.localPosition.x - w0 * 0.5f, x1 = l[l.Count - 1].transform.localPosition.x + w0 * 0.5f, gap = (x1 - x0 - w0 * l.Count) / (l.Count - 1); if (gap > 0.02f || gap < 0f) continue;
                float sum = 0f; var ws = new float[l.Count]; for (int i = 0; i < l.Count; i++) { l[i].Text.characterSize = hi; ws[i] = Width(l[i].Text); sum += ws[i]; }
                float pad = w0 * 0.16f, room = x1 - x0 - gap * (l.Count - 1) - pad * l.Count, k = Mathf.Min(1f, room / Mathf.Max(1e-4f, sum)), extra = Mathf.Max(0f, room - sum * k) / l.Count, x = x0;
                for (int i = 0; i < l.Count; i++)
                {
                    float w = ws[i] * k + pad + extra; var b = l[i]; b.Text.characterSize = hi * k; b.transform.localPosition = new Vector3(x + w * 0.5f, b.transform.localPosition.y, b.transform.localPosition.z); x += w + gap;
                    b.GetComponent<BoxCollider>().size = new Vector3(w, h0, 0.01f); var bg = b.Bg.transform; bg.localScale = new Vector3(w, h0, 1f); b.Bg.GetComponent<MeshFilter>().sharedMesh = Rounded(new Vector2(w, h0));
                }
            }
        }

        public static TextMesh Label(Transform parent, string text, Vector2 pos, float size, Color c, TextAnchor anchor = TextAnchor.MiddleLeft, float layer = 2f, float fit = 0f)
        {
            var t = WristDisplay.MakeText(parent, "Txt", size, c, anchor);
            t.gameObject.layer = Layers.UI;
            t.alignment = anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.UpperCenter ? TextAlignment.Center : TextAlignment.Left;
            t.transform.localPosition = new Vector3(pos.x, pos.y, -layer * Z);
            t.text = text;
            if (fit > 0f) Fit(t, fit);
            return t;
        }

        public static UIButton Button(Transform parent, string label, Vector2 pos, Vector2 size, Action onClick, Color? color = null, float textSize = 0.0042f)
        {
            var go = new GameObject("Btn " + label);
            go.layer = Layers.UI;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, -Z);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(size.x, size.y, 0.01f);
            var b = go.AddComponent<UIButton>();
            b.BaseColor = color ?? Btn;
            b.Bg = Quad(go.transform, "Bg", Vector2.zero, size, b.BaseColor);
            b.Text = Label(go.transform, label, Vector2.zero, textSize, Text, TextAnchor.MiddleCenter, 2f, size.x * 0.92f);
            b.OnClick = onClick;
            return b;
        }

        public static UISlider Slider(Transform parent, Vector2 pos, float width, float min, float max, float step, Func<float> get, Action<float> set)
        {
            var go = new GameObject("Slider");
            go.layer = Layers.UI;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, -Z);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(width + 0.03f, 0.05f, 0.01f);
            var s = go.AddComponent<UISlider>();
            s.Width = width; s.Min = min; s.Max = max; s.Step = step; s.Get = get; s.Set = set;
            Quad(go.transform, "Track", Vector2.zero, new Vector2(width, 0.012f), Btn);
            s.Fill = Quad(go.transform, "Fill", Vector2.zero, new Vector2(width, 0.012f), Accent, 1f).transform;
            s.Knob = Quad(go.transform, "Knob", Vector2.zero, new Vector2(0.026f, 0.034f), Text, 2f).transform;
            s.Sync();
            return s;
        }
    }

    public sealed class UIButton : UIWidget
    {
        public Renderer Bg;
        public TextMesh Text;
        public Color BaseColor;
        public Action OnClick;
        bool _hover;

        public void SetColor(Color c) { BaseColor = c; Bg.sharedMaterial = Mats.Ui(_hover ? Color.Lerp(c, Color.white, 0.22f) : c); }
        public void SetLabel(string s) { if (Text.text != s) Text.text = s; }

        public override void Hover(bool on)
        {
            _hover = on;
            Bg.sharedMaterial = Mats.Ui(on ? Color.Lerp(BaseColor, Color.white, 0.22f) : BaseColor);
            transform.localScale = Vector3.one * (on ? 1.045f : 1f);
            if (on) Sfx.Play("ui/hover", transform.position, 0.12f, 1.3f);
        }

        public override void Press(Vector3 local)
        {
            transform.localScale = Vector3.one * 0.96f;
            Sfx.Play("ui/click", transform.position, 0.45f, 1f);
            OnClick?.Invoke();
        }

        public override void Release() => transform.localScale = Vector3.one;
    }

    public sealed class UISlider : UIWidget
    {
        public float Width, Min, Max, Step;
        public Func<float> Get;
        public Action<float> Set;
        public Transform Fill, Knob;
        float _lastSound;

        public void Sync()
        {
            float k = Mathf.InverseLerp(Min, Max, Get());
            Knob.localPosition = new Vector3(-Width / 2f + k * Width, 0, Knob.localPosition.z);
            Fill.localScale = new Vector3(Mathf.Max(0.0001f, k * Width), 0.012f, 1f);
            Fill.localPosition = new Vector3(-Width / 2f + k * Width / 2f, 0, Fill.localPosition.z);
        }

        public override void Press(Vector3 local) => Drag(local);

        public override void Drag(Vector3 local)
        {
            float k = Mathf.Clamp01((local.x + Width / 2f) / Width);
            float v = Mathf.Lerp(Min, Max, k);
            if (Step > 0f) v = Mathf.Round(v / Step) * Step;
            v = Mathf.Clamp(v, Min, Max);
            if (!Mathf.Approximately(v, Get()))
            {
                Set(v);
                if (Time.unscaledTime - _lastSound > 0.05f) { _lastSound = Time.unscaledTime; Sfx.Play("ui/hover", transform.position, 0.2f, 1.2f); }
            }
            Sync();
        }
    }

    /// <summary>Laser de pointage du menu (une par main) : gâchette = cliquer, maintenir = glisser un curseur.</summary>
    public sealed class UIPointer : MonoBehaviour
    {
        PhysicsHand _hand;
        LineRenderer _line;
        Transform _dot;
        UIWidget _hover, _pressed;

        public static UIPointer Attach(PhysicsHand hand)
        {
            var go = new GameObject(hand.IsLeft ? "UIPointerL" : "UIPointerR");
            var p = go.AddComponent<UIPointer>();
            p._hand = hand;
            p._line = go.AddComponent<LineRenderer>();
            p._line.positionCount = 2;
            p._line.startWidth = 0.004f; p._line.endWidth = 0.002f;
            p._line.sharedMaterial = Mats.Unlit(new Color(0.6f, 0.85f, 1f));
            p._line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p._line.enabled = false;
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(dot.GetComponent<Collider>());
            dot.transform.localScale = Vector3.one * 0.012f;
            dot.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(Color.white);
            dot.transform.SetParent(go.transform, false);
            p._dot = dot.transform;
            p._dot.gameObject.SetActive(false);
            return p;
        }

        void Update()
        {
            bool active = GameMenu.AnyOpen && !_hand.Busy;
            if (!active)
            {
                if (_line.enabled) { _line.enabled = false; _dot.gameObject.SetActive(false); }
                SetHover(null);
                if (_pressed != null) { _pressed.Release(); _pressed = null; }
                return;
            }
            var c = _hand.Ctrl;
            var rig = VRRig.Instance;
            var origin = rig.TrackingToWorld(c.PointerPosition);
            var dir = rig.TrackingToWorld(c.PointerRotation) * Vector3.forward;
            var end = origin + dir * 3f;
            UIWidget w = null;
            if (Physics.Raycast(origin, dir, out var hit, 3f, Layers.UIMask, QueryTriggerInteraction.Collide))
            {
                end = hit.point;
                w = hit.collider.GetComponent<UIWidget>();
            }
            _line.enabled = true;
            _line.SetPosition(0, origin);
            _line.SetPosition(1, end);
            _dot.gameObject.SetActive(w != null || hit.collider != null);
            _dot.position = end;

            if (_pressed != null)
            {
                if (c.TriggerHeld)
                {
                    var plane = new Plane(_pressed.transform.forward, _pressed.transform.position);
                    if (plane.Raycast(new Ray(origin, dir), out float d)) _pressed.Drag(_pressed.transform.InverseTransformPoint(origin + dir * d));
                }
                else { _pressed.Release(); _pressed = null; }
                return;
            }
            SetHover(w);
            if (w != null && c.TriggerDown)
            {
                _pressed = w;
                w.Press(w.transform.InverseTransformPoint(hit.point));
                c.Haptic(0.25f, 0.03f);
            }
        }

        void SetHover(UIWidget w)
        {
            if (w == _hover) return;
            if (_hover != null) _hover.Hover(false);
            _hover = w;
            if (_hover != null) { _hover.Hover(true); _hand.Ctrl.Haptic(0.08f, 0.015f); }
        }
    }
}
