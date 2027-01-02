using System;
using System.Collections.Generic;
using System.IO;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Live
{
    [Serializable]
    public sealed class Legend
    {
        public string id, name, av;
        public int coins, gifts, lives, likes, comments, follows;
        public long first, last;
        public string lastLive;   // date du dernier live (aaaa-mm-jj) pour compter les lives
    }

    [Serializable]
    sealed class LegendFile { public List<Legend> legends = new List<Legend>(); public List<PantheonPlace> places = new List<PantheonPlace>(); }

    [Serializable]
    public sealed class PantheonPlace { public int map; public float x, y, z, yaw; }

    /// <summary>
    /// Panthéon des légendes : classement de tous les temps des meilleurs soutiens (gardé dans le casque), et un temple grec
    /// en marbre sur chaque map pour les honorer : marches, colonnes cannelées, fronton gravé, tapis rouge, braseros,
    /// podium or / argent / bronze avec grands portraits éclairés, couronne au-dessus du n°1, mur des légendes encadrées d'or,
    /// panneau des héros du live du jour.
    /// </summary>
    public sealed class LivePantheon : MonoBehaviour
    {
        public static LivePantheon Instance { get; private set; }
        public static readonly List<Legend> Legends = new List<Legend>();
        static readonly List<PantheonPlace> Places = new List<PantheonPlace>();
        static string FilePath => Path.Combine(Application.persistentDataPath, "live_pantheon.json");

        public static bool Show = true;
        public static bool ShowCoins = true;
        public static int Version;

        Transform _root;
        int _builtMap = -1, _shownVersion = -1;
        float _nextCheck, _nextSave;
        bool _dirty;
        // éléments dynamiques
        readonly List<(Renderer photo, TextMesh name, TextMesh info)> _podium = new List<(Renderer, TextMesh, TextMesh)>();
        readonly List<(Renderer photo, TextMesh name, TextMesh info, GameObject frame)> _wall = new List<(Renderer, TextMesh, TextMesh, GameObject)>();
        readonly List<(Renderer photo, TextMesh name)> _today = new List<(Renderer, TextMesh)>();
        readonly List<(Renderer photo, TextMesh name, Func<Legend, int> key, string unit)> _honors = new List<(Renderer, TextMesh, Func<Legend, int>, string)>();
        Transform _crown; AudioSource _choir;

        // dimensions du temple (mètres)
        const float Wd = 16f, Dp = 13f, StepH = 0.22f, Steps = 4, ColH = 6.2f;

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Panthéon des légendes").AddComponent<LivePantheon>();
            Load();
            Show = PlayerPrefs.GetInt("bf_panth", 1) == 1; ShowCoins = PlayerPrefs.GetInt("bf_panthcoins", 1) == 1;
            LiveLink.OnMessage += m =>
            {
                if (m == null || string.IsNullOrEmpty(m.u) || LiveRules.IsBanned(m.u)) return;
                var v = Viewer.From(m);
                switch (m.t)
                {
                    case "gift": Credit(v, Mathf.Max(1, m.c) * Mathf.Max(1, m.d), Mathf.Max(1, m.c)); break;
                    case "like": Get(v).likes += Mathf.Max(1, m.c); Touch(); break;
                    case "chat": Get(v).comments++; Touch(); break;
                    case "follow": Get(v).follows++; Touch(); break;
                }
            };
        }

        static void Load()
        {
            Legends.Clear(); Places.Clear();
            try
            {
                if (!File.Exists(FilePath)) return;
                var f = JsonUtility.FromJson<LegendFile>(File.ReadAllText(FilePath));
                if (f?.legends != null) Legends.AddRange(f.legends);
                if (f?.places != null) Places.AddRange(f.places);
            }
            catch (Exception e) { Debug.LogWarning("[Live] Panthéon illisible : " + e.Message); }
        }

        public static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(new LegendFile { legends = Legends, places = Places }, true)); }
            catch (Exception e) { Debug.LogWarning("[Live] Sauvegarde du Panthéon impossible : " + e.Message); }
        }

        static readonly Dictionary<string, Legend> ById = new Dictionary<string, Legend>();

        /// <summary>Fiche du spectateur (créée au premier passage) ; compte aussi ses lives (fidélité).</summary>
        static Legend Get(Viewer v)
        {
            if (!ById.TryGetValue(v.Id, out var l))
            {
                foreach (var x in Legends) if (x.id == v.Id) { l = x; break; }
                if (l == null) { l = new Legend { id = v.Id, first = DateTime.Now.Ticks }; Legends.Add(l); }
                ById[v.Id] = l;
            }
            if (!string.IsNullOrEmpty(v.Name)) l.name = v.Name;
            if (!string.IsNullOrEmpty(v.Avatar)) l.av = v.Avatar;
            l.last = DateTime.Now.Ticks;
            var today = DateTime.Now.ToString("yyyy-MM-dd");
            if (l.lastLive != today) { l.lives++; l.lastLive = today; }
            return l;
        }

        static float _nextVersion;
        static void Touch()
        {
            if (Instance != null) Instance._dirty = true;
            if (Time.unscaledTime > _nextVersion) { _nextVersion = Time.unscaledTime + 5f; Version++; }
        }

        public static void Credit(Viewer v, int coins, int gifts)
        {
            var l = Get(v);
            l.coins += coins; l.gifts += gifts;
            Version++;
            if (Instance != null) Instance._dirty = true;
        }

        public static Legend Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (ById.TryGetValue(id, out var l)) return l;
            foreach (var x in Legends) if (x.id == id) { ById[id] = x; return x; }
            return null;
        }

        /// <summary>Statut du spectateur (affiché sur sa plaque et dans le fil) selon tout ce qu'il a fait depuis le début.</summary>
        public static string TitleOf(string id)
        {
            var l = Find(id);
            if (l == null) return "";
            var top = Top(3);
            for (int i = 0; i < top.Count; i++) if (top[i].id == id) return i == 0 ? "♛ Légende n°1" : "♛ Légende";
            if (l.coins >= 20000) return "◆ Diamant";
            if (l.coins >= 5000) return "◆ Or";
            if (l.coins >= 1000) return "◆ Argent";
            if (l.coins >= 100) return "◆ Bronze";
            if (l.lives >= 10) return "✦ Pilier du live";
            if (l.lives >= 5) return "✦ Fidèle";
            return "";
        }

        public static Legend BestBy(Func<Legend, int> key)
        {
            Legend best = null; int bv = 0;
            foreach (var l in Legends) { int v = key(l); if (v > bv) { bv = v; best = l; } }
            return best;
        }

        public static List<Legend> Top(int n)
        {
            var l = new List<Legend>(Legends);
            l.Sort((a, b) => b.coins != a.coins ? b.coins.CompareTo(a.coins) : b.gifts.CompareTo(a.gifts));
            if (l.Count > n) l.RemoveRange(n, l.Count - n);
            return l;
        }

        public static void ResetAll() { Legends.Clear(); ById.Clear(); Version++; Save(); }

        public static void PlaceHere()
        {
            var w = VoxelWorld.Instance; var rig = VRRig.Instance;
            if (w == null || rig == null || Instance == null) return;
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var p = rig.transform.position + f * (Dp / 2f + 6f);
            Places.RemoveAll(x => x.map == w.CurrentMap);
            Places.Add(new PantheonPlace { map = w.CurrentMap, x = p.x, y = rig.transform.position.y, z = p.z, yaw = Quaternion.LookRotation(f).eulerAngles.y });   // l'entrée face au joueur
            Save();
            Instance._builtMap = -1;   // reconstruire
        }

        public static void Rotate(float deg)
        {
            var w = VoxelWorld.Instance; if (w == null || Instance == null || Instance._root == null) return;
            var pl = Places.Find(x => x.map == w.CurrentMap);
            if (pl == null) { var r = Instance._root; pl = new PantheonPlace { map = w.CurrentMap, x = r.position.x, y = r.position.y, z = r.position.z, yaw = r.eulerAngles.y }; Places.Add(pl); }
            pl.yaw = Mathf.Repeat(pl.yaw + deg, 360f);
            Save();
            Instance._builtMap = -1;
        }

        public static void AutoPlace()
        {
            var w = VoxelWorld.Instance; if (w == null || Instance == null) return;
            Places.RemoveAll(x => x.map == w.CurrentMap); Save(); Instance._builtMap = -1;
        }

        // ───────── placement par défaut : derrière le point d'apparition, face à lui ─────────
        Vector3 DefaultSpot(VoxelWorld w, out float yaw)
        {
            var sp = w.SpawnPoint();
            var fwd = w.SpawnForward;
            float back = w.CurrentMap == 1 ? 26f : w.CurrentMap == 2 ? 30f : 20f;
            var p = sp - fwd * back;
            if (w.IsHouse) p = new Vector3(VoxelWorld.SizeX / 2f, 0f, VoxelWorld.SizeZ / 2f + 34f);   // au bout de l'allée du jardin
            if (w.CurrentMap == VoxelWorld.IslandMap) p = new Vector3(VoxelWorld.SizeX / 2f - 12f, 0f, VoxelWorld.SizeZ / 2f - 8f);   // dans les terres, pas dans l'océan
            p.x = Mathf.Clamp(p.x, Wd / 2f + 2f, VoxelWorld.SizeX - Wd / 2f - 2f);
            p.z = Mathf.Clamp(p.z, Dp / 2f + 2f, VoxelWorld.SizeZ - Dp / 2f - 2f);
            if (w.IsModelMap) { p = sp - fwd * 12f; p.y = sp.y; }
            else
            {   // on pose le temple au niveau du sol devant son entrée (côté joueur) : on y entre de plain-pied
                var ts = sp - p; ts.y = 0f; var fp = p + ts.normalized * (Dp / 2f + 7f);
                p.y = w.GroundNear(Mathf.Clamp(Mathf.FloorToInt(fp.x), 1, VoxelWorld.SizeX - 2), Mathf.Clamp(Mathf.FloorToInt(fp.z), 1, VoxelWorld.SizeZ - 2), sp.y, 3);
            }
            var away = p - sp; away.y = 0f; if (away.sqrMagnitude < 0.01f) away = -fwd;
            yaw = Quaternion.LookRotation(away.normalized).eulerAngles.y;   // l'entrée (côté -Z du temple) regarde le point d'apparition
            return p;
        }

        /// <summary>Dégage le terrain en blocs sous et dans le temple (sol plat, rien au travers des colonnes).</summary>
        static void Clear(VoxelWorld w, Vector3 c, float yaw, float groundY)
        {
            if (w.IsModelMap) return;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            int gy = Mathf.FloorToInt(groundY) - 1;
            float hw = Wd / 2f + 3f, hd = Dp / 2f + 5f;
            for (float a = -hw; a <= hw; a += 0.5f)
                for (float b = -hd; b <= hd; b += 0.5f)
                {
                    var q = VoxelWorld.ToBlock(c + rot * new Vector3(a, 0f, b));
                    if (!VoxelWorld.InBounds(q.x, gy, q.z) || w.IsProtected(new Vector3Int(q.x, gy, q.z))) continue;
                    for (int y = gy + 1; y < gy + 14 && y < VoxelWorld.Height; y++) { var qq = new Vector3Int(q.x, y, q.z); if (w.Get(qq) != Block.Air) w.Set(qq, Block.Air); }
                    for (int y = gy; y >= Mathf.Max(1, gy - 4); y--) { var qq = new Vector3Int(q.x, y, q.z); if (!Blocks.Solid(w.Get(qq))) w.Set(qq, y == gy ? Block.Grass : Block.Dirt); }
                }
        }

        void Update()
        {
            if (_dirty && Time.unscaledTime > _nextSave) { _dirty = false; _nextSave = Time.unscaledTime + 8f; Save(); }
            var w = VoxelWorld.Instance;
            bool show = Show && !(w != null && w.IsPlanet) && House.PantheonVisible && Settings.LiveEnabled && w != null && VRRig.Instance != null && Time.timeSinceLevelLoad > 2f;
            if (!show) { if (_root != null) _root.gameObject.SetActive(false); return; }
            if (_builtMap != w.CurrentMap || _root == null) BuildTemple(w);
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            if (Time.unscaledTime > _nextCheck)
            {
                _nextCheck = Time.unscaledTime + 3f; if (_choir != null) _choir.volume = 0.4f * Settings.AmbienceVolume;
                if (_shownVersion != Version + LiveStats.Fans.Count * 31) { _shownVersion = Version + LiveStats.Fans.Count * 31; Refresh(); }
            }
            if (_crown != null) _crown.localRotation = Quaternion.Euler(0f, Time.time * 40f, 0f) * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.3f) * 4f);
        }

        // ───────── construction du temple ─────────
        static Material Marble, MarbleDark, Gold, Silver, Bronze, Carpet, FloorMat, Wood, Plaque;

        static void InitMats()
        {
            if (Marble != null) return;
            Marble = MarbleMat(new Color(0.95f, 0.935f, 0.90f), new Color(0.66f, 0.63f, 0.60f), 0.72f, 3);
            MarbleDark = MarbleMat(new Color(0.80f, 0.765f, 0.71f), new Color(0.52f, 0.46f, 0.40f), 0.6f, 8);
            Gold = Mats.Lit(new Color(1f, 0.76f, 0.28f), 0.85f, 0.95f);
            Silver = Mats.Lit(new Color(0.82f, 0.84f, 0.88f), 0.85f, 0.95f);
            Bronze = Mats.Lit(new Color(0.8f, 0.5f, 0.28f), 0.8f, 0.9f);
            Carpet = Mats.Lit(new Color(0.55f, 0.04f, 0.08f), 0.15f);
            Plaque = Mats.Lit(new Color(0.10f, 0.075f, 0.055f), 0.75f, 0.35f);
            Wood = Mats.Lit(new Color(0.3f, 0.18f, 0.1f), 0.4f);
            // sol en damier de marbre (texture 2 tons, veinée)
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    bool dark = ((x / 64) + (y / 64)) % 2 == 1;
                    float vein = Mathf.PerlinNoise(x * 0.06f + (dark ? 7f : 0f), y * 0.02f) ;
                    float v = Mathf.Abs(Mathf.Sin((x * 0.05f + y * 0.11f + vein * 6f)));
                    float k = Mathf.Lerp(0.88f, 1f, Mathf.PerlinNoise(x * 0.2f, y * 0.2f)) - (v < 0.06f ? 0.18f : 0f);
                    var c = dark ? new Color(0.22f, 0.2f, 0.2f) : new Color(0.95f, 0.93f, 0.9f);
                    if (x % 64 == 0 || y % 64 == 0) k *= 0.8f;   // joints
                    px[y * N + x] = (Color32)(c * k);
                }
            t.SetPixels32(px); t.Apply(true, true);
            FloorMat = new Material(Mats.Lit(Color.white, 0.8f));
            if (FloorMat.HasProperty("_BaseMap")) FloorMat.SetTexture("_BaseMap", t);
            FloorMat.mainTexture = t;
            FloorMat.mainTextureScale = new Vector2(Wd / 2f, Dp / 2f);
            if (FloorMat.HasProperty("_BaseMap")) FloorMat.SetTextureScale("_BaseMap", new Vector2(Wd / 2f, Dp / 2f));
        }

        /// <summary>Marbre veiné : fond nuancé et veines fines qui serpentent.</summary>
        static Material _tiles;
        /// <summary>Tuiles romaines : rangées bombées de terre cuite patinée, légèrement différentes les unes des autres.</summary>
        static Material RoofTiles(float len, float depth)
        {
            if (_tiles != null) return _tiles; const int N = 256; var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {   // 4 rangs (le long de la pente, x) × 8 colonnes (z)
                float fx = x / (float)N * 4f, fy = y / (float)N * 8f; int a = Mathf.FloorToInt(fx), b = Mathf.FloorToInt(fy); float u = fx - a, v = fy - b; float round = Mathf.Sin(v * Mathf.PI); float h = Mathf.PerlinNoise(a * 7.3f + 0.5f, b * 5.1f + 0.5f), n = Mathf.PerlinNoise(x * 0.11f, y * 0.11f); float k = (0.42f + 0.62f * Mathf.Sqrt(round)) * (u < 0.07f ? 0.45f : u < 0.14f ? 0.85f : 1f) * (0.80f + 0.34f * h) * (0.90f + 0.2f * n); var c = Color.Lerp(new Color(0.58f, 0.29f, 0.19f), new Color(0.50f, 0.40f, 0.30f), h * 0.6f) * k; c.a = 1f; px[y * N + x] = c;
            }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6, name = "Tuiles" }; t.SetPixels32(px); t.Apply(true, true); _tiles = new Material(Mats.Lit(Color.white, 0.22f)) { name = "Tuiles" }; _tiles.mainTexture = t; _tiles.SetTexture("_BaseMap", t); _tiles.SetTextureScale("_BaseMap", new Vector2(len / 1.5f, depth / 2.4f)); _tiles.mainTextureScale = new Vector2(len / 1.5f, depth / 2.4f); return _tiles;
        }

        static Material MarbleMat(Color c, Color vein, float smooth, int seed)
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Mirror, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (float)N, v = y / (float)N, w = (Mathf.PerlinNoise(u * 3f + seed, v * 3f) - 0.5f) * 1.5f + (Mathf.PerlinNoise(u * 9f + seed, v * 9f + 4f) - 0.5f) * 0.45f;
                float a = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u * 2.1f + v * 1.3f + w) * 3.1f)), 14f), b = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin((u * 1.2f - v * 2.6f + w * 1.4f + 1.7f) * 2.7f)), 26f), k = Mathf.Clamp01(a * 0.55f + b * 0.65f) * (0.45f + 0.75f * Mathf.PerlinNoise(u * 5f + 9f, v * 5f + seed));
                var col = Color.Lerp(c * (0.95f + 0.08f * Mathf.PerlinNoise(u * 6f, v * 6f + seed)), vein, k); col.a = 1f; px[y * N + x] = col;
            }
            t.SetPixels(px); t.Apply(true, true); var m = new Material(Mats.Lit(Color.white, smooth)) { name = "Marbre" + seed }; m.mainTexture = t; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t); return m;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool collide = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            if (!collide) Destroy(g.GetComponent<Collider>());
            g.layer = collide ? Layers.World : 0;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>Colonne cannelée (profil tourné) : base moulurée, fût légèrement galbé à 20 cannelures, chapiteau.</summary>
        static Mesh _column;
        static Mesh ColumnMesh()
        {
            if (_column != null) return _column;
            // profil (rayon, hauteur) de bas en haut, normalisé pour 1 m de haut
            var prof = new List<Vector2>
            {
                new Vector2(0.34f, 0f), new Vector2(0.34f, 0.03f), new Vector2(0.3f, 0.035f), new Vector2(0.3f, 0.05f), new Vector2(0.27f, 0.06f),
                new Vector2(0.24f, 0.075f)
            };
            for (int i = 0; i <= 10; i++) { float h = Mathf.Lerp(0.075f, 0.88f, i / 10f); prof.Add(new Vector2(0.24f - 0.035f * Mathf.Pow(i / 10f, 1.6f), h)); }
            prof.Add(new Vector2(0.22f, 0.9f)); prof.Add(new Vector2(0.27f, 0.93f)); prof.Add(new Vector2(0.31f, 0.955f)); prof.Add(new Vector2(0.36f, 0.96f));
            prof.Add(new Vector2(0.36f, 1f));
            const int seg = 40;
            var V = new List<Vector3>(); var T = new List<int>();
            for (int r = 0; r < prof.Count; r++)
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    float rad = prof[r].x;
                    bool shaft = prof[r].y > 0.07f && prof[r].y < 0.89f;
                    if (shaft) rad *= 1f - 0.06f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 10f)), 0.6f);   // cannelures
                    V.Add(new Vector3(Mathf.Cos(a) * rad, prof[r].y, Mathf.Sin(a) * rad));
                }
            for (int r = 0; r < prof.Count - 1; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = r * (seg + 1) + s, b = a + seg + 1;
                    T.Add(a); T.Add(b); T.Add(a + 1); T.Add(a + 1); T.Add(b); T.Add(b + 1);
                }
            _column = new Mesh { name = "Colonne" };
            _column.SetVertices(V); _column.SetTriangles(T, 0); _column.RecalculateNormals(); _column.RecalculateBounds();
            return _column;
        }

        static void Column(Transform parent, Vector3 pos, float h)
        {
            var g = new GameObject("Colonne");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = new Vector3(1.25f, h, 1.25f);
            g.AddComponent<MeshFilter>().sharedMesh = ColumnMesh();
            g.AddComponent<MeshRenderer>().sharedMaterial = Marble;
            var col = g.AddComponent<CapsuleCollider>(); col.radius = 0.28f; col.height = 1f; col.center = new Vector3(0f, 0.5f, 0f);
            g.layer = Layers.World;
        }

        /// <summary>Fronton triangulaire (prisme) au-dessus de l'entablement.</summary>
        static void Pediment(Transform parent, Vector3 pos, float width, float height, float depth, Material m)
        {
            var g = new GameObject("Fronton");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            float w = width / 2f, d = depth / 2f;
            var V = new[]
            {
                new Vector3(-w, 0, -d), new Vector3(w, 0, -d), new Vector3(0, height, -d),
                new Vector3(-w, 0, d), new Vector3(w, 0, d), new Vector3(0, height, d)
            };
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int i = verts.Count; verts.Add(a); verts.Add(b); verts.Add(c); tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e) { Tri(a, b, c); Tri(a, c, e); }
            Tri(V[0], V[2], V[1]); Tri(V[3], V[4], V[5]);
            Quad(V[0], V[3], V[5], V[2]); Quad(V[1], V[2], V[5], V[4]); Quad(V[0], V[1], V[4], V[3]);
            var mesh = new Mesh { name = "Fronton" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        static void Brazier(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Brasero").transform;
            root.SetParent(parent, false); root.localPosition = pos;
            Box(root, "Pied", new Vector3(0, 0.55f, 0), new Vector3(0.22f, 1.1f, 0.22f), MarbleDark);
            Box(root, "Socle", new Vector3(0, 0.05f, 0), new Vector3(0.55f, 0.1f, 0.55f), MarbleDark);
            var bowl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bowl.transform.SetParent(root, false); bowl.transform.localPosition = new Vector3(0, 1.2f, 0); bowl.transform.localScale = new Vector3(0.75f, 0.32f, 0.75f);
            bowl.GetComponent<Renderer>().sharedMaterial = Bronze; Destroy(bowl.GetComponent<Collider>());
            var fire = new GameObject("Flammes");
            fire.transform.SetParent(root, false); fire.transform.localPosition = new Vector3(0, 1.32f, 0);
            var ps = fire.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 0.7f; main.startSpeed = 1.3f; main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.95f); main.maxParticles = 60;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.1f, 0.9f), new Color(1f, 0.85f, 0.3f, 0.9f));
            var em = ps.emission; em.rateOverTime = 26f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.22f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) }, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            fire.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mats.Fx(true, Mats.Tex("Flame"), true, false, false, 1.5f);
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = 2; ts.numTilesY = 2; ts.frameOverTime = new ParticleSystem.MinMaxCurve(0f); ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var light = fire.AddComponent<Light>();
            light.type = LightType.Point; light.color = new Color(1f, 0.6f, 0.25f); light.range = 7f; light.intensity = 1.6f; light.shadows = LightShadows.None;
            fire.AddComponent<Flicker>();
        }

        sealed class Flicker : MonoBehaviour
        {
            Light _l; float _base;
            void Start() { _l = GetComponent<Light>(); _base = _l != null ? _l.intensity : 1f; }
            void Update() { if (_l != null) _l.intensity = _base * (0.85f + Mathf.PerlinNoise(Time.time * 6f, GetInstanceID()) * 0.3f); }
        }

        static TextMesh Text(Transform parent, string s, Vector3 pos, float size, Color c, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var tm = WristDisplay.MakeText(parent, "Texte", size, c, anchor);
            tm.text = s;
            tm.alignment = TextAlignment.Center;
            tm.transform.localPosition = pos;
            return tm;
        }

        static Renderer Plane(Transform parent, string name, Vector3 pos, Vector2 size, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name; Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = pos; q.transform.localScale = new Vector3(size.x, size.y, 1f);
            q.transform.localRotation = Quaternion.identity;   // face vers -Z local (vers l'entrée)
            var r = q.GetComponent<Renderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        void BuildTemple(VoxelWorld w)
        {
            InitMats();
            if (_root != null) Destroy(_root.gameObject);
            _podium.Clear(); _wall.Clear(); _today.Clear(); _honors.Clear();
            _builtMap = w.CurrentMap;
            var pl = Places.Find(x => x.map == w.CurrentMap);
            Vector3 c; float yaw;
            if (pl != null) { c = new Vector3(pl.x, pl.y, pl.z); yaw = pl.yaw; }
            else c = DefaultSpot(w, out yaw);
            Clear(w, c, yaw, c.y);
            _root = new GameObject("Temple").transform;
            _root.SetParent(transform, false);
            _root.position = c; _root.rotation = Quaternion.Euler(0f, yaw, 0f);
            // chœur doux, audible en s'approchant
            _choir = new GameObject("Chœur").AddComponent<AudioSource>(); _choir.transform.SetParent(_root, false); _choir.transform.localPosition = new Vector3(0f, 4f, 0f); _choir.clip = Sfx.First("ambience/pantheon_loop"); _choir.loop = true; _choir.spatialBlend = 1f; _choir.rolloffMode = AudioRolloffMode.Linear; _choir.minDistance = 4f; _choir.maxDistance = 26f; _choir.dopplerLevel = 0f; _choir.volume = 0.4f * Settings.AmbienceVolume; if (_choir.clip != null) _choir.Play();
            var R = _root;
            // L'entrée est du côté -Z local, le fond (mur des légendes) du côté +Z.
            float top = StepH * Steps;
            for (int i = 0; i < Steps; i++)
            {
                float inset = i * 0.45f;      // la plus large en bas
                Box(R, "Marche " + (i + 1), new Vector3(0, StepH * (i + 0.5f), 0), new Vector3(Wd + 1.8f - inset * 2f + 0.9f, StepH, Dp + 1.8f - inset * 2f + 0.9f), i % 2 == 0 ? Marble : MarbleDark);
            }
            // rampes invisibles posées sur les marches : on monte sans à-coups, à la marche comme en courant (confort VR)
            foreach (var (dir, len, half) in new[] { (0f, Wd, Dp / 2f), (180f, Wd, Dp / 2f), (90f, Dp, Wd / 2f), (270f, Dp, Wd / 2f) })
            {
                var ra = new GameObject("Rampe"); ra.layer = Layers.World; ra.transform.SetParent(R, false); float hi = half, lo = half + 1.35f + 0.5f;
                var d = Quaternion.Euler(0, dir, 0) * Vector3.back; var a = d * lo + Vector3.up * -0.02f; var b = d * hi + Vector3.up * (top + 0.012f);
                ra.transform.localPosition = (a + b) * 0.5f; ra.transform.localRotation = Quaternion.LookRotation(b - a, Vector3.up); var bc = ra.AddComponent<BoxCollider>(); bc.size = new Vector3(len + 0.9f, 0.04f, (b - a).magnitude); bc.center = new Vector3(0, -0.02f, 0);
            }
            var floor = Box(R, "Sol", new Vector3(0, top + 0.01f, 0.2f), new Vector3(Wd - 0.6f, 0.02f, Dp - 0.6f), FloorMat);
            Box(R, "Tapis rouge", new Vector3(0, top + 0.03f, -Dp / 2f + 2.2f), new Vector3(2.2f, 0.02f, 5.5f), Carpet, false);
            for (int i = 0; i < Steps; i++) { float fz = (Dp + 2.7f) / 2f - i * 0.45f; Box(R, "Tapis, marche", new Vector3(0, StepH * (i + 1) + 0.012f, -(fz - 0.235f)), new Vector3(2.2f, 0.02f, 0.49f), Carpet, false); Box(R, "Tapis, contremarche", new Vector3(0, StepH * (i + 0.5f) + 0.01f, -(fz + 0.008f)), new Vector3(2.2f, StepH, 0.02f), Carpet, false); }
            // colonnade : 6 en façade, 4 sur chaque côté, 6 au fond
            float cy = top;
            for (int i = 0; i < 6; i++)
            {
                float x = Mathf.Lerp(-Wd / 2f + 0.9f, Wd / 2f - 0.9f, i / 5f);
                Column(R, new Vector3(x, cy, -Dp / 2f + 0.9f), ColH);
            }
            for (int i = 1; i <= 3; i++)
            {
                float z = Mathf.Lerp(-Dp / 2f + 0.9f, Dp / 2f - 0.9f, i / 4f);
                Column(R, new Vector3(-Wd / 2f + 0.9f, cy, z), ColH);
                Column(R, new Vector3(Wd / 2f - 0.9f, cy, z), ColH);
            }
            // mur du fond (cella) et murs latéraux bas
            Box(R, "Mur des légendes", new Vector3(0, cy + ColH / 2f, Dp / 2f - 0.6f), new Vector3(Wd - 1.6f, ColH, 0.5f), MarbleDark);
            // plinthe, pilastres et corniche dorée du mur du fond, plafond à caissons, tentures, lumière chaude
            Box(R, "Plinthe", new Vector3(0, cy + 0.25f, Dp / 2f - 0.9f), new Vector3(Wd - 1.6f, 0.5f, 0.14f), Marble, false); Box(R, "Corniche intérieure", new Vector3(0, cy + ColH - 0.06f, Dp / 2f - 0.92f), new Vector3(Wd - 1.6f, 0.12f, 0.2f), Gold, false);
            for (int i = 0; i < 7; i++) Box(R, "Pilastre", new Vector3(Mathf.Lerp(-Wd / 2f + 1.0f, Wd / 2f - 1.0f, i / 6f), cy + ColH / 2f, Dp / 2f - 0.88f), new Vector3(0.16f, ColH, 0.1f), Marble, false);
            for (int i = 0; i <= 6; i++) Box(R, "Caisson", new Vector3(Mathf.Lerp(-Wd / 2f + 0.5f, Wd / 2f - 0.5f, i / 6f), cy + ColH - 0.10f, 0), new Vector3(0.22f, 0.24f, Dp - 0.6f), Marble, false);
            for (int i = 0; i <= 5; i++) Box(R, "Caisson", new Vector3(0, cy + ColH - 0.12f, Mathf.Lerp(-Dp / 2f + 0.5f, Dp / 2f - 0.6f, i / 5f)), new Vector3(Wd - 0.6f, 0.20f, 0.22f), Marble, false);
            foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 2; i++) { var bp = new Vector3(s * (Wd / 2f - 0.9f), cy + ColH * 0.58f, Mathf.Lerp(-Dp / 2f + 0.9f, Dp / 2f - 0.9f, (i * 2 + 1.5f) / 4f - 0.125f + i * 0.0f)); Box(R, "Tenture", bp, new Vector3(0.05f, ColH * 0.66f, 1.15f), Carpet, false); Box(R, "Tringle", bp + Vector3.up * ColH * 0.34f, new Vector3(0.09f, 0.09f, 1.35f), Gold, false); Box(R, "Frange", bp - Vector3.up * ColH * 0.335f, new Vector3(0.07f, 0.10f, 1.15f), Gold, false); }
            foreach (var lp in new[] { new Vector3(-Wd / 4f, cy + ColH - 1.1f, 1.2f), new Vector3(Wd / 4f, cy + ColH - 1.1f, 1.2f) }) { var li = new GameObject("Lustre").AddComponent<Light>(); li.transform.SetParent(R, false); li.transform.localPosition = lp; li.type = LightType.Point; li.range = 11f; li.intensity = 2.1f; li.color = new Color(1f, 0.84f, 0.62f); li.shadows = LightShadows.None; var bu = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(bu.GetComponent<Collider>()); bu.transform.SetParent(li.transform, false); bu.transform.localScale = Vector3.one * 0.34f; bu.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(1f, 0.90f, 0.70f)); Box(li.transform, "Chaîne", new Vector3(0, 0.6f, 0), new Vector3(0.03f, 1.0f, 0.03f), Gold, false); Box(li.transform, "Cercle", new Vector3(0, -0.02f, 0), new Vector3(0.44f, 0.05f, 0.44f), Gold, false); }
            // entablement + corniche
            float ey = cy + ColH;
            Box(R, "Architrave", new Vector3(0, ey + 0.3f, 0), new Vector3(Wd + 0.4f, 0.6f, Dp + 0.4f), Marble);
            Box(R, "Frise dorée", new Vector3(0, ey + 0.66f, -Dp / 2f - 0.19f), new Vector3(Wd + 0.4f, 0.12f, 0.04f), Gold, false);
            Box(R, "Corniche", new Vector3(0, ey + 0.82f, 0), new Vector3(Wd + 1f, 0.24f, Dp + 1f), Marble);
            Pediment(R, new Vector3(0, ey + 0.94f, 0), Wd + 1f, 2.2f, Dp + 1f, Marble);
            // toiture : deux pans de tuiles romaines, faîtage et acrotères dorés
            {
                float hw = (Wd + 1f) / 2f, len = Mathf.Sqrt(hw * hw + 2.2f * 2.2f) + 0.35f, an = Mathf.Atan2(2.2f, hw) * Mathf.Rad2Deg; var tiles = RoofTiles(len, Dp + 1.5f);
                foreach (float s in new[] { -1f, 1f }) { var rot = Quaternion.Euler(0, 0, -s * an); var mid = new Vector3(s * hw * 0.5f, ey + 0.94f + 1.1f, 0) + rot * new Vector3(s * 0.17f, 0.07f, 0); var g = Box(R, "Toiture", mid, new Vector3(len, 0.13f, Dp + 1.5f), tiles); g.transform.localRotation = rot; Box(R, "Acrotère", new Vector3(s * (hw + 0.1f), ey + 1.28f, -Dp / 2f - 0.55f), new Vector3(0.34f, 0.5f, 0.34f), Gold, false); }
                Box(R, "Faîtage", new Vector3(0, ey + 0.94f + 2.28f, 0), new Vector3(0.34f, 0.16f, Dp + 1.6f), MarbleDark, false); Box(R, "Acrotère", new Vector3(0, ey + 0.94f + 2.62f, -Dp / 2f - 0.6f), new Vector3(0.42f, 0.66f, 0.42f), Gold, false);
            }
            Text(R, "PANTHÉON DES LÉGENDES", new Vector3(0, ey + 0.32f, -Dp / 2f - 0.22f), 0.05f, new Color(0.55f, 0.4f, 0.1f));
            Text(R, "★", new Vector3(0, ey + 1.6f, -Dp / 2f - 0.52f), 0.09f, new Color(1f, 0.78f, 0.3f));
            // braseros de part et d'autre de l'entrée
            Brazier(R, new Vector3(-2.2f, 0f, -Dp / 2f - 1.6f));
            Brazier(R, new Vector3(2.2f, 0f, -Dp / 2f - 1.6f));
            // podium or / argent / bronze
            var pedestals = new[] { (x: 0f, h: 1.6f, m: Gold, c: new Color(1f, 0.8f, 0.3f)), (x: -3.4f, h: 1.15f, m: Silver, c: new Color(0.85f, 0.88f, 0.95f)), (x: 3.4f, h: 0.8f, m: Bronze, c: new Color(0.95f, 0.6f, 0.35f)) };
            for (int i = 0; i < 3; i++)
            {
                var p = pedestals[i];
                float pz = 1.2f;
                Box(R, "Socle " + (i + 1), new Vector3(p.x, cy + p.h / 2f, pz), new Vector3(1.6f, p.h, 1.2f), Marble);
                Box(R, "Liseré " + (i + 1), new Vector3(p.x, cy + p.h - 0.05f, pz - 0.61f), new Vector3(1.62f, 0.08f, 0.02f), p.m, false);
                Text(R, (i + 1).ToString(), new Vector3(p.x, cy + (p.h - 0.45f) * 0.5f, pz - 0.62f), 0.045f, p.c);
                // grand portrait encadré
                var frame = Box(R, "Cadre " + (i + 1), new Vector3(p.x, cy + p.h + 1.15f, pz + 0.1f), new Vector3(1.75f, 1.75f, 0.12f), p.m, false);
                var photo = Plane(R, "Portrait " + (i + 1), new Vector3(p.x, cy + p.h + 1.15f, pz + 0.02f), new Vector2(1.5f, 1.5f), LiveAvatars.Generated(new Viewer("?", "vide" + i, "")));
                Box(R, "Plaque", new Vector3(p.x, cy + p.h - 0.24f, pz - 0.61f), new Vector3(1.5f, 0.38f, 0.03f), Plaque, false);
                var name = Text(R, "", new Vector3(p.x, cy + p.h - 0.17f, pz - 0.635f), 0.022f, new Color(1f, 0.88f, 0.58f));
                var info = Text(R, "", new Vector3(p.x, cy + p.h - 0.34f, pz - 0.635f), 0.012f, new Color(0.94f, 0.90f, 0.82f));
                _podium.Add((photo, name, info));
                // projecteur
                var lg = new GameObject("Projecteur " + (i + 1)).AddComponent<Light>();
                lg.transform.SetParent(R, false);
                lg.transform.localPosition = new Vector3(p.x, cy + ColH - 0.5f, pz - 2.2f);
                lg.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -(ColH - p.h - 1.6f), 2.3f));
                lg.type = LightType.Spot; lg.spotAngle = 38f; lg.range = 9f; lg.intensity = i == 0 ? 3.2f : 2.2f; lg.color = new Color(1f, 0.93f, 0.8f); lg.shadows = LightShadows.None;
            }
            // couronne au-dessus du n°1
            _crown = new GameObject("Couronne").transform;
            _crown.SetParent(R, false);
            _crown.localPosition = new Vector3(0f, cy + 1.6f + 2.35f, 1.3f);
            Box(_crown, "Anneau", Vector3.zero, new Vector3(0.7f, 0.14f, 0.7f), Gold, false);
            for (int k = 0; k < 6; k++)
            {
                var pt = Box(_crown, "Pointe", Quaternion.Euler(0, k * 60f, 0) * new Vector3(0, 0.17f, 0.3f), new Vector3(0.1f, 0.22f, 0.1f), Gold, false);
                pt.transform.localRotation = Quaternion.Euler(0, k * 60f, 45f);
            }
            var gem = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(gem.GetComponent<Collider>());
            gem.transform.SetParent(_crown, false); gem.transform.localPosition = new Vector3(0, 0.05f, -0.36f); gem.transform.localScale = Vector3.one * 0.11f;
            gem.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.85f, 0.05f, 0.15f), 0.95f);
            // mur des légendes : 12 portraits (n°4 à 15) en 2 rangées
            for (int i = 0; i < 12; i++)
            {
                int col = i % 6, row = i / 6;
                float x = Mathf.Lerp(-Wd / 2f + 2.2f, Wd / 2f - 2.2f, col / 5f);
                float y = cy + ColH - 1.3f - row * 1.85f;
                float z = Dp / 2f - 0.86f;
                var frame = Box(R, "Cadre légende", new Vector3(x, y, z + 0.02f), new Vector3(1.12f, 1.42f, 0.06f), Gold, false);
                var photo = Plane(R, "Légende", new Vector3(x, y + 0.13f, z - 0.02f), new Vector2(0.9f, 0.9f), LiveAvatars.Generated(new Viewer("?", "w" + i, "")));
                Box(R, "Plaque", new Vector3(x, y - 0.51f, z - 0.02f), new Vector3(1.04f, 0.33f, 0.04f), Plaque, false);
                var name = Text(R, "", new Vector3(x, y - 0.435f, z - 0.05f), 0.0135f, new Color(1f, 0.86f, 0.52f));
                var info = Text(R, "", new Vector3(x, y - 0.585f, z - 0.05f), 0.0092f, new Color(0.92f, 0.88f, 0.80f));
                _wall.Add((photo, name, info, frame));
            }
            Text(R, "MUR DES LÉGENDES", new Vector3(0, cy + ColH - 0.25f, Dp / 2f - 0.88f), 0.03f, new Color(0.55f, 0.4f, 0.1f));
            // héros du jour : stèle à droite de l'entrée
            var stele = new GameObject("Héros du jour").transform;
            stele.SetParent(R, false);
            stele.localPosition = new Vector3(Wd / 2f + 2.6f, 0f, -Dp / 2f - 0.5f);
            Box(stele, "Stèle", new Vector3(0, 1.3f, 0), new Vector3(2.3f, 2.6f, 0.3f), Marble);
            Box(stele, "Socle", new Vector3(0, 0.1f, 0), new Vector3(2.6f, 0.2f, 0.6f), MarbleDark);
            Text(stele, "HÉROS DU LIVE", new Vector3(0, 2.35f, -0.17f), 0.02f, new Color(0.55f, 0.4f, 0.1f));
            for (int i = 0; i < 3; i++)
            {
                float y = 1.9f - i * 0.6f;
                var ph = Plane(stele, "Héros", new Vector3(-0.8f, y, -0.16f), new Vector2(0.46f, 0.46f), LiveAvatars.Generated(new Viewer("?", "t" + i, "")));
                var nm = Text(stele, "", new Vector3(0.2f, y, -0.17f), 0.014f, new Color(0.25f, 0.18f, 0.08f));
                _today.Add((ph, nm));
            }
            // Allée d'honneur (à gauche de l'entrée) : les meilleurs dans d'autres domaines
            var honors = new (string title, Func<Legend, int> key, string unit, Material m)[]
            {
                ("ROI DES LIKES", l => l.likes, "likes", Gold),
                ("LE PLUS FIDÈLE", l => l.lives, "lives", Silver),
                ("LE PLUS BAVARD", l => l.comments, "messages", Bronze),
                ("AMBASSADEUR", l => l.follows * 10 + l.gifts, "cadeaux", Silver),
            };
            for (int i = 0; i < honors.Length; i++)
            {
                var h = honors[i];
                var st = new GameObject("Honneur " + h.title).transform;
                st.SetParent(R, false);
                st.localPosition = new Vector3(-Wd / 2f - 2.4f - (i % 2) * 2.8f, 0f, -Dp / 2f + 1.5f + (i / 2) * 4.2f);
                st.localRotation = Quaternion.Euler(0f, -35f, 0f);
                Box(st, "Socle", new Vector3(0, 0.45f, 0), new Vector3(1.2f, 0.9f, 1.2f), Marble);
                Box(st, "Plinthe", new Vector3(0, 0.05f, 0), new Vector3(1.5f, 0.1f, 1.5f), MarbleDark);
                // buste : pilier + médaillon-portrait encadré de métal
                Box(st, "Pilier", new Vector3(0, 1.35f, 0), new Vector3(0.35f, 0.9f, 0.35f), MarbleDark);
                Box(st, "Médaillon", new Vector3(0, 2.2f, 0.02f), new Vector3(1.05f, 1.05f, 0.1f), h.m, false);
                var ph = Plane(st, "Portrait", new Vector3(0, 2.2f, -0.04f), new Vector2(0.88f, 0.88f), LiveAvatars.Generated(new Viewer("?", "h" + i, "")));
                Text(st, h.title, new Vector3(0, 0.72f, -0.61f), 0.012f, new Color(0.5f, 0.38f, 0.1f));
                var nm = Text(st, "", new Vector3(0, 0.42f, -0.61f), 0.011f, new Color(0.22f, 0.17f, 0.1f));
                _honors.Add((ph, nm, h.key, h.unit));
            }
            _shownVersion = -1;
        }

        // ───────── mise à jour des portraits ─────────
        void Refresh()
        {
            if (_root == null) return;
            var top = Top(15);
            for (int i = 0; i < _podium.Count; i++)
            {
                var slot = _podium[i];
                if (i < top.Count)
                {
                    var l = top[i];
                    var v = new Viewer(l.name, l.id, l.av);
                    var ph = slot.photo;
                    ph.sharedMaterial = LiveAvatars.Get(v, m => { if (ph != null) ph.sharedMaterial = m; });
                    slot.name.text = Short(l.name, 16);
                    slot.info.text = (ShowCoins ? l.coins.ToString("N0").Replace("\u00a0", " ") + " pièces · " : "") + l.gifts + " cadeaux";
                }
                else { slot.name.text = "Place libre"; slot.info.text = "offre un cadeau !"; }
            }
            if (_crown != null) _crown.gameObject.SetActive(top.Count > 0);
            for (int i = 0; i < _wall.Count; i++)
            {
                var slot = _wall[i];
                int k = i + 3;
                bool on = k < top.Count;
                slot.photo.gameObject.SetActive(on);
                slot.name.text = on ? (k + 1) + ". " + Short(top[k].name, 14) : "";
                slot.info.text = on ? (ShowCoins ? top[k].coins + " pièces · " : "") + top[k].gifts + " cadeaux" : "";
                if (!on) continue;
                var v = new Viewer(top[k].name, top[k].id, top[k].av);
                var ph = slot.photo;
                ph.sharedMaterial = LiveAvatars.Get(v, m => { if (ph != null) ph.sharedMaterial = m; });
            }
            foreach (var h in _honors)
            {
                var best = BestBy(h.key);
                h.photo.gameObject.SetActive(best != null);
                h.name.text = best != null ? Short(best.name, 14) + "\n" + h.key(best) + " " + h.unit : "à conquérir !";
                if (best == null) continue;
                var ph = h.photo;
                ph.sharedMaterial = LiveAvatars.Get(new Viewer(best.name, best.id, best.av), m => { if (ph != null) ph.sharedMaterial = m; });
            }
            var today = LiveStats.Top(3);
            for (int i = 0; i < _today.Count; i++)
            {
                var slot = _today[i];
                bool on = i < today.Count && today[i].Gifts + today[i].Likes + today[i].Comments > 0;
                slot.photo.gameObject.SetActive(on);
                slot.name.text = on ? Short(today[i].V.Name, 14) + "\n★ " + today[i].Gifts + "  ♥ " + today[i].Likes : (i == 0 ? "En attente…" : "");
                if (!on) continue;
                var ph = slot.photo;
                ph.sharedMaterial = LiveAvatars.Get(today[i].V, m => { if (ph != null) ph.sharedMaterial = m; });
            }
        }

        static string Short(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length > n ? s.Substring(0, n - 1) + "…" : s;
    }
}
