using BlockForge.Player;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>Petit texte qui s'envole dans le monde (gains, dégâts…). Sa taille apparente reste lisible de loin.</summary>
    public sealed class FloatText : MonoBehaviour
    {
        float _t; TextMesh _m; Color _c; Vector3 _p;
        static int _alive;
        public static void Show(Vector3 p, string text, Color c)
        {
            if (_alive > 14) return;
            var m = WristDisplay.MakeText(null, "Gain", 0.02f, c, TextAnchor.MiddleCenter); m.text = text; var f = m.gameObject.AddComponent<FloatText>(); f._m = m; f._c = c; f._p = p; _alive++; f.LateUpdate();
        }
        void OnDestroy() => _alive--;
        void LateUpdate()
        {
            _t += Time.deltaTime; if (_t > 1.5f) { Destroy(gameObject); return; }
            var rig = VRRig.Instance; if (rig == null) return;
            var d = _p - rig.Head.position; float k = d.magnitude; var show = k > 30f ? rig.Head.position + d / k * 30f : _p; float s = Mathf.Max(1f, Mathf.Min(k, 30f) * 0.28f);
            transform.position = show + Vector3.up * (_t * 0.35f * s); transform.rotation = Quaternion.LookRotation(transform.position - rig.Head.position);
            transform.localScale = Vector3.one * s * Mathf.SmoothStep(0f, 1f, _t * 6f); var c = _c; c.a = Mathf.Clamp01((1.5f - _t) * 2.5f); _m.color = c;
        }
    }
}
