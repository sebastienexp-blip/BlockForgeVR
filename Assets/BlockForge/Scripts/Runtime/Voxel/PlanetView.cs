using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// La planète (map Tour du ciel) : une vraie sphère de 1,5 km de rayon sous l'île, avec océans, continents,
    /// déserts, banquises et une couche de nuages qui tourne lentement. Les terres lointaines épousent sa courbure.
    /// Au sol on ne la remarque pas (le brouillard cache l'horizon) ; en montant, l'horizon s'arrondit et, au
    /// sommet des tours, on voit la Terre en forme de planète sous ses pieds, dans le noir de l'espace.
    /// </summary>
    public sealed class PlanetView : MonoBehaviour
    {
        public const float Radius = 1500f;
        static PlanetView _inst;
        Renderer _ground, _clouds, _atmo;
        Transform _cloudT;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { VoxelWorld.WorldReady -= Build; VoxelWorld.WorldReady += Build; }

        /// <summary>Centre de la planète (sous le milieu de l'île).</summary>
        public static Vector3 Center => new Vector3(VoxelWorld.SizeX / 2f, 20f - Radius, VoxelWorld.SizeZ / 2f);

        static void Build()
        {
            if (_inst != null) Destroy(_inst.gameObject);
            _inst = null;
            var w = VoxelWorld.Instance;
            if (w == null || w.CurrentMap != 2) return;
            var go = new GameObject("Planete");
            _inst = go.AddComponent<PlanetView>();
            go.transform.position = Center - Vector3.up * 3f; // juste sous le sol de l'île

            var mesh = Sphere(96, 48);
            var tex = Surface(512, 256, w.Seed, out var cloudTex);

            var g = new GameObject("Surface");
            g.transform.SetParent(go.transform, false);
            g.transform.localScale = Vector3.one * Radius;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            var mat = new Material(Mats.Lit(Color.white, 0.25f)) { name = "Planete" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _inst._ground = mr;

            var c = new GameObject("Nuages");
            c.transform.SetParent(go.transform, false);
            c.transform.localScale = Vector3.one * (Radius + 14f);
            c.AddComponent<MeshFilter>().sharedMesh = mesh;
            var cr = c.AddComponent<MeshRenderer>();
            var cm = new Material(Mats.Transparent(new Color(1f, 1f, 1f, 1f))) { name = "NuagesPlanete" };
            if (cm.HasProperty("_BaseMap")) cm.SetTexture("_BaseMap", cloudTex);
            cm.mainTexture = cloudTex;
            cr.sharedMaterial = cm;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cr.receiveShadows = false;
            _inst._clouds = cr;

            // Atmosphère : fine couche bleutée autour de la planète (le liseré bleu de l'horizon vu de l'espace)
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(go.transform, false);
            at.transform.localScale = Vector3.one * (Radius + 45f);
            at.AddComponent<MeshFilter>().sharedMesh = mesh;
            var ar = at.AddComponent<MeshRenderer>();
            ar.sharedMaterial = new Material(Mats.Transparent(new Color(0.45f, 0.68f, 1f, 0.16f))) { name = "Atmosphere" };
            ar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ar.receiveShadows = false;
            _inst._atmo = ar;
            _inst._cloudT = c.transform;
            _inst.Show(false);
        }

        bool _shown = true;
        void Show(bool on)
        {
            if (_shown == on) return;
            _shown = on;
            _ground.enabled = on; _clouds.enabled = on; _atmo.enabled = on;
        }

        void Update()
        {
            Show(EnvironmentController.Space > 0.02f);
            if (_shown) _cloudT.Rotate(0.3f * Time.deltaTime, 0.6f * Time.deltaTime, 0f, Space.World);
        }

        /// <summary>Sphère UV : u = longitude, v = latitude (pôles sur l'axe Y).</summary>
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
            var m = new Mesh { name = "Sphere" };
            m.vertices = v; m.normals = nr; m.uv = uv; m.triangles = t;
            m.RecalculateBounds();
            return m;
        }

        static float Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + z * 1274126177 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        /// <summary>Bruit de valeur en 3D (pas de couture sur la sphère).</summary>
        static float Noise3(Vector3 p, int seed)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float L(float a, float b, float t) => a + (b - a) * t;
            float c00 = L(Hash(x, y, z, seed), Hash(x + 1, y, z, seed), fx), c10 = L(Hash(x, y + 1, z, seed), Hash(x + 1, y + 1, z, seed), fx);
            float c01 = L(Hash(x, y, z + 1, seed), Hash(x + 1, y, z + 1, seed), fx), c11 = L(Hash(x, y + 1, z + 1, seed), Hash(x + 1, y + 1, z + 1, seed), fx);
            return L(L(c00, c10, fy), L(c01, c11, fy), fz);
        }

        static float Fbm3(Vector3 p, int seed, int oct)
        {
            float s = 0, a = 1, n = 0;
            for (int o = 0; o < oct; o++) { s += Noise3(p, seed + o * 31) * a; n += a; a *= 0.5f; p *= 2.07f; }
            return s / n;
        }

        /// <summary>Texture de la surface (océans, côtes, forêts, déserts, montagnes, banquises) et des nuages.</summary>
        static Texture2D Surface(int W, int H, int seed, out Texture2D clouds)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "SurfacePlanete" };
            clouds = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "NuagesPlanete" };
            var px = new Color32[W * H]; var cp = new Color32[W * H];
            var ocean = new Color(0.04f, 0.16f, 0.38f); var shallow = new Color(0.1f, 0.38f, 0.55f);
            var grass = new Color(0.22f, 0.45f, 0.16f); var forest = new Color(0.1f, 0.3f, 0.1f);
            var desert = new Color(0.78f, 0.68f, 0.45f); var rock = new Color(0.45f, 0.4f, 0.36f); var ice = new Color(0.92f, 0.95f, 0.98f);
            for (int j = 0; j < H; j++)
            {
                float lat = Mathf.PI * (j / (float)(H - 1) - 0.5f);
                for (int i = 0; i < W; i++)
                {
                    float lon = 2f * Mathf.PI * i / W;
                    var d = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    // L'axe des pôles est l'axe X : le dessus de la sphère (sous l'île) est sur l'équateur, en pleine terre
                    float polar = Mathf.Abs(d.x);
                    float land = Fbm3(d * 2.2f + Vector3.one * 7f, seed, 6) + Mathf.Max(0f, d.y - 0.9f) * 3f; // continent garanti sous l'île
                    float moist = Fbm3(d * 3.1f + Vector3.one * 19f, seed + 5, 4);
                    float height = land - 0.52f;
                    Color col;
                    if (height < -0.03f) col = Color.Lerp(ocean, shallow, Mathf.Clamp01((height + 0.12f) / 0.09f));
                    else if (height < 0f) col = Color.Lerp(shallow, desert, 0.6f);
                    else if (height > 0.17f) col = Color.Lerp(rock, ice, Mathf.Clamp01((height - 0.2f) / 0.06f));
                    else col = moist > 0.55f ? Color.Lerp(grass, forest, (moist - 0.55f) * 4f) : Color.Lerp(desert, grass, Mathf.Clamp01(moist / 0.55f * 1.2f - 0.1f));
                    if (polar > 0.82f - Fbm3(d * 6f, seed + 9, 3) * 0.12f) col = ice;
                    px[j * W + i] = col;
                    // Nuages : bandes tourbillonnantes, plus denses vers l'équateur et les latitudes moyennes
                    float cl = Fbm3(d * 4f + new Vector3(0, 0, Fbm3(d * 2f, seed + 77, 3) * 2f), seed + 41, 5);
                    float a = Mathf.Clamp01((cl - 0.5f) * 3.2f) * 0.9f;
                    cp[j * W + i] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(px); tex.Apply(true, true);
            clouds.SetPixels32(cp); clouds.Apply(true, true);
            return tex;
        }
    }
}
