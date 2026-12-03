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
    /// <summary>
    /// Style d'une tranche : anneaux concentriques (du bord vers le centre), chacun avec son matériau.
    /// Exemple chair : peau, graisse, fascia, muscle… Tout est de la géométrie (aucune image).
    /// </summary>
    public sealed class CapStyle
    {
        /// <summary>Matériau de chaque anneau, du bord vers le centre.</summary>
        public Material[] Mats;
        /// <summary>Fraction du rayon où finit chaque anneau (décroissant, le dernier vaut 0 = centre).</summary>
        public float[] Ends;
        /// <summary>Décalage (m) vers l'extérieur de la tranche : les os et organes passent devant la chair coupée.</summary>
        public float Lift;
        /// <summary>Relief (m) de l'intérieur : chair bosselée, humide.</summary>
        public float Lumps;
        /// <summary>Irrégularité des limites entre anneaux (fraction du rayon).</summary>
        public float Wobble;
        /// <summary>Épaisseur minimale (m) des anneaux extérieurs (peau, graisse) quelle que soit la taille de la coupe.</summary>
        public float[] MinThick;

        static readonly Dictionary<Material, CapStyle> SolidCache = new Dictionary<Material, CapStyle>();
        public static CapStyle Solid(Material m, float lift = 0f)
        {
            if (m == null) return null;
            if (lift == 0f && SolidCache.TryGetValue(m, out var c) && c != null) return c;
            var st = new CapStyle { Mats = new[] { m }, Ends = new[] { 0f }, Lift = lift };
            if (lift == 0f) SolidCache[m] = st;
            return st;
        }
    }

    public static class MeshSlicer
    {
        struct V { public Vector3 p, n; public Vector2 uv; }

        static V Lerp(V a, V b, float t) => new V { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t).normalized, uv = Vector2.Lerp(a.uv, b.uv, t) };

        /// <summary>Intérieur de chaque matériau (os → os coupé avec la moelle, organe → sa chair…). Sinon : le style par défaut de la coupe.</summary>
        public static readonly Dictionary<Material, CapStyle> InsideOf = new Dictionary<Material, CapStyle>();

        sealed class Builder
        {
            public readonly List<Vector3> P = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<List<int>> Subs = new List<List<int>>();
            public readonly List<List<int>> CapSubs = new List<List<int>>();
            public int Sub;
            public List<int> Skin { get { while (Subs.Count <= Sub) Subs.Add(new List<int>()); return Subs[Sub]; } }
            public List<int> CapSub(int slot) { while (CapSubs.Count <= slot) CapSubs.Add(new List<int>()); return CapSubs[slot]; }
            public void Tri(V a, V b, V c)
            {
                int i = P.Count;
                P.Add(a.p); N.Add(a.n); UV.Add(a.uv);
                P.Add(b.p); N.Add(b.n); UV.Add(b.uv);
                P.Add(c.p); N.Add(c.n); UV.Add(c.uv);
                var s = Skin; s.Add(i); s.Add(i + 1); s.Add(i + 2);
            }
            public Mesh Build(int subCount, int capSlots)
            {
                var m = new Mesh { name = "Morceau", indexFormat = P.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(P); m.SetNormals(N); m.SetUVs(0, UV);
                m.subMeshCount = subCount + capSlots;
                for (int s = 0; s < subCount; s++) m.SetTriangles(s < Subs.Count ? Subs[s] : new List<int>(), s);
                for (int s = 0; s < capSlots; s++) m.SetTriangles(s < CapSubs.Count ? CapSubs[s] : new List<int>(), subCount + s);
                m.RecalculateBounds();
                return m;
            }
        }

        struct Seg { public Vector3 a, b; public int sub; }

        /// <summary>Ancienne signature : tranche d'une seule couleur.</summary>
        public static bool Slice(Mesh mesh, Plane plane, out Mesh above, out Mesh below)
        {
            var ok = Slice(mesh, plane, new Material[0], CapStyle.Solid(CapMaterial(Flesh)), 1f, out above, out below, out _);
            return ok;
        }

        /// <summary>
        /// Coupe un maillage (repère local) par un plan (repère local). Chaque contour de la coupe (un os, un organe,
        /// la peau…) est refermé par une tranche en anneaux selon le matériau d'où il vient. unit = mètres par unité locale.
        /// mats = matériaux finaux (sous-maillages d'origine + tranches, fusionnés par matériau).
        /// </summary>
        public static bool Slice(Mesh mesh, Plane plane, Material[] srcMats, CapStyle def, float unit, out Mesh above, out Mesh below, out Material[] mats)
        {
            above = below = null; mats = null;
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
            var segs = new List<Seg>();
            var cut = new List<Vector3>(2);
            int subCount = mesh.subMeshCount;
            var tv = new V[3]; var td = new float[3];
            for (int sm = 0; sm < subCount; sm++)
            {
                A.Sub = B.Sub = sm;
                var tris = mesh.GetTriangles(sm);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    V Get(int k) => new V { p = verts[k], n = hasN ? norms[k] : Vector3.up, uv = hasUV ? uvs[k] : Vector2.zero };
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    float d0 = d[i0], d1 = d[i1], d2 = d[i2];
                    // Triangle entièrement d'un côté : copié tel quel (cas le plus fréquent, sans allocation)
                    if (d0 >= 0f && d1 >= 0f && d2 >= 0f) { A.Tri(Get(i0), Get(i1), Get(i2)); continue; }
                    if (d0 < 0f && d1 < 0f && d2 < 0f) { B.Tri(Get(i0), Get(i1), Get(i2)); continue; }
                    tv[0] = Get(i0); tv[1] = Get(i1); tv[2] = Get(i2);
                    td[0] = d0; td[1] = d1; td[2] = d2;
                    cut.Clear();
                    ClipTri(tv, td, A, B, cut);
                    if (cut.Count == 2 && (cut[0] - cut[1]).sqrMagnitude > 1e-14f) segs.Add(new Seg { a = cut[0], b = cut[1], sub = sm });
                }
            }
            if (segs.Count < 3) return false;
            // Matériaux d'origine (un par sous-maillage)
            var src = new Material[subCount];
            for (int i = 0; i < subCount; i++) src[i] = srcMats != null && srcMats.Length > 0 ? srcMats[Mathf.Min(i, srcMats.Length - 1)] : null;
            var slots = new List<Material>();
            float eps = Mathf.Max(1e-7f, mesh.bounds.size.magnitude * 2e-5f);
            foreach (var loop in Loops(segs, eps))
            {
                // Style : celui du matériau dont vient la plus grande partie du contour
                var counts = new Dictionary<int, int>(); int best = loop.sub; int bc = -1;
                foreach (var sb in loop.subs) { counts.TryGetValue(sb, out var c0); counts[sb] = ++c0; if (c0 > bc) { bc = c0; best = sb; } }
                CapStyle st = null;
                var sm0 = best < src.Length ? src[best] : null;
                if (sm0 != null) InsideOf.TryGetValue(sm0, out st);
                if (st == null) st = def ?? CapStyle.Solid(CapMaterial(Flesh));
                var slotIdx = new int[st.Mats.Length];
                for (int k = 0; k < st.Mats.Length; k++)
                {
                    int f = slots.IndexOf(st.Mats[k]);
                    if (f < 0) { slots.Add(st.Mats[k]); f = slots.Count - 1; }
                    slotIdx[k] = f;
                }
                RingCap(loop.pts, plane.normal, st, slotIdx, Mathf.Max(1e-6f, unit), A, B);
            }
            above = A.Build(subCount, slots.Count);
            below = B.Build(subCount, slots.Count);
            if (A.P.Count < 3 || B.P.Count < 3) return false;
            var all = new List<Material>(src); all.AddRange(slots);
            mats = all.ToArray();
            Dedupe(ref above, ref below, ref mats);
            return true;
        }

        sealed class Loop { public List<Vector3> pts = new List<Vector3>(); public List<int> subs = new List<int>(); public int sub; }

        /// <summary>Relie les segments de coupe bout à bout : un contour fermé par os, organe, membre…</summary>
        static List<Loop> Loops(List<Seg> segs, float eps)
        {
            var res = new List<Loop>();
            var map = new Dictionary<Vector3Int, List<int>>();
            Vector3Int K(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x / eps), Mathf.RoundToInt(p.y / eps), Mathf.RoundToInt(p.z / eps));
            for (int i = 0; i < segs.Count; i++)
            {
                foreach (var p in new[] { segs[i].a, segs[i].b })
                {
                    var k = K(p);
                    if (!map.TryGetValue(k, out var l)) map[k] = l = new List<int>(2);
                    l.Add(i);
                }
            }
            var used = new bool[segs.Count];
            int Find(Vector3 p, int not)
            {
                var k = K(p);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dz = -1; dz <= 1; dz++)
                            if (map.TryGetValue(new Vector3Int(k.x + dx, k.y + dy, k.z + dz), out var l))
                                foreach (var i in l)
                                    if (!used[i] && i != not && ((segs[i].a - p).sqrMagnitude < eps * eps * 9f || (segs[i].b - p).sqrMagnitude < eps * eps * 9f)) return i;
                return -1;
            }
            for (int s = 0; s < segs.Count; s++)
            {
                if (used[s]) continue;
                used[s] = true;
                var loop = new Loop { sub = segs[s].sub };
                loop.pts.Add(segs[s].a); loop.subs.Add(segs[s].sub);
                var start = segs[s].a; var cur = segs[s].b;
                for (int guard = 0; guard < segs.Count; guard++)
                {
                    if ((cur - start).sqrMagnitude < eps * eps * 9f) break;
                    loop.pts.Add(cur);
                    int n = Find(cur, -1);
                    if (n < 0) break;
                    used[n] = true;
                    loop.subs.Add(segs[n].sub);
                    cur = (segs[n].a - cur).sqrMagnitude < (segs[n].b - cur).sqrMagnitude ? segs[n].b : segs[n].a;
                }
                if (loop.pts.Count >= 3) res.Add(loop);
            }
            return res;
        }

        /// <summary>Tranche isolée (moignon arraché…) : contour en repère local, face tournée vers faceNormal.</summary>
        public static Mesh CapMesh(List<Vector3> loop, Vector3 faceNormal, CapStyle st, out Material[] mats)
        {
            var A = new Builder(); var Bd = new Builder();
            var slots = new int[st.Mats.Length];
            for (int i = 0; i < slots.Length; i++) slots[i] = i;
            RingCap(loop, -faceNormal, st, slots, 1f, A, Bd);
            var m = A.Build(0, st.Mats.Length);
            mats = st.Mats;
            return m;
        }

        static float Noise(float a, float seed) => Mathf.Sin(a * 3f + seed) * 0.5f + Mathf.Sin(a * 7f + seed * 1.7f) * 0.3f + Mathf.Sin(a * 13f + seed * 2.3f) * 0.2f;

        /// <summary>Tranche en anneaux concentriques d'un contour (les deux côtés de la coupe).</summary>
        static void RingCap(List<Vector3> pts, Vector3 n, CapStyle st, int[] slot, float unit, Builder above, Builder below)
        {
            int cnt = pts.Count;
            var c = Vector3.zero;
            // Centre pondéré par la longueur des côtés (plus stable que la moyenne des points)
            float tot = 0f;
            for (int i = 0; i < cnt; i++) { var a = pts[i]; var b = pts[(i + 1) % cnt]; float l = (b - a).magnitude; c += (a + b) * 0.5f * l; tot += l; }
            if (tot < 1e-9f) return;
            c /= tot;
            float rad = 0f;
            foreach (var p in pts) rad = Mathf.Max(rad, (p - c).magnitude);
            rad = Mathf.Max(rad * unit, 1e-5f); // rayon en mètres
            var u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var w = Vector3.Cross(n, u);
            var ang = new float[cnt];
            for (int i = 0; i < cnt; i++) ang[i] = Mathf.Atan2(Vector3.Dot(pts[i] - c, w), Vector3.Dot(pts[i] - c, u));
            int R = st.Mats.Length;
            // Limites d'anneaux : fraction du rayon, avec épaisseur minimale (peau, graisse) et irrégularité
            var ends = new float[R];
            float prev = 1f;
            for (int k = 0; k < R; k++)
            {
                float e = st.Ends != null && k < st.Ends.Length ? st.Ends[k] : 0f;
                if (st.MinThick != null && k < st.MinThick.Length && st.MinThick[k] > 0f && e > 0f) e = Mathf.Min(e, prev - st.MinThick[k] / rad);
                e = Mathf.Clamp(e, 0f, prev);
                ends[k] = e; prev = e;
            }
            float seed = Random.value * 50f;
            // Anneaux de points (k = 0 : le bord)
            var rings = new List<Vector3[]>();
            var lumps = new List<float[]>();
            rings.Add(pts.ToArray()); lumps.Add(new float[cnt]);
            for (int k = 0; k < R; k++)
            {
                if (ends[k] <= 0.001f) break;
                var ring = new Vector3[cnt]; var lu = new float[cnt];
                for (int i = 0; i < cnt; i++)
                {
                    float f = ends[k] * (1f + st.Wobble * Noise(ang[i], seed + k * 5.3f));
                    f = Mathf.Clamp(f, 0.02f, 0.995f);
                    ring[i] = c + (pts[i] - c) * f;
                    lu[i] = k >= 1 ? st.Lumps * (0.5f + 0.5f * Noise(ang[i] * 2f, seed + k)) : 0f;
                }
                rings.Add(ring); lumps.Add(lu);
            }
            float cl = st.Lumps * 0.8f;
            AddRings(above, rings, lumps, c, cl, -n, st, slot, unit);
            AddRings(below, rings, lumps, c, cl, n, st, slot, unit);
        }

        static void AddRings(Builder b, List<Vector3[]> rings, List<float[]> lumps, Vector3 c, float centerLump, Vector3 fn, CapStyle st, int[] slot, float unit)
        {
            float lift = st.Lift / unit;
            // La chair coupée se creuse (relief vers l'intérieur) : les os et organes, légèrement en avant, restent visibles
            float lsign = st.Lift > 0f ? 1f : -1f;
            int cnt = rings[0].Length;
            for (int k = 0; k < rings.Count; k++)
            {
                int matIdx = Mathf.Min(k, slot.Length - 1);
                var tri = b.CapSub(slot[matIdx]);
                var o = rings[k]; var lo = lumps[k];
                bool last = k == rings.Count - 1;
                if (last)
                {
                    // Centre : éventail
                    var cc = c + fn * (lift + lsign * centerLump / unit);
                    for (int i = 0; i < cnt; i++)
                    {
                        int j = (i + 1) % cnt;
                        Face(b, tri, cc, o[i] + fn * (lift + lsign * lo[i] / unit), o[j] + fn * (lift + lsign * lo[j] / unit), fn, st.Lumps > 0f && k > 0);
                    }
                }
                else
                {
                    var inn = rings[k + 1]; var li = lumps[k + 1];
                    for (int i = 0; i < cnt; i++)
                    {
                        int j = (i + 1) % cnt;
                        var a0 = o[i] + fn * (lift + lsign * lo[i] / unit); var a1 = o[j] + fn * (lift + lsign * lo[j] / unit);
                        var b0 = inn[i] + fn * (lift + lsign * li[i] / unit); var b1 = inn[j] + fn * (lift + lsign * li[j] / unit);
                        Face(b, tri, a0, a1, b1, fn, st.Lumps > 0f && k > 0);
                        Face(b, tri, a0, b1, b0, fn, st.Lumps > 0f && k > 0);
                    }
                }
            }
        }

        static void Face(Builder b, List<int> tri, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 fn, bool jitter)
        {
            int i = b.P.Count;
            Vector3 N() => jitter ? (fn + Random.insideUnitSphere * 0.35f).normalized : fn;
            b.P.Add(p0); b.N.Add(N()); b.UV.Add(Vector2.zero);
            b.P.Add(p1); b.N.Add(N()); b.UV.Add(Vector2.zero);
            b.P.Add(p2); b.N.Add(N()); b.UV.Add(Vector2.zero);
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), fn) < 0f) { tri.Add(i); tri.Add(i + 2); tri.Add(i + 1); }
            else { tri.Add(i); tri.Add(i + 1); tri.Add(i + 2); }
        }

        /// <summary>Fusionne les sous-maillages qui ont le même matériau (évite qu'ils se multiplient à chaque recoupe).</summary>
        static void Dedupe(ref Mesh a, ref Mesh b, ref Material[] mats)
        {
            var uniq = new List<Material>(); var map = new int[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                int f = mats[i] != null ? uniq.IndexOf(mats[i]) : -1;
                if (f < 0) { uniq.Add(mats[i]); f = uniq.Count - 1; }
                map[i] = f;
            }
            if (uniq.Count == mats.Length) return;
            foreach (var m in new[] { a, b })
            {
                var lists = new List<int>[uniq.Count];
                for (int k = 0; k < uniq.Count; k++) lists[k] = new List<int>();
                for (int s = 0; s < m.subMeshCount && s < map.Length; s++) lists[map[s]].AddRange(m.GetTriangles(s));
                m.subMeshCount = uniq.Count;
                for (int k = 0; k < uniq.Count; k++) m.SetTriangles(lists[k], k);
            }
            mats = uniq.ToArray();
        }

        static readonly List<V> _pa = new List<V>(4), _pb = new List<V>(4);
        static void ClipTri(V[] v, float[] d, Builder above, Builder below, List<Vector3> cut)
        {
            var pa = _pa; var pb = _pb; pa.Clear(); pb.Clear();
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

        public static void SplitRenderers(Transform root, Plane world, bool keepAbove, Transform freeRoot, Material cap,
                                          out float keptVol, out float freeVol, List<MeshFilter> keptPieces, List<MeshFilter> freePieces)
            => SplitRenderers(root, world, keepAbove, freeRoot, CapStyle.Solid(cap), out keptVol, out freeVol, keptPieces, freePieces);

        /// <summary>
        /// Coupe en deux tous les maillages sous root. Les morceaux du côté « libre » sont rattachés à freeRoot ;
        /// ceux du côté gardé restent en place. keepAbove : le côté positif du plan est gardé.
        /// cap = tranche par défaut (chair en couches…) ; les os et organes ont leur propre intérieur (MeshSlicer.InsideOf).
        /// </summary>
        public static void SplitRenderers(Transform root, Plane world, bool keepAbove, Transform freeRoot, CapStyle cap,
                                          out float keptVol, out float freeVol, List<MeshFilter> keptPieces, List<MeshFilter> freePieces)
        {
            keptVol = freeVol = 0f;
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null || mf.GetComponent<TextMesh>() != null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                var t = mf.transform;
                // Plaies, os et moignons (mode gore) : jamais découpés, ils suivent le morceau du côté où ils sont
                var ga = mf.GetComponentInParent<GoreAttach>(true);
                if (ga != null)
                {
                    if (ga.transform.parent != null && ga.transform.IsChildOf(root) && (world.GetDistanceToPoint(ga.transform.position) >= 0f) != keepAbove)
                        ga.transform.SetParent(freeRoot, true);
                    continue;
                }
                var lp = ToLocal(t, world);
                var ls = t.lossyScale;
                float unit = Mathf.Max(1e-5f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
                if (mf.sharedMesh.isReadable && Slice(mf.sharedMesh, lp, mr.sharedMaterials, cap, unit, out var up, out var down, out var newMats))
                {
                    var keepM = keepAbove ? up : down;
                    var freeM = keepAbove ? down : up;
                    // La pièce gardée remplace l'ancienne ; la pièce libre est une copie placée au même endroit
                    var go = new GameObject(t.name + " (coupé)");
                    go.layer = Layers.Debris;
                    go.transform.SetPositionAndRotation(t.position, t.rotation);
                    go.transform.localScale = t.lossyScale;
                    go.transform.SetParent(freeRoot, true);
                    go.AddComponent<MeshFilter>().sharedMesh = freeM;
                    var r2 = go.AddComponent<MeshRenderer>();
                    r2.sharedMaterials = newMats;
                    r2.enabled = mr.enabled;
                    r2.shadowCastingMode = mr.shadowCastingMode;
                    if (mf.GetComponent<Anatomy.Marker>() != null) go.AddComponent<Anatomy.Marker>();
                    mf.sharedMesh = keepM;
                    mr.sharedMaterials = newMats;
                    keptVol += Volume(keepM, t); freeVol += Volume(freeM, go.transform);
                    keptPieces?.Add(mf); freePieces?.Add(go.GetComponent<MeshFilter>());
                }
                else
                {
                    // Entièrement d'un côté : on le déplace s'il est du côté libre
                    float side = world.GetDistanceToPoint(t.TransformPoint(mf.sharedMesh.bounds.center));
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

        /// <summary>Donne des collisions convexes aux morceaux assez gros d'un objet libre.</summary>
        public static void AddColliders(List<MeshFilter> pieces, int layer)
        {
            pieces.RemoveAll(p => p == null || p.GetComponentInParent<GoreAttach>() != null || p.GetComponent<Anatomy.Marker>() != null);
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
        public CapStyle CapMat;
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
            MeshSlicer.SplitRenderers(transform, world, true, other.transform, CapMat != null && Settings.Gore ? CapMat : CapStyle.Solid(MeshSlicer.CapMaterial(Inside)), out float kv, out float fv, kept, free);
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
