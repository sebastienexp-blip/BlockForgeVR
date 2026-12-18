using BlockForge.Enemies;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>Pseudo du spectateur flottant au-dessus de ce qu'il a fait apparaître (toujours tourné vers le joueur).</summary>
    public sealed class LiveTag : MonoBehaviour
    {
        Transform _follow;
        RagdollEnemy _npc;
        float _height;
        TextMesh _tm, _shadow;

        public static void Attach(GameObject target, string name, Color c)
        {
            if (target == null) return;
            var go = new GameObject("Pseudo " + name);
            var t = go.AddComponent<LiveTag>();
            t._follow = target.transform;
            t._npc = target.GetComponent<RagdollEnemy>();
            var b = new Bounds(target.transform.position, Vector3.zero);
            foreach (var r in target.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            t._height = Mathf.Max(0.6f, b.max.y - target.transform.position.y) + 0.35f;
            string txt = name.Length > 20 ? name.Substring(0, 19) + "…" : name;
            t._shadow = WristDisplay.MakeText(go.transform, "Ombre", 0.012f, new Color(0f, 0f, 0f, 0.8f), TextAnchor.MiddleCenter);
            t._shadow.text = txt; t._shadow.transform.localPosition = new Vector3(0.004f, -0.004f, 0.002f);
            t._tm = WristDisplay.MakeText(go.transform, "Texte", 0.012f, c, TextAnchor.MiddleCenter);
            t._tm.text = txt;
        }

        void LateUpdate()
        {
            if (_follow == null) { Destroy(gameObject); return; }
            Vector3 p = _npc != null ? _npc.HeadPosition + Vector3.up * 0.45f : _follow.position + Vector3.up * _height;
            transform.position = p;
            var rig = VRRig.Instance;
            if (rig == null) return;
            var d = p - rig.Head.position;
            transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            float dist = d.magnitude;
            transform.localScale = Vector3.one * Mathf.Clamp(dist / 6f, 0.5f, 2.5f);
            bool show = LiveFeed.Tags && dist < 45f && (_npc == null || _npc.Alive);
            if (_tm.gameObject.activeSelf != show) { _tm.gameObject.SetActive(show); _shadow.gameObject.SetActive(show); }
        }
    }
}
