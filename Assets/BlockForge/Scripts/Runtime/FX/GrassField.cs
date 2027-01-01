using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Prairie en 3D autour du joueur : de vraies lames d'herbe et des fleurs sur les blocs d'herbe, agitées par le vent et
    /// écartées par les pieds. Construite par carrés de 4 m qui suivent le joueur ; un carré est refait si le terrain change.
    /// </summary>
    public sealed class GrassField : MonoBehaviour
    {
        const int P = 4, Half = 3;                       // carrés de 4 blocs, 7 × 7 autour du joueur
        sealed class Patch { public int X = int.MinValue, Z; public int Hash; public Mesh Mesh; public MeshRenderer R; public bool Empty = true; }
        readonly Patch[] _p = new Patch[(Half * 2 + 1) * (Half * 2 + 1)]; Material _mat; int _scan; bool _on;
        static readonly List<Vector3> V = new List<Vector3>(4096); static readonly List<Vector4> U = new List<Vector4>(4096); static readonly List<Color> C = new List<Color>(4096); static readonly List<int> T = new List<int>(8192);
        static readonly int[] Top = new int[P * P]; readonly Vector4[] _push = new Vector4[6]; static readonly Collider[] Hits = new Collider[16];
        static readonly int IdPush = Shader.PropertyToID("_BF_Push"), IdWind = Shader.PropertyToID("_BF_Wind"); float _nextPush;

        public static void Create() { new GameObject("Prairie").AddComponent<GrassField>(); }

        void Start()
        {
            _mat = Mats.Own("BF_Grass"); if (_mat == null) { enabled = false; return; }
            for (int i = 0; i < _p.Length; i++)
            {
                var g = new GameObject("Herbe " + i); g.transform.SetParent(transform, false); var m = new Mesh { name = "Herbe" }; m.MarkDynamic(); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = true; r.enabled = false; _p[i] = new Patch { Mesh = m, R = r };
            }
            VoxelWorld.WorldReady += Reset;
        }
        void OnDestroy() => VoxelWorld.WorldReady -= Reset;
        void Reset() { foreach (var p in _p) if (p != null) { p.X = int.MinValue; p.R.enabled = false; p.Empty = true; } }

        static int Mod(int a, int n) => (a % n + n) % n;

        void Update()
        {
            var rig = VRRig.Instance; var w = VoxelWorld.Instance; if (rig == null || w == null) return; var hp = rig.Head.position;
            bool on = Settings.Grass && PerfGuard.Level < 3 && EnvironmentController.Space < 0.2f && (!w.IsHouse || House.Outside) && hp.y < VoxelWorld.Height + 24f && Cosmos.StarSystem.Here.Airless == false;
            if (on != _on) { _on = on; foreach (var p in _p) p.R.enabled = on && !p.Empty && p.X != int.MinValue; }
            if (!on) return;
            float fade = PerfGuard.Level >= 2 ? 9f : 13.5f; _mat.SetVector("_Fade", new Vector4(fade * 0.62f, fade, 0, 0));
            int cx = Mathf.FloorToInt(hp.x / P), cz = Mathf.FloorToInt(hp.z / P); int N = Half * 2 + 1, built = 0;
            // carrés manquants d'abord (les plus proches), puis vérification tournante
            for (int ring = 0; ring <= Half && built < 2; ring++)
                for (int a = -ring; a <= ring && built < 2; a++) for (int b = -ring; b <= ring && built < 2; b++)
                {
                    if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) != ring) continue; int x = cx + a, z = cz + b; var p = _p[Mod(x, N) * N + Mod(z, N)]; if (p.X == x && p.Z == z) continue; p.X = x; p.Z = z; p.Hash = 0; if (Make(w, p, hp.y)) built++;
                }
            for (int k = 0; k < 2; k++) { _scan = (_scan + 1) % _p.Length; var p = _p[_scan]; if (p.X != int.MinValue) Make(w, p, hp.y); }
            Push(rig);
        }

        /// <summary>Renvoie vrai si le maillage a été refait.</summary>
        bool Make(VoxelWorld w, Patch p, float refY)
        {
            int ox = p.X * P, oz = p.Z * P, hash = 17 + BlockLight.Version * 7919; bool any = false;
            for (int i = 0; i < P; i++) for (int j = 0; j < P; j++)
            {
                int x = ox + i, z = oz + j, y = -1; if (VoxelWorld.InBounds(x, 1, z)) { int from = Mathf.Min(VoxelWorld.Height - 2, Mathf.FloorToInt(refY) + 10), to = Mathf.Max(0, from - 34); for (int q = from; q >= to; q--) { var b = w.Get(x, q, z); if (b == Block.Air) continue; if (b == Block.Grass && w.Get(x, q + 1, z) == Block.Air) { y = q + 1; break; } if (!Blocks.IsLeaves(b)) break; } }
                Top[i * P + j] = y; hash = hash * 31 + y; if (y > 0) any = true;
            }
            if (hash == p.Hash) return false; p.Hash = hash;
            V.Clear(); U.Clear(); C.Clear(); T.Clear();
            if (any) for (int i = 0; i < P; i++) for (int j = 0; j < P; j++) if (Top[i * P + j] > 0) Cell(ox + i, oz + j, Top[i * P + j]);
            p.Empty = V.Count == 0; p.Mesh.Clear(); if (!p.Empty) { p.Mesh.SetVertices(V); p.Mesh.SetUVs(0, U); p.Mesh.SetColors(C); p.Mesh.SetTriangles(T, 0); p.Mesh.bounds = new Bounds(new Vector3(ox + P / 2f, refY, oz + P / 2f), new Vector3(P + 2f, 80f, P + 2f)); }
            p.R.enabled = _on && !p.Empty; return true;
        }

        static void Cell(int x, int z, int y)
        {
            var lw = VoxelWorld.Instance; var li = lw != null ? BlockLight.LightAt(lw, new Vector3(x + 0.5f, y + 0.3f, z + 0.5f)) : Vector3.zero; var lit = new Color(li.x, li.y, li.z, 0f);   // lueur des lampes voisines (couleur des brins : alpha 0)
            uint h = (uint)(x * 73856093 ^ z * 19349663); float R() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return (h & 0xFFFFFF) / 16777216f; } R(); R();
            float dens = Mathf.PerlinNoise(x * 0.13f + 31f, z * 0.13f + 7f); int n = 14 + Mathf.RoundToInt(dens * 15f); float tall = 0.12f + dens * 0.15f;
            for (int i = 0; i < n; i++)
            {
                float px = x + R(), pz = z + R(), a = R() * 6.2832f, hh = tall * (0.65f + R() * 0.75f), wd = 0.0075f + R() * 0.0065f, sd = R(); var s = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var f = new Vector3(-s.z, 0f, s.x) * hh * (0.12f + R() * 0.35f); var b = new Vector3(px, y - 0.01f, pz);
                int k = V.Count; void A(Vector3 p, float t) { V.Add(p); U.Add(new Vector4(t, sd, px, pz)); C.Add(lit); }
                A(b - s * wd, 0f); A(b + s * wd, 0f); A(b + f * 0.35f - s * wd * 0.8f + Vector3.up * hh * 0.55f, 0.55f); A(b + f * 0.35f + s * wd * 0.8f + Vector3.up * hh * 0.55f, 0.55f); A(b + f + Vector3.up * hh, 1f);
                T.Add(k); T.Add(k + 2); T.Add(k + 1); T.Add(k + 1); T.Add(k + 2); T.Add(k + 3); T.Add(k + 2); T.Add(k + 4); T.Add(k + 3);
            }
            // fleurs : par petits groupes
            bool home = Cosmos.StarSystem.Here.Home; float fl = Mathf.PerlinNoise(x * 0.21f + 90f, z * 0.21f + 3f); if (fl < 0.63f || R() > 0.45f) return;
            var pal = home ? new[] { new Color(0.90f, 0.86f, 0.80f), new Color(0.90f, 0.62f, 0.06f), new Color(0.62f, 0.05f, 0.05f), new Color(0.32f, 0.20f, 0.62f), new Color(0.80f, 0.30f, 0.45f) } : new[] { new Color(0.1f, 0.75f, 0.9f), new Color(0.95f, 0.5f, 0.1f), new Color(0.8f, 0.2f, 0.9f) };
            var col = pal[Mathf.FloorToInt(Mathf.PerlinNoise(x * 0.07f + 11f, z * 0.07f + 51f) * 2.2f * pal.Length) % pal.Length]; int m = 1 + Mathf.FloorToInt(R() * 2.4f);
            for (int i = 0; i < m; i++)
            {
                float px = x + 0.1f + R() * 0.8f, pz = z + 0.1f + R() * 0.8f, hh = 0.20f + R() * 0.16f, sd = R(), r = 0.032f + R() * 0.02f, a0 = R() * 6.28f; var b = new Vector3(px, y, pz); int k = V.Count; void A(Vector3 p, float t, Color c) { V.Add(p); U.Add(new Vector4(t, sd, px, pz)); C.Add(c); } var g = lit;
                A(b + Vector3.left * 0.005f, 0.2f, g); A(b + Vector3.right * 0.005f, 0.2f, g); A(b + Vector3.up * hh, 0.9f, g); T.Add(k); T.Add(k + 2); T.Add(k + 1);
                var ce = b + Vector3.up * hh; k = V.Count; var ccol = new Color(0.85f, 0.55f, 0.05f, 1f); A(ce + Vector3.up * 0.004f, 1f, ccol); var tl = new Vector3((R() - 0.5f) * 0.7f, 1f, (R() - 0.5f) * 0.7f).normalized; var q = Quaternion.FromToRotation(Vector3.up, tl);
                for (int e = 0; e < 5; e++) { float a = a0 + e * 1.2566f; var d = q * new Vector3(Mathf.Cos(a), 0.18f, Mathf.Sin(a)); var sid = q * new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)); int kk = V.Count; var cc = col * (0.85f + R() * 0.3f); cc.a = 1f; A(ce, 1f, cc * 0.7f + new Color(0, 0, 0, 0.3f)); A(ce + d * r * 0.7f + sid * r * 0.45f, 1f, cc); A(ce + d * r * 1.25f, 1f, cc); A(ce + d * r * 0.7f - sid * r * 0.45f, 1f, cc); T.Add(kk); T.Add(kk + 1); T.Add(kk + 2); T.Add(kk); T.Add(kk + 2); T.Add(kk + 3); }
            }
        }

        void Push(VRRig rig)
        {
            if (Time.time < _nextPush) { _push[0] = new Vector4(rig.Head.position.x, rig.transform.position.y, rig.Head.position.z, 0.55f); Shader.SetGlobalVectorArray(IdPush, _push); return; } _nextPush = Time.time + 0.12f;
            _push[0] = new Vector4(rig.Head.position.x, rig.transform.position.y, rig.Head.position.z, 0.55f); int n = Physics.OverlapSphereNonAlloc(rig.transform.position, 7f, Hits, (1 << Layers.Enemy) | (1 << Layers.Props), QueryTriggerInteraction.Ignore), k = 1;
            for (int i = 0; i < n && k < 6; i++) { var b = Hits[i].bounds; if (b.size.magnitude < 0.18f) continue; _push[k++] = new Vector4(b.center.x, b.min.y, b.center.z, Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) + 0.18f, 0.25f, 1.2f)); }
            for (; k < 6; k++) _push[k] = new Vector4(0, -999f, 0, 0.01f); Shader.SetGlobalVectorArray(IdPush, _push); Shader.SetGlobalFloat(IdWind, Settings.Weather == 3 ? 1f : Settings.Weather == 2 ? 0.55f : 0.15f);
        }
    }
}
