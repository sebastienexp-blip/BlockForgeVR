using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.UI;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Caresses : passer doucement la main ouverte sur un animal (ou un familier) le rend heureux, avec de petits cœurs.</summary>
    public sealed class Petting : MonoBehaviour
    {
        static readonly Collider[] Hits = new Collider[12];
        readonly float[] _acc = new float[2]; readonly Animal[] _on = new Animal[2]; readonly Vector3[] _last = new Vector3[2];
        float _next, _cool;
        public static void Create() => new GameObject("Caresses").AddComponent<Petting>();

        void Update()
        {
            if (Time.time < _next) return;
            float dt = Time.time - _next + 0.08f; _next = Time.time + 0.08f;
            var rig = VRRig.Instance; if (rig == null) return;
            for (int i = 0; i < 2; i++)
            {
                var h = i == 0 ? rig.LeftHand : rig.RightHand;
                if (h == null || h.Busy) { _acc[i] = 0f; continue; }
                var p = h.transform.position; float sp = ((p - _last[i]) - rig.Velocity * dt).magnitude / Mathf.Max(0.01f, dt); _last[i] = p;
                Animal a = null;
                int n = Physics.OverlapSphereNonAlloc(p, 0.13f, Hits, (1 << Layers.Props) | (1 << Layers.Enemy), QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n && a == null; k++) a = Hits[k].GetComponentInParent<Animal>();
                if (a == null || a.IsDead || a.Sp.Temper == Temper.Hostile || sp > 1.6f) { _acc[i] = Mathf.Max(0f, _acc[i] - dt); continue; }
                if (_on[i] != a) { _on[i] = a; _acc[i] = 0f; }
                if (sp < 0.06f) continue;
                _acc[i] += dt;
                h.Ctrl.Haptic(0.06f, 0.03f);
                if (_acc[i] < 0.7f || Time.time < _cool) continue;
                _acc[i] = 0f; _cool = Time.time + 1.6f;
                a.Cheer();
                Achievements.Add("pet");
                h.Ctrl.Haptic(0.25f, 0.1f);
                for (int k = 0; k < 3; k++) Heart.Spawn(p + Random.insideUnitSphere * 0.18f + Vector3.up * 0.15f, k * 0.12f);
            }
        }

        sealed class Heart : MonoBehaviour
        {
            float _t; TextMesh _m;
            public static void Spawn(Vector3 p, float delay)
            {
                var m = WristDisplay.MakeText(null, "Cœur", 0.011f, new Color(1f, 0.35f, 0.5f), TextAnchor.MiddleCenter);
                m.text = "♥"; m.transform.position = p; var h = m.gameObject.AddComponent<Heart>(); h._m = m; h._t = -delay; m.transform.localScale = Vector3.zero;
            }
            void Update()
            {
                _t += Time.deltaTime; if (_t < 0f) return;
                if (_t > 1.3f) { Destroy(gameObject); return; }
                transform.position += new Vector3(Mathf.Sin(_t * 6f) * 0.08f, 0.32f, 0f) * Time.deltaTime;
                var rig = VRRig.Instance; if (rig != null) transform.rotation = Quaternion.LookRotation(transform.position - rig.Head.position);
                transform.localScale = Vector3.one * Mathf.Clamp01(_t * 7f) * Mathf.Clamp01((1.3f - _t) * 3f);
            }
        }
    }
}
