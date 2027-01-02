using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Carte « Manhattan » : une ville de gratte-ciel générée (rien d'importé), faite pour se balancer à la toile.
    /// Quadrillage d'avenues (nord-sud) et de rues (est-ouest), îlots de bâtiments à gradins façon Art déco,
    /// tours de verre, châteaux d'eau sur les toits, un grand parc au centre, trottoirs, lampadaires et taxis.
    /// Façades : petites textures de fenêtres calculées au lancement (aucune image), répétées étage par étage.
    /// La zone de blocs (128 × 128) reste au centre : on peut y construire comme ailleurs.
    /// </summary>
    public sealed partial class CityBuilder : MonoBehaviour
    {
        public const int Map = 4;
        const float Street = 12f, Avenue = 18f, BlockW = 46f, BlockD = 30f;
        const int AvenuesX = 11, StreetsZ = 18;
        const float GroundY = 1f;

        static CityBuilder _inst;
        static Vector3 _spawn;
        static bool _has;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { VoxelWorld.WorldReady -= Build; VoxelWorld.WorldReady += Build; }

        public static Vector3 SpawnPoint(VoxelWorld w) => _has ? _spawn : new Vector3(VoxelWorld.SizeX / 2f, GroundY + 0.02f, VoxelWorld.SizeZ / 2f);
        public static bool Active => _inst != null;

        /// <summary>Pour les captures : pied du plus haut immeuble proche d'un point.</summary>
        public static bool TallestNear(Vector3 p, float range, out Vector3 baseCenter, out float height)
        {
            baseCenter = p; height = 0f;
            if (_inst == null) return false;
            foreach (var b in _inst._blds)
            {
                var c = (b.Min + b.Max) * 0.5f;
                if (new Vector2(c.x - p.x, c.z - p.z).magnitude > range) continue;
                float h = b.Max.y - b.Min.y;
                if (h > height) { height = h; baseCenter = new Vector3(c.x, b.Min.y, b.Min.z); }
            }
            return height > 0f;
        }

        static void Build()
        {
            if (_inst != null) Destroy(_inst.gameObject);
            _inst = null; _has = false;
            var w = VoxelWorld.Instance;
            if (w == null || w.CurrentMap != Map) return;
            var go = new GameObject("Manhattan");
            _inst = go.AddComponent<CityBuilder>();
            _inst.Generate(w.Seed);
        }

        // ───────────────────────── Matériaux (textures calculées) ─────────────────────────
        enum Style { Glass, Brick, Stone, Concrete, DarkGlass }
        static readonly Dictionary<Style, Material> Facades = new Dictionary<Style, Material>();
        static readonly Vector2[] Bay = { new Vector2(3f, 3.6f), new Vector2(2.6f, 3.2f), new Vector2(3.2f, 4f), new Vector2(4f, 3.5f), new Vector2(3f, 3.6f) };

        static Material Facade(Style s)
        {
            if (Facades.TryGetValue(s, out var m) && m != null) return m;
            m = PaintFacade(s);
            Facades[s] = m;
            return m;
        }

        // ───────────────────────── Construction des maillages ─────────────────────────
        sealed class MeshAcc
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> U = new List<Vector2>(); public readonly List<int> T = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int k = V.Count; V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                N.Add(n); N.Add(n); N.Add(n); N.Add(n); U.Add(ua); U.Add(ub); U.Add(uc); U.Add(ud);
                // a-b-c-d dans le sens des aiguilles vu de l'extérieur (face avant Unity)
                var f = Vector3.Cross(b - a, d - a);
                if (Vector3.Dot(f, n) >= 0f) { T.Add(k); T.Add(k + 1); T.Add(k + 2); T.Add(k); T.Add(k + 2); T.Add(k + 3); }
                else { T.Add(k); T.Add(k + 2); T.Add(k + 1); T.Add(k); T.Add(k + 3); T.Add(k + 2); }
            }
        }
        readonly Dictionary<Material, MeshAcc> _acc = new Dictionary<Material, MeshAcc>();
        MeshAcc Acc(Material m) { if (!_acc.TryGetValue(m, out var a)) { a = new MeshAcc(); _acc[m] = a; } return a; }

        Transform _colRoot;

        /// <summary>Bloc (bâtiment, étage en retrait) : quatre façades texturées par étage + toit, et sa collision.</summary>
        Dictionary<Material, MeshAcc> _target;   // null : décor fixe de la ville ; sinon : maillage de l'îlot en cours
        Bld _bld;                                 // bâtiment en cours de construction (ses morceaux lui appartiennent)

        MeshAcc AccT(Material m)
        {
            if (_target == null) return Acc(m);
            if (!_target.TryGetValue(m, out var a)) { a = new MeshAcc(); _target[m] = a; }
            return a;
        }

        void Box(Vector3 min, Vector3 max, Material wall, Vector2 bay, Material roof, bool collide = true, float uOff = 0f)
        {
            // Pendant la génération d'un bâtiment, on enregistre ses morceaux (pour pouvoir le détruire ensuite)
            if (_bld != null && _target == null)
            {
                _bld.Parts.Add(new Part { Min = min, Max = max, Wall = wall, Bay = bay, Roof = roof, Collide = collide, UOff = uOff, Tier = _tierMode });
                _bld.Min = Vector3.Min(_bld.Min, min); _bld.Max = Vector3.Max(_bld.Max, max);
                if (collide)
                {
                    var bc = new GameObject("C").AddComponent<BoxCollider>();
                    bc.gameObject.layer = Layers.World;
                    bc.transform.SetParent(_colRoot, false);
                    bc.center = (min + max) * 0.5f; bc.size = max - min;
                    _bld.Cols.Add(bc);
                }
                return;
            }
            var w = AccT(wall);
            Vector3 s = max - min;
            float v0 = min.y / bay.y, v1 = max.y / bay.y;
            // Façades (nord, sud, est, ouest)
            void Face(Vector3 a, Vector3 b, Vector3 n, float len)
            {
                float u1 = uOff + len / bay.x * BayUv;
                w.Quad(new Vector3(a.x, min.y, a.z), new Vector3(b.x, min.y, b.z), new Vector3(b.x, max.y, b.z), new Vector3(a.x, max.y, a.z), n,
                       new Vector2(uOff, v0 * BayUv), new Vector2(u1, v0 * BayUv), new Vector2(u1, v1 * BayUv), new Vector2(uOff, v1 * BayUv));
            }
            Face(new Vector3(min.x, 0, max.z), new Vector3(max.x, 0, max.z), Vector3.forward, s.x);
            Face(new Vector3(max.x, 0, min.z), new Vector3(min.x, 0, min.z), Vector3.back, s.x);
            Face(new Vector3(max.x, 0, max.z), new Vector3(max.x, 0, min.z), Vector3.right, s.z);
            Face(new Vector3(min.x, 0, min.z), new Vector3(min.x, 0, max.z), Vector3.left, s.z);
            if (roof != null)
                AccT(roof).Quad(new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z), Vector3.up,
                               Vector2.zero, new Vector2(0, s.z * 0.1f), new Vector2(s.x * 0.1f, s.z * 0.1f), new Vector2(s.x * 0.1f, 0));
            if (collide && _target == null)
            {
                var c = new GameObject("C").AddComponent<BoxCollider>();
                c.gameObject.layer = Layers.World;
                c.transform.SetParent(_colRoot, false);
                c.center = (min + max) * 0.5f; c.size = s;
            }
        }

        void Flat(Material m, Vector3 min, Vector3 max, float uvScale = 0.1f, bool collide = false)
        {
            Box(min, max, m, new Vector2(1f / uvScale, 1f / uvScale), m, collide);
        }

        void WaterMesh(string n, List<Vector3> v, List<Vector3> nn, List<Color32> c, List<int> t)
        {
            var g = new GameObject(n); g.layer = Layers.World; g.transform.SetParent(transform, false); var m = new Mesh { name = n };
            m.SetVertices(v); m.SetNormals(nn); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Mats.Water(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>L'Hudson et l'East River : la même eau que la mer, tout autour de la ville, qui suit la courbure de la planète jusqu'à l'horizon.</summary>
        void Rivers(Vector3 a, Vector3 b)
        {
            var rim = new List<(Vector3 p, Vector3 d)>();
            void Side(Vector3 from, Vector3 to, Vector3 d) { int k = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / 70f)); for (int i = 0; i <= k; i++) rim.Add((Vector3.Lerp(from, to, i / (float)k), d)); }
            void Corner(Vector3 p, float deg) { for (int i = 1; i < 7; i++) { float q = (deg + i * 90f / 7f) * Mathf.Deg2Rad; rim.Add((p, new Vector3(Mathf.Cos(q), 0f, Mathf.Sin(q)))); } }
            Vector3 c00 = new Vector3(a.x, a.y, a.z), c10 = new Vector3(b.x, a.y, a.z), c11 = new Vector3(b.x, a.y, b.z), c01 = new Vector3(a.x, a.y, b.z);
            Side(c00, c10, Vector3.back); Corner(c10, -90f); Side(c10, c11, Vector3.right); Corner(c11, 0f); Side(c11, c01, Vector3.forward); Corner(c01, 90f); Side(c01, c00, Vector3.left); Corner(c00, 180f);
            var far = new[] { 0f, 12f, 40f, 90f, 180f, 320f, 520f, 800f, 1150f, 1600f, 2100f, 2500f }; const float R = 6000f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var t = new List<int>(); int w = rim.Count;
            foreach (float e in far) foreach (var q in rim)
            {
                float th = e / R; v.Add(q.p + q.d * (Mathf.Sin(th) * R) + Vector3.up * ((Mathf.Cos(th) - 1f) * R)); n.Add(q.d * Mathf.Sin(th) + Vector3.up * Mathf.Cos(th)); c.Add(new Color32((byte)(e < 1f ? 120 : 0), 0, (byte)(e < 1f ? 70 : 250), 0));
            }
            for (int i = 0; i < far.Length - 1; i++) for (int j = 0; j < w; j++) { int j2 = (j + 1) % w, k0 = i * w + j, k1 = i * w + j2, k2 = k0 + w, k3 = k1 + w; t.Add(k0); t.Add(k1); t.Add(k2); t.Add(k1); t.Add(k3); t.Add(k2); }
            WaterMesh("Fleuves", v, n, c, t);
            var col = new GameObject("Fond des fleuves").AddComponent<BoxCollider>(); col.gameObject.layer = Layers.World; col.transform.SetParent(_colRoot, false); col.center = new Vector3((a.x + b.x) * 0.5f, a.y - 1f, (a.z + b.z) * 0.5f); col.size = new Vector3(b.x - a.x + 2400f, 2f, b.z - a.z + 2400f);
        }

        /// <summary>Bassin du parc : vraie eau, vaguelettes et reflets, un peu d'écume au bord.</summary>
        void Pond(Vector3 mid, float hx, float hz)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color32>(); var t = new List<int>(); int nx = Mathf.RoundToInt(hx * 2f), nz = Mathf.RoundToInt(hz * 2f);
            for (int i = 0; i <= nx; i++) for (int j = 0; j <= nz; j++)
            {
                float edge = Mathf.Min(Mathf.Min(i, nx - i), Mathf.Min(j, nz - j)); v.Add(mid + new Vector3(-hx + i, 0f, -hz + j)); n.Add(Vector3.up); c.Add(new Color32((byte)(edge < 0.5f ? 170 : 0), 255, (byte)Mathf.Clamp(12f + edge * 14f, 0f, 90f), 255));
            }
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { int k = i * (nz + 1) + j; t.Add(k); t.Add(k + 1); t.Add(k + nz + 2); t.Add(k); t.Add(k + nz + 2); t.Add(k + nz + 1); }
            WaterMesh("Lac du parc", v, n, c, t);
        }

        // ───────────────────────── Génération ─────────────────────────
        void Generate(int seed)
        {
            var rng = new System.Random(seed ^ 0x51ab);
            float R() => (float)rng.NextDouble();
            _colRoot = new GameObject("Collisions").transform; _colRoot.SetParent(transform, false);

            var asphalt = Asphalt();
            var sidewalk = Walk();
            var curb = Mats.Lit(new Color(0.5f, 0.5f, 0.48f), 0.1f);
            var roofM = RoofGravel(false);
            var roofTar = RoofGravel(true);
            var grass = Lawn();
            var water = Mats.Lit(new Color(0.07f, 0.10f, 0.09f), 0.05f);
            var yellow = Mats.Lit(new Color(0.95f, 0.75f, 0.1f), 0.2f);
            var white = Mats.Lit(new Color(0.9f, 0.9f, 0.88f), 0.2f);
            var metal = Mats.Lit(new Color(0.3f, 0.31f, 0.33f), 0.6f, 0.7f);
            var wood = Mats.Lit(new Color(0.42f, 0.3f, 0.2f), 0.2f);
            var trunk = Mats.Lit(new Color(0.3f, 0.22f, 0.14f), 0.1f);
            var leaves = Mats.Lit(new Color(0.2f, 0.42f, 0.16f), 0.1f);
            var tint = Mats.Lit(new Color(0.08f, 0.09f, 0.11f), 0.9f);

            // Le centre de la ville coïncide avec le centre de la zone de blocs
            float cityW = AvenuesX * (BlockW + Avenue) + Avenue, cityD = StreetsZ * (BlockD + Street) + Street;
            var o = new Vector3(VoxelWorld.SizeX / 2f - cityW / 2f, 0f, VoxelWorld.SizeZ / 2f - cityD / 2f);
            float y = GroundY;
            // Chaussée : une grande dalle (et sa collision) un peu sous les trottoirs
            Flat(asphalt, o + new Vector3(-40f, y - 1f, -40f), o + new Vector3(cityW + 40f, y + 0.005f, cityD + 40f), 0.05f, true);

            // Fleuves tout autour : Manhattan est une île
            Rivers(o + new Vector3(-39f, y - 0.6f, -39f), o + new Vector3(cityW + 39f, y - 0.6f, cityD + 39f));
            // Parc central : 2 avenues × 6 rues au milieu
            int px0 = AvenuesX / 2 - 1, px1 = AvenuesX / 2, pz0 = StreetsZ / 2 + 2, pz1 = StreetsZ / 2 + 7;
            int spawnBx = AvenuesX / 2, spawnBz = StreetsZ / 2 - 1;

            for (int bx = 0; bx < AvenuesX; bx++)
                for (int bz = 0; bz < StreetsZ; bz++)
                {
                    int blockIdx = (bx >> 1) * StreetsZ + (bz >> 1);      // quatre pâtés de maisons par maillage : quatre fois moins de dessins
                    var b0 = o + new Vector3(Avenue + bx * (BlockW + Avenue), y, Street + bz * (BlockD + Street));
                    var b1 = b0 + new Vector3(BlockW, 0, BlockD);
                    bool park = bx >= px0 && bx <= px1 && bz >= pz0 && bz <= pz1;
                    // Trottoir surélevé (bordure)
                    Flat(sidewalk, b0 + new Vector3(0, -0.2f, 0), b1 + new Vector3(0, 0.16f, 0), 0.25f, true);
                    if (park)
                    {
                        Flat(grass, b0 + new Vector3(3f, 0f, 3f), b1 + new Vector3(-3f, 0.2f, -3f), 0.2f, true);
                        continue;
                    }
                    // Le bloc d'apparition : une petite place dégagée (on voit la ville tout autour)
                    if (bx == spawnBx && bz == spawnBz)
                    {
                        _spawn = new Vector3((b0.x + b1.x) * 0.5f, y + 0.2f, b0.z + 4f); _has = true;
                        Flat(Plaza(), b0 + new Vector3(2f, 0.16f, 2f), b1 + new Vector3(-2f, 0.2f, -2f), 0.3f, true);
                        // Écran géant façon Times Square, au fond de la place
                        Box(new Vector3(b0.x + 6f, y, b1.z - 6f), new Vector3(b1.x - 6f, y + 60f, b1.z - 2f), Facade(Style.DarkGlass), Bay[4], roofTar);
                        Billboard(new Vector3((b0.x + b1.x) * 0.5f, y + 22f, b1.z - 6.15f), Vector3.back, BlockW - 18f, 16f, 0, null);
                        Billboard(new Vector3((b0.x + b1.x) * 0.5f, y + 40f, b1.z - 6.15f), Vector3.back, BlockW - 24f, 10f, 1, null);
                        // Panneaux sur les côtés de la place
                        Billboard(new Vector3(b0.x + 2.2f, y + 9f, (b0.z + b1.z) * 0.5f), Vector3.right, 14f, 6.5f, 2, null);
                        Billboard(new Vector3(b1.x - 2.2f, y + 9f, (b0.z + b1.z) * 0.5f), Vector3.left, 14f, 6.5f, 3, null);
                        continue;
                    }
                    // Hauteur : quartier des affaires au centre (gratte-ciel), plus bas vers les bords
                    float dx = (bx - (AvenuesX - 1) / 2f) / (AvenuesX / 2f), dz = (bz - StreetsZ * 0.3f) / (StreetsZ / 2f);
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dz * dz * 0.8f));
                    float core2 = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + Mathf.Pow((bz - StreetsZ * 0.85f) / (StreetsZ / 2f), 2f) * 2f));
                    core = Mathf.Max(core, core2 * 0.8f);
                    // Parcelles : 2 à 4 bâtiments par îlot, le long de l'axe le plus long
                    int lots = 2 + rng.Next(3);
                    float cut = b0.x;
                    for (int l = 0; l < lots; l++)
                    {
                        float lw = l == lots - 1 ? b1.x - cut : Mathf.Max(9f, BlockW / lots * (0.7f + 0.6f * R()));
                        if (cut + lw > b1.x) lw = b1.x - cut;
                        if (lw < 6f) break;
                        // Parfois deux bâtiments dos à dos dans la profondeur
                        bool split = R() < 0.35f;
                        for (int k = 0; k < (split ? 2 : 1); k++)
                        {
                            float z0 = split ? (k == 0 ? b0.z : b0.z + BlockD * 0.5f) : b0.z, z1 = split ? (k == 0 ? b0.z + BlockD * 0.5f : b1.z) : b1.z;
                            var bd = new Bld { Block = blockIdx, Min = Vector3.one * 1e9f, Max = Vector3.one * -1e9f };
                            _bld = bd;
                            Building(rng, new Vector3(cut + 1.2f, y + 0.16f, z0 + 1.2f), new Vector3(cut + lw - 1.2f, 0, z1 - 1.2f), core, roofM, roofTar, metal, wood);
                            _bld = null;
                            if (bd.Parts.Count > 0) { _blds.Add(bd); BlockOf(blockIdx).Add(bd); }
                        }
                        cut += lw;
                    }
                }

            // Arbres, allées et lac du parc
            var p0 = o + new Vector3(Avenue + px0 * (BlockW + Avenue), y, Street + pz0 * (BlockD + Street));
            var p1 = o + new Vector3(Avenue + (px1 + 1) * (BlockW + Avenue) - Avenue, y, Street + (pz1 + 1) * (BlockD + Street) - Street);
            var lake = new Vector3((p0.x + p1.x) * 0.5f + 8f, y, (p0.z + p1.z) * 0.5f + 20f);
            Flat(water, lake + new Vector3(-16f, 0.05f, -22f), lake + new Vector3(16f, 0.17f, 22f), 0.1f);
            Box(lake + new Vector3(-16.5f, 0f, -22.5f), lake + new Vector3(-16f, 0.36f, 22.5f), curb, new Vector2(1, 1), curb, true); Box(lake + new Vector3(16f, 0f, -22.5f), lake + new Vector3(16.5f, 0.36f, 22.5f), curb, new Vector2(1, 1), curb, true);
            Box(lake + new Vector3(-16f, 0f, -22.5f), lake + new Vector3(16f, 0.36f, -22f), curb, new Vector2(1, 1), curb, true); Box(lake + new Vector3(-16f, 0f, 22f), lake + new Vector3(16f, 0.36f, 22.5f), curb, new Vector2(1, 1), curb, true);
            Pond(lake + new Vector3(0f, 0.27f, 0f), 16f, 22f);
            for (int i = 0; i < 140; i++)
            {
                var tp = new Vector3(Mathf.Lerp(p0.x + 5f, p1.x - 5f, R()), y + 0.2f, Mathf.Lerp(p0.z + 5f, p1.z - 5f, R()));
                if (Mathf.Abs(tp.x - lake.x) < 19f && Mathf.Abs(tp.z - lake.z) < 25f) continue;
                float th = 3f + 3f * R(), cr = 2f + 1.6f * R();
                Box(tp + new Vector3(-0.25f, 0, -0.25f), tp + new Vector3(0.25f, th, 0.25f), trunk, new Vector2(1, 1), null, true);
                Box(tp + new Vector3(-cr, th - 0.5f, -cr), tp + new Vector3(cr, th + cr * 1.6f, cr), leaves, new Vector2(2, 2), leaves, false);
                Box(tp + new Vector3(-cr * 0.7f, th + cr * 1.6f, -cr * 0.7f), tp + new Vector3(cr * 0.7f, th + cr * 2.3f, cr * 0.7f), leaves, new Vector2(2, 2), leaves, false);
            }

            var parked = new Dictionary<int, Transform>();
            // Marquages au sol (lignes jaunes des avenues), lampadaires et taxis
            for (int ax = 0; ax <= AvenuesX; ax++)
            {
                float cx = o.x + ax * (BlockW + Avenue) + Avenue * 0.5f;
                for (float z = o.z; z < o.z + cityD; z += 9f)
                    Flat(yellow, new Vector3(cx - 0.12f, y + 0.005f, z), new Vector3(cx + 0.12f, y + 0.012f, z + 4.5f), 0.5f);
            }
            for (int sz = 0; sz <= StreetsZ; sz++)
            {
                float cz = o.z + sz * (BlockD + Street) + Street * 0.5f;
                for (float x = o.x; x < o.x + cityW; x += 9f)
                    Flat(white, new Vector3(x, y + 0.005f, cz - 0.1f), new Vector3(x + 4f, y + 0.012f, cz + 0.1f), 0.5f);
            }
            for (int ax = 0; ax <= AvenuesX; ax++)
                for (int sz = 0; sz < StreetsZ; sz++)
                {
                    float cx = o.x + ax * (BlockW + Avenue);
                    float z = o.z + Street + sz * (BlockD + Street) + BlockD * 0.5f;
                    foreach (float side in new[] { 0.6f, Avenue - 0.6f })
                    {
                        var lp = new Vector3(cx + side, y + 0.16f, z);
                        Box(lp + new Vector3(-0.1f, 0, -0.1f), lp + new Vector3(0.1f, 7.5f, 0.1f), metal, new Vector2(1, 1), metal, true);
                        float dir = side < 1f ? 1f : -1f;
                        Box(lp + new Vector3(dir < 0 ? -1.6f : 0f, 7.3f, -0.12f), lp + new Vector3(dir < 0 ? 0f : 1.6f, 7.5f, 0.12f), metal, new Vector2(1, 1), metal, false);
                        _lamps.Add(lp + new Vector3(dir * 1.3f, 7.15f, 0f));
                        Flat(Mats.Unlit(new Color(1f, 0.92f, 0.7f)), lp + new Vector3(dir * 1.3f - 0.25f, 7.2f, -0.15f), lp + new Vector3(dir * 1.3f + 0.25f, 7.3f, 0.15f), 1f);
                    }
                    // Taxis garés le long des avenues
                    if (R() < 0.45f)
                    {
                        var tp = new Vector3(cx + (R() < 0.5f ? 2.6f : Avenue - 2.6f), y, z + (R() - 0.5f) * 14f);
                        // mêmes carrosseries que les voitures qui roulent ; toute l'avenue est fusionnée à la fin
                        int ak = Mathf.RoundToInt(cx); if (!parked.TryGetValue(ak, out var pr)) { pr = new GameObject("Voitures garées " + ak).transform; pr.SetParent(transform, false); parked[ak] = pr; }
                        int hk = Mathf.Abs(Mathf.RoundToInt(tp.x * 7f + tp.z * 13f)); bool cab = hk % 5 < 2; var tones = new[] { new Color(0.56f, 0.07f, 0.06f), new Color(0.10f, 0.19f, 0.40f), new Color(0.78f, 0.79f, 0.81f), new Color(0.07f, 0.07f, 0.08f), new Color(0.15f, 0.31f, 0.22f), new Color(0.42f, 0.44f, 0.47f), new Color(0.50f, 0.36f, 0.20f) };
                        CityCar.Parked(pr, tp, tp.x - cx < Avenue * 0.5f ? 180f : 0f, cab ? new Color(0.98f, 0.76f, 0.10f) : tones[hk / 5 % tones.Length], cab);
                        var pc = new GameObject("Garée").AddComponent<BoxCollider>(); pc.gameObject.layer = Layers.World; pc.transform.SetParent(_colRoot, false); pc.center = tp + new Vector3(0f, 0.75f, 0f); pc.size = new Vector3(1.86f, 1.45f, 4.6f);
                    }
                }

            foreach (var kv in parked) BodyProxy.Merge(kv.Value, true);
            // Passages piétons et lignes d'arrêt à chaque carrefour
            {
                var wa = Acc(white); void Stripe(float xa, float za, float xb, float zb) => wa.Quad(new Vector3(xa, y + 0.014f, za), new Vector3(xa, y + 0.014f, zb), new Vector3(xb, y + 0.014f, zb), new Vector3(xb, y + 0.014f, za), Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                for (int ax = 0; ax <= AvenuesX; ax++) for (int sz = 0; sz <= StreetsZ; sz++)
                {
                    float xa = o.x + ax * (BlockW + Avenue), za = o.z + sz * (BlockD + Street);
                    for (float q = 0.9f; q < Avenue - 1f; q += 1.3f) { Stripe(xa + q, za - 3.4f, xa + q + 0.62f, za - 0.5f); Stripe(xa + q, za + Street + 0.5f, xa + q + 0.62f, za + Street + 3.4f); }
                    for (float q = 0.9f; q < Street - 1f; q += 1.3f) { Stripe(xa - 3.4f, za + q, xa - 0.5f, za + q + 0.62f); Stripe(xa + Avenue + 0.5f, za + q, xa + Avenue + 3.4f, za + q + 0.62f); }
                    Stripe(xa + Avenue * 0.5f + 0.3f, za - 4.5f, xa + Avenue - 0.5f, za - 4.1f); Stripe(xa + 0.5f, za + Street + 4.1f, xa + Avenue * 0.5f - 0.3f, za + Street + 4.5f);
                }
            }
            BuildShops(); BuildLamps(); BuildTraffic(o, cityD, rng);

            // Îlots : un maillage par îlot (reconstruit quand un de ses bâtiments est abîmé)
            foreach (var kv in _blocks) RebuildBlock(kv.Key);
            // Maillages finaux du décor fixe (un par matériau)
            foreach (var kv in _acc)
            {
                var a = kv.Value;
                if (a.V.Count == 0) continue;
                var m = new Mesh { name = "Ville " + kv.Key.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(a.V); m.SetNormals(a.N); m.SetUVs(0, a.U); m.SetTriangles(a.T, 0); m.RecalculateBounds();
                var g = new GameObject(m.name);
                g.layer = Layers.World;
                g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            _acc.Clear();
            Debug.Log("[BlockForge] Manhattan : " + _blds.Count + " bâtiments destructibles, " + _colRoot.childCount + " collisions, départ " + _spawn);
        }

        /// <summary>Un bâtiment : socle, étages en retrait (gratte-ciel), toit, château d'eau ou flèche.</summary>
        void Building(System.Random rng, Vector3 min, Vector3 max, float core, Material roof, Material tar, Material metal, Material wood)
        {
            float R() => (float)rng.NextDouble();
            float w = max.x - min.x, d = max.z - min.z;
            if (w < 4f || d < 4f) return;
            // Hauteur : jusqu'à ~230 m au cœur, 15-40 m en périphérie
            float h = Mathf.Lerp(14f, 45f, R()) + core * core * Mathf.Lerp(30f, 190f, R());
            if (R() < 0.08f) h *= 0.5f;
            Style st;
            float rs = R();
            if (h > 110f) st = rs < 0.55f ? Style.Glass : rs < 0.75f ? Style.DarkGlass : Style.Stone;
            else if (h > 50f) st = rs < 0.35f ? Style.Stone : rs < 0.6f ? Style.Glass : rs < 0.8f ? Style.Concrete : Style.Brick;
            else st = rs < 0.55f ? Style.Brick : rs < 0.8f ? Style.Stone : Style.Concrete;
            var mat = Facade(st); var bay = Bay[(int)st];
            float uOff = Mathf.Floor(R() * 4f) * 0.25f;
            var roofM = st == Style.Brick ? tar : roof;
            float baseY = min.y;
            if (_bld != null) { _bld.Wall = mat; _bld.Bay = bay; _bld.UOff = uOff; _bld.RoofM = roofM; }
            if (_bld != null && h > 11f) AddShop(_bld, min, max, rng.Next(8));
            _tierMode = true;
            // Socle (rez-de-chaussée vitré un peu plus sombre), puis gradins Art déco pour les plus hautes tours
            bool tiers = h > 70f && st != Style.Glass && R() < 0.75f;
            if (!tiers)
            {
                Box(new Vector3(min.x, baseY, min.z), new Vector3(max.x, baseY + h, max.z), mat, bay, roofM, true, uOff);
                _tierMode = false;
                // Corniche
                Box(new Vector3(min.x - 0.3f, baseY + h - 0.6f, min.z - 0.3f), new Vector3(max.x + 0.3f, baseY + h, max.z + 0.3f), roofM, new Vector2(2, 2), roofM, false);
            }
            else
            {
                float[] frac = { 0.45f, 0.72f, 0.9f, 1f };
                float[] inset = { 0f, 0.13f, 0.24f, 0.33f };
                float y0 = baseY;
                for (int i = 0; i < frac.Length; i++)
                {
                    float y1 = baseY + h * frac[i];
                    float ix = w * inset[i], iz = d * inset[i];
                    if (w - 2 * ix < 3f || d - 2 * iz < 3f) break;
                    Box(new Vector3(min.x + ix, y0, min.z + iz), new Vector3(max.x - ix, y1, max.z - iz), mat, bay, roofM, true, uOff);
                    y0 = y1;
                }
                _tierMode = false;
                // Flèche
                if (R() < 0.6f)
                {
                    var c = new Vector3((min.x + max.x) * 0.5f, baseY + h, (min.z + max.z) * 0.5f);
                    float sp = 15f + 35f * R();
                    Box(c + new Vector3(-1.2f, 0, -1.2f), c + new Vector3(1.2f, sp * 0.35f, 1.2f), metal, new Vector2(2, 2), metal, true);
                    Box(c + new Vector3(-0.25f, sp * 0.35f, -0.25f), c + new Vector3(0.25f, sp, 0.25f), metal, new Vector2(2, 2), metal, true);
                }
            }
            _tierMode = false;
            // Panneau publicitaire sur la façade sud (côté rue)
            if (h > 26f && w > 12f && R() < 0.22f)
            {
                float bw = Mathf.Min(w * 0.8f, 18f), bh = bw * 0.45f;
                Billboard(new Vector3((min.x + max.x) * 0.5f, baseY + 7f + bh * 0.5f + R() * Mathf.Min(10f, h * 0.2f), min.z - 0.12f), Vector3.back, bw, bh, rng.Next(Ads.Length), _bld);
            }
            // Château d'eau en bois sur les immeubles moyens
            if (!tiers && h < 70f && R() < 0.45f)
            {
                var c = new Vector3(Mathf.Lerp(min.x + 2.5f, max.x - 2.5f, R()), baseY + h, Mathf.Lerp(min.z + 2.5f, max.z - 2.5f, R()));
                foreach (float lx in new[] { -1.3f, 1.3f }) foreach (float lz in new[] { -1.3f, 1.3f })
                    Box(c + new Vector3(lx - 0.1f, 0, lz - 0.1f), c + new Vector3(lx + 0.1f, 3f, lz + 0.1f), metal, new Vector2(1, 1), metal, false);
                Box(c + new Vector3(-1.7f, 3f, -1.7f), c + new Vector3(1.7f, 6.5f, 1.7f), wood, new Vector2(0.6f, 1f), wood, true);
                Box(c + new Vector3(-1.2f, 6.5f, -1.2f), c + new Vector3(1.2f, 7.4f, 1.2f), wood, new Vector2(0.6f, 1f), metal, false);
            }
            // Petits édicules techniques sur le toit
            if (R() < 0.6f && w > 8f && d > 8f && !tiers)
            {
                var c = new Vector3(Mathf.Lerp(min.x + 3f, max.x - 3f, R()), baseY + h, Mathf.Lerp(min.z + 3f, max.z - 3f, R()));
                Box(c + new Vector3(-1.8f, 0, -1.4f), c + new Vector3(1.8f, 2.6f, 1.4f), roof, new Vector2(2, 2), tar, true);
            }
        }
    
        // ───────────────────────── Bâtiments destructibles ─────────────────────────
        sealed class Part { public Vector3 Min, Max; public Material Wall, Roof; public Vector2 Bay; public bool Collide, Tier; public float UOff; public GameObject Obj; }

        sealed class Bld
        {
            public int Block;
            public Vector3 Min, Max;
            public Material Wall, RoofM; public Vector2 Bay; public float UOff;
            public readonly List<Part> Parts = new List<Part>();
            public readonly List<BoxCollider> Cols = new List<BoxCollider>();
            // Après le premier dégât : grille de cellules (un étage × environ une travée)
            public bool[] Cells; public int Nx, Ny, Nz; public Vector3 Cs, Origin;
            public GameObject Body;
            public bool Dirty, Gone;
        }

        bool _tierMode;
        readonly List<Bld> _blds = new List<Bld>();
        readonly Dictionary<int, List<Bld>> _blocks = new Dictionary<int, List<Bld>>();
        readonly Dictionary<int, GameObject> _blockGo = new Dictionary<int, GameObject>();
        readonly HashSet<int> _dirtyBlocks = new HashSet<int>();
        static Material _concrete, _rubble;
        int _debrisThisFrame;
        static readonly List<GameObject> Debris = new List<GameObject>();

        List<Bld> BlockOf(int i) { if (!_blocks.TryGetValue(i, out var l)) { l = new List<Bld>(); _blocks[i] = l; } return l; }

        /// <summary>Maillage d'un îlot : tous ses bâtiments encore intacts.</summary>
        void RebuildBlock(int bi)
        {
            if (_blockGo.TryGetValue(bi, out var old) && old != null) Destroy(old);
            var go = new GameObject("Îlot " + bi);
            go.transform.SetParent(transform, false);
            _blockGo[bi] = go;
            _target = new Dictionary<Material, MeshAcc>();
            foreach (var b in BlockOf(bi))
            {
                if (b.Cells != null) continue;
                foreach (var pt in b.Parts) if (pt.Wall != null) Box(pt.Min, pt.Max, pt.Wall, pt.Bay, pt.Roof, false, pt.UOff);
            }
            Emit(_target, go.transform);
            _target = null;
        }

        static void Emit(Dictionary<Material, MeshAcc> acc, Transform parent)
        {
            foreach (var kv in acc)
            {
                var a = kv.Value;
                if (a.V.Count == 0) continue;
                var m = new Mesh { name = kv.Key.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(a.V); m.SetNormals(a.N); m.SetUVs(0, a.U); m.SetTriangles(a.T, 0); m.RecalculateBounds();
                var g = new GameObject(m.name);
                g.layer = Layers.World;
                g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                g.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
            }
        }

        /// <summary>Dégâts dans la ville (explosions, pouvoirs, rayons…) : les étages touchés disparaissent, ce qui n'est plus porté s'effondre.</summary>
        public static void Damage(Vector3 p, float radius)
        {
            if (_inst == null || radius <= 0.05f) return;
            _inst.DoDamage(p, radius);
            if (radius > 1.2f) foreach (var c in _inst._cars) if (c != null && (c.transform.position + Vector3.up * 0.7f - p).sqrMagnitude < (radius + 2.2f) * (radius + 2.2f)) c.Boom();
        }

        void DoDamage(Vector3 p, float r)
        {
            float reach = r + 4f;
            foreach (var b in _blds)
            {
                if (b.Gone) continue;
                if (p.x < b.Min.x - reach || p.x > b.Max.x + reach || p.y < b.Min.y - reach || p.y > b.Max.y + reach || p.z < b.Min.z - reach || p.z > b.Max.z + reach) continue;
                // Le coup touche-t-il vraiment le corps du bâtiment ?
                float rq = Mathf.Max(r, 1.9f);
                bool touch = false;
                foreach (var pt in b.Parts)
                {
                    if (!pt.Tier) continue;
                    var cp = new Vector3(Mathf.Clamp(p.x, pt.Min.x, pt.Max.x), Mathf.Clamp(p.y, pt.Min.y, pt.Max.y), Mathf.Clamp(p.z, pt.Min.z, pt.Max.z));
                    if ((cp - p).sqrMagnitude < rq * rq) { touch = true; break; }
                }
                if (!touch) continue;
                if (b.Cells == null) Convert(b);
                int killed = 0;
                // Les petites frappes (boules d'énergie, rayons) enlèvent au moins la cellule touchée, les grosses explosions tout un pan
                float rr = Mathf.Max(r, Mathf.Min(b.Cs.x, b.Cs.y) * 0.55f);
                var lo = Vector3.Scale(p - Vector3.one * (rr + 0.1f) - b.Origin, new Vector3(1f / b.Cs.x, 1f / b.Cs.y, 1f / b.Cs.z));
                var hi = Vector3.Scale(p + Vector3.one * (rr + 0.1f) - b.Origin, new Vector3(1f / b.Cs.x, 1f / b.Cs.y, 1f / b.Cs.z));
                int x0 = Mathf.Max(0, Mathf.FloorToInt(lo.x)), x1 = Mathf.Min(b.Nx - 1, Mathf.FloorToInt(hi.x));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(lo.y)), y1 = Mathf.Min(b.Ny - 1, Mathf.FloorToInt(hi.y));
                int z0 = Mathf.Max(0, Mathf.FloorToInt(lo.z)), z1 = Mathf.Min(b.Nz - 1, Mathf.FloorToInt(hi.z));
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                        for (int z = z0; z <= z1; z++)
                        {
                            int i = (y * b.Nz + z) * b.Nx + x;
                            if (!b.Cells[i]) continue;
                            var c = b.Origin + Vector3.Scale(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), b.Cs);
                            var d = new Vector3(Mathf.Max(0f, Mathf.Abs(p.x - c.x) - b.Cs.x * 0.5f), Mathf.Max(0f, Mathf.Abs(p.y - c.y) - b.Cs.y * 0.5f), Mathf.Max(0f, Mathf.Abs(p.z - c.z) - b.Cs.z * 0.5f));
                            if (d.magnitude < rr) { b.Cells[i] = false; killed++; if (killed < 6) Chunk(c, b.Wall, b.Cs * 0.35f, (c - p).normalized * 6f); }
                        }
                if (killed > 0)
                {
                    b.Dirty = true; if (p.y - rr < GroundY + ShopH + 1f) BreakShop(b, p.y - rr);
                    FX.Dust(p, new Color(0.6f, 0.58f, 0.55f), Mathf.Min(60, 10 + killed * 4));
                    if (killed > 3) Sfx.Play(Sfx.Has("blocks/break_stone") ? "blocks/break_stone" : "combat/explosion_far", p, 1f, 0.6f);
                }
            }
        }

        /// <summary>Premier dégât : le bâtiment quitte le maillage de l'îlot et devient une grille de cellules.</summary>
        void Convert(Bld b)
        {
            var size = b.Max - b.Min;
            // Grille calée sur le corps du bâtiment (étages principaux)
            Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
            foreach (var pt in b.Parts) if (pt.Tier) { mn = Vector3.Min(mn, pt.Min); mx = Vector3.Max(mx, pt.Max); }
            if (mn.x > 1e8f) { mn = b.Min; mx = b.Max; }
            var sz = mx - mn;
            b.Nx = Mathf.Max(1, Mathf.RoundToInt(sz.x / 3.6f)); b.Nz = Mathf.Max(1, Mathf.RoundToInt(sz.z / 3.6f)); b.Ny = Mathf.Max(1, Mathf.RoundToInt(sz.y / Mathf.Max(2.6f, b.Bay.y)));
            b.Cs = new Vector3(sz.x / b.Nx, sz.y / b.Ny, sz.z / b.Nz); b.Origin = mn;
            b.Cells = new bool[b.Nx * b.Ny * b.Nz];
            for (int x = 0; x < b.Nx; x++)
                for (int y = 0; y < b.Ny; y++)
                    for (int z = 0; z < b.Nz; z++)
                    {
                        var c = b.Origin + Vector3.Scale(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), b.Cs);
                        bool inside = false;
                        foreach (var pt in b.Parts)
                            if (pt.Tier && c.x > pt.Min.x && c.x < pt.Max.x && c.y > pt.Min.y && c.y < pt.Max.y && c.z > pt.Min.z && c.z < pt.Max.z) { inside = true; break; }
                        b.Cells[(y * b.Nz + z) * b.Nx + x] = inside;
                    }
            foreach (var c in b.Cols) if (c != null) Destroy(c.gameObject);
            b.Cols.Clear();
            _dirtyBlocks.Add(b.Block);
            b.Dirty = true;
        }

        void LateUpdate()
        {
            _debrisThisFrame = 0;
            if (_shopDirty != 0) BuildShops();
            foreach (var bi in _dirtyBlocks) RebuildBlock(bi);
            _dirtyBlocks.Clear();
            foreach (var b in _blds) if (b.Dirty && !b.Gone) { b.Dirty = false; Settle(b); RebuildBody(b); }
            if (Debris.Count > 0) Debris.RemoveAll(d => d == null);
        }

        bool Alive(Bld b, int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < b.Nx && y < b.Ny && z < b.Nz && b.Cells[(y * b.Nz + z) * b.Nx + x];

        /// <summary>Ce qui ne touche plus le sol (par d'autres cellules) s'effondre en gros blocs qui tombent.</summary>
        void Settle(Bld b)
        {
            int n = b.Cells.Length;
            var ok = new bool[n];
            var q = new Queue<int>();
            for (int x = 0; x < b.Nx; x++) for (int z = 0; z < b.Nz; z++) { int i = z * b.Nx + x; if (b.Cells[i]) { ok[i] = true; q.Enqueue(i); } }
            int nxz = b.Nx * b.Nz;
            while (q.Count > 0)
            {
                int i = q.Dequeue();
                int y = i / nxz, rem = i % nxz, z = rem / b.Nx, x = rem % b.Nx;
                void Try(int xx, int yy, int zz) { if (!Alive(b, xx, yy, zz)) return; int j = (yy * b.Nz + zz) * b.Nx + xx; if (ok[j]) return; ok[j] = true; q.Enqueue(j); }
                Try(x + 1, y, z); Try(x - 1, y, z); Try(x, y + 1, z); Try(x, y - 1, z); Try(x, y, z + 1); Try(x, y, z - 1);
            }
            // Cellules suspendues : elles tombent en blocs (un étage chacun si peu nombreux, regroupés sinon)
            int loose = 0;
            for (int i = 0; i < n; i++) if (b.Cells[i] && !ok[i]) loose++;
            int g = loose <= 55 ? 1 : loose <= 420 ? 2 : 3;
            int fallen = 0;
            for (int x = 0; x < b.Nx; x += g)
                for (int y = 0; y < b.Ny; y += g)
                    for (int z = 0; z < b.Nz; z += g)
                    {
                        int cnt = 0;
                        for (int dx = 0; dx < g; dx++) for (int dy = 0; dy < g; dy++) for (int dz = 0; dz < g; dz++)
                        {
                            int xx = x + dx, yy = y + dy, zz = z + dz;
                            if (!Alive(b, xx, yy, zz)) continue;
                            int j = (yy * b.Nz + zz) * b.Nx + xx;
                            if (ok[j]) continue;
                            b.Cells[j] = false; cnt++;
                        }
                        if (cnt == 0) continue;
                        fallen += cnt;
                        var ext = new Vector3(Mathf.Min(g, b.Nx - x), Mathf.Min(g, b.Ny - y), Mathf.Min(g, b.Nz - z));
                        var c = b.Origin + Vector3.Scale(new Vector3(x, y, z) + ext * 0.5f, b.Cs);
                        Chunk(c, b.Wall, Vector3.Scale(b.Cs, ext) * 0.9f, Random.insideUnitSphere * 1.5f, true);
                    }
            if (fallen > 0)
            {
                FX.Dust(b.Origin + Vector3.Scale(new Vector3(b.Nx, b.Ny * 0.5f, b.Nz) * 0.5f, b.Cs), new Color(0.6f, 0.58f, 0.55f), 80);
                Sfx.Play("combat/explosion_far", b.Origin + new Vector3(b.Cs.x * b.Nx * 0.5f, b.Cs.y * b.Ny * 0.4f, b.Cs.z * b.Nz * 0.5f), 1f, 0.5f);
            }
            // Décor (flèche, château d'eau, panneau) : il tombe si plus rien ne le porte
            foreach (var pt in b.Parts)
            {
                if (pt.Tier || (pt.Wall == null && pt.Obj == null)) continue;
                var below = new Vector3((pt.Min.x + pt.Max.x) * 0.5f, pt.Min.y - 0.5f, (pt.Min.z + pt.Max.z) * 0.5f);
                bool board = pt.Obj != null;
                if (board) below = (pt.Min + pt.Max) * 0.5f + (pt.Max.z < b.Origin.z + 0.5f ? Vector3.forward * 1.5f : Vector3.zero);
                var l = Vector3.Scale(below - b.Origin, new Vector3(1f / b.Cs.x, 1f / b.Cs.y, 1f / b.Cs.z));
                int cx = Mathf.Clamp(Mathf.FloorToInt(l.x), 0, b.Nx - 1), cy = Mathf.FloorToInt(l.y), cz = Mathf.Clamp(Mathf.FloorToInt(l.z), 0, b.Nz - 1);
                bool supported = cy < 0 ? true : Alive(b, cx, Mathf.Min(cy, b.Ny - 1), cz);
                if (supported) continue;
                if (board) { var o = pt.Obj; pt.Obj = null; Topple(o); }
                else { Chunk((pt.Min + pt.Max) * 0.5f, pt.Wall, pt.Max - pt.Min, Random.insideUnitSphere, true); pt.Wall = null; }
            }
            bool any = false; foreach (var c in b.Cells) if (c) { any = true; break; }
            if (!any) b.Gone = true;
        }

        /// <summary>Maillage du bâtiment abîmé : façades dehors, béton à vif sur les cassures ; collisions par colonnes.</summary>
        void RebuildBody(Bld b)
        {
            if (b.Body != null) Destroy(b.Body);
            if (b.Gone) return;
            if (_concrete == null) { _concrete = Mats.Lit(new Color(0.45f, 0.44f, 0.42f), 0.1f); _rubble = Mats.Lit(new Color(0.32f, 0.31f, 0.3f), 0.1f); }
            var body = new GameObject("Bâtiment abîmé");
            body.transform.SetParent(transform, false);
            b.Body = body;
            var acc = new Dictionary<Material, MeshAcc>();
            MeshAcc A(Material m) { if (!acc.TryGetValue(m, out var a)) { a = new MeshAcc(); acc[m] = a; } return a; }
            var bay = b.Bay;
            for (int x = 0; x < b.Nx; x++)
                for (int y = 0; y < b.Ny; y++)
                    for (int z = 0; z < b.Nz; z++)
                    {
                        if (!Alive(b, x, y, z)) continue;
                        var p0 = b.Origin + Vector3.Scale(new Vector3(x, y, z), b.Cs);
                        var p1 = p0 + b.Cs;
                        // ±X
                        for (int sx = -1; sx <= 1; sx += 2)
                        {
                            if (Alive(b, x + sx, y, z)) continue;
                            bool outside = x + sx < 0 || x + sx >= b.Nx || !WasInside(b, x + sx, y, z);
                            float px = sx > 0 ? p1.x : p0.x;
                            var m = outside ? b.Wall : _concrete;
                            float u0 = b.UOff + p0.z / bay.x * BayUv, u1 = b.UOff + p1.z / bay.x * BayUv, v0 = p0.y / bay.y * BayUv, v1 = p1.y / bay.y * BayUv;
                            A(m).Quad(new Vector3(px, p0.y, p0.z), new Vector3(px, p0.y, p1.z), new Vector3(px, p1.y, p1.z), new Vector3(px, p1.y, p0.z), new Vector3(sx, 0, 0),
                                      new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                        }
                        // ±Z
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            if (Alive(b, x, y, z + sz)) continue;
                            bool outside = z + sz < 0 || z + sz >= b.Nz || !WasInside(b, x, y, z + sz);
                            float pz = sz > 0 ? p1.z : p0.z;
                            var m = outside ? b.Wall : _concrete;
                            float u0 = b.UOff + p0.x / bay.x * BayUv, u1 = b.UOff + p1.x / bay.x * BayUv, v0 = p0.y / bay.y * BayUv, v1 = p1.y / bay.y * BayUv;
                            A(m).Quad(new Vector3(p0.x, p0.y, pz), new Vector3(p1.x, p0.y, pz), new Vector3(p1.x, p1.y, pz), new Vector3(p0.x, p1.y, pz), new Vector3(0, 0, sz),
                                      new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                        }
                        // Dessus / dessous
                        if (!Alive(b, x, y + 1, z))
                        {
                            var m = (y + 1 >= b.Ny || !WasInside(b, x, y + 1, z)) ? (b.RoofM != null ? b.RoofM : _concrete) : _rubble;
                            A(m).Quad(new Vector3(p0.x, p1.y, p0.z), new Vector3(p0.x, p1.y, p1.z), new Vector3(p1.x, p1.y, p1.z), new Vector3(p1.x, p1.y, p0.z), Vector3.up, Vector2.zero, new Vector2(0, 1), Vector2.one, new Vector2(1, 0));
                        }
                        if (y > 0 && !Alive(b, x, y - 1, z))
                            A(_concrete).Quad(new Vector3(p0.x, p0.y, p0.z), new Vector3(p1.x, p0.y, p0.z), new Vector3(p1.x, p0.y, p1.z), new Vector3(p0.x, p0.y, p1.z), Vector3.down, Vector2.zero, new Vector2(1, 0), Vector2.one, new Vector2(0, 1));
                    }
            // Décor encore en place (flèches, châteaux d'eau, corniches)
            var keep = _target; _target = acc; var keepB = _bld; _bld = null;
            foreach (var pt in b.Parts) if (!pt.Tier && pt.Wall != null) Box(pt.Min, pt.Max, pt.Wall, pt.Bay, pt.Roof, false, pt.UOff);
            _target = keep; _bld = keepB;
            Emit(acc, body.transform);
            // Collisions : une boîte par tronçon vertical continu de chaque colonne
            for (int x = 0; x < b.Nx; x++)
                for (int z = 0; z < b.Nz; z++)
                {
                    int y = 0;
                    while (y < b.Ny)
                    {
                        while (y < b.Ny && !Alive(b, x, y, z)) y++;
                        if (y >= b.Ny) break;
                        int y0 = y;
                        while (y < b.Ny && Alive(b, x, y, z)) y++;
                        var bc = body.AddComponent<BoxCollider>();
                        var p0 = b.Origin + Vector3.Scale(new Vector3(x, y0, z), b.Cs);
                        var p1 = b.Origin + Vector3.Scale(new Vector3(x + 1, y, z + 1), b.Cs);
                        bc.center = (p0 + p1) * 0.5f; bc.size = p1 - p0;
                    }
                }
            body.layer = Layers.World;
        }

        /// <summary>La cellule faisait-elle partie du bâtiment d'origine ? (sinon c'est l'extérieur : on voit la façade)</summary>
        static bool WasInside(Bld b, int x, int y, int z)
        {
            var c = b.Origin + Vector3.Scale(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), b.Cs);
            foreach (var pt in b.Parts)
                if (pt.Tier && c.x > pt.Min.x && c.x < pt.Max.x && c.y > pt.Min.y && c.y < pt.Max.y && c.z > pt.Min.z && c.z < pt.Max.z) return true;
            return false;
        }

        /// <summary>Gros débris qui tombe (pan de mur, étages entiers) ; disparaît au bout d'un moment.</summary>
        void Chunk(Vector3 c, Material m, Vector3 size, Vector3 vel, bool heavy = false)
        {
            if (m == null) return;
            if (_debrisThisFrame > (heavy ? 90 : 30)) return;
            if (Debris.Count > 160) { var o = Debris[0]; Debris.RemoveAt(0); if (o != null) Destroy(o); }
            _debrisThisFrame++;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Débris";
            g.layer = Layers.Props;
            g.transform.position = c;
            g.transform.rotation = Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(-6f, 6f), Random.Range(-6f, 6f));
            g.transform.localScale = new Vector3(Mathf.Max(0.3f, size.x), Mathf.Max(0.3f, size.y), Mathf.Max(0.3f, size.z));
            g.GetComponent<Renderer>().sharedMaterial = m;
            var rb = g.AddComponent<Rigidbody>();
            rb.mass = Mathf.Clamp(size.x * size.y * size.z * 40f, 5f, 4000f);
            rb.linearVelocity = vel;
            rb.angularVelocity = Random.insideUnitSphere * (heavy ? 0.6f : 3f);
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            g.AddComponent<AutoDestroy>().Init(heavy ? 25f : 12f);
            Debris.Add(g);
        }

        void Topple(GameObject board)
        {
            if (board == null) return;
            foreach (var r in board.GetComponentsInChildren<Renderer>()) r.enabled = r.enabled;
            var rb = board.AddComponent<Rigidbody>();
            rb.mass = 300f;
            var bc = board.AddComponent<BoxCollider>();
            bc.size = new Vector3(1f, 1f, 0.05f);
            rb.angularVelocity = Random.insideUnitSphere;
            board.AddComponent<AutoDestroy>().Init(25f);
        }

        // ───────────────────────── Panneaux publicitaires ─────────────────────────
        static readonly (string top, string bottom, Color bg, Color accent)[] Ads =
        {
            ("SEBRAKON", "ABONNE-TOI !", new Color(0.05f, 0.05f, 0.06f), new Color(1f, 0.17f, 0.33f)),
            ("@sebrakon", "EN LIVE SUR TIKTOK", new Color(0.04f, 0.04f, 0.05f), new Color(0.0f, 0.95f, 0.92f)),
            ("VR FREAKSHOW", "ABONNE-TOI !", new Color(0.22f, 0.05f, 0.32f), new Color(1f, 0.85f, 0.2f)),
            ("SEBRAKON", "LIKE ♥ PARTAGE ♥ ABONNE", new Color(0.75f, 0.06f, 0.18f), Color.white),
            ("BLOCKFORGE VR", "LE JEU DE SEBRAKON", new Color(0.06f, 0.12f, 0.3f), new Color(0.35f, 0.8f, 1f)),
            ("REJOINS LE LIVE !", "@sebrakon", new Color(0.05f, 0.05f, 0.06f), new Color(1f, 0.17f, 0.33f)),
            ("ACTIVE LA CLOCHE", "SEBRAKON", new Color(0.95f, 0.75f, 0.1f), new Color(0.1f, 0.08f, 0.05f)),
            ("SEBRAKON TV", "TOUS LES SOIRS EN LIVE", new Color(0.0f, 0.55f, 0.55f), Color.white),
        };

        /// <summary>Panneau lumineux : fond, liseré, gros titre et sous-titre (texte réel, pas d'image).</summary>
        void Billboard(Vector3 center, Vector3 normal, float w, float h, int ad, Bld owner)
        {
            var a = Ads[Mathf.Abs(ad) % Ads.Length];
            var root = new GameObject("Panneau " + a.top);
            root.layer = Layers.World;
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-normal, Vector3.up));
            Quad(root.transform, Vector3.forward * 0.02f, new Vector2(w + 0.6f, h + 0.6f), a.accent);
            Quad(root.transform, Vector3.zero, new Vector2(w, h), a.bg);
            // Bande de couleur en bas, façon logo de réseau social
            Quad(root.transform, new Vector3(0, -h * 0.36f, -0.01f), new Vector2(w * 0.92f, h * 0.06f), a.accent);
            BodyProxy.Merge(root.transform);
            float t1 = Mathf.Min(h * 0.42f, w / Mathf.Max(4, a.top.Length) * 1.55f);
            float t2 = Mathf.Min(h * 0.2f, w / Mathf.Max(6, a.bottom.Length) * 1.6f);
            var r1 = Text(root.transform, a.top, new Vector3(0, h * 0.1f, -0.04f), t1, Color.white);
            var r2 = Text(root.transform, a.bottom, new Vector3(0, -h * 0.22f, -0.04f), t2, a.accent);
            _boards.Add((root.transform, new[] { r1, r2 }));
            if (owner != null)
            {
                var pt = new Part { Min = center - new Vector3(w, h, 0.2f) * 0.5f, Max = center + new Vector3(w, h, 0.2f) * 0.5f, Obj = root };
                owner.Parts.Add(pt);
            }
        }

        static void Quad(Transform parent, Vector3 local, Vector2 size, Color c)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.layer = Layers.World;
            q.transform.SetParent(parent, false);
            q.transform.localPosition = local;
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            q.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(c);
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Texte de hauteur donnée (en mètres).</summary>
        static Renderer Text(Transform parent, string s, Vector3 local, float height, Color c)
        {
            var t = Player.WristDisplay.MakeText(parent, "Texte", height / 7f, c, TextAnchor.MiddleCenter);
            t.alignment = TextAlignment.Center;
            t.fontStyle = FontStyle.Bold;
            t.text = s;
            t.gameObject.layer = Layers.World;
            t.transform.localPosition = local;
            return t.GetComponent<Renderer>();
        }

        // Le texte 3D s'affiche par-dessus tout : on le cache quand un immeuble est devant le panneau
        readonly List<(Transform root, Renderer[] texts)> _boards = new List<(Transform, Renderer[])>();
        int _boardCursor;

        void Update()
        {
            var rig = Player.VRRig.Instance;
            if (rig == null) return;
            var eye = rig.Head.position; if (_poolM != null) NightUpdate(eye); if (_boards.Count == 0) return;
            int n = Mathf.Min(_boards.Count, 12);
            for (int k = 0; k < n; k++)
            {
                _boardCursor = (_boardCursor + 1) % _boards.Count;
                var (root, texts) = _boards[_boardCursor];
                if (root == null) continue;
                var to = root.position - eye;
                float d = to.magnitude;
                // Vu de dos ou caché par un immeuble : texte masqué
                bool vis = d < 700f && Vector3.Dot(root.forward, to) > 0f
                           && !Physics.Raycast(eye, to / Mathf.Max(0.01f, d), d - 1.2f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                foreach (var r in texts) if (r != null && r.enabled != vis) r.enabled = vis;
            }
        }
    }
}
