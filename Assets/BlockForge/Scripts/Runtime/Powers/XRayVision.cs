using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Pouvoir « Vision rayons X » : le squelette, le cœur qui bat et les poumons des corps proches apparaissent à travers la peau.
    /// Les os fêlés sont orange, les os brisés rouges et clignotants : on voit l'effet de chaque coup.
    /// </summary>
    public sealed class XRayVision : MonoBehaviour
    {
        const float Range = 11f; const int MaxBodies = 5;
        sealed class Over { public RagdollPart P; public GameObject Go; public MeshRenderer R; public Mesh Src; public int State = -1; public Material[] Base; }
        readonly Dictionary<RagdollPart, Over> _on = new Dictionary<RagdollPart, Over>(); readonly List<RagdollEnemy> _near = new List<RagdollEnemy>(); readonly List<RagdollPart> _drop = new List<RagdollPart>(), _parts = new List<RagdollPart>();
        Material _bone, _crack, _broken, _heart, _soft; float _next; bool _ready;
        /// <summary>Morceaux affichés (vérifications automatiques).</summary>
        public static int Shown { get; private set; }

        public static void Create() { new GameObject("Vision rayons X").AddComponent<XRayVision>(); }

        bool Init()
        {
            if (_ready) return _bone != null; _ready = true; _bone = Mats.Own("BF_XRay"); if (_bone == null) return false;
            Material M(Color c) { var m = new Material(_bone); m.SetColor("_BaseColor", c); return m; }
            _crack = M(new Color(1f, 0.55f, 0.12f, 1.1f)); _broken = M(new Color(1f, 0.12f, 0.06f, 1.6f)); _heart = M(new Color(1f, 0.15f, 0.2f, 0.9f)); _soft = M(new Color(0.20f, 0.45f, 0.65f, 0.10f)); _bone.SetColor("_BaseColor", new Color(0.55f, 0.85f, 1f, 0.62f)); return true;
        }

        void Update()
        {
            bool want = Powers.Has(Powers.XRay); if (!want && _on.Count == 0) return;
            if (want && Init()) { float t = Time.time; _broken.SetColor("_BaseColor", new Color(1f, 0.12f, 0.06f, 1.25f + 0.6f * Mathf.Sin(t * 9f))); float b = Mathf.Repeat(t * 1.35f, 1f); _heart.SetColor("_BaseColor", new Color(1f, 0.15f, 0.2f, 0.45f + 0.9f * (Mathf.Exp(-b * 9f) + 0.7f * Mathf.Exp(-Mathf.Abs(b - 0.28f) * 14f)))); }
            if (Time.time < _next) return; _next = Time.time + 0.2f; var rig = VRRig.Instance; _near.Clear();
            if (want && _bone != null && rig != null)
            {
                var eye = rig.Head.position; foreach (var e in RagdollEnemy.All) if (e != null && e.BleedsRed && (e.Center - eye).sqrMagnitude < Range * Range) _near.Add(e); _near.Sort((a, b) => (a.Center - eye).sqrMagnitude.CompareTo((b.Center - eye).sqrMagnitude)); if (_near.Count > MaxBodies) _near.RemoveRange(MaxBodies, _near.Count - MaxBodies);
            }
            _drop.Clear(); foreach (var kv in _on) { var o = kv.Value; if (o.P == null || o.Go == null || !_near.Contains(o.P.Owner) || Source(o.P) != o.Src) _drop.Add(kv.Key); } foreach (var p in _drop) { if (_on[p].Go != null) Destroy(_on[p].Go); _on.Remove(p); }
            foreach (var e in _near)
            {
                e.GetComponentsInChildren(_parts); foreach (var p in _parts)
                {
                    if (!_on.TryGetValue(p, out var o)) { o = Make(p); if (o == null) continue; _on[p] = o; }
                    int st = p.Fracture > 0 || (p.name == "Chest" && e.BrokenRibs > 0) || (p.IsHead && e.SkullBroken) ? 2 : p.Cracked || p.BoneHurt > 12f ? 1 : 0; if (st == o.State) continue; o.State = st; var ms = (Material[])o.Base.Clone(); for (int i = 0; i < ms.Length; i++) if (ms[i] == _bone) ms[i] = st == 2 ? _broken : st == 1 ? _crack : _bone; o.R.sharedMaterials = ms;
                }
            }
            Shown = _on.Count;
        }

        static Mesh Source(RagdollPart p) { var k = p.GetComponentInChildren<Anatomy.Marker>(true); if (k == null) return null; var f = k.GetComponent<MeshFilter>(); return f != null ? f.sharedMesh : null; }

        Over Make(RagdollPart p)
        {
            var k = p.GetComponentInChildren<Anatomy.Marker>(true); if (k == null) return null; var mf = k.GetComponent<MeshFilter>(); var mr = k.GetComponent<MeshRenderer>(); if (mf == null || mf.sharedMesh == null || mr == null) return null;
            var g = new GameObject("Rayons X"); g.AddComponent<GoreAttach>(); g.layer = p.gameObject.layer; g.transform.SetParent(k.transform, false); g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh; var r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var src = mr.sharedMaterials; var ms = new Material[src.Length]; var heart = Anatomy.Mat(Anatomy.M.Heart); for (int i = 0; i < src.Length; i++) { var s = src[i]; bool hard = s == null || s == Anatomy.Mat(Anatomy.M.Bone) || s == Anatomy.Mat(Anatomy.M.Teeth) || s == Anatomy.SkullMaterial; ms[i] = hard ? _bone : s == heart ? _heart : _soft; }
            r.sharedMaterials = ms; return new Over { P = p, Go = g, R = r, Src = mf.sharedMesh, Base = ms };
        }
    }
}
