using System.Collections.Generic;
using BlockForge.Enemies;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Anatomie interne en vraie géométrie (aucune image) : squelette complet (crâne, mâchoire et dents, colonne,
    /// côtes et cartilages, sternum, clavicules, omoplates, bassin, humérus, radius et cubitus, os des mains, fémur,
    /// tibia et péroné, os des pieds) et organes (cerveau, cervelet, cœur, aorte, veine cave, trachée, œsophage,
    /// poumons, foie, estomac, rate, reins, intestin grêle, côlon, vessie).
    /// Chaque morceau du corps a sa propre anatomie, cachée tant qu'il n'est pas ouvert ; une découpe coupe les os et
    /// les organes avec leur intérieur propre (os cortical et moelle, myocarde et cavités, matière grise et blanche…).
    /// </summary>
    public static class Anatomy
    {
        /// <summary>Marque les maillages anatomiques (cachés jusqu'à la découpe, sans collisions).</summary>
        public sealed class Marker : MonoBehaviour { }

        // ───────────────────────── Matériaux ─────────────────────────
        public enum M { Bone, Cartilage, Teeth, Brain, Heart, Artery, Vein, Lung, Liver, Stomach, Spleen, Kidney, Gut, Colon, Bladder, Trachea, Count }
        static Material[] _mats;

        public static Material Mat(M m) { Init(); return _mats[(int)m]; }
        public static Material SkullMaterial { get { Init(); return _skullMat; } }

        static void Init()
        {
            if (_mats != null && _mats[0] != null) return;
            _mats = new Material[(int)M.Count];
            Material L(Color c, float sm) => new Material(Mats.Lit(c, sm)) { name = "Anatomie" };
            _mats[(int)M.Bone] = L(new Color(0.88f, 0.83f, 0.72f), 0.35f);
            _mats[(int)M.Cartilage] = L(new Color(0.82f, 0.86f, 0.88f), 0.65f);
            _mats[(int)M.Teeth] = L(new Color(0.95f, 0.93f, 0.86f), 0.7f);
            _mats[(int)M.Brain] = L(new Color(0.8f, 0.63f, 0.63f), 0.6f);
            _mats[(int)M.Heart] = L(new Color(0.46f, 0.07f, 0.08f), 0.65f);
            _mats[(int)M.Artery] = L(new Color(0.62f, 0.1f, 0.1f), 0.7f);
            _mats[(int)M.Vein] = L(new Color(0.28f, 0.14f, 0.32f), 0.7f);
            _mats[(int)M.Lung] = L(new Color(0.8f, 0.45f, 0.49f), 0.45f);
            _mats[(int)M.Liver] = L(new Color(0.34f, 0.08f, 0.07f), 0.7f);
            _mats[(int)M.Stomach] = L(new Color(0.8f, 0.55f, 0.52f), 0.65f);
            _mats[(int)M.Spleen] = L(new Color(0.3f, 0.06f, 0.12f), 0.65f);
            _mats[(int)M.Kidney] = L(new Color(0.44f, 0.11f, 0.1f), 0.65f);
            _mats[(int)M.Gut] = L(new Color(0.86f, 0.6f, 0.56f), 0.72f);
            _mats[(int)M.Colon] = L(new Color(0.74f, 0.52f, 0.44f), 0.68f);
            _mats[(int)M.Bladder] = L(new Color(0.84f, 0.72f, 0.58f), 0.6f);
            _mats[(int)M.Trachea] = L(new Color(0.85f, 0.75f, 0.74f), 0.6f);

            // Intérieurs (tranches) : anneaux concentriques
            CapStyle S(float lift, float lumps, float wob, params (Color c, float end, float sm)[] rings)
            {
                var st = new CapStyle { Lift = lift, Lumps = lumps, Wobble = wob, Mats = new Material[rings.Length], Ends = new float[rings.Length] };
                for (int i = 0; i < rings.Length; i++) { st.Mats[i] = L(rings[i].c, rings[i].sm); st.Ends[i] = rings[i].end; }
                return st;
            }
            var bone = S(0.0006f, 0f, 0.1f, (new Color(0.9f, 0.85f, 0.74f), 0.62f, 0.3f), (new Color(0.72f, 0.42f, 0.3f), 0.5f, 0.4f), (new Color(0.5f, 0.1f, 0.07f), 0f, 0.6f));
            var skull = S(0.0006f, 0f, 0.04f, (new Color(0.9f, 0.85f, 0.74f), 0.94f, 0.3f), (new Color(0.66f, 0.36f, 0.27f), 0.89f, 0.4f), (new Color(0.88f, 0.82f, 0.7f), 0.86f, 0.3f), (new Color(0.5f, 0.1f, 0.08f), 0f, 0.6f));
            var cart = S(0.0006f, 0f, 0.05f, (new Color(0.86f, 0.9f, 0.9f), 0f, 0.6f));
            var teeth = S(0.0007f, 0f, 0.05f, (new Color(0.96f, 0.94f, 0.88f), 0.55f, 0.7f), (new Color(0.92f, 0.82f, 0.6f), 0.3f, 0.5f), (new Color(0.75f, 0.25f, 0.25f), 0f, 0.5f));
            var brain = S(0.0012f, 0.0012f, 0.22f, (new Color(0.68f, 0.52f, 0.52f), 0.78f, 0.55f), (new Color(0.93f, 0.87f, 0.83f), 0.12f, 0.55f), (new Color(0.55f, 0.2f, 0.22f), 0f, 0.7f));
            var heart = S(0.0009f, 0.001f, 0.18f, (new Color(0.56f, 0.1f, 0.1f), 0.42f, 0.6f), (new Color(0.18f, 0.0f, 0.01f), 0f, 0.9f));
            var vessel = S(0.0009f, 0f, 0.05f, (new Color(0.7f, 0.25f, 0.25f), 0.7f, 0.6f), (new Color(0.22f, 0.0f, 0.01f), 0f, 0.95f));
            var lung = S(0.0009f, 0.0018f, 0.12f, (new Color(0.72f, 0.3f, 0.36f), 0.9f, 0.4f), (new Color(0.62f, 0.2f, 0.27f), 0f, 0.45f));
            var liver = S(0.0009f, 0.0014f, 0.1f, (new Color(0.4f, 0.09f, 0.07f), 0f, 0.75f));
            var stomach = S(0.0009f, 0.001f, 0.08f, (new Color(0.74f, 0.38f, 0.38f), 0.78f, 0.6f), (new Color(0.48f, 0.36f, 0.22f), 0f, 0.85f));
            var spleen = S(0.0009f, 0.001f, 0.1f, (new Color(0.36f, 0.05f, 0.12f), 0f, 0.7f));
            var kidney = S(0.0009f, 0.0008f, 0.14f, (new Color(0.5f, 0.14f, 0.11f), 0.58f, 0.6f), (new Color(0.64f, 0.27f, 0.24f), 0.2f, 0.6f), (new Color(0.88f, 0.8f, 0.6f), 0f, 0.5f));
            var gut = S(0.001f, 0f, 0.06f, (new Color(0.8f, 0.48f, 0.45f), 0.55f, 0.7f), (new Color(0.38f, 0.22f, 0.14f), 0f, 0.9f));
            var bladder = S(0.0009f, 0f, 0.06f, (new Color(0.8f, 0.6f, 0.52f), 0.8f, 0.6f), (new Color(0.85f, 0.75f, 0.35f), 0f, 0.95f));
            var trachea = S(0.0009f, 0f, 0.04f, (new Color(0.86f, 0.88f, 0.88f), 0.7f, 0.6f), (new Color(0.12f, 0.05f, 0.05f), 0f, 0.6f));
            Reg(M.Bone, bone); Reg(M.Cartilage, cart); Reg(M.Teeth, teeth); Reg(M.Brain, brain); Reg(M.Heart, heart);
            Reg(M.Artery, vessel); Reg(M.Vein, vessel); Reg(M.Lung, lung); Reg(M.Liver, liver); Reg(M.Stomach, stomach);
            Reg(M.Spleen, spleen); Reg(M.Kidney, kidney); Reg(M.Gut, gut); Reg(M.Colon, gut); Reg(M.Bladder, bladder); Reg(M.Trachea, trachea);
            _skull = skull;
            MeshSlicer.InsideOf[_skullMat = L(new Color(0.88f, 0.83f, 0.72f), 0.35f)] = skull;
            // Les tranches de tranches gardent leur aspect : chaque anneau se recoupe comme lui-même
            foreach (var st in new[] { bone, skull, cart, teeth, brain, heart, vessel, lung, liver, stomach, spleen, kidney, gut, bladder, trachea })
                foreach (var m in st.Mats) if (!MeshSlicer.InsideOf.ContainsKey(m)) MeshSlicer.InsideOf[m] = CapStyle.Solid(m, st.Lift);
        }
        static CapStyle _skull;
        static Material _skullMat;
        static void Reg(M m, CapStyle st) => MeshSlicer.InsideOf[_mats[(int)m]] = st;

        // ───────────────────────── Construction de maillages ─────────────────────────
        /// <summary>Maillage à plusieurs matériaux (un sous-maillage par matériau anatomique).</summary>
        public sealed class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<int>[] T = new List<int>[(int)M.Count + 1];
            public MB() { for (int i = 0; i < T.Length; i++) T[i] = new List<int>(); }
            int _seed = 1;
            float Rnd() { _seed = (_seed * 1103515245 + 12345) & 0x7fffffff; return (_seed & 0xffff) / 65535f; }

            /// <summary>Ellipsoïde (bosselé, déformable) : organes, têtes d'os, crâne…</summary>
            public void Ellipsoid(int mat, Vector3 c, Vector3 r, Quaternion q, int seg = 14, int rings = 10, float bump = 0.04f, System.Func<Vector3, Vector3, Vector3> deform = null)
            {
                int b = V.Count;
                float s1 = Rnd() * 10f, s2 = Rnd() * 10f;
                for (int i = 0; i <= rings; i++)
                {
                    float lat = Mathf.PI * (i / (float)rings - 0.5f);
                    for (int j = 0; j <= seg; j++)
                    {
                        float lon = 2f * Mathf.PI * (j % seg) / seg;
                        var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                        float k = 1f + bump * Mathf.Sin(d.x * 7f + s1) * Mathf.Sin(d.y * 6f + s2) * Mathf.Sin(d.z * 5f + 1.7f);
                        var p = Vector3.Scale(d * k, r);
                        if (deform != null) p = deform(d, p);
                        V.Add(c + q * p);
                    }
                }
                var t = T[mat];
                for (int i = 0; i < rings; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        int a = b + i * (seg + 1) + j, a2 = a + seg + 1;
                        t.Add(a); t.Add(a + 1); t.Add(a2);
                        t.Add(a + 1); t.Add(a2 + 1); t.Add(a2);
                    }
            }

            /// <summary>Tube le long d'un chemin (os longs, côtes, vaisseaux, intestins), fermé aux deux bouts.</summary>
            public void Tube(int mat, IList<Vector3> path, IList<float> rad, int sides = 8, float flat = 1f, Vector3? up = null, float bump = 0.05f)
            {
                int n = path.Count;
                if (n < 2) return;
                int b = V.Count;
                var t = T[mat];
                Vector3 prevN = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    var tan = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                    Vector3 nrm;
                    if (i == 0) { var refv = up ?? (Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right); nrm = Vector3.Cross(tan, Vector3.Cross(refv, tan)).normalized; }
                    else nrm = Vector3.ProjectOnPlane(prevN, tan).normalized;
                    if (nrm.sqrMagnitude < 0.5f) nrm = Vector3.Cross(tan, Vector3.right).normalized;
                    prevN = nrm;
                    var bin = Vector3.Cross(tan, nrm);
                    float r = rad[Mathf.Min(i, rad.Count - 1)];
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = 2f * Mathf.PI * (s % sides) / sides;
                        float k = 1f + bump * Mathf.Sin(a * 3f + i * 1.3f + Rnd());
                        V.Add(path[i] + (nrm * Mathf.Cos(a) * flat + bin * Mathf.Sin(a)) * r * k);
                    }
                }
                for (int i = 0; i < n - 1; i++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = b + i * (sides + 1) + s, a2 = a + sides + 1;
                        t.Add(a); t.Add(a2); t.Add(a + 1);
                        t.Add(a + 1); t.Add(a2); t.Add(a2 + 1);
                    }
                // Bouts fermés
                int c0 = V.Count; V.Add(path[0]);
                for (int s = 0; s < sides; s++) { t.Add(c0); t.Add(b + s); t.Add(b + s + 1); }
                int c1 = V.Count; V.Add(path[n - 1]);
                int last = b + (n - 1) * (sides + 1);
                for (int s = 0; s < sides; s++) { t.Add(c1); t.Add(last + s + 1); t.Add(last + s); }
            }

            public void Tube(int mat, Vector3 a, Vector3 b, float ra, float rb, int sides = 8, int segs = 4)
            {
                var p = new List<Vector3>(); var r = new List<float>();
                for (int i = 0; i <= segs; i++) { float u = i / (float)segs; p.Add(Vector3.Lerp(a, b, u)); r.Add(Mathf.Lerp(ra, rb, u)); }
                Tube(mat, p, r, sides);
            }

            public Mesh Build(out Material[] mats)
            {
                Init();
                var m = new Mesh { name = "Anatomie", indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(V);
                var used = new List<int>();
                for (int i = 0; i < T.Length; i++) if (T[i].Count > 0) used.Add(i);
                m.subMeshCount = used.Count;
                mats = new Material[used.Count];
                for (int k = 0; k < used.Count; k++)
                {
                    m.SetTriangles(T[used[k]], k);
                    mats[k] = used[k] == (int)M.Count ? _skullMat : _mats[used[k]];
                }
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }
        }
        const int Skull = (int)M.Count; // sous-maillage du crâne (intérieur à 3 couches)

        // ───────────────────────── Formes d'organes ─────────────────────────
        static Vector3 HeartShape(Vector3 d, Vector3 p) { if (p.y < 0f) { float k = 1f + p.y * 2.2f; p.x *= Mathf.Max(0.15f, k); p.z *= Mathf.Max(0.15f, k); } return p; }
        static Vector3 LungShape(Vector3 d, Vector3 p, float side)
        {
            if (d.y > 0f) { float k = 1f - d.y * 0.65f; p.x *= k; p.z *= k; }
            if (d.x * side < -0.2f) p.x *= 0.55f; // face interne creusée (place du cœur)
            p += new Vector3(0f, 0f, 0f) * 0f;
            return p;
        }
        static Vector3 LiverShape(Vector3 d, Vector3 p) { p.y *= 1f + d.x * 0.7f; if (d.y < -0.3f) p.y *= 0.6f; return p; }
        static Vector3 KidneyShape(Vector3 d, Vector3 p, float side) { if (d.x * side < 0f) p.x *= 1f - 0.7f * Mathf.Cos(d.y * 1.6f) * Mathf.Abs(d.x); return p; }
        static Vector3 BrainShape(Vector3 d, Vector3 p)
        {
            p *= 1f + 0.05f * Mathf.Sin(d.x * 31f + d.z * 9f) * Mathf.Sin(d.y * 27f + d.z * 19f);
            if (Mathf.Abs(d.x) < 0.08f && d.y > -0.1f) p.y *= 0.92f; // scissure entre les hémisphères
            if (d.y < -0.2f) p.y *= 0.8f;
            return p;
        }
        static Vector3 StomachShape(Vector3 d, Vector3 p) { p.y += 0.35f * p.x * p.x / Mathf.Max(0.02f, Mathf.Abs(p.x) + 0.05f) * 0f; p.y -= 0.25f * Mathf.Abs(p.x) * Mathf.Sign(p.x) * 0.6f; return p; }

        /// <summary>Organe isolé (pour les organes qui tombent du corps).</summary>
        public static Mesh OrganMesh(Gore.Organ o, out Material mat)
        {
            Init();
            var mb = new MB();
            var q = Quaternion.identity;
            M m;
            switch (o)
            {
                case Gore.Organ.Heart: m = M.Heart; mb.Ellipsoid((int)m, Vector3.zero, Vector3.one * 0.5f, q, 16, 12, 0.05f, HeartShape);
                    mb.Tube((int)M.Artery, new Vector3(0f, 0.35f, 0f), new Vector3(0.05f, 0.7f, -0.1f), 0.12f, 0.11f); break;
                case Gore.Organ.Lung: m = M.Lung; mb.Ellipsoid((int)m, Vector3.zero, Vector3.one * 0.5f, q, 16, 12, 0.06f, (d, p) => LungShape(d, p, 1f)); break;
                case Gore.Organ.Liver: m = M.Liver; mb.Ellipsoid((int)m, Vector3.zero, Vector3.one * 0.5f, q, 16, 10, 0.04f, LiverShape); break;
                case Gore.Organ.Stomach: m = M.Stomach; mb.Ellipsoid((int)m, Vector3.zero, Vector3.one * 0.5f, q, 16, 10, 0.06f, StomachShape); break;
                case Gore.Organ.Kidney: m = M.Kidney; mb.Ellipsoid((int)m, Vector3.zero, Vector3.one * 0.5f, q, 14, 10, 0.03f, (d, p) => KidneyShape(d, p, 1f)); break;
                default: m = M.Brain; mb.Ellipsoid((int)m, Vector3.zero, Vector3.one * 0.5f, q, 22, 16, 0.02f, BrainShape); break;
            }
            mat = _mats[(int)m];
            var mesh = mb.Build(out var mats);
            return mesh;
        }

        public static Material OrganMaterials(Gore.Organ o, out Material[] all)
        {
            Init();
            all = o == Gore.Organ.Heart ? new[] { _mats[(int)M.Heart], _mats[(int)M.Artery] }
                : new[] { _mats[(int)(o == Gore.Organ.Lung ? M.Lung : o == Gore.Organ.Liver ? M.Liver : o == Gore.Organ.Stomach ? M.Stomach : o == Gore.Organ.Kidney ? M.Kidney : M.Brain)] };
            return all[0];
        }

        // ───────────────────────── Anatomie par morceau du corps ─────────────────────────
        static readonly Dictionary<string, (Mesh mesh, Material[] mats)> Cache = new Dictionary<string, (Mesh, Material[])>();

        /// <summary>Ajoute l'anatomie (cachée) à chaque morceau d'un corps qui saigne.</summary>
        public static void Build(IList<RagdollPart> parts, bool female)
        {
            Init();
            foreach (var p in parts)
            {
                if (p == null) continue;
                var box = p.GetComponent<BoxCollider>();
                if (box == null) continue;
                var size = Vector3.Scale(box.size, p.transform.lossyScale);
                string key = p.name + (female ? "F" : "M") + Mathf.RoundToInt(size.x * 200f) + "_" + Mathf.RoundToInt(size.y * 200f) + "_" + Mathf.RoundToInt(size.z * 200f);
                if (!Cache.TryGetValue(key, out var e) || e.mesh == null)
                {
                    var mb = new MB();
                    PartAnatomy(mb, p.name, size * 0.5f, box.center, female);
                    var mesh = mb.Build(out var mats);
                    Cache[key] = e = (mesh, mats);
                    Debug.Log("[BlockForge] Anatomie " + key + " : " + mesh.vertexCount + " sommets, " + mats.Length + " matériaux");
                }
                var go = new GameObject("Anatomie");
                go.layer = p.gameObject.layer;
                go.transform.SetParent(p.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = e.mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = e.mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.enabled = false;
                go.AddComponent<Marker>();
            }
        }

        /// <summary>Rend visible l'anatomie d'un morceau (il vient d'être ouvert).</summary>
        public static void Expose(Transform t)
        {
            if (t == null) return;
            foreach (var mk in t.GetComponentsInChildren<Marker>(true))
            {
                var r = mk.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = true;
            }
        }

        static void PartAnatomy(MB mb, string name, Vector3 h, Vector3 o, bool female)
        {
            float side = name.EndsWith("L") ? -1f : 1f;    // côté du corps (x)
            float med = -side;                              // vers l'axe du corps
            Vector3 P(float x, float y, float z) => o + new Vector3(x * h.x, y * h.y, z * h.z);
            var q = Quaternion.identity;
            int B = (int)M.Bone, C = (int)M.Cartilage;
            float mn = Mathf.Min(h.x, h.z);
            if (name == "Head")
            {
                // Crâne (os à trois couches : tables et diploé) et cerveau
                var sc = P(0f, 0.12f, -0.04f); var sr = new Vector3(0.74f * h.x, 0.78f * h.y, 0.84f * h.z);
                mb.Ellipsoid(Skull, sc, sr, q, 18, 12, 0.015f);
                mb.Ellipsoid((int)M.Brain, sc + new Vector3(0f, 0.04f * h.y, 0f), sr * 0.86f, q, 22, 16, 0.01f, BrainShape);
                mb.Ellipsoid((int)M.Brain, P(0f, -0.28f, -0.5f), new Vector3(0.38f * h.x, 0.2f * h.y, 0.24f * h.z), q, 14, 8, 0.05f);   // cervelet
                // Mâchoire, maxillaire et dents
                var jaw = new List<Vector3>(); var jr = new List<float>();
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.Lerp(-1f, 1f, i / 10f);
                    jaw.Add(P(a * 0.56f, -0.52f - 0.12f * (1f - Mathf.Abs(a)) + (Mathf.Abs(a) > 0.85f ? 0.25f * (Mathf.Abs(a) - 0.85f) / 0.15f : 0f), 0.72f - 0.95f * a * a));
                    jr.Add(0.07f * h.y);
                }
                mb.Tube(B, jaw, jr, 8, 0.6f, Vector3.forward);
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < 12; i++)
                    {
                        float a = Mathf.Lerp(-0.85f, 0.85f, i / 11f);
                        var tp = P(a * 0.46f, row == 0 ? -0.3f : -0.42f, 0.78f - 0.9f * a * a);
                        mb.Ellipsoid((int)M.Teeth, tp, new Vector3(0.045f * h.x, 0.06f * h.y, 0.04f * h.z), q, 6, 4, 0f);
                    }
                // Vertèbres cervicales
                for (int i = 0; i < 2; i++)
                {
                    float y = -0.62f - i * 0.22f;
                    mb.Tube(B, P(0f, y + 0.07f, -0.22f), P(0f, y - 0.07f, -0.22f), 0.16f * mn, 0.16f * mn, 10, 1);
                    mb.Tube(C, P(0f, y - 0.075f, -0.22f), P(0f, y - 0.12f, -0.22f), 0.15f * mn, 0.15f * mn, 10, 1);
                }
                mb.Tube((int)M.Artery, P(0.25f, -1f, 0.05f), P(0.25f, -0.4f, 0f), 0.04f * mn, 0.04f * mn, 6, 2);
                mb.Tube((int)M.Artery, P(-0.25f, -1f, 0.05f), P(-0.25f, -0.4f, 0f), 0.04f * mn, 0.04f * mn, 6, 2);
                mb.Tube((int)M.Trachea, P(0f, -1f, 0.32f), P(0f, -0.6f, 0.3f), 0.1f * mn, 0.1f * mn, 8, 2);
            }
            else if (name == "Chest")
            {
                // Colonne thoracique : corps vertébraux, disques, apophyses épineuses
                for (int i = 0; i < 7; i++)
                {
                    float y0 = 0.98f - i * 0.28f, y1 = y0 - 0.2f;
                    mb.Tube(B, P(0f, y0, -0.56f), P(0f, y1, -0.56f), 0.2f * h.z, 0.2f * h.z, 10, 1);
                    mb.Tube(C, P(0f, y1, -0.56f), P(0f, y1 - 0.08f, -0.56f), 0.19f * h.z, 0.19f * h.z, 10, 1);
                    mb.Tube(B, P(0f, y0 - 0.06f, -0.7f), P(0f, y0 - 0.16f, -0.95f), 0.06f * h.z, 0.04f * h.z, 6, 1);
                }
                // Côtes (os puis cartilage costal) et sternum
                for (int i = 0; i < 10; i++)
                {
                    float y = 0.78f - i * 0.15f;
                    float w = 0.62f + 0.3f * Mathf.Sin(Mathf.Clamp01(i / 6f) * Mathf.PI * 0.5f);
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        // Ellipse horizontale : de la colonne (dos) vers le sternum (devant), en descendant
                        var bone = new List<Vector3>(); var cart = new List<Vector3>(); var rr = new List<float> { 0.075f * h.z };
                        float th1 = i < 7 ? 165f : i < 9 ? 150f : 120f;
                        for (int k = 0; k <= 12; k++)
                        {
                            float th = Mathf.Lerp(14f, th1, k / 12f);
                            float r = th * Mathf.Deg2Rad;
                            var pt = P(sd * w * Mathf.Sin(r), y - 0.16f * (th / 180f), 0.14f - 0.72f * Mathf.Cos(r));
                            if (th <= 128f || i >= 9) bone.Add(pt);
                            if (th >= 120f && i < 9) cart.Add(pt);
                        }
                        mb.Tube(B, bone, rr, 7, 0.5f, Vector3.up);
                        if (cart.Count >= 2) mb.Tube(C, cart, rr, 7, 0.5f, Vector3.up);
                    }
                }
                mb.Tube(B, new List<Vector3> { P(0f, 0.72f, 0.86f), P(0f, 0.3f, 0.88f), P(0f, -0.25f, 0.86f), P(0f, -0.4f, 0.8f) }, new List<float> { 0.11f * h.x, 0.1f * h.x, 0.08f * h.x, 0.03f * h.x }, 8, 0.35f, Vector3.forward);
                // Clavicules et omoplates
                foreach (float sd in new[] { -1f, 1f })
                {
                    mb.Tube(B, new List<Vector3> { P(sd * 0.1f, 0.86f, 0.8f), P(sd * 0.45f, 0.92f, 0.62f), P(sd * 0.85f, 0.95f, 0.1f) }, new List<float> { 0.06f * h.z, 0.055f * h.z, 0.06f * h.z }, 7);
                    mb.Ellipsoid(B, P(sd * 0.52f, 0.52f, -0.8f), new Vector3(0.28f * h.x, 0.36f * h.y, 0.05f * h.z), Quaternion.Euler(0f, sd * 18f, 0f), 12, 8, 0.03f);
                }
                // Poumons, cœur et gros vaisseaux
                mb.Ellipsoid((int)M.Lung, P(0.42f, 0.18f, -0.02f), new Vector3(0.36f * h.x, 0.56f * h.y, 0.62f * h.z), q, 16, 12, 0.05f, (d, p) => LungShape(d, p, 1f));
                mb.Ellipsoid((int)M.Lung, P(-0.43f, 0.2f, -0.02f), new Vector3(0.33f * h.x, 0.54f * h.y, 0.6f * h.z), q, 16, 12, 0.05f, (d, p) => LungShape(d, p, -1f));
                mb.Ellipsoid((int)M.Heart, P(-0.1f, -0.02f, 0.38f), new Vector3(0.24f * h.x, 0.24f * h.y, 0.36f * h.z), Quaternion.Euler(20f, 0f, 25f), 16, 12, 0.05f, HeartShape);
                mb.Tube((int)M.Artery, new List<Vector3> { P(-0.05f, 0.18f, 0.42f), P(0f, 0.5f, 0.25f), P(-0.08f, 0.52f, -0.1f), P(-0.12f, 0.3f, -0.36f), P(-0.12f, -1f, -0.36f) },
                        new List<float> { 0.13f * h.z, 0.13f * h.z, 0.12f * h.z, 0.11f * h.z, 0.1f * h.z }, 8);
                mb.Tube((int)M.Vein, P(0.14f, 0.7f, 0.2f), P(0.14f, -1f, 0.0f), 0.12f * h.z, 0.12f * h.z, 8, 4);
                mb.Tube((int)M.Trachea, new List<Vector3> { P(0f, 1f, 0.3f), P(0f, 0.55f, 0.15f), P(0.22f, 0.4f, 0.05f) }, new List<float> { 0.1f * h.z, 0.1f * h.z, 0.06f * h.z }, 8);
                mb.Tube((int)M.Trachea, P(0f, 0.55f, 0.15f), P(-0.22f, 0.4f, 0.05f), 0.08f * h.z, 0.06f * h.z, 8, 2);
                mb.Tube((int)M.Stomach, P(-0.04f, 1f, -0.25f), P(-0.15f, -0.5f, -0.1f), 0.07f * h.z, 0.08f * h.z, 7, 4); // œsophage
                // Abdomen haut : foie, estomac, rate, reins
                mb.Ellipsoid((int)M.Liver, P(0.32f, -0.66f, 0.18f), new Vector3(0.52f * h.x, 0.22f * h.y, 0.66f * h.z), q, 16, 10, 0.04f, LiverShape);
                mb.Ellipsoid((int)M.Stomach, P(-0.36f, -0.62f, 0.26f), new Vector3(0.32f * h.x, 0.2f * h.y, 0.5f * h.z), Quaternion.Euler(0f, 0f, -20f), 14, 10, 0.06f, StomachShape);
                mb.Ellipsoid((int)M.Spleen, P(-0.7f, -0.5f, -0.25f), new Vector3(0.14f * h.x, 0.14f * h.y, 0.28f * h.z), q, 10, 8, 0.04f);
                foreach (float sd in new[] { -1f, 1f })
                    mb.Ellipsoid((int)M.Kidney, P(sd * 0.42f, -0.8f, -0.5f), new Vector3(0.14f * h.x, 0.16f * h.y, 0.18f * h.z), q, 12, 8, 0.03f, (d, p) => KidneyShape(d, p, sd));
            }
            else if (name == "Pelvis")
            {
                // Bassin : ailes iliaques, sacrum, arc pubien, cavités des hanches ; vertèbres lombaires
                foreach (float sd in new[] { -1f, 1f })
                {
                    mb.Ellipsoid(B, P(sd * 0.6f, 0.25f, -0.15f), new Vector3(0.3f * h.x, 0.62f * h.y, 0.14f * h.z), Quaternion.Euler(0f, sd * -35f, sd * 10f), 12, 8, 0.04f);
                    mb.Ellipsoid(B, P(sd * 0.55f, -0.45f, 0.1f), new Vector3(0.14f * h.x, 0.3f * h.y, 0.22f * h.z), q, 10, 8, 0.03f);
                }
                mb.Ellipsoid(B, P(0f, -0.05f, -0.72f), new Vector3(0.22f * h.x, 0.62f * h.y, 0.16f * h.z), Quaternion.Euler(-15f, 0f, 0f), 10, 8, 0.03f);
                mb.Tube(B, new List<Vector3> { P(-0.5f, -0.55f, 0.15f), P(-0.25f, -0.8f, 0.55f), P(0f, -0.82f, 0.62f), P(0.25f, -0.8f, 0.55f), P(0.5f, -0.55f, 0.15f) }, new List<float> { 0.08f * h.y }, 8);
                for (int i = 0; i < 2; i++)
                {
                    float y0 = 1f - i * 0.5f;
                    mb.Tube(B, P(0f, y0, -0.5f), P(0f, y0 - 0.34f, -0.5f), 0.24f * h.z, 0.24f * h.z, 10, 1);
                    mb.Tube(C, P(0f, y0 - 0.34f, -0.5f), P(0f, y0 - 0.48f, -0.5f), 0.23f * h.z, 0.23f * h.z, 10, 1);
                }
                // Intestin grêle (anses enroulées) encadré par le côlon ; vessie
                var gut = new List<Vector3>(); var gr = new List<float>();
                int layers = 3, rows = 3, steps = 18;
                for (int L = 0; L < layers; L++)
                    for (int r = 0; r < rows; r++)
                        for (int k = 0; k <= steps; k++)
                        {
                            float u = k / (float)steps; if (r % 2 == 1) u = 1f - u;
                            float x = Mathf.Lerp(-0.5f, 0.5f, u);
                            float y = 0.6f - r * 0.42f + 0.1f * Mathf.Sin(u * 18f + L);
                            float z = 0.62f - L * 0.32f + 0.08f * Mathf.Cos(u * 14f + r);
                            gut.Add(P(x, y, z)); gr.Add(0.12f * h.y);
                        }
                mb.Tube((int)M.Gut, gut, gr, 8, 1f, null, 0.08f);
                mb.Tube((int)M.Colon, new List<Vector3> { P(0.68f, -0.6f, 0.3f), P(0.7f, 0.85f, 0.35f), P(0f, 0.95f, 0.75f), P(-0.7f, 0.85f, 0.35f), P(-0.68f, -0.4f, 0.3f), P(-0.3f, -0.7f, -0.2f) },
                        new List<float> { 0.2f * h.y }, 9, 1f, null, 0.12f);
                mb.Ellipsoid((int)M.Bladder, P(0f, -0.5f, 0.45f), new Vector3(0.22f * h.x, 0.3f * h.y, 0.28f * h.z), q, 12, 8, 0.03f);
                mb.Tube((int)M.Artery, P(-0.12f, 1f, -0.3f), P(-0.4f, -1f, 0.1f), 0.07f * h.z, 0.06f * h.z, 6, 3);
                mb.Tube((int)M.Artery, P(-0.12f, 1f, -0.3f), P(0.4f, -1f, 0.1f), 0.07f * h.z, 0.06f * h.z, 6, 3);
            }
            else if (name.StartsWith("UpperArm"))
            {
                // Humérus : tête articulaire, diaphyse, épicondyles ; artère humérale
                mb.Ellipsoid(C, P(med * 0.15f, 0.82f, 0f), Vector3.one * 0.36f * mn, q, 12, 8, 0.02f);
                mb.Tube(B, new List<Vector3> { P(med * 0.08f, 0.8f, 0f), P(0f, 0.4f, -0.04f), P(0f, -0.4f, 0f), P(0f, -0.82f, 0.04f) }, new List<float> { 0.26f * mn, 0.18f * mn, 0.17f * mn, 0.2f * mn }, 9);
                mb.Ellipsoid(B, P(0f, -0.86f, 0.03f), new Vector3(0.42f * h.x, 0.12f * h.y, 0.24f * h.z), q, 12, 6, 0.04f);
                mb.Tube((int)M.Artery, P(med * 0.42f, 1f, 0.2f), P(med * 0.3f, -1f, 0.35f), 0.06f * mn, 0.06f * mn, 6, 3);
                mb.Tube((int)M.Vein, P(med * 0.5f, 1f, 0.05f), P(med * 0.4f, -1f, 0.15f), 0.05f * mn, 0.05f * mn, 6, 3);
            }
            else if (name.StartsWith("LowerArm"))
            {
                // Radius et cubitus, carpe, métacarpes et phalanges
                mb.Tube(B, new List<Vector3> { P(-side * 0.25f, 0.95f, -0.1f), P(-side * 0.22f, 0.2f, -0.12f), P(-side * 0.2f, -0.5f, -0.1f) }, new List<float> { 0.2f * mn, 0.12f * mn, 0.13f * mn }, 8);
                mb.Tube(B, new List<Vector3> { P(side * 0.2f, 0.9f, 0.08f), P(side * 0.22f, 0.2f, 0.1f), P(side * 0.25f, -0.5f, 0.06f) }, new List<float> { 0.13f * mn, 0.12f * mn, 0.18f * mn }, 8);
                mb.Ellipsoid(B, P(0f, -0.6f, 0f), new Vector3(0.36f * h.x, 0.08f * h.y, 0.22f * h.z), q, 10, 6, 0.08f);
                for (int i = 0; i < 4; i++)
                {
                    float x = Mathf.Lerp(-0.3f, 0.3f, i / 3f);
                    mb.Tube(B, P(x, -0.66f, 0f), P(x * 1.1f, -0.98f, 0.04f), 0.06f * mn, 0.05f * mn, 6, 2);
                }
                mb.Tube(B, P(med * 0.35f, -0.62f, 0.1f), P(med * 0.5f, -0.86f, 0.4f), 0.07f * mn, 0.05f * mn, 6, 2); // pouce
                mb.Tube((int)M.Artery, P(-side * 0.35f, 1f, 0.3f), P(-side * 0.3f, -0.6f, 0.35f), 0.05f * mn, 0.045f * mn, 6, 3);
            }
            else if (name.StartsWith("UpperLeg"))
            {
                // Fémur : tête et col, grand trochanter, diaphyse, condyles ; artère et veine fémorales
                mb.Ellipsoid(C, P(med * 0.42f, 0.86f, 0.05f), Vector3.one * 0.3f * mn, q, 12, 8, 0.02f);
                mb.Tube(B, P(med * 0.38f, 0.84f, 0.04f), P(0f, 0.7f, 0f), 0.16f * mn, 0.2f * mn, 8, 2);
                mb.Ellipsoid(B, P(side * 0.2f, 0.78f, -0.04f), new Vector3(0.2f * h.x, 0.14f * h.y, 0.2f * h.z), q, 10, 6, 0.06f);
                mb.Tube(B, new List<Vector3> { P(0f, 0.74f, 0f), P(0f, 0.2f, 0.06f), P(0f, -0.4f, 0.05f), P(0f, -0.8f, 0f) }, new List<float> { 0.24f * mn, 0.19f * mn, 0.19f * mn, 0.25f * mn }, 10);
                foreach (float sd in new[] { -0.2f, 0.2f })
                    mb.Ellipsoid(C, P(sd, -0.9f, -0.02f), new Vector3(0.2f * h.x, 0.1f * h.y, 0.3f * h.z), q, 10, 6, 0.02f);
                mb.Tube((int)M.Artery, P(med * 0.3f, 1f, 0.4f), P(med * 0.15f, -1f, -0.35f), 0.08f * mn, 0.07f * mn, 7, 4);
                mb.Tube((int)M.Vein, P(med * 0.45f, 1f, 0.3f), P(med * 0.28f, -1f, -0.4f), 0.08f * mn, 0.07f * mn, 7, 4);
            }
            else if (name.StartsWith("LowerLeg"))
            {
                // Tibia (plateau), péroné, os du pied (talus, calcanéum, métatarses)
                mb.Ellipsoid(C, P(med * 0.05f, 0.9f, 0.05f), new Vector3(0.4f * h.x, 0.07f * h.y, 0.34f * h.z), q, 12, 6, 0.02f);
                mb.Tube(B, new List<Vector3> { P(med * 0.05f, 0.88f, 0.08f), P(med * 0.1f, 0.3f, 0.2f), P(med * 0.12f, -0.4f, 0.12f), P(med * 0.1f, -0.74f, 0.05f) }, new List<float> { 0.3f * mn, 0.2f * mn, 0.18f * mn, 0.24f * mn }, 10);
                mb.Tube(B, new List<Vector3> { P(side * 0.32f, 0.8f, -0.18f), P(side * 0.3f, 0f, -0.15f), P(side * 0.3f, -0.76f, -0.1f) }, new List<float> { 0.11f * mn, 0.08f * mn, 0.11f * mn }, 7);
                mb.Ellipsoid(B, P(0f, -0.84f, -0.15f), new Vector3(0.26f * h.x, 0.08f * h.y, 0.4f * h.z), q, 10, 6, 0.08f);
                for (int i = 0; i < 5; i++)
                {
                    float x = Mathf.Lerp(-0.32f, 0.32f, i / 4f);
                    mb.Tube(B, P(x * 0.6f, -0.86f, 0.1f), P(x, -0.94f, 0.85f), 0.07f * mn, 0.05f * mn, 6, 2);
                }
                mb.Tube((int)M.Artery, P(med * 0.15f, 1f, -0.35f), P(0f, -0.8f, -0.2f), 0.06f * mn, 0.05f * mn, 6, 3);
            }
        }
    }
}
