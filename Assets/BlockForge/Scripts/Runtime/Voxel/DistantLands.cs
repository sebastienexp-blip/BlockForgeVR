using System.Collections.Generic;
using BlockForge.Cosmos;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Terres lointaines : un vrai paysage en 3D (collines, forêts, montagnes enneigées, lacs et mer) qui prolonge
    /// le monde en cubes jusqu'à 3 km dans toutes les directions. Au bord de la carte, il reprend exactement la
    /// hauteur des blocs, puis s'éloigne en relief de plus en plus grand. Comme c'est du relief et pas une image,
    /// il reste cohérent quand on monte : depuis le haut de la Tour du ciel on le voit d'en haut, et il se fond
    /// dans le bleu de la planète vue de l'espace. Décor uniquement : on ne peut pas y marcher (le bord du monde
    /// reste la limite de jeu).
    /// </summary>
    public sealed class DistantLands : MonoBehaviour
    {
        static DistantLands _inst;
        const float Reach = 3000f;
        const int Rings = 46;
        const float Sea = 17.85f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook() { VoxelWorld.WorldReady -= Build; VoxelWorld.WorldReady += Build; }

        static float[] Lines(int size)
        {
            var l = new List<float>();
            for (int k = Rings; k >= 1; k--) l.Add(-(1.5f * k + Reach * Mathf.Pow(k / (float)Rings, 2.4f)));
            for (int v = 0; v <= size; v += 8) l.Add(v);
            if (l[l.Count - 1] != size) l.Add(size);
            for (int k = 1; k <= Rings; k++) l.Add(size + 1.5f * k + Reach * Mathf.Pow(k / (float)Rings, 2.4f));
            return l.ToArray();
        }

        static void Build()
        {
            if (_inst != null) Destroy(_inst.gameObject);
            var w = VoxelWorld.Instance;
            if (w == null || w.IsModelMap) return; // la ville importée a déjà son horizon (mer, collines)
            var go = new GameObject("TerresLointaines");
            _inst = go.AddComponent<DistantLands>();
            int map = w.CurrentMap;
            int seed = w.Seed;
            var pd = StarSystem.Here;
            if (map == VoxelWorld.PlanetMap && pd.Type == PlanetType.Gazeuse) { Destroy(go); _inst = null; return; }   // pas de sol : des îles dans les nuages
            bool planet = map == VoxelWorld.PlanetMap;
            _planet = planet ? pd : null;
            var xs = Lines(VoxelWorld.SizeX);
            var zs = Lines(VoxelWorld.SizeZ);
            int nx = xs.Length, nz = zs.Length;
            var hgt = new float[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    hgt[i, j] = Height(w, xs[i], zs[j], map, seed);

            // Palette de couleurs (texture 8×8) : chaque triangle prend une case → relief à facettes, éclairé normalement
            var pal = new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "PaletteTerres" };
            var cols = new Color[64];
            var rng = new System.Random(seed);
            Color[] bases =
            {
                new Color(0.36f, 0.58f, 0.22f), new Color(0.3f, 0.52f, 0.2f),   // herbe
                new Color(0.17f, 0.36f, 0.14f), new Color(0.13f, 0.3f, 0.12f),  // forêt
                new Color(0.5f, 0.48f, 0.45f), new Color(0.42f, 0.41f, 0.4f),   // roche
                new Color(0.93f, 0.94f, 0.97f), new Color(0.82f, 0.78f, 0.6f),  // neige, sable
            };
            if (planet)
                bases = new[] { pd.FarGround, pd.FarGround * 0.9f, pd.FarForest, pd.FarForest * 0.85f, pd.FarRock, pd.FarRock * 0.85f, pd.FarPeak, Blocks.Get(Blocks.Find(pd.Beach)).Debris * 0.95f };
            for (int r = 0; r < 8; r++)
                for (int c = 0; c < 8; c++)
                {
                    float v = 0.9f + (float)rng.NextDouble() * 0.2f;
                    var b = bases[r]; b.r *= v; b.g *= v; b.b *= v; b.a = 1f;
                    cols[r * 8 + c] = b;
                }
            pal.SetPixels(cols); pal.Apply(false, false);

            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var wv = new List<Vector3>(); var wt = new List<int>();
            for (int i = 0; i < nx - 1; i++)
                for (int j = 0; j < nz - 1; j++)
                {
                    // Les cases qui sont dans le monde en cubes sont laissées vides
                    bool inside = xs[i] >= 0 && xs[i + 1] <= VoxelWorld.SizeX && zs[j] >= 0 && zs[j + 1] <= VoxelWorld.SizeZ;
                    if (inside) continue;
                    var a = new Vector3(xs[i], hgt[i, j], zs[j]);
                    var b = new Vector3(xs[i + 1], hgt[i + 1, j], zs[j]);
                    var c = new Vector3(xs[i + 1], hgt[i + 1, j + 1], zs[j + 1]);
                    var d = new Vector3(xs[i], hgt[i, j + 1], zs[j + 1]);
                    Vector3 a0 = a, b0 = b, c0 = c, d0 = d; // couleurs choisies d'après le relief d'origine
                    bool deepSea = minSea(a, b, c, d) < Sea && (map == 0 || map == VoxelWorld.IslandMap || (planet && pd.Liquid != Liquid.Aucun));
                    {
                        // Map de la Tour du ciel : le paysage épouse la courbure de la planète, puis laisse place
                        // à la surface de la planète (océans, continents) vue de l'espace
                        if (!Wrap(ref a) || !Wrap(ref b) || !Wrap(ref c) || !Wrap(ref d)) continue;
                    }
                    Tri(a, d, c, a0, d0, c0, verts, uvs, tris, rng, seed);
                    Tri(a, c, b, a0, c0, b0, verts, uvs, tris, rng, seed);
                    if (deepSea)
                    {
                        int k = wv.Count;
                        var s0 = new Vector3(xs[i], Sea, zs[j]); var s1 = new Vector3(xs[i], Sea, zs[j + 1]); var s2 = new Vector3(xs[i + 1], Sea, zs[j + 1]); var s3 = new Vector3(xs[i + 1], Sea, zs[j]);
                        Wrap(ref s0); Wrap(ref s1); Wrap(ref s2); Wrap(ref s3);
                        wv.Add(s0); wv.Add(s1); wv.Add(s2); wv.Add(s3);
                        wt.Add(k); wt.Add(k + 1); wt.Add(k + 2); wt.Add(k); wt.Add(k + 2); wt.Add(k + 3);
                    }
                }
            var mesh = new Mesh { name = "Terres", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.layer = Layers.World;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;   // on peut y marcher et s'y poser
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(Mats.Lit(Color.white, 0.05f)) { name = "Terres" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", pal);
            mat.mainTexture = pal;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (wv.Count > 0)
            {
                var water = new GameObject("MerLointaine");
                water.transform.SetParent(go.transform, false);
                var wm = new Mesh { name = "Mer", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                wm.SetVertices(wv); wm.SetTriangles(wt, 0); wm.RecalculateNormals(); wm.RecalculateBounds();
                water.AddComponent<MeshFilter>().sharedMesh = wm;
                var wr = water.AddComponent<MeshRenderer>();
                wr.sharedMaterial = SeaMat(planet ? pd : null);
                wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Cache ou montre le paysage lointain (quand on est dans la maison).</summary>
        public static void Show(bool on) { if (_inst != null) foreach (var r in _inst.GetComponentsInChildren<Renderer>(true)) r.enabled = on; }
        static PlanetDef _planet;
        static float minSea(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y));

        /// <summary>Surface des mers lointaines : reflets du soleil et du ciel (ou lave, glace, acide selon la planète).</summary>
        static Material SeaMat(PlanetDef p)
        {
            if (p != null && p.Liquid == Liquid.Lave) { var lava = new Material(Mats.Unlit(new Color(0.95f, 0.35f, 0.08f))); return lava; }
            var c = p == null ? new Color(0.05f, 0.22f, 0.34f) : p.Liquid == Liquid.Glace ? Color.Lerp(p.LiquidCol, Color.white, 0.55f) : Color.Lerp(p.LiquidCol, Color.black, 0.35f);
            return new Material(Mats.Lit(c, p != null && p.Liquid == Liquid.Glace ? 0.75f : 0.9f));
        }

        /// <summary>Enroule un point du paysage sur la sphère de la planète (à partir du bord de l'île).</summary>
        static bool Wrap(ref Vector3 p)
        {
            var q = new Vector3(Mathf.Clamp(p.x, 0f, VoxelWorld.SizeX), 0f, Mathf.Clamp(p.z, 0f, VoxelWorld.SizeZ));
            var off = new Vector3(p.x - q.x, 0f, p.z - q.z);
            float e = off.magnitude;
            if (e < 0.001f) return true;
            float R = PlanetView.Radius;
            float th = e / R;
            if (th > 0.42f) return false; // au-delà : la planète elle-même
            var n = off / e;
            // Les reliefs s'aplanissent vers l'horizon pour laisser voir la courbure de la planète depuis le sommet des tours
            float rel = p.y - PlanetView.Base;
            float up = rel < 0f ? rel : rel * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.42f, th)));
            p = new Vector3(q.x, PlanetView.Base, q.z) + n * (Mathf.Sin(th) * (R + up)) + Vector3.up * ((Mathf.Cos(th) - 1f) * R + up * Mathf.Cos(th));
            return true;
        }

        static void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 a0, Vector3 b0, Vector3 c0, List<Vector3> v, List<Vector2> uv, List<int> t, System.Random rng, int seed)
        {
            var n = Vector3.Cross(b0 - a0, c0 - a0).normalized;
            float h = (a0.y + b0.y + c0.y) / 3f;
            var mid = (a0 + b0 + c0) / 3f;
            float forest = Mathf.PerlinNoise(mid.x * 0.012f + seed % 97, mid.z * 0.012f);
            int row;
            if (h < 18.4f) row = 7;                                   // plage, fond de lac
            else if (h > 92f + forest * 12f) row = 6;                 // neiges
            else if (n.y < 0.72f || h > 72f) row = 4 + (n.y < 0.55f ? 1 : 0); // roche
            else if (forest > 0.56f) row = 2 + (forest > 0.66f ? 1 : 0);      // forêts
            else row = forest > 0.45f ? 1 : 0;                        // prairies
            int col = rng.Next(8);
            var p = new Vector2((col + 0.5f) / 8f, (row + 0.5f) / 8f);
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            uv.Add(p); uv.Add(p); uv.Add(p);
            t.Add(k); t.Add(k + 1); t.Add(k + 2);
        }

        static float Fbm(float x, float z, int seed)
        {
            float s = 0f, a = 1f, f = 1f, norm = 0f;
            for (int o = 0; o < 5; o++)
            {
                s += a * Mathf.PerlinNoise(x * f + seed % 1000 * 0.37f + o * 17.3f, z * f + o * 9.1f);
                norm += a; a *= 0.5f; f *= 2.03f;
            }
            return s / norm;
        }

        /// <summary>Au bout des terres modélisées, le relief plonge sous la surface de la planète vue de l'espace.</summary>
        static float Sink(float h, float e)
        {
            float lim = PlanetView.Radius * 0.40f;
            return h - Mathf.Clamp01((e - lim * 0.86f) / (lim * 0.14f)) * (h + 30f);
        }

        /// <summary>Relief : hauteur des blocs au bord du monde, puis collines et montagnes de plus en plus grandes.</summary>
        static float Height(VoxelWorld w, float x, float z, int map, int seed)
        {
            float ex = Mathf.Max(-x, x - VoxelWorld.SizeX, 0f), ez = Mathf.Max(-z, z - VoxelWorld.SizeZ, 0f);
            float e = Mathf.Max(ex, ez);
            int cx = Mathf.Clamp(Mathf.FloorToInt(x), 0, VoxelWorld.SizeX - 1), cz = Mathf.Clamp(Mathf.FloorToInt(z), 0, VoxelWorld.SizeZ - 1);
            float edge = w.SurfaceY(cx, cz);
            if (_planet != null)
            {
                float ph = PlanetTerrain.Height(_planet, x + Settings.SiteX, z + Settings.SiteZ, e);
                float g0 = e <= 0f ? edge : Mathf.Round(ph) + 1f;
                return Sink(Mathf.Lerp(g0, ph + 0.5f, Mathf.Clamp01(e / 60f)), e);
            }
            if (map == VoxelWorld.IslandMap)
            {   // océan, avec quelques îles au loin
                float isl = Mathf.Max(0f, Mathf.PerlinNoise(x * 0.0035f + 7f, z * 0.0035f + 90f) - 0.66f) * 150f * Mathf.Clamp01((e - 180f) / 200f);
                return Mathf.Lerp(edge, 9f + isl + (Fbm(x * 0.01f, z * 0.01f, seed) - 0.5f) * 5f, Mathf.Clamp01(e / 30f));
            }
            float n = Fbm(x * 0.006f, z * 0.006f, seed);
            float amp = Mathf.Lerp(map == 0 ? 6f : 3f, 55f, Mathf.Clamp01(e / 1600f));
            float far = 20f + (n - 0.42f) * amp * 2f;
            // Chaînes de montagnes au loin
            float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.0022f + 50f, z * 0.0022f + seed % 300) * 2f - 1f);
            far += ridge * ridge * ridge * Mathf.Clamp01((e - 250f) / 900f) * 140f;
            if (map == 0) far -= Mathf.Clamp01((Mathf.PerlinNoise(x * 0.003f + 9f, z * 0.003f + 3f) - 0.62f) * 6f) * 14f; // lacs et bras de mer
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / 48f));
            float hgt = Mathf.Lerp(edge, far, t);
            // Près du bord, des paliers d'un bloc pour se raccorder aux cubes
            return Sink(Mathf.Lerp(Mathf.Round(hgt), hgt, Mathf.Clamp01(e / 70f)), e);
        }
    }
}
