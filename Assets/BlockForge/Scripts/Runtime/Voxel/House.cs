using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Voxel
{
    public sealed partial class VoxelWorld
    {
        /// <summary>Campagne autour de la maison du salon : jardin, allée, mare, potager, champ de fleurs, bois et collines.</summary>
        void GenerateHouseWorld(int seed)
        {
            const int G = 20; var rng = new System.Random(seed); int cx = SizeX / 2, cz = SizeZ / 2;
            Block path = Blocks.Find("Chemin de terre"), farm = Blocks.Find("Terre labourée"), hay = Blocks.Find("Botte de foin"), lamp = Blocks.Find("Lanterne marine");
            if (farm == Block.Stone) farm = Block.Dirt; if (path == Block.Stone) path = Block.Gravel;
            Block oak = Blocks.Find("Bois de chêne"), oakL = Blocks.Find("Feuilles de chêne"); bBirchLog = Blocks.Find("Bois de bouleau"); bBirchLeaves = Blocks.Find("Feuilles de bouleau"); bCherryLog = Blocks.Find("Bois de cerisier"); bCherryLeaves = Blocks.Find("Feuilles de cerisier");
            var hts = new int[SizeX, SizeZ]; float o1 = seed % 91, o2 = seed % 57 + 9.7f;
            int px = cx - 24, pz = cz + 14;                      // mare
            for (int x = 0; x < SizeX; x++) for (int z = 0; z < SizeZ; z++)
            {
                float d = Mathf.Max(Mathf.Abs(x - cx) * 0.95f, Mathf.Abs(z - cz - 8) * 0.72f), k = Mathf.Clamp01((d - 24f) / 20f);
                int h = G + Mathf.RoundToInt(((Mathf.PerlinNoise(x * 0.045f + o1, z * 0.045f + o2) - 0.32f) * 11f + (Mathf.PerlinNoise(x * 0.11f + o2, z * 0.11f) - 0.5f) * 3f) * k * k);
                h = Mathf.Max(h, G - 1);
                float pd = Mathf.Sqrt((x - px) * (x - px) / 49f + (z - pz) * (z - pz) / 30f) + (Mathf.PerlinNoise(x * 0.3f, z * 0.3f) - 0.5f) * 0.35f; bool water = pd < 1f, shore = pd < 1.28f;
                int bed = water ? G - 1 - Mathf.Clamp(Mathf.RoundToInt((1f - pd) * 4.5f), 1, 4) : h; if (water || shore) h = G; hts[x, z] = water ? -1 : h;
                for (int y = 0; y <= (water ? bed : h); y++)
                    _blocks[Idx(x, y, z)] = (byte)(y == 0 ? Block.Bedrock : y < h - 3 ? Block.Stone : (water || shore) && y >= (water ? bed : h) - 1 ? Block.Sand : y < h ? Block.Dirt : Block.Grass);
                if (water) for (int y = bed + 1; y <= G - 1; y++) _blocks[Idx(x, y, z)] = (byte)Block.Water;
            }
            // allée, devant la maison et jusqu'au fond du jardin
            for (int z = cz + 3; z < cz + 30; z++) for (int x = cx - 1; x <= cx + 1; x++) if (hts[x, z] > 0 && !(x != cx && rng.NextDouble() < 0.12)) Put(x, hts[x, z], z, path);
            // potager et bottes de foin
            for (int x = cx + 14; x < cx + 25; x++) for (int z = cz + 8; z < cz + 18; z++) if (hts[x, z] > 0) { Put(x, hts[x, z], z, (x - cx) % 3 == 1 ? path : farm); }
            foreach (var q in new[] { new Vector2Int(cx + 27, cz + 9), new Vector2Int(cx + 27, cz + 10), new Vector2Int(cx + 28, cz + 9) }) { Put(q.x, hts[q.x, q.y] + 1, q.y, hay); } Put(cx + 27, hts[cx + 27, cz + 9] + 2, cz + 9, hay);
            // arbres : cerisiers au jardin, bois tout autour
            foreach (var q in new[] { new Vector2Int(cx - 13, cz + 11), new Vector2Int(cx + 11, cz + 22), new Vector2Int(cx - 12, cz - 12), new Vector2Int(cx + 15, cz - 10) }) if (hts[q.x, q.y] > 0) Tree(q.x, hts[q.x, q.y] + 1, q.y, 4 + rng.Next(2), rng, bCherryLog, bCherryLeaves);
            for (int i = 0; i < 260; i++)
            {
                int x = rng.Next(3, SizeX - 3), z = rng.Next(3, SizeZ - 3);
                if (Mathf.Abs(x - cx) < 27 && z > cz - 20 && z < cz + 48 || hts[x, z] < 0 || Get(x, hts[x, z] + 1, z) != Block.Air) continue;
                if (Mathf.PerlinNoise(x * 0.06f + o2, z * 0.06f + o1) < 0.42f) continue;
                if (rng.NextDouble() < 0.6) Tree(x, hts[x, z] + 1, z, 4 + rng.Next(3), rng, oak, oakL); else Tree(x, hts[x, z] + 1, z, 5 + rng.Next(3), rng, bBirchLog, bBirchLeaves);
            }
        }
    }

    /// <summary>
    /// La maison qui contient le salon. De l'intérieur on ne voit que la pièce ; on sort par la montre, en volant à travers
    /// le toit ou en décollant, et on découvre la maison, son jardin et toute la campagne. La porte permet de rentrer.
    /// </summary>
    public sealed class House : MonoBehaviour
    {
        static House _h; static GameObject _inner, _walls; static Bounds _b; static bool _active;
        /// <summary>Le joueur est dehors (map du salon).</summary>
        public static bool Outside { get; private set; }
        public static bool Exists => _active && _h != null;
        public static bool PantheonVisible => !_active || Outside;
        Transform _shell; Vector3 _door; TextMesh _prompt; float _push, _nextSmoke; Material _pane, _bulb; Light _lamp; GameObject _lampGo;

        /// <summary>Nouveau monde chargé.</summary>
        public static void Reset(bool interior) { _h = null; _inner = _walls = null; _active = interior; Outside = false; Arriving = interior && Cosmos.SpaceTravel.Busy; Visible(!interior || Arriving); }
        /// <summary>Le joueur revient de l'espace : on l'attend dehors, pas dans la pièce.</summary>
        public static bool Arriving { get; private set; }

        static void Visible(bool land)
        {
            foreach (var ch in FindObjectsByType<Chunk>(FindObjectsSortMode.None)) foreach (var r in ch.GetComponentsInChildren<Renderer>(true)) r.enabled = land;
            DistantLands.Show(land);
        }

        public static void Build(Transform root, GameObject inner, GameObject walls, Bounds room)
        {
            if (root == null) return;
            _inner = inner; _walls = walls; _b = room;
            _h = new GameObject("Maison").AddComponent<House>(); _h.transform.SetParent(root, false); _h.Make();
            if (Arriving) { Set(true); return; }
            DistantLands.Show(false);   // (le paysage a pu être construit après l'appel de Reset)
        }

        static Texture2D Tex(int n, System.Func<int, int, Color> f) { var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6 }; var c = new Color[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { c[y * n + x] = f(x, y); c[y * n + x].a = 1f; } t.SetPixels(c); t.Apply(true, true); return t; }
        static Material M(Color c, float s, Texture2D t, Vector2 tile) { var m = new Material(Mats.Lit(c, s)); if (t != null) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", tile); m.mainTexture = t; } return m; }
        static float N(float x, float y) => Mathf.PerlinNoise(x, y);

        GameObject Box(Vector3 c, Vector3 s, Material m, bool col = false, Quaternion? r = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.layer = Layers.World; g.transform.SetParent(_shell, false); g.transform.position = c; g.transform.localScale = s; g.transform.rotation = r ?? Quaternion.identity; g.GetComponent<Renderer>().sharedMaterial = m; if (!col) Destroy(g.GetComponent<Collider>()); return g;
        }

        void Make()
        {
            _shell = new GameObject("Extérieur").transform; _shell.SetParent(transform, false);
            float g = _b.min.y, x0 = _b.min.x - 0.28f, x1 = _b.max.x + 0.28f, z0 = _b.min.z - 0.28f, z1 = _b.max.z + 0.28f, top = _b.max.y + 0.3f, cx = _b.center.x, cz = _b.center.z, w = x1 - x0, d = z1 - z0, h = top - g;
            var plaster = M(Color.white, 0.12f, Tex(128, (x, y) => { float v = 0.93f + (N(x * 0.11f, y * 0.11f) - 0.5f) * 0.10f + (N(x * 0.6f, y * 0.6f) - 0.5f) * 0.06f; return new Color(v, v * 0.955f, v * 0.86f); }), new Vector2(3f, 1.5f));
            var beam = M(Color.white, 0.25f, Tex(64, (x, y) => { float v = 0.8f + (N(x * 0.9f, y * 0.06f) - 0.5f) * 0.6f; return new Color(0.27f * v, 0.16f * v, 0.09f * v); }), Vector2.one);
            var stone = M(Color.white, 0.2f, Tex(128, (x, y) => { int row = y / 32; int bx = (x + (row % 2) * 32) % 128; bool j = y % 32 < 3 || bx % 64 < 3; float v = j ? 0.36f : 0.52f + (N((bx / 64) * 3.7f + row * 5.1f, 2f) - 0.5f) * 0.28f + (N(x * 0.3f, y * 0.3f) - 0.5f) * 0.14f; return new Color(v, v * 0.97f, v * 0.91f); }), new Vector2(8f, 0.5f));
            var tile = M(Color.white, 0.3f, Tex(128, (x, y) => { int row = y / 16; int bx = (x + (row % 2) * 8) % 128; float e = (y % 16) / 16f, side = Mathf.Abs((bx % 16) / 16f - 0.5f) * 2f; float v = 0.62f + e * 0.42f - Mathf.Pow(side, 6f) * 0.4f + (N((bx / 16) * 2.3f, row * 1.9f) - 0.5f) * 0.42f; return new Color(0.58f * v, 0.25f * v, 0.17f * v); }), new Vector2(w * 0.5f, 2.5f));
            var doorM = M(new Color(0.16f, 0.36f, 0.30f), 0.5f, null, Vector2.one); var white = M(new Color(0.94f, 0.94f, 0.92f), 0.4f, null, Vector2.one); var brass = Mats.Lit(new Color(0.95f, 0.72f, 0.3f), 0.85f, 0.9f);
            _pane = new Material(Mats.Lit(new Color(0.20f, 0.27f, 0.34f), 0.92f, 0.2f)); _pane.EnableKeyword("_EMISSION");
            // murs et soubassement (un seul bloc creux : le salon est dedans)
            foreach (var q in new[] { (new Vector3(cx, g + h / 2f, z0), new Vector3(w, h, 0.22f)), (new Vector3(cx, g + h / 2f, z1), new Vector3(w, h, 0.22f)), (new Vector3(x0, g + h / 2f, cz), new Vector3(0.22f, h, d)), (new Vector3(x1, g + h / 2f, cz), new Vector3(0.22f, h, d)) })
            { Box(q.Item1, q.Item2, plaster, true); Box(new Vector3(q.Item1.x, g + 0.22f, q.Item1.z), new Vector3(q.Item2.x + 0.1f, 0.5f, q.Item2.z + 0.1f), stone); }
            // colombages
            foreach (float x in new[] { x0, x1 }) foreach (float z in new[] { z0, z1 }) Box(new Vector3(x, g + h / 2f, z), new Vector3(0.30f, h, 0.30f), beam);
            void Frame(bool alongX, float a0, float a1, float fix)
            {
                float L = a1 - a0; int n = Mathf.Max(2, Mathf.RoundToInt(L / 1.9f));
                Vector3 P(float a, float y) => alongX ? new Vector3(a, y, fix) : new Vector3(fix, y, a);
                Vector3 S(float l, float hh) => alongX ? new Vector3(l, hh, 0.27f) : new Vector3(0.27f, hh, l);
                Box(P((a0 + a1) / 2f, top - 0.08f), S(L, 0.18f), beam); Box(P((a0 + a1) / 2f, g + h * 0.5f + 0.35f), S(L, 0.14f), beam); Box(P((a0 + a1) / 2f, g + 0.52f), S(L, 0.12f), beam);
                for (int i = 1; i < n; i++) Box(P(Mathf.Lerp(a0, a1, i / (float)n), g + h / 2f), S(0.14f, h), beam);
            }
            Frame(true, x0, x1, z0); Frame(true, x0, x1, z1); Frame(false, z0, z1, x0); Frame(false, z0, z1, x1);
            // toit à deux pans, pignons, rives
            float over = 0.65f, rise = d * 0.46f; var rm = new Mesh { name = "Toit" };
            {
                float a = x0 - over, b = x1 + over, e0 = z0 - over, e1 = z1 + over, ey = top - over * rise / (d / 2f), ry = top + rise; const float T = 0.16f;
                var v = new[] { new Vector3(a, ey, e0), new Vector3(b, ey, e0), new Vector3(b, ry, cz), new Vector3(a, ry, cz), new Vector3(b, ey, e1), new Vector3(a, ey, e1), new Vector3(a, ry, cz), new Vector3(b, ry, cz), new Vector3(a, ey - T, e0), new Vector3(b, ey - T, e0), new Vector3(b, ry - T, cz), new Vector3(a, ry - T, cz), new Vector3(b, ey - T, e1), new Vector3(a, ey - T, e1), new Vector3(a, ry - T, cz), new Vector3(b, ry - T, cz) };
                var uv = new Vector2[16]; for (int i = 0; i < 16; i++) { int k = i % 4; uv[i] = new Vector2(k == 1 || k == 2 ? 1f : 0f, k >= 2 ? 1f : 0f); }
                rm.vertices = v; rm.uv = uv; rm.triangles = new[] { 0, 3, 2, 0, 2, 1, 4, 7, 6, 4, 6, 5, 8, 9, 10, 8, 10, 11, 12, 13, 14, 12, 14, 15 }; rm.RecalculateNormals(); rm.RecalculateBounds();
                var go = new GameObject("Toit"); go.layer = Layers.World; go.transform.SetParent(_shell, false); go.AddComponent<MeshFilter>().sharedMesh = rm; go.AddComponent<MeshRenderer>().sharedMaterial = tile; go.AddComponent<MeshCollider>().sharedMesh = rm;
                float len = Mathf.Sqrt((d / 2f + over) * (d / 2f + over) + (ry - ey) * (ry - ey)), ang = Mathf.Atan2(ry - ey, d / 2f + over) * Mathf.Rad2Deg;
                foreach (float x in new[] { a, b }) { Box(new Vector3(x, (ey + ry) / 2f - 0.06f, (e0 + cz) / 2f), new Vector3(0.12f, 0.24f, len), beam, false, Quaternion.Euler(-ang, 0, 0)); Box(new Vector3(x, (ey + ry) / 2f - 0.06f, (e1 + cz) / 2f), new Vector3(0.12f, 0.24f, len), beam, false, Quaternion.Euler(ang, 0, 0)); }
                Box(new Vector3(cx, ry + 0.02f, cz), new Vector3(b - a, 0.16f, 0.26f), tile);
                var gm = new Mesh { name = "Pignons" }; gm.vertices = new[] { new Vector3(x0 - 0.1f, top - 0.05f, z0), new Vector3(x0 - 0.1f, top - 0.05f, z1), new Vector3(x0 - 0.1f, ry - 0.2f, cz), new Vector3(x1 + 0.1f, top - 0.05f, z0), new Vector3(x1 + 0.1f, top - 0.05f, z1), new Vector3(x1 + 0.1f, ry - 0.2f, cz) };
                gm.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0.7f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0.7f) }; gm.triangles = new[] { 0, 1, 2, 3, 5, 4 }; gm.RecalculateNormals(); gm.RecalculateBounds();
                var gg = new GameObject("Pignons"); gg.layer = Layers.World; gg.transform.SetParent(_shell, false); gg.AddComponent<MeshFilter>().sharedMesh = gm; gg.AddComponent<MeshRenderer>().sharedMaterial = plaster;
                foreach (float x in new[] { x0 - 0.12f, x1 + 0.12f }) { Box(new Vector3(x, top + rise * 0.45f, cz), new Vector3(0.1f, rise * 0.9f, 0.16f), beam); Window(new Vector3(x + (x < cx ? -0.03f : 0.03f), top + rise * 0.34f, cz + 0f), x < cx ? Vector3.left : Vector3.right, 0.8f, 0.8f, white, beam); }
                // cheminée
                var ch = new Vector3(cx + w * 0.27f, ry + 0.1f, cz - d * 0.12f); Box(ch, new Vector3(0.75f, 1.9f, 0.75f), stone, true); Box(ch + Vector3.up * 0.98f, new Vector3(0.92f, 0.14f, 0.92f), stone); _smoke = ch + Vector3.up * 1.15f;
            }
            // façades : porte côté jardin (+Z), fenêtres, lampe, perron
            float dy = g + 1.05f; _door = new Vector3(cx, g, z1 + 0.12f);
            Box(new Vector3(cx, dy, z1 + 0.10f), new Vector3(1.22f, 2.22f, 0.10f), beam); Box(new Vector3(cx, dy - 0.02f, z1 + 0.14f), new Vector3(1.0f, 2.06f, 0.08f), doorM);
            for (int i = 0; i < 2; i++) for (int k = 0; k < 2; k++) Box(new Vector3(cx - 0.23f + i * 0.46f, dy - 0.5f + k * 0.95f, z1 + 0.185f), new Vector3(0.34f, 0.72f, 0.02f), M(new Color(0.13f, 0.30f, 0.25f), 0.5f, null, Vector2.one));
            Box(new Vector3(cx + 0.4f, dy - 0.05f, z1 + 0.23f), new Vector3(0.05f, 0.16f, 0.06f), brass);
            Box(new Vector3(cx, g + 0.06f, z1 + 0.85f), new Vector3(2.2f, 0.16f, 1.5f), stone, true); Box(new Vector3(cx, g + 0.155f, z1 + 0.75f), new Vector3(1.0f, 0.03f, 0.6f), M(new Color(0.45f, 0.30f, 0.16f), 0.05f, null, Vector2.one));
            foreach (float s in new[] { -1f, 1f }) { Box(new Vector3(cx + s * 0.95f, g + 1.25f, z1 + 1.45f), new Vector3(0.13f, 2.35f, 0.13f), beam, true); }
            Box(new Vector3(cx, g + 2.55f, z1 + 0.78f), new Vector3(2.5f, 0.1f, 1.75f), tile, false, Quaternion.Euler(12f, 0, 0));
            _lampGo = Box(new Vector3(cx + 0.82f, g + 1.95f, z1 + 0.22f), new Vector3(0.14f, 0.24f, 0.14f), Mats.Unlit(new Color(1f, 0.82f, 0.5f)));
            var lg = new GameObject("Lampe du perron"); lg.transform.SetParent(_shell, false); lg.transform.position = new Vector3(cx + 0.5f, g + 2.0f, z1 + 0.8f); _lamp = lg.AddComponent<Light>(); _lamp.type = LightType.Point; _lamp.range = 8f; _lamp.intensity = 0f; _lamp.color = new Color(1f, 0.78f, 0.48f); _lamp.shadows = LightShadows.None;
            for (float x = x0 + 1.3f; x < x1 - 1.0f; x += 2.0f) { if (Mathf.Abs(x - cx) > 1.5f) Window(new Vector3(x, g + 1.5f, z1 + 0.12f), Vector3.forward, 0.95f, 1.15f, white, doorM); Window(new Vector3(x, g + 1.5f, z0 - 0.12f), Vector3.back, 0.95f, 1.15f, white, doorM); }
            for (float z = z0 + 1.3f; z < z1 - 1.0f; z += 2.2f) { Window(new Vector3(x0 - 0.12f, g + 1.5f, z), Vector3.left, 0.95f, 1.15f, white, doorM); Window(new Vector3(x1 + 0.12f, g + 1.5f, z), Vector3.right, 0.95f, 1.15f, white, doorM); }
            // lampadaires fins le long de l'allée et barrière blanche du jardin
            var iron = Mats.Lit(new Color(0.07f, 0.08f, 0.09f), 0.6f, 0.5f); _bulb = new Material(Mats.Lit(new Color(0.95f, 0.88f, 0.72f), 0.4f)); _bulb.EnableKeyword("_EMISSION");
            for (int i = 0; i < 4; i++) foreach (float s in new[] { -1f, 1f }) { var b = new Vector3(cx + s * 2.6f, g, z1 + 5f + i * 6f); Box(b + Vector3.up * 1.2f, new Vector3(0.07f, 2.4f, 0.07f), iron, true); Box(b + Vector3.up * 0.06f, new Vector3(0.26f, 0.12f, 0.26f), iron); Box(b + Vector3.up * 2.52f, new Vector3(0.20f, 0.28f, 0.20f), _bulb); Box(b + Vector3.up * 2.69f, new Vector3(0.30f, 0.05f, 0.30f), iron); Box(b + Vector3.up * 2.37f, new Vector3(0.26f, 0.04f, 0.26f), iron); }
            void Fence(Vector3 a, Vector3 b2) { float L = (b2 - a).magnitude; var d2 = (b2 - a) / L; var r2 = Quaternion.LookRotation(d2); foreach (float y in new[] { 0.35f, 0.72f }) Box((a + b2) / 2f + Vector3.up * y, new Vector3(0.05f, 0.09f, L), white, false, r2); for (float q = 0f; q <= L; q += 0.36f) Box(a + d2 * q + Vector3.up * 0.48f, new Vector3(0.035f, 0.96f, 0.13f), white, false, r2); }
            Fence(new Vector3(cx - 11f, g, z1 + 4f), new Vector3(cx - 11f, g, z1 + 20f)); Fence(new Vector3(cx + 11f, g, z1 + 4f), new Vector3(cx + 11f, g, z1 + 20f)); Fence(new Vector3(cx - 11f, g, z1 + 4f), new Vector3(x0 - 1f, g, z1 + 4f)); Fence(new Vector3(x1 + 1f, g, z1 + 4f), new Vector3(cx + 11f, g, z1 + 4f));
            _prompt = WristDisplay.MakeText(_shell, "Invite", 0.014f, new Color(1f, 0.9f, 0.65f), TextAnchor.MiddleCenter); _prompt.alignment = TextAlignment.Center; _prompt.text = "A : entrer"; _prompt.transform.position = _door + new Vector3(0, 2.0f, 0.55f); _prompt.transform.rotation = Quaternion.LookRotation(Vector3.back);
            _shell.gameObject.SetActive(false);
        }
        Vector3 _smoke;

        void Window(Vector3 c, Vector3 n, float w, float h, Material frame, Material shutter)
        {
            var r = Quaternion.LookRotation(n); Vector3 P(float x, float y, float z) => c + r * new Vector3(x, y, z); Vector3 S(float x, float y, float z) => new Vector3(x, y, z);
            Box(P(0, 0, 0.01f), S(w, h, 0.04f), _pane, false, r);
            foreach (float s in new[] { -1f, 1f }) { Box(P(s * w / 2f, 0, 0.03f), S(0.07f, h + 0.07f, 0.08f), frame, false, r); Box(P(0, s * h / 2f, 0.03f), S(w, 0.07f, 0.08f), frame, false, r); if (h > 1f) { Box(P(s * (w / 2f + 0.24f), 0, 0.04f), S(0.36f, h + 0.05f, 0.05f), shutter, false, r); } }
            Box(P(0, 0, 0.03f), S(0.04f, h, 0.05f), frame, false, r); Box(P(0, h * 0.1f, 0.03f), S(w, 0.04f, 0.05f), frame, false, r); Box(P(0, -h / 2f - 0.07f, 0.08f), S(w + 0.2f, 0.06f, 0.2f), frame, false, r);
        }

        // ───────────────────────── Entrer / sortir ─────────────────────────
        static void Set(bool outside)
        {
            if (!Exists || Outside == outside) return;
            Outside = outside; Visible(outside);
            if (_inner != null) foreach (var r in _inner.GetComponentsInChildren<Renderer>(true)) r.enabled = !outside;
            foreach (var l in _h.transform.parent.GetComponentsInChildren<Light>(true)) if (l != _h._lamp) l.enabled = !outside;
            if (_walls != null) _walls.SetActive(!outside);
            _h._shell.gameObject.SetActive(outside);
            Physics.SyncTransforms();
        }

        /// <summary>Passe de la pièce au jardin (porte) ou au-dessus du toit. Sans effet si on n'est pas dans le salon.</summary>
        public static void Exit(bool roof)
        {
            var rig = VRRig.Instance; if (!Exists || Outside || rig == null) return;
            Set(true);
            if (roof) rig.TeleportTo(new Vector3(Mathf.Clamp(rig.transform.position.x, _b.min.x, _b.max.x), _b.max.y + (_b.size.z + 0.56f) * 0.46f + 1.2f, _b.center.z), null);
            else rig.TeleportTo(_h._door + new Vector3(0f, 0.2f, 1.3f), Quaternion.identity);
            Sfx.Play2D(roof ? "power/whoosh" : "ui/open", 0.7f, 1f);
        }

        public static void Enter() { var rig = VRRig.Instance; if (!Exists || !Outside || rig == null) return; Set(false); rig.TeleportTo(WorldModel.SpawnPoint(VoxelWorld.Instance) + Vector3.up * 0.05f, Quaternion.identity); Sfx.Play2D("ui/close", 0.7f, 1f); }

        void Update()
        {
            var rig = VRRig.Instance; if (rig == null || _h != this || _shell == null) return; var hp = rig.Head.position;
            if (!Outside)
            {
                // en volant contre le plafond pendant une demi-seconde, on passe à travers le toit
                bool up = PowerSystem.Flying && hp.y > _b.max.y - 0.75f && (XRInput.Right.Primary || rig.Head.forward.y * XRInput.Left.Stick.y > 0.3f);
                _push = up ? _push + Time.deltaTime : 0f; if (_push > 0.45f) { _push = 0f; Exit(true); }
                return;
            }
            if (rig.Head.position.y < _b.max.y && _b.Contains(hp)) { Set(false); return; }        // retour au point d'apparition
            bool near = (rig.transform.position - _door).sqrMagnitude < 2.4f * 2.4f && !UI.GameMenu.AnyOpen;
            if (_prompt.gameObject.activeSelf != near) _prompt.gameObject.SetActive(near);
            if (near) VRRig.OfferAction(); if (near && XRInput.Right.PrimaryDown) { Enter(); return; }
            float n = EnvironmentController.Night; _pane.SetColor("_EmissionColor", new Color(1f, 0.66f, 0.30f) * Mathf.Clamp01(n * 1.4f - 0.2f) * 1.25f); _bulb.SetColor("_EmissionColor", new Color(1f, 0.80f, 0.48f) * Mathf.Clamp01(n * 1.4f - 0.1f) * 1.6f); _lamp.intensity = Mathf.Clamp01(n * 1.5f - 0.2f) * 2.2f;
            if (Time.time > _nextSmoke && (hp - _smoke).sqrMagnitude < 4900f) { _nextSmoke = Time.time + 0.45f; FX.Poof(_smoke, new Color(0.8f, 0.8f, 0.82f), 1); }
        }
    }
}
