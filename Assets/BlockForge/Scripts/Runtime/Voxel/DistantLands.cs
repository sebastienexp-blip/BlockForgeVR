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
        const int Rings = 66;
        const float Sea = VoxelWorld.SeaLevel + 0.88f;      // même niveau que l'eau en blocs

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

            // Lissage là où la grille est large : pas de pics pointus au loin
            for (int pass = 0; pass < 2; pass++)
            {
                var src = (float[,])hgt.Clone();
                for (int i = 1; i < nx - 1; i++)
                    for (int j = 1; j < nz - 1; j++)
                    {
                        float ex = Mathf.Max(-xs[i], xs[i] - VoxelWorld.SizeX, 0f), ez = Mathf.Max(-zs[j], zs[j] - VoxelWorld.SizeZ, 0f), k = Mathf.Clamp01((Mathf.Max(ex, ez) - 60f) / 240f) * 0.75f;
                        if (k <= 0f) continue;
                        float m = (src[i - 1, j] + src[i + 1, j] + src[i, j - 1] + src[i, j + 1]) * 0.17f + (src[i - 1, j - 1] + src[i + 1, j + 1] + src[i - 1, j + 1] + src[i + 1, j - 1]) * 0.08f;
                        hgt[i, j] = Mathf.Lerp(src[i, j], m, k);
                    }
            }
            bool sea = HasSea = map == 0 || map == VoxelWorld.IslandMap || map == VoxelWorld.HouseMap || (planet && pd.Liquid != Liquid.Aucun);

            // Maillage lisse partagé : position enroulée sur la planète, normale du relief, coordonnées d'origine pour le shader
            var verts = new Vector3[nx * nz]; var norms = new Vector3[nx * nz]; var uv0 = new Vector2[nx * nz]; var uv1 = new Vector2[nx * nz]; var ok = new bool[nx * nz]; var tris = new List<int>((nx - 1) * (nz - 1) * 6);
            var wv = new List<Vector3>(); var wt = new List<int>(); var wc = new List<Color32>(); var wn = new List<Vector3>();
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    int k = i * nz + j; var q = new Vector3(xs[i], hgt[i, j], zs[j]); uv0[k] = new Vector2(q.x, q.z); uv1[k] = new Vector2(q.y, 0f);
                    int i0 = Mathf.Max(0, i - 1), i1 = Mathf.Min(nx - 1, i + 1), j0 = Mathf.Max(0, j - 1), j1 = Mathf.Min(nz - 1, j + 1);
                    var n = new Vector3(-(hgt[i1, j] - hgt[i0, j]) / (xs[i1] - xs[i0]), 1f, -(hgt[i, j1] - hgt[i, j0]) / (zs[j1] - zs[j0])).normalized;
                    ok[k] = Wrap(ref q); verts[k] = q;
                    norms[k] = Quaternion.FromToRotation(Vector3.up, UpAt(xs[i], zs[j])) * n;
                }
            for (int i = 0; i < nx - 1; i++)
                for (int j = 0; j < nz - 1; j++)
                {
                    // Les cases qui sont dans le monde en cubes sont laissées vides
                    if (xs[i] >= 0 && xs[i + 1] <= VoxelWorld.SizeX && zs[j] >= 0 && zs[j + 1] <= VoxelWorld.SizeZ) continue;
                    int a = i * nz + j, b = a + nz, c = b + 1, d = a + 1;
                    if (!ok[a] || !ok[b] || !ok[c] || !ok[d]) continue;
                    // diagonale la plus courte en hauteur : crêtes propres
                    if (Mathf.Abs(hgt[i, j] - hgt[i + 1, j + 1]) < Mathf.Abs(hgt[i + 1, j] - hgt[i, j + 1])) { tris.Add(a); tris.Add(d); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(b); }
                    else { tris.Add(a); tris.Add(d); tris.Add(b); tris.Add(b); tris.Add(d); tris.Add(c); }
                    float low = Mathf.Min(Mathf.Min(hgt[i, j], hgt[i + 1, j]), Mathf.Min(hgt[i, j + 1], hgt[i + 1, j + 1]));
                    if (sea && low < Sea)
                    {
                        int k = wv.Count;
                        for (int q = 0; q < 4; q++)
                        {
                            int ii = q == 2 || q == 3 ? i + 1 : i, jj = q == 1 || q == 2 ? j + 1 : j; var s0 = new Vector3(xs[ii], Sea, zs[jj]); Wrap(ref s0); wv.Add(s0); wn.Add(UpAt(xs[ii], zs[jj]));
                            float dep = Mathf.Clamp(Sea - hgt[ii, jj], 0f, 10f); wc.Add(new Color32((byte)(dep < 0.35f ? 200 : 0), 255, (byte)Mathf.Clamp(dep * 25f, 0f, 250f), 255));
                        }
                        wt.Add(k); wt.Add(k + 1); wt.Add(k + 2); wt.Add(k); wt.Add(k + 2); wt.Add(k + 3);
                    }
                }
            var mesh = new Mesh { name = "Terres", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uv0; mesh.uv2 = uv1; mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.layer = Layers.World;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;   // on peut y marcher et s'y poser
            var mr = go.AddComponent<MeshRenderer>();
            var mat = Mats.Own("BF_Land") ?? new Material(Mats.Lit(new Color(0.36f, 0.46f, 0.22f), 0.05f));
            if (planet)
            {
                mat.SetColor("_ColGrass", pd.FarGround); mat.SetColor("_ColGrass2", Color.Lerp(pd.FarGround, pd.FarRock, 0.3f)); mat.SetColor("_ColForest", pd.FarForest); mat.SetColor("_ColRock", pd.FarRock); mat.SetColor("_ColPeak", pd.FarPeak);
                mat.SetColor("_ColBeach", Blocks.Get(Blocks.Find(pd.Beach)).Debris * 0.95f); mat.SetVector("_L", new Vector4(pd.Liquid == Liquid.Aucun ? -50f : Sea, 72f, 96f, pd.PlantCount > 0 ? 1f : 0f));
            }
            else mat.SetVector("_L", new Vector4(Sea, map == VoxelWorld.IslandMap ? 60f : 78f, 122f, 1f));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (wv.Count > 0)
            {
                var water = new GameObject("MerLointaine");
                water.transform.SetParent(go.transform, false);
                var wm = new Mesh { name = "Mer", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                wm.SetVertices(wv); wm.SetNormals(wn); wm.SetColors(wc); wm.SetTriangles(wt, 0); wm.RecalculateBounds();
                water.AddComponent<MeshFilter>().sharedMesh = wm;
                var wr = water.AddComponent<MeshRenderer>();
                // la même eau que tout près : mêmes vagues, mêmes reflets, aucune ligne de séparation
                wr.sharedMaterial = !planet || pd.Liquid == Liquid.Eau || pd.Liquid == Liquid.Acide ? Mats.Water() : SeaMat(pd);
                wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Verticale locale d'un point du paysage (il épouse la courbure de la planète).</summary>
        static Vector3 UpAt(float x, float z)
        {
            var off = new Vector3(x - Mathf.Clamp(x, 0f, VoxelWorld.SizeX), 0f, z - Mathf.Clamp(z, 0f, VoxelWorld.SizeZ)); float e = off.magnitude; if (e < 0.001f) return Vector3.up;
            float th = e / PlanetView.Radius; return off / e * Mathf.Sin(th) + Vector3.up * Mathf.Cos(th);
        }

        /// <summary>Cache ou montre le paysage lointain (quand on est dans la maison).</summary>
        /// <summary>Une mer entoure la zone en blocs.</summary>
        public static bool HasSea { get; private set; }
        public static void Show(bool on) { if (_inst != null) foreach (var r in _inst.GetComponentsInChildren<Renderer>(true)) r.enabled = on; }
        static PlanetDef _planet;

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

        /// <summary>Hauteur du vrai sol au bord de la map (sans les arbres).</summary>
        static int Edge(VoxelWorld w, int x, int z)
        {
            int y = w.SurfaceY(x, z);
            while (y > 2) { var b = w.Get(x, y - 1, z); if (b != Block.Air && !Blocks.IsLeaves(b) && !Blocks.Get(b).Name.StartsWith("Bois") && b != Block.Log) break; y--; }
            return y;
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
            float edge = Edge(w, cx, cz);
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
