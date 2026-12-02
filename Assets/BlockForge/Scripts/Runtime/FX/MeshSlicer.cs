using System.Collections.Generic;
using BlockForge.Items;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Découpe réelle des maillages : un plan (celui de la lame, dans le sens du coup) coupe chaque morceau en deux.
    /// La face coupée est refermée par une « tranche » de la couleur de l'intérieur (chair, os, pierre, fruit…).
    /// Les pièces restent convexes, donc elles peuvent être recoupées autant de fois qu'on veut.
    /// </summary>
    public static class MeshSlicer
    {
        struct V { public Vector3 p, n; public Vector2 uv; }

        static V Lerp(V a, V b, float t) => new V { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t).normalized, uv = Vector2.Lerp(a.uv, b.uv, t) };

        sealed class Builder
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            // Un sous-maillage par matériau d'origine, puis la tranche (dernier sous-maillage)
            public readonly List<List<int>> Subs = new List<List<int>>();
            public readonly List<int> Cap = new List<int>();
            public int Sub;
            public List<int> Skin { get { while (Subs.Count <= Sub) Subs.Add(new List<int>()); return Subs[Sub]; } }
            public void Tri(V a, V b, V c)
            {
                int i = P.Count;
                P.Add(a.p); N.Add(a.n); UV.Add(a.uv);
                P.Add(b.p); N.Add(b.n); UV.Add(b.uv);
                P.Add(c.p); N.Add(c.n); UV.Add(c.uv);
                var s = Skin; s.Add(i); s.Add(i + 1); s.Add(i + 2);
            }
            public Mesh Build(int subCount)
            {
                var m = new Mesh { name = "Morceau", indexFormat = P.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(P); m.SetNormals(N); m.SetUVs(0, UV);
                m.subMeshCount = subCount + 1;
                for (int s = 0; s < subCount; s++) m.SetTriangles(s < Subs.Count ? Subs[s] : new List<int>(), s);
                m.SetTriangles(Cap, subCount);
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>Coupe un maillage (repère local) par un plan (repère local). Faux si le plan ne le traverse pas.</summary>
        public static bool Slice(Mesh mesh, Plane plane, out Mesh above, out Mesh below)
        {
            above = below = null;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var uvs = mesh.uv;
            bool hasN = norms != null && norms.Length == verts.Length, hasUV = uvs != null && uvs.Length == verts.Length;
            int pos = 0, neg = 0;
            var d = new float[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                d[i] = plane.GetDistanceToPoint(verts[i]);
                if (d[i] > 1e-5f) pos++; else if (d[i] < -1e-5f) neg++;
            }
            if (pos == 0 || neg == 0) return false;

            var A = new Builder(); var B = new Builder();
            var cut = new List<Vector3>();
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                A.Sub = B.Sub = sm;
                var tris = mesh.GetTriangles(sm);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    V Get(int k) => new V { p = verts[k], n = hasN ? norms[k] : Vector3.up, uv = hasUV ? uvs[k] : Vector2.zero };
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    var tv = new[] { Get(i0), Get(i1), Get(i2) };
                    var td = new[] { d[i0], d[i1], d[i2] };
                    ClipTri(tv, td, A, B, cut);
                }
            }
            if (cut.Count < 3) return false;
            Cap(cut, plane, A, B);
            above = A.Build(mesh.subMeshCount);
            below = B.Build(mesh.subMeshCount);
            return A.P.Count >= 3 && B.P.Count >= 3;
        }

        static void ClipTri(V[] v, float[] d, Builder above, Builder below, List<Vector3> cut)
        {
            var pa = new List<V>(4); var pb = new List<V>(4);
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3;
                bool ia = d[i] >= 0f, ja = d[j] >= 0f;
                if (ia) pa.Add(v[i]); else pb.Add(v[i]);
                if (ia != ja)
                {
                    float t = d[i] / (d[i] - d[j]);
                    var x = Lerp(v[i], v[j], t);
                    pa.Add(x); pb.Add(x);
                    cut.Add(x.p);
                }
            }
            for (int k = 1; k + 1 < pa.Count; k++) above.Tri(pa[0], pa[k], pa[k + 1]);
            for (int k = 1; k + 1 < pb.Count; k++) below.Tri(pb[0], pb[k], pb[k + 1]);
        }

        /// <summary>Referme la coupe : polygone de section trié autour de son centre, triangulé en éventail.</summary>
        static void Cap(List<Vector3> pts, Plane plane, Builder above, Builder below)
        {
            var uniq = new List<Vector3>();
            foreach (var p in pts)
            {
                bool dup = false;
                foreach (var q in uniq) if ((p - q).sqrMagnitude < 1e-8f) { dup = true; break; }
                if (!dup) uniq.Add(p);
            }
            if (uniq.Count < 3) return;
            var c = Vector3.zero;
            foreach (var p in uniq) c += p;
            c /= uniq.Count;
            var n = plane.normal;
            var u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var w = Vector3.Cross(n, u);
            uniq.Sort((a, b) => Mathf.Atan2(Vector3.Dot(a - c, w), Vector3.Dot(a - c, u)).CompareTo(Mathf.Atan2(Vector3.Dot(b - c, w), Vector3.Dot(b - c, u))));
            float size = 0f;
            foreach (var p in uniq) size = Mathf.Max(size, (p - c).magnitude);
            size = Mathf.Max(size, 1e-4f);
            // UV radiales normalisées : centre de la section = (0.5, 0.5), bord = cercle de rayon 0.5 dans toutes les
            // directions. Les textures de coupe (peau, graisse, muscle, os au centre) suivent ainsi la forme réelle.
            Vector2 UVp(Vector3 p)
            {
                float du = Vector3.Dot(p - c, u), dw = Vector3.Dot(p - c, w);
                float m = Mathf.Sqrt(du * du + dw * dw);
                if (m < 1e-6f) return new Vector2(0.5f, 0.5f);
                return new Vector2(0.5f + du / m * 0.5f, 0.5f + dw / m * 0.5f);
            }
            for (int i = 0; i < uniq.Count; i++)
            {
                var p0 = uniq[i]; var p1 = uniq[(i + 1) % uniq.Count];
                // Côté « dessus » : la tranche regarde vers -n ; côté « dessous » : vers +n
                AddCap(above, c, p1, p0, -n, UVp);
                AddCap(below, c, p0, p1, n, UVp);
            }
        }

        static void AddCap(Builder b, Vector3 c, Vector3 p0, Vector3 p1, Vector3 n, System.Func<Vector3, Vector2> uv)
        {
            int i = b.P.Count;
            b.P.Add(c); b.N.Add(n); b.UV.Add(uv(c));
            b.P.Add(p0); b.N.Add(n); b.UV.Add(uv(p0));
            b.P.Add(p1); b.N.Add(n); b.UV.Add(uv(p1));
            // Orientation : la face doit regarder dans le sens de n
            if (Vector3.Dot(Vector3.Cross(p0 - c, p1 - c), n) < 0f) { b.Cap.Add(i); b.Cap.Add(i + 2); b.Cap.Add(i + 1); }
            else { b.Cap.Add(i); b.Cap.Add(i + 1); b.Cap.Add(i + 2); }
        }

        /// <summary>Plan monde → plan dans le repère local d'un objet (gère les échelles non uniformes).</summary>
        public static Plane ToLocal(Transform t, Plane world)
        {
            var p = -world.normal * world.distance;
            var n = world.normal;
            var u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var w = Vector3.Cross(n, u);
            var a = t.InverseTransformPoint(p); var b = t.InverseTransformPoint(p + u); var c = t.InverseTransformPoint(p + w);
            var lp = new Plane(a, b, c);
            if (lp.GetDistanceToPoint(t.InverseTransformPoint(p + n)) < 0f) lp.Flip();
            return lp;
        }

        static float Volume(Mesh m, Transform t)
        {
            var s = Vector3.Scale(m.bounds.size, t.lossyScale);
            return Mathf.Abs(s.x * s.y * s.z);
        }

        /// <summary>
        /// Coupe en deux tous les maillages sous root. Les morceaux du côté « libre » sont rattachés à freeRoot ;
        /// ceux du côté gardé restent en place. keepAbove : le côté positif du plan est gardé.
        /// Renvoie le volume (approx.) gardé et libéré, et le maillage principal de chaque côté (pour les collisions).
        /// </summary>
        public static void SplitRenderers(Transform root, Plane world, bool keepAbove, Transform freeRoot, Material cap,
                                          out float keptVol, out float freeVol, List<MeshFilter> keptPieces, List<MeshFilter> freePieces,
                                          System.Func<MeshFilter, Material> capFor = null)
        {
            keptVol = freeVol = 0f;
            var filters = root.GetComponentsInChildren<MeshFilter>();
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null || mf.GetComponent<TextMesh>() != null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var t = mf.transform;
                // Plaies, os et moignons (mode gore) : jamais découpés, ils suivent le morceau du côté où ils sont
                var ga = mf.GetComponentInParent<GoreAttach>();
                if (ga != null)
                {
                    if (ga.transform.parent != null && ga.transform.IsChildOf(root) && (world.GetDistanceToPoint(ga.transform.position) >= 0f) != keepAbove)
                        ga.transform.SetParent(freeRoot, true);
                    continue;
                }
                var lp = ToLocal(t, world);
                if (Slice(mf.sharedMesh, lp, out var up, out var down))
                {
                    var keepM = keepAbove ? up : down;
                    var freeM = keepAbove ? down : up;
                    var mat = mr.sharedMaterial;
                    var capM = capFor != null ? (capFor(mf) ?? cap) : cap;
                    // La pièce gardée remplace l'ancienne ; la pièce libre est une copie placée au même endroit
                    var go = new GameObject(t.name + " (coupé)");
                    go.layer = Layers.Debris;
                    go.transform.SetPositionAndRotation(t.position, t.rotation);
                    go.transform.localScale = t.lossyScale;
                    go.transform.SetParent(freeRoot, true);
                    var newMats = WithCap(mr.sharedMaterials, mf.sharedMesh.subMeshCount, capM, ref keepM, ref freeM);
                    go.AddComponent<MeshFilter>().sharedMesh = freeM;
                    var r2 = go.AddComponent<MeshRenderer>();
                    r2.sharedMaterials = newMats;
                    mf.sharedMesh = keepM;
                    mr.sharedMaterials = newMats;
                    keptVol += Volume(keepM, t); freeVol += Volume(freeM, go.transform);
                    keptPieces?.Add(mf); freePieces?.Add(go.GetComponent<MeshFilter>());
                }
                else
                {
                    // Entièrement d'un côté : on le déplace s'il est du côté libre
                    float side = world.GetDistanceToPoint(mr.bounds.center);
                    bool above = side >= 0f;
                    if (above != keepAbove)
                    {
                        t.SetParent(freeRoot, true);
                        foreach (var c in t.GetComponentsInChildren<Transform>()) c.gameObject.layer = Layers.Debris;
                        freeVol += Volume(mf.sharedMesh, t);
                        freePieces?.Add(mf);
                    }
                    else { keptVol += Volume(mf.sharedMesh, t); keptPieces?.Add(mf); }
                }
            }
        }

        /// <summary>
        /// Matériaux après une coupe : ceux d'origine (un par sous-maillage) + la tranche. Si le dernier matériau
        /// était déjà la même tranche (morceau recoupé), les deux sous-maillages de tranche sont fusionnés.
        /// </summary>
        static Material[] WithCap(Material[] mats, int subCount, Material cap, ref Mesh keep, ref Mesh free)
        {
            var list = new List<Material>();
            for (int i = 0; i < subCount; i++) list.Add(i < mats.Length ? mats[i] : (mats.Length > 0 ? mats[mats.Length - 1] : cap));
            if (subCount > 0 && list[subCount - 1] == cap)
            {
                keep = MergeLast(keep); free = MergeLast(free);
                return list.ToArray();
            }
            list.Add(cap);
            return list.ToArray();
        }

        static Mesh MergeLast(Mesh m)
        {
            int n = m.subMeshCount;
            if (n < 2) return m;
            var a = new List<int>(m.GetTriangles(n - 2)); a.AddRange(m.GetTriangles(n - 1));
            var keepTris = new List<int[]>();
            for (int s = 0; s < n - 2; s++) keepTris.Add(m.GetTriangles(s));
            m.subMeshCount = n - 1;
            for (int s = 0; s < n - 2; s++) m.SetTriangles(keepTris[s], s);
            m.SetTriangles(a, n - 2);
            return m;
        }

        /// <summary>Donne des collisions convexes aux morceaux assez gros d'un objet libre.</summary>
        public static void AddColliders(List<MeshFilter> pieces, int layer)
        {
            pieces.RemoveAll(p => p == null || p.GetComponentInParent<GoreAttach>() != null);
            int n = 0;
            foreach (var mf in pieces)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var s = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                if (s.x < 0.03f && s.y < 0.03f && s.z < 0.03f) continue;
                foreach (var old in mf.GetComponents<Collider>()) Object.Destroy(old);
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                mf.gameObject.layer = layer;
                if (++n >= 12) break;
            }
        }

        static readonly Dictionary<Color, Material> CapMats = new Dictionary<Color, Material>();
        public static Material CapMaterial(Color c) { if (!CapMats.TryGetValue(c, out var m)) CapMats[c] = m = Mats.Lit(c, 0.35f); return m; }

        public static readonly Color Flesh = new Color(0.62f, 0.07f, 0.07f);
    }

    /// <summary>
    /// Objet ou morceau qui peut être découpé par une lame (morceaux de créatures, fruits, citrouilles…).
    /// </summary>
    public sealed class Sliceable : MonoBehaviour
    {
        public Color Inside = MeshSlicer.Flesh;
        public bool Bleeds = true;
        /// <summary>Matériau de la tranche (mode gore : chair, graisse, os…). Null = couleur unie Inside.</summary>
        public Material CapMat;
        /// <summary>Mode gore : chaque nouvelle coupe fait un moignon qui saigne.</summary>
        public float BleedStrength;
        public float MinVolume = 0.0006f;
        float _nextCut;
        static int _alive;
        const int MaxPieces = 160;

        void OnEnable() => _alive++;
        void OnDisable() => _alive--;

        /// <summary>Coupe cet objet le long du plan (monde). Renvoie la nouvelle moitié, ou null.</summary>
        public GameObject Cut(Plane world, Vector3 point, Vector3 push)
        {
            if (Time.time < _nextCut || _alive >= MaxPieces) return null;
            var rb = GetComponent<Rigidbody>();
            if (rb == null) return null;
            _nextCut = Time.time + 0.12f;
            var other = new GameObject(name);
            other.layer = Layers.Debris;
            other.transform.SetPositionAndRotation(transform.position, transform.rotation);
            var kept = new List<MeshFilter>(); var free = new List<MeshFilter>();
            MeshSlicer.SplitRenderers(transform, world, true, other.transform, CapMat != null && Settings.Gore ? CapMat : MeshSlicer.CapMaterial(Inside), out float kv, out float fv, kept, free);
            if (fv < MinVolume || kv < MinVolume || free.Count == 0)
            {
                // Trop petit pour être recoupé : on remet les morceaux libres en place
                foreach (var mf in free) if (mf != null) mf.transform.SetParent(transform, true);
                Destroy(other);
                return null;
            }
            float total = kv + fv;
            var rb2 = other.AddComponent<Rigidbody>();
            rb2.mass = Mathf.Max(0.05f, rb.mass * fv / total);
            rb.mass = Mathf.Max(0.05f, rb.mass * kv / total);
            rb2.interpolation = RigidbodyInterpolation.Interpolate;
            rb2.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb2.linearVelocity = rb.linearVelocity + push;
            rb2.angularVelocity = rb.angularVelocity;
            rb.linearVelocity -= push * 0.4f;
            MeshSlicer.AddColliders(kept, gameObject.layer);
            MeshSlicer.AddColliders(free, Layers.Debris);
            var s2 = other.AddComponent<Sliceable>();
            s2.Inside = Inside; s2.Bleeds = Bleeds; s2.MinVolume = MinVolume; s2.CapMat = CapMat; s2.BleedStrength = BleedStrength * 0.7f;
            if (other.GetComponent<Grabbable>() == null) other.AddComponent<Grabbable>().DisplayName = "Morceau";
            other.AddComponent<AutoDestroy>().Init(90f);
            // Nourriture coupée : chaque moitié reste mangeable
            var food = GetComponent<Items.Food>();
            if (food != null) { var f2 = other.AddComponent<Items.Food>(); f2.CopyFrom(food, fv / total); food.Nutrition *= kv / total; }
            if (Bleeds && Settings.BloodOn) FX.Hit(point, Inside, 14);
            if (Bleeds && Settings.Gore && BleedStrength > 0.05f)
            {
                // Les deux nouvelles tranches saignent
                var cc = world.ClosestPointOnPlane(point);
                Gore.Stump(transform, cc, -world.normal, BleedStrength, 0f);
                Gore.Stump(other.transform, cc, world.normal, BleedStrength * 0.8f, 0f);
                Gore.Spray(cc, push.sqrMagnitude > 0.01f ? push.normalized : Vector3.up, BleedStrength, 2.5f);
                Sfx.Play("combat/gore_squelch", point, 0.7f, Random.Range(0.9f, 1.1f));
            }
            Sandbox.Register(other);
            return other;
        }
    }
}
