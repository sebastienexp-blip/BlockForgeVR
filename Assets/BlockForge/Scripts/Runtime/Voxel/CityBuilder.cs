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
    public sealed class CityBuilder : MonoBehaviour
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
            const int N = 64; // 4 × 4 travées par texture
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "Façade " + s };
            var rng = new System.Random((int)s * 77 + 5);
            Color wall, glass, frame;
            switch (s)
            {
                case Style.Glass: wall = new Color(0.55f, 0.6f, 0.65f); glass = new Color(0.22f, 0.34f, 0.46f); frame = new Color(0.7f, 0.74f, 0.78f); break;
                case Style.DarkGlass: wall = new Color(0.12f, 0.13f, 0.15f); glass = new Color(0.08f, 0.1f, 0.14f); frame = new Color(0.2f, 0.21f, 0.23f); break;
                case Style.Brick: wall = new Color(0.52f, 0.27f, 0.2f); glass = new Color(0.12f, 0.14f, 0.17f); frame = new Color(0.86f, 0.84f, 0.78f); break;
                case Style.Stone: wall = new Color(0.78f, 0.72f, 0.6f); glass = new Color(0.14f, 0.17f, 0.2f); frame = new Color(0.62f, 0.56f, 0.46f); break;
                default: wall = new Color(0.62f, 0.62f, 0.6f); glass = new Color(0.16f, 0.2f, 0.25f); frame = new Color(0.5f, 0.5f, 0.5f); break;
            }
            var px = new Color[N * N];
            for (int by = 0; by < 4; by++)
                for (int bx = 0; bx < 4; bx++)
                {
                    // Une fenêtre sur sept est éclairée ou à stores tirés
                    float lit = (float)rng.NextDouble();
                    var g = lit < 0.12f ? Color.Lerp(glass, new Color(0.95f, 0.85f, 0.6f), 0.55f) : lit < 0.25f ? Color.Lerp(glass, wall, 0.5f) : glass * (0.85f + 0.3f * (float)rng.NextDouble());
                    for (int y = 0; y < 16; y++)
                        for (int x = 0; x < 16; x++)
                        {
                            Color c;
                            bool win;
                            switch (s)
                            {
                                case Style.Glass: case Style.DarkGlass: win = x > 0 && y > 1; break;           // mur-rideau : presque tout en verre
                                case Style.Concrete: win = y > 5 && y < 13; break;                               // bandeaux horizontaux
                                case Style.Stone: win = x > 4 && x < 12 && y > 2 && y < 14; break;                // hautes fenêtres
                                default: win = x > 3 && x < 13 && y > 3 && y < 13; break;                         // brique
                            }
                            bool edge = win && (x == 0 || y == 0 || (s == Style.Brick && (x == 4 || x == 12 || y == 4 || y == 12)) || (s == Style.Stone && (x == 5 || x == 11 || y == 3 || y == 13)));
                            if (!win) c = wall * (0.94f + 0.08f * (float)rng.NextDouble());
                            else if (edge || (s <= Style.Glass && (x == 1 || y == 2))) c = frame;
                            else c = g * (1f - 0.12f * y / 16f);
                            if (s == Style.Brick && !win && (y % 3 == 0)) c *= 0.9f; // joints de briques
                            c.a = 1f;
                            px[(by * 16 + y) * N + bx * 16 + x] = c;
                        }
                }
            tex.SetPixels(px); tex.Apply(true);
            m = new Material(Mats.Lit(Color.white, s <= Style.Glass || s == Style.DarkGlass ? 0.75f : 0.2f, s == Style.Glass || s == Style.DarkGlass ? 0.35f : 0f)) { name = "Façade " + s };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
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
        void Box(Vector3 min, Vector3 max, Material wall, Vector2 bay, Material roof, bool collide = true, float uOff = 0f)
        {
            var w = Acc(wall);
            Vector3 s = max - min;
            float v0 = min.y / bay.y, v1 = max.y / bay.y;
            // Façades (nord, sud, est, ouest)
            void Face(Vector3 a, Vector3 b, Vector3 n, float len)
            {
                float u1 = uOff + len / bay.x * 0.25f;
                w.Quad(new Vector3(a.x, min.y, a.z), new Vector3(b.x, min.y, b.z), new Vector3(b.x, max.y, b.z), new Vector3(a.x, max.y, a.z), n,
                       new Vector2(uOff, v0 * 0.25f), new Vector2(u1, v0 * 0.25f), new Vector2(u1, v1 * 0.25f), new Vector2(uOff, v1 * 0.25f));
            }
            Face(new Vector3(min.x, 0, max.z), new Vector3(max.x, 0, max.z), Vector3.forward, s.x);
            Face(new Vector3(max.x, 0, min.z), new Vector3(min.x, 0, min.z), Vector3.back, s.x);
            Face(new Vector3(max.x, 0, max.z), new Vector3(max.x, 0, min.z), Vector3.right, s.z);
            Face(new Vector3(min.x, 0, min.z), new Vector3(min.x, 0, max.z), Vector3.left, s.z);
            if (roof != null)
                Acc(roof).Quad(new Vector3(min.x, max.y, min.z), new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z), new Vector3(max.x, max.y, min.z), Vector3.up,
                               Vector2.zero, new Vector2(0, s.z * 0.1f), new Vector2(s.x * 0.1f, s.z * 0.1f), new Vector2(s.x * 0.1f, 0));
            if (collide)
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

        // ───────────────────────── Génération ─────────────────────────
        void Generate(int seed)
        {
            var rng = new System.Random(seed ^ 0x51ab);
            float R() => (float)rng.NextDouble();
            _colRoot = new GameObject("Collisions").transform; _colRoot.SetParent(transform, false);

            var asphalt = Mats.Lit(new Color(0.16f, 0.16f, 0.17f), 0.25f);
            var sidewalk = Mats.Lit(new Color(0.62f, 0.61f, 0.58f), 0.15f);
            var curb = Mats.Lit(new Color(0.5f, 0.5f, 0.48f), 0.1f);
            var roofM = Mats.Lit(new Color(0.34f, 0.34f, 0.35f), 0.1f);
            var roofTar = Mats.Lit(new Color(0.22f, 0.22f, 0.23f), 0.1f);
            var grass = Mats.Lit(new Color(0.25f, 0.45f, 0.18f), 0.1f);
            var water = Mats.Lit(new Color(0.18f, 0.3f, 0.38f), 0.9f);
            var yellow = Mats.Lit(new Color(0.95f, 0.75f, 0.1f), 0.2f);
            var white = Mats.Lit(new Color(0.9f, 0.9f, 0.88f), 0.2f);
            var metal = Mats.Lit(new Color(0.3f, 0.31f, 0.33f), 0.6f, 0.7f);
            var wood = Mats.Lit(new Color(0.42f, 0.3f, 0.2f), 0.2f);
            var trunk = Mats.Lit(new Color(0.3f, 0.22f, 0.14f), 0.1f);
            var leaves = Mats.Lit(new Color(0.2f, 0.42f, 0.16f), 0.1f);
            var taxi = Mats.Lit(new Color(0.98f, 0.78f, 0.12f), 0.6f);
            var tint = Mats.Lit(new Color(0.08f, 0.09f, 0.11f), 0.9f);

            // Le centre de la ville coïncide avec le centre de la zone de blocs
            float cityW = AvenuesX * (BlockW + Avenue) + Avenue, cityD = StreetsZ * (BlockD + Street) + Street;
            var o = new Vector3(VoxelWorld.SizeX / 2f - cityW / 2f, 0f, VoxelWorld.SizeZ / 2f - cityD / 2f);
            float y = GroundY;
            // Chaussée : une grande dalle (et sa collision) un peu sous les trottoirs
            Flat(asphalt, o + new Vector3(-40f, y - 1f, -40f), o + new Vector3(cityW + 40f, y + 0.005f, cityD + 40f), 0.05f, true);

            // Fleuves tout autour : Manhattan est une île
            Flat(water, o + new Vector3(-1500f, y - 2f, -1500f), o + new Vector3(cityW + 1500f, y - 0.6f, cityD + 1500f), 0.02f, true);
            // Parc central : 2 avenues × 6 rues au milieu
            int px0 = AvenuesX / 2 - 1, px1 = AvenuesX / 2, pz0 = StreetsZ / 2 + 2, pz1 = StreetsZ / 2 + 7;
            int spawnBx = AvenuesX / 2, spawnBz = StreetsZ / 2 - 1;

            for (int bx = 0; bx < AvenuesX; bx++)
                for (int bz = 0; bz < StreetsZ; bz++)
                {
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
                        Flat(Mats.Lit(new Color(0.55f, 0.52f, 0.5f), 0.2f), b0 + new Vector3(2f, 0.16f, 2f), b1 + new Vector3(-2f, 0.2f, -2f), 0.3f, true);
                        // Écran géant façon Times Square, au fond de la place
                        Box(new Vector3(b0.x + 6f, y, b1.z - 6f), new Vector3(b1.x - 6f, y + 60f, b1.z - 2f), Facade(Style.DarkGlass), Bay[4], roofTar);
                        Flat(Mats.Unlit(new Color(0.15f, 0.55f, 0.95f)), new Vector3(b0.x + 9f, y + 14f, b1.z - 6.2f), new Vector3(b1.x - 9f, y + 30f, b1.z - 6f), 0.05f);
                        Flat(Mats.Unlit(new Color(0.95f, 0.3f, 0.35f)), new Vector3(b0.x + 12f, y + 34f, b1.z - 6.2f), new Vector3(b1.x - 12f, y + 44f, b1.z - 6f), 0.05f);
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
                            Building(rng, new Vector3(cut + 1.2f, y + 0.16f, z0 + 1.2f), new Vector3(cut + lw - 1.2f, 0, z1 - 1.2f), core, roofM, roofTar, metal, wood);
                        }
                        cut += lw;
                    }
                }

            // Arbres, allées et lac du parc
            var p0 = o + new Vector3(Avenue + px0 * (BlockW + Avenue), y, Street + pz0 * (BlockD + Street));
            var p1 = o + new Vector3(Avenue + (px1 + 1) * (BlockW + Avenue) - Avenue, y, Street + (pz1 + 1) * (BlockD + Street) - Street);
            var lake = new Vector3((p0.x + p1.x) * 0.5f + 8f, y, (p0.z + p1.z) * 0.5f + 20f);
            Flat(water, lake + new Vector3(-16f, 0.05f, -22f), lake + new Vector3(16f, 0.22f, 22f), 0.1f);
            for (int i = 0; i < 140; i++)
            {
                var tp = new Vector3(Mathf.Lerp(p0.x + 5f, p1.x - 5f, R()), y + 0.2f, Mathf.Lerp(p0.z + 5f, p1.z - 5f, R()));
                if (Mathf.Abs(tp.x - lake.x) < 19f && Mathf.Abs(tp.z - lake.z) < 25f) continue;
                float th = 3f + 3f * R(), cr = 2f + 1.6f * R();
                Box(tp + new Vector3(-0.25f, 0, -0.25f), tp + new Vector3(0.25f, th, 0.25f), trunk, new Vector2(1, 1), null, true);
                Box(tp + new Vector3(-cr, th - 0.5f, -cr), tp + new Vector3(cr, th + cr * 1.6f, cr), leaves, new Vector2(2, 2), leaves, false);
                Box(tp + new Vector3(-cr * 0.7f, th + cr * 1.6f, -cr * 0.7f), tp + new Vector3(cr * 0.7f, th + cr * 2.3f, cr * 0.7f), leaves, new Vector2(2, 2), leaves, false);
            }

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
                        Flat(Mats.Unlit(new Color(1f, 0.92f, 0.7f)), lp + new Vector3(dir * 1.3f - 0.25f, 7.2f, -0.15f), lp + new Vector3(dir * 1.3f + 0.25f, 7.3f, 0.15f), 1f);
                    }
                    // Taxis garés le long des avenues
                    if (R() < 0.45f)
                    {
                        var tp = new Vector3(cx + (R() < 0.5f ? 2.6f : Avenue - 2.6f), y, z + (R() - 0.5f) * 14f);
                        Box(tp + new Vector3(-0.95f, 0.3f, -2.3f), tp + new Vector3(0.95f, 1.05f, 2.3f), taxi, new Vector2(4, 4), taxi, true);
                        Box(tp + new Vector3(-0.85f, 1.05f, -1.1f), tp + new Vector3(0.85f, 1.55f, 1.0f), tint, new Vector2(4, 4), taxi, false);
                        Box(tp + new Vector3(-0.2f, 1.55f, -0.15f), tp + new Vector3(0.2f, 1.72f, 0.15f), white, new Vector2(1, 1), white, false);
                        foreach (float wx in new[] { -0.96f, 0.96f }) foreach (float wz in new[] { -1.5f, 1.5f })
                            Box(tp + new Vector3(wx - 0.06f, 0f, wz - 0.35f), tp + new Vector3(wx + 0.06f, 0.65f, wz + 0.35f), tint, new Vector2(1, 1), tint, false);
                    }
                }

            // Maillages finaux (un par matériau)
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
            Debug.Log("[BlockForge] Manhattan : " + _colRoot.childCount + " collisions, départ " + _spawn);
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
            // Socle (rez-de-chaussée vitré un peu plus sombre), puis gradins Art déco pour les plus hautes tours
            bool tiers = h > 70f && st != Style.Glass && R() < 0.75f;
            if (!tiers)
            {
                Box(new Vector3(min.x, baseY, min.z), new Vector3(max.x, baseY + h, max.z), mat, bay, roofM, true, uOff);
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
                // Flèche
                if (R() < 0.6f)
                {
                    var c = new Vector3((min.x + max.x) * 0.5f, baseY + h, (min.z + max.z) * 0.5f);
                    float sp = 15f + 35f * R();
                    Box(c + new Vector3(-1.2f, 0, -1.2f), c + new Vector3(1.2f, sp * 0.35f, 1.2f), metal, new Vector2(2, 2), metal, true);
                    Box(c + new Vector3(-0.25f, sp * 0.35f, -0.25f), c + new Vector3(0.25f, sp, 0.25f), metal, new Vector2(2, 2), metal, true);
                }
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
    }
}
