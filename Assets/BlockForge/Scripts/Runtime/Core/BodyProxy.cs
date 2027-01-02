using System.Collections.Generic;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Fluidité : vu de loin, un personnage (30 à 40 pièces), un animal, une voiture ou un objet composé devient un seul maillage
    /// qui suit exactement les mêmes mouvements (chaque pièce sert d'os). De près, et dès qu'il est abîmé, les vraies pièces reviennent.
    /// </summary>
    public sealed class BodyProxy : MonoBehaviour
    {
        static readonly List<BodyProxy> All = new List<BodyProxy>(); static Material _mat; static bool _tried; static Driver _driver;
        /// <summary>Réglage d'essai : tout en pièces d'origine.</summary>
        public static bool Off;
        public static int Count => All.Count; public static int Merged { get { int n = 0; foreach (var p in All) if (p != null && p._far) n++; return n; } }

        float _near; Transform _anchor; readonly List<MeshRenderer> _src = new List<MeshRenderer>(); SkinnedMeshRenderer _smr; Mesh _mesh; bool _far; int _sig, _tries; float _again; Vector3 _ext;

        sealed class Driver : MonoBehaviour
        {
            int _i;
            void LateUpdate()
            {
                var rig = VRRig.Instance; if (rig == null) return; var eye = rig.Head.position;
                for (int k = All.Count - 1; k >= 0; k--) { var p = All[k]; if (p == null) { All.RemoveAt(k); continue; } if (p._far && p.transform.hierarchyCount != p._sig) p.Changed(); }      // quelque chose s'est ajouté ou détaché : on montre les vraies pièces tout de suite
                int n = Mathf.Min(All.Count, 1 + All.Count / 8); for (int k = 0; k < n && All.Count > 0; k++) { _i = (_i + 1) % All.Count; All[_i].Tick(eye); }
            }
        }

        static Material Mat() { if (!_tried) { _tried = true; _mat = Mats.Own("BF_Proxy"); } return _mat; }

        /// <summary>near : distance (m) au-delà de laquelle l'objet est fusionné. anchor : la pièce centrale qui porte les limites d'affichage.</summary>
        public static void Attach(GameObject root, float near, Transform anchor = null, int min = 5)
        {
            if (root == null || Mat() == null || root.GetComponent<BodyProxy>() != null || root.GetComponentInChildren<SkinnedMeshRenderer>() != null) return;
            int n = 0; foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) if (r.enabled) n++; if (n < min) return;
            if (_driver == null) _driver = new GameObject("Fusion des corps lointains").AddComponent<Driver>();
            var p = root.AddComponent<BodyProxy>(); p._near = near; p._anchor = anchor != null ? anchor : root.transform; p._again = Time.time + Random.Range(0.3f, 1.2f); All.Add(p);
        }

        void OnDestroy() { All.Remove(this); if (_mesh != null) Destroy(_mesh); }

        void Changed() { Show(false); _again = Time.time + 2.5f; if (++_tries > 6) _again = float.MaxValue; Drop(); }
        void Drop() { if (_smr != null) Destroy(_smr.gameObject); _smr = null; if (_mesh != null) Destroy(_mesh); _mesh = null; _src.Clear(); }

        void Tick(Vector3 eye)
        {
            if (_anchor == null) { Show(false); return; }
            float d = (_anchor.position - eye).sqrMagnitude; bool want = !Off && Time.time > _again && d > (_far ? _near * _near * 0.85f : _near * _near);
            if (want == _far) return; if (want && (_mesh == null || transform.hierarchyCount != _sig)) { Drop(); if (!Build()) { _again = float.MaxValue; return; } } Show(want);
        }

        void Show(bool far)
        {
            if (_far == far) return; _far = far; foreach (var r in _src) if (r != null) r.forceRenderingOff = far; if (_smr != null) _smr.enabled = far;
        }

        static readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(), Mv = new List<Vector3>(), Mn = new List<Vector3>(); static readonly List<Color> C = new List<Color>(); static readonly List<Vector2> U = new List<Vector2>(); static readonly List<int> T = new List<int>(), Mt = new List<int>(); static readonly List<BoneWeight> W = new List<BoneWeight>();

        /// <summary>Matériau simple (couleur unie, opaque) qui peut être fusionné.</summary>
        static bool Simple(Material m, out Color c, out Vector2 uv)
        {
            c = Color.white; uv = Vector2.zero; if (m == null || m.shader == null || m.renderQueue >= 2450) return false; string s = m.shader.name; bool unlit = s.Contains("Unlit"); if (!unlit && !s.Contains("/Lit") && !s.Contains("Skin") && !s.Contains("Simple Lit")) return false;
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null && m.GetTexture("_BaseMap") != Texture2D.whiteTexture) return false; if (m.IsKeywordEnabled("_EMISSION") || !m.HasProperty("_BaseColor")) return false;
            c = m.GetColor("_BaseColor"); if (c.a < 0.99f) return false; c = c.linear; c.a = 1f; uv = new Vector2(unlit ? 1f : 0f, m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0f); return true;
        }

        static bool Add(MeshRenderer r, int bone, Matrix4x4? bake)
        {
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return false; var m = mf.sharedMesh; var ms = r.sharedMaterials; if (m.vertexCount > 2600 || ms.Length < m.subMeshCount) return false;
            foreach (var q in ms) if (!Simple(q, out _, out _)) return false;
            m.GetVertices(Mv); m.GetNormals(Mn); if (Mn.Count != Mv.Count) return false;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                Simple(ms[s], out var c, out var uv); m.GetTriangles(Mt, s); int b = V.Count; bool flip = bake.HasValue && bake.Value.determinant < 0f;
                // (un sommet par couleur : les pièces à plusieurs matériaux sont dédoublées)
                for (int i = 0; i < Mv.Count; i++) { V.Add(bake.HasValue ? bake.Value.MultiplyPoint3x4(Mv[i]) : Mv[i]); N.Add(bake.HasValue ? bake.Value.inverse.transpose.MultiplyVector(Mn[i]).normalized : Mn[i]); C.Add(c); U.Add(uv); W.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f }); }
                for (int i = 0; i + 2 < Mt.Count; i += 3) { T.Add(b + Mt[i]); T.Add(b + Mt[flip ? i + 2 : i + 1]); T.Add(b + Mt[flip ? i + 1 : i + 2]); }
            }
            return true;
        }
        static void Clear() { V.Clear(); N.Clear(); C.Clear(); U.Clear(); T.Clear(); W.Clear(); }

        bool Build()
        {
            Clear(); _src.Clear(); var bones = new List<Transform>(); var bounds = new Bounds(_anchor.position, Vector3.zero);
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) { if (!r.enabled || r.forceRenderingOff || r.transform.lossyScale.x * r.transform.lossyScale.y * r.transform.lossyScale.z < 0f) continue; if (!Add(r, bones.Count, null)) continue; bones.Add(r.transform); _src.Add(r); bounds.Encapsulate(r.bounds); if (V.Count > 14000) break; }
            if (_src.Count < 4) { _src.Clear(); return false; }
            _mesh = new Mesh { name = "Corps fusionné" }; _mesh.SetVertices(V); _mesh.SetNormals(N); _mesh.SetColors(C); _mesh.SetUVs(0, U); _mesh.boneWeights = W.ToArray(); var bp = new Matrix4x4[bones.Count]; for (int i = 0; i < bp.Length; i++) bp[i] = Matrix4x4.identity; _mesh.bindposes = bp; _mesh.SetTriangles(T, 0); _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4f);
            var g = new GameObject("Vu de loin"); g.layer = gameObject.layer; g.transform.SetParent(transform, false); _smr = g.AddComponent<SkinnedMeshRenderer>(); _smr.sharedMesh = _mesh; _smr.bones = bones.ToArray(); _smr.rootBone = _anchor; _smr.sharedMaterial = _mat; _smr.quality = SkinQuality.Bone1; _smr.updateWhenOffscreen = false; var sc = _anchor.lossyScale; float e = bounds.extents.magnitude + 0.25f; _smr.localBounds = new Bounds(_anchor.InverseTransformPoint(bounds.center), new Vector3(2f * e / Mathf.Max(0.01f, Mathf.Abs(sc.x)), 2f * e / Mathf.Max(0.01f, Mathf.Abs(sc.y)), 2f * e / Mathf.Max(0.01f, Mathf.Abs(sc.z)))); _smr.skinnedMotionVectors = false; _smr.enabled = false; _sig = transform.hierarchyCount; return true;
        }

        /// <summary>Fusionne définitivement des pièces fixes (panneaux, décors) posées sous un même parent.</summary>
        public static void Merge(Transform root, bool shadows = false)
        {
            if (Mat() == null) return; Clear(); var done = new List<GameObject>(); var inv = root.worldToLocalMatrix; foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) if (r.enabled && r.transform != root && r.GetComponent<TextMesh>() == null && Add(r, 0, inv * r.transform.localToWorldMatrix)) done.Add(r.gameObject);
            if (done.Count < 2) return; var m = new Mesh { name = "Pièces fusionnées", indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetUVs(0, U); m.SetTriangles(T, 0); m.RecalculateBounds(); var g = new GameObject("Fusion"); g.layer = root.gameObject.layer; g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = m; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = _mat; mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var q in done) { q.SetActive(false); Destroy(q); }
        }
    }
}
