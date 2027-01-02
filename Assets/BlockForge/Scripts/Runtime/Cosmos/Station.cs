using System;
using System.Collections.Generic;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// Station orbitale : un grand anneau autour d'un moyeu, des panneaux solaires, et un hangar ouvert sur l'espace où l'on
    /// peut se poser (à pied, en volant ou en vaisseau), marcher avec une vraie gravité, voir la planète à travers le sol
    /// vitré et acheter des améliorations sur les présentoirs.
    /// </summary>
    public sealed class Station : MonoBehaviour
    {
        static Station _s; const float W = 30f, H = 9.5f, D = 34f;      // hangar : intérieur
        Transform _hall; Transform _ring; readonly List<Stand> _stands = new List<Stand>(); readonly List<(Transform t, Transform eye, float ph)> _bots = new List<(Transform, Transform, float)>(); TextMesh _board; float _nextBoard; bool _in; Material _panelM, _darkM, _whiteM, _stripM, _glassM, _fieldM, _solarM, _goldM;
        sealed class Stand { public Vector3 P; public TextMesh Label; public Func<string> Name; public Func<int> Price; public Action<Vector3> Buy; public Transform Icon; }

        public static bool Here { get { var h = StarSystem.Here; return h.Home || (h.Seed * 31 + StarSystem.Current.Id) % 5 < 3; } }
        public static string StationName { get { var h = StarSystem.Here; if (h.Home) return "Station Horizon"; string[] n = { "Kepler", "Andromède", "Cassiopée", "Orion", "Véga", "Hélios", "Altaïr", "Borée", "Lyra", "Antarès" }; return "Avant-poste " + n[Mathf.Abs(h.Seed * 7 + StarSystem.Current.Id * 3) % n.Length]; } }
        public static bool Exists => _s != null;
        public static Vector3 Entrance => _s != null ? _s._hall.TransformPoint(new Vector3(0, 3.5f, -D / 2f - 26f)) : Vector3.zero;
        public static Vector3 Floor => _s != null ? _s._hall.TransformPoint(new Vector3(0, 0.1f, -D / 2f + 5f)) : Vector3.zero;
        public static Quaternion Facing => _s != null ? _s._hall.rotation : Quaternion.identity;
        public static void Forget() { _s = null; }

        /// <summary>Distance à la station (pour ralentir en approchant).</summary>
        public static float Distance(Vector3 p) { if (_s == null) return 1e9f; var l = _s._hall.InverseTransformPoint(p); var q = new Vector3(Mathf.Max(0, Mathf.Abs(l.x) - 20f), Mathf.Max(0, Mathf.Abs(l.y - H / 2f) - 12f), Mathf.Max(0, Mathf.Abs(l.z) - D / 2f - 6f)); return q.magnitude; }
        /// <summary>Dans le hangar : gravité artificielle, air respirable.</summary>
        /// <summary>Le joueur est dans la station (ambiance sonore).</summary>
        public static bool PlayerInside { get; private set; }
        public static bool Inside(Vector3 p) { if (_s == null) return false; var l = _s._hall.InverseTransformPoint(p); return Mathf.Abs(l.x) < W / 2f && l.y > -1f && l.y < H && Mathf.Abs(l.z) < D / 2f; }

        public static void Build(Transform parent, Vector3 pos)
        {
            var g = new GameObject("Station"); g.transform.SetParent(parent, false); g.transform.position = pos;
            var to = new Vector3(VoxelWorld.SizeX / 2f, pos.y, VoxelWorld.SizeZ / 2f) - pos; to.y = 0; g.transform.rotation = Quaternion.LookRotation(-to.normalized);     // l'ouverture (−Z) regarde le monde d'où l'on vient
            _s = g.AddComponent<Station>(); _s.Make();
        }

        static Texture2D Panels(int n, int cells, float contrast)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; var c = new Color[n * n]; var rng = new System.Random(cells * 7); var val = new float[cells, cells]; for (int i = 0; i < cells; i++) for (int j = 0; j < cells; j++) val[i, j] = (float)rng.NextDouble();
            int s = n / cells; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int i = x / s, j = y / s; bool wide = val[i, j] > 0.62f && i % 2 == 0; bool ln = y % s < 2 || (x % s < 2 && !(i % 2 == 1 && val[i - 1, j] > 0.62f)); float q = wide || i % 2 == 1 && val[i - 1, j] > 0.62f ? val[i - i % 2, j] : val[i, j]; float v = 0.92f - (q - 0.5f) * contrast + (Mathf.PerlinNoise(x * 0.05f, y * 0.2f) - 0.5f) * 0.06f; int rx = x % s, ry = y % s; if ((rx == 6 || rx == s - 5) && (ry == 6 || ry == s - 5)) v *= 0.72f; if (ln) v *= 0.45f; c[y * n + x] = new Color(v, v, v * 1.01f, 1f); }
            t.SetPixels(c); t.Apply(true, true); return t;
        }
        static Material Tx(Color c, float s, float m, Texture2D t, Vector2 tile) { var x = new Material(Mats.Lit(c, s, m)); x.SetTexture("_BaseMap", t); x.SetTextureScale("_BaseMap", tile); x.mainTexture = t; x.mainTextureScale = tile; return x; }
        static Material Glow(Color c, float k) { var m = new Material(Mats.Lit(c * 0.4f, 0.5f)); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * k); return m; }

        GameObject Prim(PrimitiveType t, Transform par, Vector3 p, Vector3 s, Material m, bool col = false, Quaternion? r = null) { var g = GameObject.CreatePrimitive(t); g.layer = Layers.World; g.transform.SetParent(par, false); g.transform.localPosition = p; g.transform.localRotation = r ?? Quaternion.identity; g.transform.localScale = s; var q = g.GetComponent<Renderer>(); q.sharedMaterial = m; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var c = g.GetComponent<Collider>(); if (!col) Destroy(c); else if (t != PrimitiveType.Cube) { Destroy(c); g.AddComponent<MeshCollider>().sharedMesh = g.GetComponent<MeshFilter>().sharedMesh; } return g; }
        GameObject Cube(Vector3 p, Vector3 s, Material m, bool col = true) => Prim(PrimitiveType.Cube, _hall, p, s, m, col);

        static Mesh Torus(float R, float r, int seg, int tube, float uRep) { var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); for (int i = 0; i <= seg; i++) for (int k = 0; k <= tube; k++) { float a = i * Mathf.PI * 2f / seg, b = k * Mathf.PI * 2f / tube; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); var q = d * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b); v.Add(d * R + q * r); n.Add(q); uv.Add(new Vector2(i * uRep / seg, k * 2f / tube)); } for (int i = 0; i < seg; i++) for (int k = 0; k < tube; k++) { int a = i * (tube + 1) + k, b = a + tube + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); } var m = new Mesh { name = "Anneau" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); var nn = m.normals; /* sens des faces vérifié */ var e1 = v[t[1]] - v[t[0]]; var e2 = v[t[2]] - v[t[0]]; if (Vector3.Dot(Vector3.Cross(e1, e2), n[t[0]]) < 0f) { for (int i = 0; i < t.Count; i += 3) { int q = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = q; } m.SetTriangles(t, 0); } return m; }

        void Make()
        {
            var tex = Panels(512, 8, 0.28f); _whiteM = Tx(new Color(0.84f, 0.86f, 0.89f), 0.55f, 0.35f, tex, new Vector2(4f, 2f)); _panelM = Tx(new Color(0.62f, 0.65f, 0.70f), 0.5f, 0.5f, tex, new Vector2(3f, 1f)); _darkM = Tx(new Color(0.20f, 0.21f, 0.25f), 0.45f, 0.5f, tex, new Vector2(5f, 5f)); _stripM = Glow(new Color(0.45f, 0.85f, 1f), 1.6f); _goldM = Glow(new Color(1f, 0.72f, 0.30f), 1.4f);
            _glassM = Mats.Glass(); _fieldM = Mats.Transparent(new Color(0.25f, 0.65f, 1f, 0.10f)); _solarM = Tx(new Color(0.10f, 0.16f, 0.42f), 0.85f, 0.5f, tex, new Vector2(6f, 2f));
            // ── Moyeu, anneau, rayons, panneaux solaires, antennes (derrière le hangar)
            var hub = new GameObject("Structure").transform; hub.SetParent(transform, false); hub.localPosition = new Vector3(0, H / 2f, D / 2f + 27.4f);
            Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0, -6f), new Vector3(17f, 20f, 17f), _whiteM, true, Quaternion.Euler(90f, 0, 0)); Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0, 16f), new Vector3(10f, 5f, 10f), _panelM, false, Quaternion.Euler(90f, 0, 0)); Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0, -16f), new Vector3(18.5f, 1f, 18.5f), _darkM, false, Quaternion.Euler(90f, 0, 0)); Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0, 4f), new Vector3(18f, 0.4f, 18f), _stripM, false, Quaternion.Euler(90f, 0, 0));
            _ring = new GameObject("Anneau tournant").transform; _ring.SetParent(hub, false); var tg = new GameObject("Anneau"); tg.transform.SetParent(_ring, false); tg.layer = Layers.World; tg.AddComponent<MeshFilter>().sharedMesh = Torus(62f, 5.2f, 96, 18, 40f); tg.AddComponent<MeshRenderer>().sharedMaterial = Tx(new Color(0.84f, 0.86f, 0.89f), 0.55f, 0.35f, tex, Vector2.one);
            var wg = new GameObject("Hublots"); wg.transform.SetParent(_ring, false); wg.AddComponent<MeshFilter>().sharedMesh = Torus(57.0f, 0.55f, 96, 6, 1f); wg.AddComponent<MeshRenderer>().sharedMaterial = _goldM; var wg2 = new GameObject("Liseré"); wg2.transform.SetParent(_ring, false); wg2.transform.localPosition = Vector3.forward * -4.4f; wg2.AddComponent<MeshFilter>().sharedMesh = Torus(62f, 1.0f, 96, 6, 1f); wg2.AddComponent<MeshRenderer>().sharedMaterial = _stripM;
            for (int i = 0; i < 6; i++) { var r = Quaternion.Euler(0, 0, i * 60f); Prim(PrimitiveType.Cylinder, _ring, r * new Vector3(0, 33f, 0), new Vector3(3.2f, 25f, 3.2f), _panelM, false, r); Prim(PrimitiveType.Cube, _ring, r * new Vector3(0, 62f, 0), new Vector3(13f, 12f, 12f), _darkM, false, r); }
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 2; i++) { Prim(PrimitiveType.Cylinder, hub, new Vector3(s * 34f, 0, 17f + i * 15f), new Vector3(0.9f, 26f, 0.9f), _panelM, false, Quaternion.Euler(0, 0, 90f)); for (int k = 0; k < 3; k++) Prim(PrimitiveType.Cube, hub, new Vector3(s * (22f + k * 17f), 0, 17f + i * 15f), new Vector3(15.5f, 0.25f, 10.5f), _solarM, false, Quaternion.Euler(28f, 0, 0)); } Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 0, 30f), new Vector3(3f, 12f, 3f), _panelM, false, Quaternion.Euler(90f, 0, 0));
            Prim(PrimitiveType.Cylinder, hub, new Vector3(0, 15f, 10f), new Vector3(0.5f, 8f, 0.5f), _panelM); Prim(PrimitiveType.Sphere, hub, new Vector3(0, 23.5f, 10f), new Vector3(8f, 2.2f, 8f), _whiteM, false, Quaternion.Euler(-28f, 0, 0)); Prim(PrimitiveType.Sphere, hub, new Vector3(0, 25.5f, 8.9f), Vector3.one * 0.9f, Glow(new Color(1f, 0.2f, 0.15f), 2.5f));
            // ── Hangar
            _hall = new GameObject("Hangar").transform; _hall.SetParent(transform, false); float hw = W / 2f, hd = D / 2f; const float T = 0.6f;
            float gw = 9f, gz0 = -6f, gz1 = 7f;       // partie vitrée du sol
            Cube(new Vector3(-(gw / 2f + hw) / 2f - 0f, -T / 2f, 0), new Vector3(hw - gw / 2f, T, D), _darkM); Cube(new Vector3((gw / 2f + hw) / 2f, -T / 2f, 0), new Vector3(hw - gw / 2f, T, D), _darkM); Cube(new Vector3(0, -T / 2f, (-hd + gz0) / 2f), new Vector3(gw, T, gz0 + hd), _darkM); Cube(new Vector3(0, -T / 2f, (hd + gz1) / 2f), new Vector3(gw, T, hd - gz1), _darkM);
            Cube(new Vector3(0, -0.10f, (gz0 + gz1) / 2f), new Vector3(gw, 0.14f, gz1 - gz0), _glassM); for (int i = 0; i <= 3; i++) Cube(new Vector3(0, -0.2f, Mathf.Lerp(gz0, gz1, i / 3f)), new Vector3(gw, 0.42f, 0.22f), _panelM, false); foreach (float s in new[] { -1f, 1f }) { Cube(new Vector3(s * gw / 2f, -0.2f, (gz0 + gz1) / 2f), new Vector3(0.24f, 0.44f, gz1 - gz0), _panelM, false); Cube(new Vector3(s * (gw / 2f + 0.25f), 0.012f, (gz0 + gz1) / 2f), new Vector3(0.10f, 0.03f, gz1 - gz0), _stripM, false); }
            Cube(new Vector3(0, H + T / 2f, 0), new Vector3(W + 2f * T, T, D), _panelM); Cube(new Vector3(0, H / 2f, hd + T / 2f), new Vector3(W + 2f * T, H + 2f * T, T), _whiteM);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (hw + T / 2f); Cube(new Vector3(x, 0.7f, 0), new Vector3(T, 1.4f + 2f * T, D), _whiteM); Cube(new Vector3(x, H - 1.5f, 0), new Vector3(T, 3.0f, D), _whiteM); Cube(new Vector3(x, 3.95f, 0), new Vector3(0.12f, 5.1f, D), _glassM);
                for (int i = 0; i <= 4; i++) Cube(new Vector3(x, 4f, Mathf.Lerp(-hd + 0.5f, hd - 0.5f, i / 4f)), new Vector3(T + 0.3f, 5.4f, 1.0f), _panelM, false);
                Cube(new Vector3(s * (hw - 0.06f), 1.55f, 0), new Vector3(0.08f, 0.10f, D), _stripM, false); Cube(new Vector3(s * (hw - 4f), H - 0.06f, 0), new Vector3(0.5f, 0.1f, D - 3f), _stripM, false); Cube(new Vector3(s * (hw - 1.2f), 0.012f, -hd + 8f), new Vector3(0.25f, 0.03f, 15f), _goldM, false);
                Cube(new Vector3(s * (hw + 0.4f), H / 2f, -hd - 0.4f), new Vector3(1.8f, H + 2.4f, 1.6f), _darkM); Cube(new Vector3(s * (hw - 0.45f), H / 2f, -hd - 1.25f), new Vector3(0.2f, H, 0.12f), _goldM, false);
            }
            Cube(new Vector3(0, H + 0.6f, -hd - 0.4f), new Vector3(W + 3f, 1.6f, 1.6f), _darkM); Cube(new Vector3(0, -0.55f, -hd - 1.8f), new Vector3(W + 3f, 1.0f, 4.4f), _darkM); Cube(new Vector3(0, -0.03f, -hd - 3.9f), new Vector3(W, 0.05f, 0.25f), _goldM, false); Cube(new Vector3(0, H / 2f, -hd - 0.2f), new Vector3(W, H, 0.03f), _fieldM, false);
            // piste : cercle d'atterrissage
            var pad = new GameObject("Piste"); pad.transform.SetParent(_hall, false); pad.transform.localPosition = new Vector3(-9.6f, 0.02f, -9f); pad.transform.localRotation = Quaternion.Euler(90f, 0, 0); pad.AddComponent<MeshFilter>().sharedMesh = Torus(4.0f, 0.10f, 48, 6, 1f); pad.AddComponent<MeshRenderer>().sharedMaterial = _goldM;
            foreach (var p in new[] { new Vector3(-7f, 6.5f, -4f), new Vector3(7f, 6.5f, 4f), new Vector3(0f, 6f, 13f) }) { var l = new GameObject("Lumière").AddComponent<Light>(); l.transform.SetParent(_hall, false); l.transform.localPosition = p; l.type = LightType.Point; l.range = 24f; l.intensity = 3.2f; l.color = new Color(0.86f, 0.93f, 1f); l.shadows = LightShadows.None; }
            // caisses, tuyaux
            foreach (var q in new[] { (new Vector3(12.6f, 0.8f, -12f), 1.6f, 0f), (new Vector3(12.4f, 0.6f, -10.1f), 1.2f, 20f), (new Vector3(12.7f, 2.1f, -12.1f), 1.0f, 12f), (new Vector3(-13f, 0.7f, 2f), 1.4f, -8f) }) { Prim(PrimitiveType.Cube, _hall, q.Item1, Vector3.one * q.Item2, Tx(new Color(0.85f, 0.5f, 0.15f), 0.4f, 0.3f, tex, Vector2.one * 0.5f), true, Quaternion.Euler(0, q.Item3, 0)); }
            for (int i = 0; i < 3; i++) Prim(PrimitiveType.Cylinder, _hall, new Vector3(-hw + 1.4f + i * 0.5f, H - 0.7f, 0), new Vector3(0.28f, D / 2f - 0.3f, 0.28f), i == 1 ? _goldBrass : _panelM, false, Quaternion.Euler(90f, 0, 0));
            // comptoir, écran, robots
            Cube(new Vector3(0, 0.55f, hd - 3.2f), new Vector3(9f, 1.1f, 1.0f), _panelM); Cube(new Vector3(0, 1.13f, hd - 3.2f), new Vector3(9.3f, 0.07f, 1.25f), _whiteM, false); Cube(new Vector3(0, 0.25f, hd - 3.73f), new Vector3(8.8f, 0.08f, 0.05f), _stripM, false); Cube(new Vector3(0, 5.6f, hd - 0.2f), new Vector3(12.5f, 4.6f, 0.2f), Mats.Lit(new Color(0.02f, 0.04f, 0.07f), 0.9f), false);
            foreach (float s in new[] { -1f, 1f }) { Cube(new Vector3(s * 6.3f, 5.6f, hd - 0.25f), new Vector3(0.12f, 4.7f, 0.25f), _stripM, false); Cube(new Vector3(0, 5.6f + s * 2.35f, hd - 0.25f), new Vector3(12.7f, 0.12f, 0.25f), _stripM, false); }
            _board = WristDisplay.MakeText(_hall, "Écran", 0.075f, new Color(0.65f, 0.95f, 1f), TextAnchor.MiddleCenter); _board.alignment = TextAlignment.Center; _board.transform.localPosition = new Vector3(0, 5.6f, hd - 0.34f); _board.transform.localRotation = Quaternion.identity;
            Bot(new Vector3(-2f, 1.75f, hd - 2.0f), 0f); Bot(new Vector3(2.2f, 1.75f, hd - 2.0f), 2f);
            Stands(hw, hd); Honors(hw);
            StaticCombine();
        }
        Material _goldBrass => Mats.Lit(new Color(0.85f, 0.55f, 0.22f), 0.75f, 0.8f);
        void StaticCombine() { var l = new List<GameObject>(); foreach (var r in _hall.GetComponentsInChildren<MeshRenderer>()) { bool dyn = r.GetComponent<TextMesh>() != null; foreach (var b in _bots) if (r.transform.IsChildOf(b.t)) dyn = true; foreach (var s in _stands) if (s.Icon != null && r.transform.IsChildOf(s.Icon)) dyn = true; foreach (var h in _holo) if (r.transform.IsChildOf(h.t)) dyn = true; if (!dyn) l.Add(r.gameObject); } StaticBatchingUtility.Combine(l.ToArray(), _hall.gameObject); }

        void Bot(Vector3 p, float ph)
        {
            var t = new GameObject("Robot").transform; t.SetParent(_hall, false); t.localPosition = p; var w = Mats.Lit(new Color(0.92f, 0.93f, 0.95f), 0.8f, 0.1f); var d = Mats.Lit(new Color(0.05f, 0.06f, 0.08f), 0.9f, 0.2f); var e = Mats.Unlit(new Color(0.4f, 0.95f, 1f));
            Prim(PrimitiveType.Sphere, t, new Vector3(0, -0.42f, 0), new Vector3(0.5f, 0.62f, 0.44f), w); Prim(PrimitiveType.Sphere, t, new Vector3(0, -0.3f, -0.17f), new Vector3(0.16f, 0.16f, 0.1f), e);
            var h = new GameObject("Tête").transform; h.SetParent(t, false); Prim(PrimitiveType.Sphere, h, Vector3.zero, new Vector3(0.46f, 0.38f, 0.42f), w); Prim(PrimitiveType.Sphere, h, new Vector3(0, 0, -0.07f), new Vector3(0.38f, 0.26f, 0.34f), d); foreach (float s in new[] { -1f, 1f }) { Prim(PrimitiveType.Sphere, h, new Vector3(s * 0.075f, 0.01f, -0.235f), new Vector3(0.05f, 0.08f, 0.02f), e); Prim(PrimitiveType.Sphere, t, new Vector3(s * 0.33f, -0.42f, -0.02f), new Vector3(0.13f, 0.34f, 0.15f), w, false, Quaternion.Euler(0, 0, s * 14f)); } Prim(PrimitiveType.Cylinder, h, new Vector3(0, 0.24f, 0), new Vector3(0.02f, 0.07f, 0.02f), d); Prim(PrimitiveType.Sphere, h, new Vector3(0, 0.33f, 0), Vector3.one * 0.05f, e);
            _bots.Add((t, h, ph));
        }

        // ───────────────────────── Équipage d'honneur : les trois meilleurs donateurs en hologramme ─────────────────────────
        readonly List<(Transform t, MeshRenderer photo, TextMesh name, float y)> _holo = new List<(Transform, MeshRenderer, TextMesh, float)>(); float _nextHolo; string _holoKey = "";
        void Honors(float hw)
        {
            var beam = Mats.Fx(true, null, false, false, false, 0.9f); beam.SetColor("_BaseColor", new Color(0.25f, 0.7f, 1f)); beam.SetFloat("_Cull", 0f);
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(hw - 2.4f, 0f, -7.5f + i * 3.6f); Prim(PrimitiveType.Cylinder, _hall, p + Vector3.up * 0.12f, new Vector3(1.5f, 0.12f, 1.5f), _darkM, true); Prim(PrimitiveType.Cylinder, _hall, p + Vector3.up * 0.245f, new Vector3(1.25f, 0.01f, 1.25f), _stripM);
                // faisceau : cône de lumière qui s'évase
                var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); for (int k = 0; k <= 28; k++) { float a = k * Mathf.PI * 2f / 28f; v.Add(new Vector3(Mathf.Cos(a) * 0.45f, 0f, Mathf.Sin(a) * 0.45f)); c.Add(new Color(1, 1, 1, 0.34f)); v.Add(new Vector3(Mathf.Cos(a) * 0.95f, 2.5f, Mathf.Sin(a) * 0.95f)); c.Add(new Color(1, 1, 1, 0f)); if (k < 28) { int b = k * 2; t.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 }); } }
                var m = new Mesh { name = "Faisceau" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); var root = new GameObject("Hologramme").transform; root.SetParent(_hall, false); root.localPosition = p + Vector3.up * 0.25f; var bg = new GameObject("Faisceau"); bg.transform.SetParent(root, false); bg.AddComponent<MeshFilter>().sharedMesh = m; bg.AddComponent<MeshRenderer>().sharedMaterial = beam;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.transform.SetParent(root, false); q.transform.localPosition = new Vector3(0, 1.55f, 0); q.transform.localScale = Vector3.one * (i == 1 ? 1.25f : 1.05f); var mr = q.GetComponent<MeshRenderer>(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var n = WristDisplay.MakeText(root, "Nom", 0.021f, new Color(0.75f, 0.95f, 1f), TextAnchor.MiddleCenter); n.alignment = TextAlignment.Center; n.transform.localPosition = new Vector3(0, 0.62f, 0); _holo.Add((root, mr, n, 1.55f));
            }
            var tt = WristDisplay.MakeText(_hall, "Titre", 0.034f, new Color(0.65f, 0.9f, 1f), TextAnchor.MiddleCenter); tt.text = "ÉQUIPAGE D'HONNEUR"; tt.transform.localPosition = new Vector3(hw - 0.7f, 6.9f, -3.9f); tt.transform.localRotation = Quaternion.Euler(0, 90f, 0);
        }
        void UpdateHonors(Vector3 head)
        {
            if (Time.time > _nextHolo)
            {
                _nextHolo = Time.time + 4f; var top = Live.LivePantheon.Top(3); string key = ""; foreach (var l in top) key += l.id + l.coins + "|"; int[] order = { 1, 0, 2 };
                if (key != _holoKey || _holoKey == "") { _holoKey = key == "" ? " " : key; for (int i = 0; i < 3; i++) { int r = order[i]; bool on = r < top.Count; var h = _holo[i]; h.photo.gameObject.SetActive(on); h.name.text = on ? "<size=82>n° " + (r + 1) + "</size>\n" + top[r].name : "<size=70>place libre\noffre un cadeau</size>"; if (on) { var ph = h.photo; ph.sharedMaterial = Live.LiveAvatars.Get(new Live.Viewer(top[r].name, top[r].id, top[r].av), m => { if (ph != null) ph.sharedMaterial = m; }); } } }
            }
            foreach (var h in _holo) { var d = h.t.position - head; d.y = 0; if (d.sqrMagnitude > 0.05f) { var rot = Quaternion.LookRotation(d); h.photo.transform.rotation = rot; h.name.transform.rotation = rot; } h.photo.transform.localPosition = new Vector3(0, h.y + Mathf.Sin(Time.time * 1.4f + h.t.localPosition.z) * 0.05f, 0); }
        }

        // ───────────────────────── Boutique ─────────────────────────
        static int Lv(string k) => PlayerPrefs.GetInt("bf_up_" + k, 0);
        static void Up(string k) => PlayerPrefs.SetInt("bf_up_" + k, Lv(k) + 1);
        void Stands(float hw, float hd)
        {
            static string Stars(int n) => n >= 3 ? "MAX" : "niveau " + (n + 1);
            void S(float x, float z, Color c, Func<string> name, Func<int> price, Action<Vector3> buy, Func<Transform, GameObject> icon)
            {
                var p = new Vector3(x, 0, z); Prim(PrimitiveType.Cylinder, _hall, p + Vector3.up * 0.45f, new Vector3(0.8f, 0.45f, 0.8f), _panelM, true); Prim(PrimitiveType.Cylinder, _hall, p + Vector3.up * 0.92f, new Vector3(0.9f, 0.025f, 0.9f), Glow(c, 1.3f)); var ic = new GameObject("Article").transform; ic.SetParent(_hall, false); ic.localPosition = p + Vector3.up * 1.38f; icon(ic);
                var l = WristDisplay.MakeText(_hall, "Prix", 0.011f, Color.white, TextAnchor.MiddleCenter); l.alignment = TextAlignment.Center; l.transform.localPosition = p + Vector3.up * 1.92f; _stands.Add(new Stand { P = p, Label = l, Name = name, Price = price, Buy = buy, Icon = ic });
            }
            GameObject B(Transform t, PrimitiveType k, Vector3 p, Vector3 s, Material m, Quaternion? r = null) => Prim(k, t, p, s, m, false, r);
            var steel = Mats.Lit(new Color(0.6f, 0.63f, 0.68f), 0.8f, 0.9f); var red = Mats.Lit(new Color(0.85f, 0.15f, 0.1f), 0.7f, 0.2f); float zr = hd - 8.2f;
            S(-10.5f, zr, new Color(0.3f, 0.7f, 1f), () => "Réacteurs du vaisseau\n" + Stars(Lv("speed")), () => Lv("speed") >= 3 ? -1 : 150 * (1 + Lv("speed") * 2), _ => Up("speed"), t => { B(t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.24f, 0.2f, 0.24f), steel, Quaternion.Euler(90, 0, 0)); return B(t, PrimitiveType.Sphere, new Vector3(0, 0, -0.2f), new Vector3(0.18f, 0.18f, 0.22f), Glow(new Color(0.3f, 0.7f, 1f), 2f)); });
            S(-7.6f, zr, new Color(0.3f, 1f, 0.5f), () => "Lasers du vaisseau\n" + Stars(Lv("laser")), () => Lv("laser") >= 3 ? -1 : 120 * (1 + Lv("laser") * 2), _ => Up("laser"), t => { B(t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.09f, 0.26f, 0.09f), steel, Quaternion.Euler(90, 0, 0)); return B(t, PrimitiveType.Cylinder, new Vector3(0, 0, 0.24f), new Vector3(0.05f, 0.1f, 0.05f), Glow(new Color(0.3f, 1f, 0.5f), 2f), Quaternion.Euler(90, 0, 0)); });
            S(7.6f, zr, new Color(1f, 0.5f, 0.8f), () => "Peinture du vaisseau\n" + Ship.PaintNames[(Ship.Paint + 1) % Ship.PaintNames.Length], () => 40, _ => Ship.NextPaint(), t => { B(t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.24f, 0.13f, 0.24f), steel); return B(t, PrimitiveType.Cylinder, Vector3.up * 0.135f, new Vector3(0.2f, 0.01f, 0.2f), red); });
            S(10.5f, zr, new Color(1f, 0.8f, 0.3f), () => Lv("drone") > 0 ? "Drone compagnon\nappeler / renvoyer" : "Drone compagnon\nt'éclaire et te défend", () => Lv("drone") > 0 ? 0 : 300, _ => { if (Lv("drone") == 0) { Up("drone"); Settings.Drone = true; } else Settings.Drone = !Settings.Drone; Settings.Save(); }, t => { B(t, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.26f, Mats.Lit(new Color(0.92f, 0.93f, 0.95f), 0.8f, 0.1f)); return B(t, PrimitiveType.Sphere, new Vector3(0, 0, -0.1f), Vector3.one * 0.13f, Glow(new Color(0.3f, 0.9f, 1f), 2f)); });
            S(-10.5f, zr - 4.6f, new Color(0.7f, 0.5f, 1f), () => "Carte stellaire\nhyperespace vers l'inconnu", () => 30, _ => SpaceTravel.Warp(Random.Range(1, 9999)), t => { B(t, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.3f, Glow(new Color(0.35f, 0.2f, 0.9f), 0.8f)); return B(t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.5f, 0.006f, 0.5f), Glow(new Color(0.8f, 0.7f, 1f), 1.5f), Quaternion.Euler(20, 0, 15)); });
            S(10.5f, zr - 4.6f, new Color(1f, 0.55f, 0.2f), () => "Caisse de gadgets\ngrappin, boomerang, fusées…", () => 60, p => { var l = new[] { ItemKind.Grapple, ItemKind.Boomerang, ItemKind.FireworkLauncher, ItemKind.FishingRod }; ItemFactory.Spawn(l[Random.Range(0, l.Length)], p, Quaternion.identity); }, t => B(t, PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.3f, Tx(new Color(0.9f, 0.55f, 0.18f), 0.4f, 0.2f, Panels(128, 4, 0.3f), Vector2.one)));
            S(5.2f, zr - 4.6f, new Color(0.3f, 1f, 0.6f), () => "Capsule de soin\nvie au maximum", () => 0, _ => VRRig.Instance?.Heal(), t => { var g = Glow(new Color(0.3f, 1f, 0.55f), 1.5f); B(t, PrimitiveType.Cube, Vector3.zero, new Vector3(0.3f, 0.1f, 0.1f), g); return B(t, PrimitiveType.Cube, Vector3.zero, new Vector3(0.1f, 0.3f, 0.1f), g); });
        }

        void Update()
        {
            var rig = VRRig.Instance; if (rig == null || _hall == null) return; float tm = Time.time; _ring.localRotation = Quaternion.Euler(0, 0, tm * 1.6f); var hp = rig.Head.position; float far = Distance(hp); if (far > 260f) { PlayerInside = false; return; }
            _fieldM.SetColor("_BaseColor", new Color(0.25f, 0.65f, 1f, 0.07f + 0.03f * Mathf.Sin(tm * 1.7f)));
            foreach (var b in _bots) { b.t.localPosition = new Vector3(b.t.localPosition.x, 1.75f + Mathf.Sin(tm * 1.3f + b.ph) * 0.07f, b.t.localPosition.z); var d = hp - b.eye.position; if (d.sqrMagnitude > 0.1f) b.eye.rotation = Quaternion.Slerp(b.eye.rotation, Quaternion.LookRotation(-d), Time.deltaTime * 3f); }
            UpdateHonors(hp);
            bool inside = PlayerInside = Inside(rig.transform.position + Vector3.up * 0.5f);
            if (inside && !_in && (rig.Grounded || Ship.Aboard)) { _in = true; Missions.Event("station"); Achievements.Set("station", 1); Toast.Show("BIENVENUE À BORD", StationName, "Approche-toi d'un présentoir et appuie sur A pour acheter.\nTu as " + Credits.Value + " ◆ crédits.", new Color(0.5f, 0.85f, 1f), 5f, "✦", "ui/discover"); }
            if (!inside && far > 40f) _in = false;
            if (tm > _nextBoard) { _nextBoard = tm + 1f; var h = StarSystem.Here; _board.text = "<size=130>" + StationName.ToUpper() + "</size>\nen orbite autour de " + SpaceTravel.DisplayName(h) + "\n\n" + h.TypeName + "  ·  " + h.Gravity.ToString("0.00") + " g\nTes crédits : " + Credits.Value + " ◆"; foreach (var s in _stands) Refresh(s); }
            Stand near = null; float nd = 1.35f; if (inside && !Ship.Aboard) foreach (var s in _stands) { var q = _hall.TransformPoint(s.P) - rig.Head.position; q.y = 0; if (q.magnitude < nd) { nd = q.magnitude; near = s; } }
            foreach (var s in _stands) { s.Icon.localRotation = Quaternion.Euler(0, tm * 40f, 0); s.Icon.localScale = Vector3.one * Mathf.Lerp(s.Icon.localScale.x, s == near ? 1.35f : 1f, Time.deltaTime * 8f); var v = s.Label.transform.position - hp; v.y *= 0.5f; if (v.sqrMagnitude > 0.05f) s.Label.transform.rotation = Quaternion.LookRotation(v); }
            if (near != null) VRRig.OfferAction();
            if (near != null && XRInput.Right.PrimaryDown && !GameMenu.AnyOpen)
            {
                int pr = near.Price(); if (pr < 0) { Sfx.Play2D("ui/error", 0.35f, 1f); return; }
                if (!Credits.Spend(pr)) { Toast.Show("CRÉDITS INSUFFISANTS", "Il te manque " + (pr - Credits.Value) + " ◆", "Mine des astéroïdes, découvre des planètes ou accomplis des missions.", new Color(1f, 0.6f, 0.3f), 3.5f, "◆"); return; }
                near.Buy(_hall.TransformPoint(near.P + Vector3.up * 1.5f - new Vector3(0, 0, 0.8f))); Refresh(near); Sfx.Play2D("ui/buy", 0.8f, 1f); FX.Glow(near.Icon.position, new Color(0.6f, 0.9f, 1f), 1.6f, 0.3f); XRInput.Right.Haptic(0.5f, 0.1f); if (pr > 0) { Missions.Event("buy"); Achievements.Add("buy"); }
            }
        }
        static void Refresh(Stand s) { int p = s.Price(); s.Label.text = s.Name() + "\n" + (p < 0 ? "déjà au maximum" : p == 0 ? "gratuit  ·  A" : p + " ◆  ·  A : acheter"); s.Label.color = p < 0 ? new Color(0.6f, 0.65f, 0.7f) : p > Credits.Value ? new Color(1f, 0.6f, 0.5f) : Color.white; }
    }

    /// <summary>Drone compagnon : il flotte près de l'épaule, éclaire la nuit et tire sur les ennemis proches.</summary>
    public sealed class Drone : MonoBehaviour
    {
        static Drone _d; Vector3 _v; Transform _eye; Light _l; LineRenderer _b; float _next, _off, _talk = 1f; static readonly Collider[] Hits = new Collider[40];
        public static void Create() { new GameObject("Gestion du drone").AddComponent<Keeper>(); }
        sealed class Keeper : MonoBehaviour { float _n; void Update() { if (Time.time < _n) return; _n = Time.time + 1f; bool want = Settings.Drone && PlayerPrefs.GetInt("bf_up_drone", 0) > 0 && VRRig.Instance != null; if (want && _d == null) { _d = new GameObject("Drone").AddComponent<Drone>(); _d.Make(); } else if (!want && _d != null) { FX.Poof(_d.transform.position, Color.white, 8); Destroy(_d.gameObject); _d = null; } } }
        void Make()
        {
            transform.position = VRRig.Instance.Head.position + VRRig.Instance.Head.forward; var w = Mats.Lit(new Color(0.92f, 0.93f, 0.95f), 0.8f, 0.1f); var d = Mats.Lit(new Color(0.05f, 0.06f, 0.08f), 0.9f, 0.3f);
            GameObject S(PrimitiveType t, Transform p, Vector3 q, Vector3 s, Material m) { var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(p, false); g.transform.localPosition = q; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = m; return g; }
            S(PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * 0.17f, w); S(PrimitiveType.Sphere, transform, new Vector3(0, 0, 0.035f), new Vector3(0.13f, 0.11f, 0.13f), d); _eye = S(PrimitiveType.Sphere, transform, new Vector3(0, 0, 0.085f), new Vector3(0.055f, 0.055f, 0.03f), Mats.Unlit(new Color(0.35f, 0.95f, 1f))).transform; foreach (float s in new[] { -1f, 1f }) { S(PrimitiveType.Cube, transform, new Vector3(s * 0.11f, 0.02f, -0.02f), new Vector3(0.05f, 0.015f, 0.08f), d); S(PrimitiveType.Sphere, transform, new Vector3(s * 0.15f, 0.02f, -0.02f), new Vector3(0.05f, 0.07f, 0.07f), w); }
            var lg = new GameObject("Lampe"); lg.transform.SetParent(transform, false); lg.transform.localPosition = new Vector3(0, 0, 0.1f); _l = lg.AddComponent<Light>(); _l.type = LightType.Spot; _l.range = 22f; _l.spotAngle = 75f; _l.color = new Color(0.8f, 0.95f, 1f); _l.shadows = LightShadows.None; _l.intensity = 0f;
            _b = gameObject.AddComponent<LineRenderer>(); _b.sharedMaterial = Mats.Beam(3f); _b.widthMultiplier = 0.03f; _b.startColor = _b.endColor = new Color(0.35f, 0.9f, 1f); _b.enabled = false; _b.useWorldSpace = true;
        }
        void Update()
        {
            var rig = VRRig.Instance; if (rig == null) return; float dt = Time.deltaTime; var h = rig.Head; var f = h.forward; f.y = 0; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward; var r = Vector3.Cross(Vector3.up, f);
            var goal = h.position + r * 0.75f + f * 0.55f + Vector3.up * (0.12f + Mathf.Sin(Time.time * 1.8f) * 0.05f); var d = goal - transform.position; if (d.sqrMagnitude > 400f) { transform.position = goal; d = Vector3.zero; } transform.position += d * (1f - Mathf.Exp(-dt * 5f)) + rig.Velocity * dt * 0.0f; bool vis = !Ship.Aboard; foreach (var q in GetComponentsInChildren<MeshRenderer>()) q.enabled = vis;
            if (vis && Time.time > _talk) { if (_talk > 0f) Sfx.Play("space/drone", transform.position, 0.28f, Random.Range(0.95f, 1.1f)); _talk = Time.time + Random.Range(14f, 40f); }
            _l.intensity = Mathf.Lerp(_l.intensity, vis && EnvironmentController.Night > 0.5f ? 2.6f : 0f, dt * 2f);
            Vector3 look = h.forward; if (Time.time > _next && vis)
            {
                _next = Time.time + 1.4f; int n = Physics.OverlapSphereNonAlloc(h.position, 13f, Hits, 1 << Layers.Enemy, QueryTriggerInteraction.Ignore); Enemies.RagdollPart best = null; float bd = 1e9f; for (int i = 0; i < n; i++) { var p = Hits[i].GetComponent<Enemies.RagdollPart>(); if (p == null || p.Owner == null || !p.Owner.Alive || !p.Owner.IsHostile) continue; float k = (Hits[i].transform.position - h.position).sqrMagnitude; if (k < bd) { bd = k; best = p; } }
                if (best != null) { var tp = best.transform.position; _b.enabled = true; _b.SetPosition(0, _eye.position); _b.SetPosition(1, tp); _off = Time.time + 0.07f; best.Owner.TakeDamage(9f, best, false); FX.Sparks(tp, 6); FX.Glow(_eye.position, new Color(0.4f, 0.9f, 1f), 0.3f, 0.1f); Sfx.Play("ship/laser", transform.position, 0.3f, 1.5f); if (Random.value < 0.3f) _talk = 0f; transform.rotation = Quaternion.LookRotation(tp - transform.position); }
            }
            if (_b.enabled && Time.time > _off) _b.enabled = false; transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), dt * 3f);
        }
    }
}
