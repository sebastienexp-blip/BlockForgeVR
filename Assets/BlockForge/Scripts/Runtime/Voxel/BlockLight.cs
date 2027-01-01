using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Lumière des blocs, calculée pendant la construction d'un morceau de monde puis enregistrée dans les couleurs de ses sommets :
    /// les lampes, le magma et les cristaux éclairent autour d'eux en contournant les murs (vert et bleu : ciel visible et lumière
    /// reçue, alpha : teinte), et les grottes, intérieurs et sous-bois deviennent sombres. Aucun coût pendant le jeu.
    /// </summary>
    public static class BlockLight
    {
        const int R = 9, S = VoxelWorld.ChunkSize + R * 2, SS = S * S, H = VoxelWorld.Height;
        static readonly byte[] _lv = new byte[SS * H], _hue = new byte[SS * H]; static readonly int[] _q = new int[SS * H * 2]; static byte[] _emit, _tint; static bool[] _solid, _leaf; static readonly HashSet<int> _src = new HashSet<int>(); static bool _dirty = true, _any; static int _x0, _z0;
        // colonnes autour du morceau : sommet opaque (hors feuillages) et sommet des feuillages
        const int M = 4, K = VoxelWorld.ChunkSize + M * 2; static readonly byte[] _top = new byte[K * K], _can = new byte[K * K]; static byte _max;
        static readonly (int x, int z, float w)[] Taps = BuildTaps();

        static (int, int, float)[] BuildTaps()
        {
            // colonnes autour d'un coin (-1 et 0 : les quatre qui le touchent)
            var l = new List<(int, int, float)>(); float sum = 0f; for (int x = -3; x <= 2; x++) for (int z = -3; z <= 2; z++) { float d = Mathf.Sqrt((x + 0.5f) * (x + 0.5f) + (z + 0.5f) * (z + 0.5f)); if (d > 2.7f) continue; float w = d < 1f ? 0.115f : d < 1.9f ? 0.042f : 0.022f; l.Add((x, z, w)); sum += w; } for (int i = 0; i < l.Count; i++) l[i] = (l[i].Item1, l[i].Item2, l[i].Item3 / sum); return l.ToArray();
        }

        static void Tables()
        {
            if (_emit != null) return; _emit = new byte[256]; _tint = new byte[256]; _solid = new bool[256]; _leaf = new bool[256];
            for (int i = 0; i < 256 && i < Blocks.Count; i++) { _solid[i] = Blocks.Opaque((Block)i); _leaf[i] = Blocks.IsLeaves((Block)i); }
            // teinte : 0 braise · 0,33 lampe chaude · 0,66 blanc froid · 0,85 cyan · 1 violet
            void E(string n, int level, float tint) { var b = Blocks.Find(n); if (b == Block.Stone) return; _emit[(int)b] = (byte)level; _tint[(int)b] = (byte)Mathf.RoundToInt(tint * 255f); }
            E("Pierre lumineuse", 10, 0.33f); E("Lampe", 10, 0.30f); E("Lanterne marine", 10, 0.68f); E("Bloc céleste", 9, 0.76f); E("Bloc d'énergie", 9, 0.84f); E("Magma", 9, 0.05f); E("Citrouille sculptée", 8, 0.24f); E("Bloc de mana", 8, 0.92f); E("Cristal sombre", 7, 0.82f); E("Mousse des abysses", 5, 0.84f); E("Bloc d'améthyste", 6, 1f); E("Roche infernale", 2, 0.03f); E("Panneau solaire", 2, 0.9f);
        }

        /// <summary>Niveau de lumière d'un bloc (0 : n'éclaire pas).</summary>
        public static int Emission(Block b) { Tables(); return _emit[(int)b]; }
        public static byte Tint(Block b) { Tables(); return _tint[(int)b]; }

        /// <summary>Le monde a changé d'un coup (génération, voyage) : les sources seront recensées au prochain calcul.</summary>
        public static void Reset() { _dirty = true; Version++; }

        /// <summary>Un bloc a changé. Renvoie le rayon (en blocs) où l'éclairage est à refaire, 0 si aucun.</summary>
        public static int Changed(int index, byte old, byte now)
        {
            Tables(); int a = _emit[old], b = _emit[now]; if (a == 0 && b == 0) return 0; Version++; if (!_dirty) { if (b > 0) _src.Add(index); else _src.Remove(index); } return Mathf.Max(a, b);
        }

        public static void Begin(byte[] bl, int x0, int z0)
        {
            Tables(); if (_dirty) { _dirty = false; _src.Clear(); for (int i = 0; i < bl.Length; i++) if (_emit[bl[i]] > 0) _src.Add(i); }
            _x0 = x0; _z0 = z0; const int SX = VoxelWorld.SizeX, SZ = VoxelWorld.SizeZ; _max = 0;
            for (int kz = 0; kz < K; kz++) for (int kx = 0; kx < K; kx++)
            {
                int x = Mathf.Clamp(x0 + kx - M, 0, SX - 1), z = Mathf.Clamp(z0 + kz - M, 0, SZ - 1), i = ((H - 1) * SZ + z) * SX + x, y = H - 1; byte can = 0; for (; y >= 0; y--, i -= SX * SZ) { byte b = bl[i]; if (b == 0 || !_solid[b] && !_leaf[b]) continue; if (_leaf[b]) { if (can == 0) can = (byte)(y + 1); continue; } break; }
                byte t = (byte)(y + 1); _top[kz * K + kx] = t; _can[kz * K + kx] = can; if (t > _max) _max = t; if (can > _max) _max = can;
            }
            // propagation de la lumière depuis les sources proches
            if (_any) { System.Array.Clear(_lv, 0, _lv.Length); _any = false; } int qe = 0;
            foreach (int s in _src)
            {
                int x = s % SX - x0 + R, z = s / SX % SZ - z0 + R; if (x < 0 || z < 0 || x >= S || z >= S) continue; int c = (s / (SX * SZ) * S + z) * S + x; byte b = bl[s]; _lv[c] = (byte)(_emit[b] + 1); _hue[c] = _tint[b]; if (qe < _q.Length) _q[qe++] = c; _any = true;
            }
            if (!_any) return;
            for (int qs = 0; qs < qe; qs++)
            {
                int c = _q[qs]; int l = _lv[c] - 1; if (l <= 0) continue; int x = c % S, z = c / S % S, y = c / SS; byte hue = _hue[c];
                for (int f = 0; f < 6; f++)
                {
                    int nx = x, ny = y, nz = z, nc; switch (f) { case 0: nx++; nc = c + 1; break; case 1: nx--; nc = c - 1; break; case 2: ny++; nc = c + SS; break; case 3: ny--; nc = c - SS; break; case 4: nz++; nc = c + S; break; default: nz--; nc = c - S; break; }
                    if (nx < 0 || ny < 0 || nz < 0 || nx >= S || nz >= S || ny >= H || _lv[nc] >= l) continue; int wx = x0 + nx - R, wz = z0 + nz - R; if (wx < 0 || wz < 0 || wx >= SX || wz >= SZ || _solid[bl[(ny * SZ + wz) * SX + wx]]) continue;
                    _lv[nc] = (byte)l; _hue[nc] = hue; if (l > 1 && qe < _q.Length) _q[qe++] = nc;
                }
            }
        }

        /// <summary>Part de ciel visible (0 à 255) au coin (x, y, z) du monde.</summary>
        static byte Sky(int x, int y, int z)
        {
            if (y >= _max) return 255; int kx = x - _x0 + M, kz = z - _z0 + M; float s = 0f;
            for (int i = 0; i < Taps.Length; i++)
            {
                var t = Taps[i]; int cx = kx + t.x, cz = kz + t.z; if (cx < 0) cx = 0; else if (cx >= K) cx = K - 1; if (cz < 0) cz = 0; else if (cz >= K) cz = K - 1; int c = cz * K + cx; int d = _top[c] - y; float o = d <= 1 ? 1f : d >= 6 ? 0f : 1f - (d - 1) * 0.2f; if (_can[c] > y + 1) o *= 0.66f; s += o * t.w;
            }
            return (byte)Mathf.Clamp(Mathf.RoundToInt(s * 255f), 0, 255);
        }

        /// <summary>Un plafond couvre-t-il ce coin ? (les quatre colonnes qui le touchent sont fermées au-dessus)</summary>
        static bool Covered(int x, int y, int z)
        {
            int kx = x - _x0 + M, kz = z - _z0 + M; for (int a = -1; a <= 0; a++) for (int b = -1; b <= 0; b++) if (_top[(kz + b) * K + kx + a] <= y) return false; return true;
        }

        /// <summary>Couleur d'un sommet : occlusion, ciel visible, lumière reçue (inversée) et teinte. f = face (0 à 5), ao déjà calculée.</summary>
        public static Color32 Vertex(byte ao, int x, int y, int z, Vector3Int dir, Vector3 corner, byte block)
        {
            int vx = x + (corner.x > 0.5f ? 1 : 0), vy = y + (corner.y > 0.5f ? 1 : 0), vz = z + (corner.z > 0.5f ? 1 : 0); byte sky = Sky(vx, vy, vz); if (sky > 0 && dir.y <= 0 && vy < _max && Covered(vx, dir.y < 0 ? vy : vy - 1, vz)) sky = (byte)(sky * 0.45f);
            if (_emit[block] > 5) return new Color32(255, sky, 0, _tint[block]); if (!_any) return new Color32(ao, sky, 255, 255);
            // moyenne des quatre cases d'air devant la face, autour du coin
            int ox = x + dir.x, oy = y + dir.y, oz = z + dir.z, sum = 0, n = 0, best = 0; byte hue = 84; int ux = corner.x > 0.5f ? 1 : -1, uy = corner.y > 0.5f ? 1 : -1, uz = corner.z > 0.5f ? 1 : -1;
            for (int i = 0; i < 4; i++)
            {
                int ax = ox, ay = oy, az = oz; if (dir.x != 0) { if ((i & 1) != 0) ay += uy; if ((i & 2) != 0) az += uz; } else if (dir.y != 0) { if ((i & 1) != 0) ax += ux; if ((i & 2) != 0) az += uz; } else { if ((i & 1) != 0) ax += ux; if ((i & 2) != 0) ay += uy; }
                int lx = ax - _x0 + R, lz = az - _z0 + R; if (ay < 0 || ay >= H) { n++; continue; } int c = (ay * S + lz) * S + lx; int l = _lv[c]; if (l == 0) { var w = VoxelWorld.Instance; if (w != null && Blocks.Opaque(w.Get(ax, ay, az))) continue; }
                n++; sum += l; if (l > best) { best = l; hue = _hue[c]; }
            }
            if (n == 0 || sum == 0) return new Color32(ao, sky, 255, 255); float k = Mathf.Min(0.92f, sum / (float)n / 11f); return new Color32(ao, sky, (byte)Mathf.RoundToInt((1f - k) * 255f), hue);
        }

        static Vector3 Hue(float h)
        {
            var a = new Vector3(1f, 0.26f, 0.06f); a = Vector3.Lerp(a, new Vector3(1f, 0.68f, 0.34f), h * 3f); a = Vector3.Lerp(a, new Vector3(0.82f, 0.94f, 1f), h * 3f - 1f); a = Vector3.Lerp(a, new Vector3(0.34f, 0.86f, 1f), h * 5.5f - 3.63f); return Vector3.Lerp(a, new Vector3(0.66f, 0.42f, 1f), h * 6.6f - 5.6f);
        }

        static readonly (int x, int z, float w)[] Spots = { (0, 0, 0.36f), (2, 0, 0.1f), (-2, 0, 0.1f), (0, 2, 0.1f), (0, -2, 0.1f), (2, 2, 0.06f), (-2, 2, 0.06f), (2, -2, 0.06f), (-2, -2, 0.06f) };

        /// <summary>Ambiance à un endroit : part de ciel visible (0 à 1) et lumière des blocs lumineux proches (linéaire).</summary>
        public static void Probe(VoxelWorld w, Vector3 p, out float sky, out Vector3 light)
        {
            sky = 1f; light = Vector3.zero; var bl = w.Raw; int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z); if (bl == null || !VoxelWorld.InBounds(x, y, z)) return; Tables(); const int SX = VoxelWorld.SizeX, SZ = VoxelWorld.SizeZ; sky = 0f;
            foreach (var s in Spots) { int cx = Mathf.Clamp(x + s.x, 0, SX - 1), cz = Mathf.Clamp(z + s.z, 0, SZ - 1); float o = 1f; for (int yy = y, i = (y * SZ + cz) * SX + cx; yy < H; yy++, i += SX * SZ) { byte b = bl[i]; if (b == 0) continue; if (_leaf[b]) o = 0.7f; else if (_solid[b]) { o = 0f; break; } } sky += o * s.w; }
            sky = Mathf.SmoothStep(0f, 1f, sky * 1.15f); light = LightAt(w, p) * 0.5f; float m = Mathf.Max(light.x, Mathf.Max(light.y, light.z)); if (m > 0.7f) light *= 0.7f / m;
        }

        /// <summary>Change à chaque fois qu'une source de lumière apparaît ou disparaît.</summary>
        public static int Version { get; private set; }

        /// <summary>Lumière reçue des blocs lumineux proches et visibles depuis un point (linéaire, 1 tout contre une lampe).</summary>
        public static Vector3 LightAt(VoxelWorld w, Vector3 p)
        {
            var light = Vector3.zero; var bl = w.Raw; if (_dirty || bl == null || _src.Count == 0) return light; const int SX = VoxelWorld.SizeX, SZ = VoxelWorld.SizeZ; int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            foreach (int s in _src)
            {
                int dx = s % SX - x, dz = s / SX % SZ - z, dy = s / (SX * SZ) - y, e = _emit[bl[s]]; float k = e - (Mathf.Abs(dx) + Mathf.Abs(dy) + Mathf.Abs(dz)); if (k <= 1f) continue;
                // un mur entre la lampe et le joueur : rien
                var d = new Vector3(s % SX + 0.5f, s / (SX * SZ) + 0.5f, s / SX % SZ + 0.5f) - p; int n = Mathf.CeilToInt(d.magnitude * 1.6f); bool free = true; for (int i = 1; i < n && free; i++) { var q = p + d * (i / (float)n); int qx = Mathf.FloorToInt(q.x), qy = Mathf.FloorToInt(q.y), qz = Mathf.FloorToInt(q.z); if (!VoxelWorld.InBounds(qx, qy, qz)) continue; int c = (qy * SZ + qz) * SX + qx; if (c != s && _solid[bl[c]]) free = false; }
                if (!free) continue; k /= 10f; light += Hue(_tint[bl[s]] / 255f) * (k * k);
            }
            return light;
        }
    }
}
