using System.Collections.Generic;
using BlockForge.Cosmos;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// L'espace autour du monde, sur toutes les maps : la planète sur laquelle on se trouve (une vraie sphère sous le
    /// terrain, dont l'horizon s'arrondit quand on monte) et toutes les autres planètes du système, à leur vraie place,
    /// vers lesquelles on peut voler.
    /// </summary>
    public sealed class PlanetView : MonoBehaviour
    {
        /// <summary>Rayon de la planète du joueur (plus petite sous la Tour du ciel, pour voir sa courbure depuis le sommet).</summary>
        public static float Radius { get; private set; } = 6000f;
        /// <summary>Niveau du sol au sommet de la planète.</summary>
        public static float Base { get; private set; } = 20f;
        public static Vector3 Center => new Vector3(VoxelWorld.SizeX / 2f, Base - Radius, VoxelWorld.SizeZ / 2f);

        public sealed class Body { public PlanetDef Def; public Transform T; public Vector3 Pos; public float R; public Renderer Atmo; public Renderer Surface; }
        public static readonly List<Body> Bodies = new List<Body>();
        static PlanetView _inst;
        static Mesh _sphere, _sphereLow, _ring;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { VoxelWorld.WorldReady -= Build; VoxelWorld.WorldReady += Build; }

        /// <summary>Passe du repère du système solaire au repère du monde actuel (la planète du joueur est dessous, les autres au-dessus).</summary>
        public static Vector3 ToWorld(PlanetDef here, Vector3 sysPos)
        {
            var inward = here.Pos.sqrMagnitude > 1f ? -here.Pos.normalized : Vector3.up;
            return Center + Quaternion.FromToRotation(inward, Vector3.up) * (sysPos - here.Pos);
        }

        /// <summary>
        /// Hauteur « comme au-dessus de la map » d'un point quelconque : distance réelle à la surface de la planète, même de
        /// l'autre côté du globe (même courbure que les terres lointaines).
        /// </summary>
        public static float TrueY(Vector3 p)
        {
            var c = new Vector3(Mathf.Clamp(p.x, 0f, VoxelWorld.SizeX), Base - Radius, Mathf.Clamp(p.z, 0f, VoxelWorld.SizeZ));
            return Base + (p - c).magnitude - Radius;
        }
        /// <summary>Distance horizontale à la zone en blocs.</summary>
        public static float FlatOut(Vector3 p) { float x = p.x - Mathf.Clamp(p.x, 0f, VoxelWorld.SizeX), z = p.z - Mathf.Clamp(p.z, 0f, VoxelWorld.SizeZ); return Mathf.Sqrt(x * x + z * z); }
        /// <summary>La planète sous les pieds du joueur.</summary>
        public static Body Ours => _inst != null ? _inst._home : null;

        static void Build()
        {
            if (_inst != null) Destroy(_inst.gameObject);
            _inst = null; Bodies.Clear();
            var w = VoxelWorld.Instance;
            if (w == null) return;
            int map = w.CurrentMap;
            Radius = map == 2 ? 1500f : 6000f;
            Base = w.IsModelMap ? 1f : 20f;
            var go = new GameObject("Cosmos");
            _inst = go.AddComponent<PlanetView>();
            if (_sphere == null) { _sphere = Sphere(160, 80); _sphereLow = Sphere(72, 36); }
            var here = StarSystem.Here;
            var sys = StarSystem.Current;

            // La planète du joueur
            float drop = map == 2 ? 3f : 13f;
            _inst._home = MakeBody(go.transform, here, Center - Vector3.up * drop, Radius, true);
            Orient(_inst._home.T, here);
            // Les autres
            var from = here; // position dans le système
            if (here.Home && sys.Id != 0) from = sys.Planets[0];   // (on ne devrait pas arriver ici : la Terre est dans le système 0)
            foreach (var p in sys.Planets)
            {
                if (p == here || (p.Home && here.Home)) continue;
                var b = MakeBody(go.transform, p, ToWorld(from, p.Pos), p.VisR, false);
                b.T.localRotation = Quaternion.Euler(p.Tilt, p.Spin, p.Tilt * 0.4f);
                Bodies.Add(b);
            }
        }
        Body _home;

        /// <summary>Terre : on place sous le joueur un continent (ou l'océan pour l'île tropicale), jamais un pôle.</summary>
        static void Orient(Transform t, PlanetDef p)
        {
            var w = VoxelWorld.Instance;
            // direction (repère de la texture) à amener vers le haut
            Vector3 d = p.Home ? (w.CurrentMap == VoxelWorld.IslandMap ? Dir(0.405f, 0.56f) : w.CurrentMap == CityBuilder.Map ? Dir(0.545f, 0.46f) : Dir(0.52f, 0.62f))
                               : Dir(Mathf.Repeat(0.2f + Settings.SiteX * 0.00013f, 1f), 0.5f + Mathf.Clamp(Settings.SiteZ * 0.00005f, -0.22f, 0.22f));
            t.rotation = Quaternion.FromToRotation(d, Vector3.up);
        }

        static Vector3 Dir(float u, float v)
        {
            float lon = u * 2f * Mathf.PI, lat = Mathf.PI * (v - 0.5f);
            return new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
        }

        static Body MakeBody(Transform parent, PlanetDef p, Vector3 pos, float r, bool home)
        {
            var root = new GameObject(p.Name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            var b = new Body { Def = p, T = root, Pos = pos, R = r };
            var mesh = home ? _sphere : _sphereLow;
            var mat = Mats.Own("BF_Planet");
            if (mat != null)
            {
                mat.SetTexture("_BaseMap", Mats.Tex(p.Map));
                if (p.Clouds > 0.01f) mat.SetTexture("_CloudMap", Mats.Tex("EarthClouds"));
                mat.SetColor("_ColA", p.ColA); mat.SetColor("_ColB", p.ColB); mat.SetColor("_ColC", p.ColC); mat.SetColor("_SeaCol", p.Sea); mat.SetColor("_CloudCol", p.CloudCol);
                var at = p.Atmo; at.a = p.AtmoK; mat.SetColor("_Atmo", at);
                mat.SetVector("_K", new Vector4(p.Palette ? 1f : 0f, p.SeaT, p.Clouds, p.Lava));
                mat.SetVector("_K2", new Vector4(p.Home ? 1f : 0f, home ? 1f : 0f, p.Type == PlanetType.Gazeuse ? 0.02f : 0.35f * r / 1000f, StarSystem.Here.Home ? 0f : 0.55f));
            }
            else
            {
                mat = new Material(Mats.Lit(Color.white, 0.2f));
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", Mats.Tex(p.Map));
            }
            b.Surface = Part(root, "Surface", mesh, r, mat);
            if (p.AtmoK > 0.05f)
            {
                var am = Mats.Own("BF_Atmo");
                if (am != null)
                {
                    float ra = home ? 1.05f : 1.075f;
                    var at = p.Atmo; at.a = p.AtmoK * (home ? 1.15f : 1f); am.SetColor("_Atmo", at);
                    am.SetFloat("_R", 1f / ra); am.SetFloat("_IsHome", home ? 1f : 0f);
                    b.Atmo = Part(root, "Atmosphère", mesh, r * ra, am);
                }
            }
            if (p.Ring && !home)
            {
                if (_ring == null) _ring = RingMesh();
                var rm = Mats.Fx(false, RingTex(), false);
                rm.SetColor("_BaseColor", p.RingCol);
                rm.renderQueue = 2990;
                var ring = Part(root, "Anneaux", _ring, r, rm).transform;
                ring.localRotation = Quaternion.Euler(18f, 0f, 12f);
            }
            return b;
        }

        static Renderer Part(Transform root, string name, Mesh mesh, float scale, Material m)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            g.transform.localScale = Vector3.one * scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        static readonly int IdSink = Shader.PropertyToID("_BF_LandSink");
        void Update()
        {
            float space = EnvironmentController.Space;
            var rg = Player.VRRig.Instance; float ty = rg != null ? TrueY(rg.Head.position) : 0f; var m0 = VoxelWorld.Instance != null ? VoxelWorld.Instance.CurrentMap : 0;
            Shader.SetGlobalFloat(IdSink, m0 == 2 ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(260f, 620f, ty)) : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(750f, 1900f, ty)));
            bool alien = !StarSystem.Here.Home;
            // depuis une planète, les autres se voient déjà dans le ciel ; depuis la Terre, seulement en altitude
            bool others = space > 0.01f || alien;
            foreach (var b in Bodies) if (b.T.gameObject.activeSelf != others) b.T.gameObject.SetActive(others);
            var rig = Player.VRRig.Instance;
            bool home = space > 0.004f || (rig != null && TrueY(rig.Head.position) > Base + 90f);
            if (_home != null && _home.T.gameObject.activeSelf != home) _home.T.gameObject.SetActive(home);
        }

        /// <summary>Planète la plus proche (distance à sa surface) ; null si aucune.</summary>
        public static Body Nearest(Vector3 p, out float dist)
        {
            Body best = null; dist = float.MaxValue;
            foreach (var b in Bodies) { float d = (b.Pos - p).magnitude - b.R; if (d < dist) { dist = d; best = b; } }
            return best;
        }

        // ───────── Maillages ─────────
        /// <summary>Sphère UV : u = longitude, v = latitude.</summary>
        static Mesh Sphere(int seg, int rings)
        {
            int n = (seg + 1) * (rings + 1);
            var v = new Vector3[n]; var uv = new Vector2[n]; var nr = new Vector3[n];
            int k = 0;
            for (int r = 0; r <= rings; r++)
            {
                float lat = Mathf.PI * (r / (float)rings - 0.5f);
                for (int s = 0; s <= seg; s++)
                {
                    float lon = 2f * Mathf.PI * s / seg;
                    var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    v[k] = d; nr[k] = d; uv[k] = new Vector2(s / (float)seg, r / (float)rings);
                    k++;
                }
            }
            var t = new int[seg * rings * 6];
            int q = 0;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = r * (seg + 1) + s, b = a + seg + 1;
                    t[q++] = a; t[q++] = b; t[q++] = a + 1;
                    t[q++] = a + 1; t[q++] = b; t[q++] = b + 1;
                }
            var m = new Mesh { name = "Sphere", indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.vertices = v; m.normals = nr; m.uv = uv; m.triangles = t;
            m.RecalculateBounds();
            return m;
        }

        static Mesh RingMesh()
        {
            const int seg = 128;
            var v = new Vector3[(seg + 1) * 2]; var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[seg * 6];
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2f / seg; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[s * 2] = d * 1.35f; v[s * 2 + 1] = d * 2.35f; uv[s * 2] = new Vector2(0f, 0.5f); uv[s * 2 + 1] = new Vector2(1f, 0.5f); c[s * 2] = c[s * 2 + 1] = Color.white;
            }
            for (int s = 0; s < seg; s++) { int k = s * 2, q = s * 6; t[q] = k; t[q + 1] = k + 2; t[q + 2] = k + 1; t[q + 3] = k + 1; t[q + 4] = k + 2; t[q + 5] = k + 3; }
            var m = new Mesh { name = "Anneau" }; m.vertices = v; m.uv = uv; m.colors = c; m.triangles = t; m.RecalculateBounds(); return m;
        }

        static Texture2D _ringTex;
        static Texture2D RingTex()
        {
            if (_ringTex != null) return _ringTex;
            const int N = 512;
            _ringTex = new Texture2D(N, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Anneaux" };
            var px = new Color[N * 2];
            for (int i = 0; i < N; i++)
            {
                float x = i / (float)N;
                float a = Mathf.PerlinNoise(x * 9f + 3f, 0.5f) * 0.6f + Mathf.PerlinNoise(x * 41f, 7.5f) * 0.5f + Mathf.PerlinNoise(x * 140f, 3.5f) * 0.25f - 0.28f;
                if (x > 0.52f && x < 0.58f) a *= 0.08f;                         // division
                a *= Mathf.Clamp01(x * 14f) * Mathf.Clamp01((1f - x) * 9f);
                float v = 0.75f + 0.35f * Mathf.PerlinNoise(x * 27f, 11f);
                px[i] = px[N + i] = new Color(v, v * 0.97f, v * 0.93f, Mathf.Clamp01(a * 1.3f));
            }
            _ringTex.SetPixels(px); _ringTex.Apply(true, true);
            return _ringTex;
        }
    }
}
