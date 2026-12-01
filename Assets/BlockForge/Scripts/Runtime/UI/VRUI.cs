using System;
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
            r.sharedMaterial = Mats.Unlit(c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public static TextMesh Label(Transform parent, string text, Vector2 pos, float size, Color c, TextAnchor anchor = TextAnchor.MiddleLeft, float layer = 2f)
        {
            var t = WristDisplay.MakeText(parent, "Txt", size, c, anchor);
            t.gameObject.layer = Layers.UI;
            t.alignment = anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.UpperCenter ? TextAlignment.Center : TextAlignment.Left;
            t.transform.localPosition = new Vector3(pos.x, pos.y, -layer * Z);
            t.text = text;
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
            b.Text = Label(go.transform, label, Vector2.zero, textSize, Text, TextAnchor.MiddleCenter);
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
            s.Knob = Quad(go.transform, "Knob", Vector2.zero, new Vector2(0.022f, 0.036f), Text, 2f).transform;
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

        public void SetColor(Color c) { BaseColor = c; Bg.sharedMaterial = Mats.Unlit(_hover ? Color.Lerp(c, Color.white, 0.25f) : c); }
        public void SetLabel(string s) { if (Text.text != s) Text.text = s; }

        public override void Hover(bool on)
        {
            _hover = on;
            Bg.sharedMaterial = Mats.Unlit(on ? Color.Lerp(BaseColor, Color.white, 0.25f) : BaseColor);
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
