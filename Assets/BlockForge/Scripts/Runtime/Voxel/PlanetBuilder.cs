using System.Collections.Generic;
using BlockForge.Cosmos;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Map « Planète » : la zone en blocs où l'on se pose sur une planète générée (relief, liquides, grottes, minerais, flore
    /// extraterrestre, îles flottantes, ruines). Le remplissage ne touche à aucun objet Unity : il peut tourner en tâche de fond.
    /// </summary>
    public sealed partial class VoxelWorld
    {
        public const int PlanetMap = 7;
        Vector3 _planetSpawn;
        public bool IsPlanet => CurrentMap == PlanetMap;

        /// <summary>Base du monolithe du dernier site généré (y < 0 : aucun).</summary>
        public static Vector3Int Monolith = new Vector3Int(0, -1, 0);

        /// <summary>Temple ancien du dernier site généré : pyramide en surface, escalier, grande salle du gardien en dessous.</summary>
        public struct TempleSite
        {
            public bool Ok; public Vector3Int C; public Vector2Int D; public int F;      // centre au sol, sens de l'entrée vers le fond, sol de la salle
            public Vector3Int At(int a, int y, int b) => new Vector3Int(C.x + D.y * a + D.x * b, y, C.z - D.x * a + D.y * b);
            public Vector3 Pos(float a, float y, float b) => new Vector3(C.x + 0.5f + D.y * a + D.x * b, y, C.z + 0.5f - D.x * a + D.y * b);
            public Quaternion Rot => Quaternion.LookRotation(new Vector3(D.x, 0f, D.y));
        }
        public static TempleSite Temple;
        const int StairN = 11;

        static (string wall, string worn, string odd, string rune, string polish) TempleStyle(PlanetType t)
        {
            switch (t)
            {
                case PlanetType.Glace: case PlanetType.Lune: return ("Briques de marbre", "Marbre polie", "Glace compacte", "Cristal sombre", "Marbre");
                case PlanetType.Volcan: return ("Briques infernales", "Briques de pierre noire", "Magma", "Obsidienne", "Pierre noire polie");
                case PlanetType.Desert: case PlanetType.Mars: return ("Grès", "Briques du vide", "Pierre du vide", "Pierre runique", "Calcaire polie");
                case PlanetType.Cristal: case PlanetType.Morte: case PlanetType.Exotique: return ("Briques de pierre noire", "Pierre noire", "Bloc d'améthyste", "Pierre runique", "Pierre noire polie");
                default: return ("Briques de pierre", "Briques de pierre moussues", "Briques de pierre fissurées", "Pierre runique", "Andésite polie");
            }
        }

        void GeneratePlanet()
        {
            var p = StarSystem.Current.Planets[Mathf.Clamp(Settings.PlanetIndex, 0, StarSystem.Current.Planets.Count - 1)];
            _planetSpawn = FillPlanet(_blocks, p, Settings.SiteX, Settings.SiteZ);
            StoreSpawn();
            _changedSinceSave = true;
            Debug.Log("[BlockForge] Planète générée : " + p.Name + " (" + p.TypeName + ")");
        }

        /// <summary>Remplit un tableau de blocs (sans danger hors du fil principal). Renvoie le point d'apparition.</summary>
        public static Vector3 FillPlanet(byte[] bl, PlanetDef p, int sx, int sz)
        {
            System.Array.Clear(bl, 0, bl.Length);
            var rng = new System.Random(p.Seed * 31 + sx * 7 + sz * 13);
            const int W = PlanetTerrain.Sea;
            byte top = (byte)Blocks.Find(p.Top), sub = (byte)Blocks.Find(p.Sub), rock = (byte)Blocks.Find(p.Rock), beach = (byte)Blocks.Find(p.Beach), peak = (byte)Blocks.Find(p.Peak);
            byte ore = (byte)Blocks.Find(p.Ore), glow = (byte)Blocks.Find(p.Glow), magma = (byte)Blocks.Find("Magma"), ice = (byte)Blocks.Find("Glace");
            int cx = SizeX / 2, cz = SizeZ / 2;
            var H = new int[SizeX, SizeZ];
            void Put(int x, int y, int z, byte b) { if (InBounds(x, y, z)) bl[Idx(x, y, z)] = b; }
            byte At(int x, int y, int z) => InBounds(x, y, z) ? bl[Idx(x, y, z)] : (byte)0;
            void PutAir(int x, int y, int z, byte b) { if (InBounds(x, y, z) && (bl[Idx(x, y, z)] == 0 || bl[Idx(x, y, z)] == (byte)Block.Water)) bl[Idx(x, y, z)] = b; }

            bool gas = p.Type == PlanetType.Gazeuse;
            if (!gas)
            {
                for (int x = 0; x < SizeX; x++)
                    for (int z = 0; z < SizeZ; z++)
                    {
                        int h = Mathf.RoundToInt(PlanetTerrain.Height(p, x + sx, z + sz));
                        H[x, z] = h;
                        bool wet = p.Liquid != Liquid.Aucun;
                        for (int y = 0; y <= h; y++)
                        {
                            byte b = y == 0 ? (byte)Block.Bedrock : y < h - 3 ? rock : y < h ? sub : top;
                            if (y >= h - 2 && wet && h <= W + 1) b = beach;
                            else if (y == h && h > 38) b = peak;
                            bl[Idx(x, y, z)] = b;
                        }
                        if (wet)
                            for (int y = h + 1; y <= W; y++)
                                bl[Idx(x, y, z)] = p.Liquid == Liquid.Lave ? magma : p.Liquid == Liquid.Glace && y == W ? ice : (byte)Block.Water;
                    }
                // falaises : la roche apparaît dans les pentes raides
                for (int x = 1; x < SizeX - 1; x++)
                    for (int z = 1; z < SizeZ - 1; z++)
                    {
                        int h = H[x, z];
                        int lo = Mathf.Min(Mathf.Min(H[x - 1, z], H[x + 1, z]), Mathf.Min(H[x, z - 1], H[x, z + 1]));
                        if (h - lo >= 3) for (int y = lo + 1; y <= h; y++) Put(x, y, z, rock);
                    }
                // grottes et minerais
                for (int x = 1; x < SizeX - 1; x++)
                    for (int z = 1; z < SizeZ - 1; z++)
                    {
                        int h = H[x, z]; float X = x + sx + 900.5f, Z = z + sz + 900.5f;
                        for (int y = 2; y < h - (h <= W + 2 ? 6 : 2); y++)
                        {
                            float a = Mathf.Abs(Mathf.PerlinNoise(X * 0.062f + 3000f, y * 0.085f + Z * 0.021f + 3000f) - 0.5f) + Mathf.Abs(Mathf.PerlinNoise(Z * 0.062f + 3100f, y * 0.085f + X * 0.021f + 3100f) - 0.5f);
                            if (a < 0.062f) Put(x, y, z, 0);
                            else if (a < 0.072f && ((x * 7 + y * 13 + z * 5) % 23) == 0) Put(x, y, z, glow);
                        }
                    }
                for (int i = 0; i < 130; i++)
                {
                    int x = rng.Next(2, SizeX - 2), z = rng.Next(2, SizeZ - 2), y = rng.Next(3, Mathf.Max(5, H[x, z] - 2));
                    int n = 3 + rng.Next(6);
                    for (int k = 0; k < n; k++) { if (At(x, y, z) == rock || At(x, y, z) == sub) Put(x, y, z, ore); x += rng.Next(3) - 1; y += rng.Next(3) - 1; z += rng.Next(3) - 1; }
                }
            }

            // Îles flottantes
            void Island(int ix, int iy, int iz, float rad, float thick)
            {
                int r = Mathf.CeilToInt(rad) + 2;
                for (int x = ix - r; x <= ix + r; x++)
                    for (int z = iz - r; z <= iz + r; z++)
                    {
                        if (!InBounds(x, 1, z)) continue;
                        float n = Mathf.PerlinNoise(x * 0.16f + 400f + sx, z * 0.16f + 400f + sz);
                        float d = Mathf.Sqrt((x - ix) * (x - ix) + (z - iz) * (z - iz)) / (rad * (0.75f + n * 0.5f));
                        if (d >= 1f) continue;
                        int up = Mathf.RoundToInt((1f - d * d) * (1.5f + n * 2f)), dn = Mathf.RoundToInt((1f - Mathf.Pow(d, 1.6f)) * thick * (0.7f + Mathf.PerlinNoise(x * 0.33f + 90f, z * 0.33f + 90f) * 0.7f));
                        for (int y = iy - dn; y <= iy + up; y++) Put(x, y, z, y == iy + up ? top : y > iy + up - 3 ? sub : rock);
                        if (gas) H[x, z] = Mathf.Max(H[x, z], iy + up);
                    }
            }
            if (gas)
            {
                Island(cx, 24, cz, 31f, 15f);
                for (int i = 0; i < 20; i++)
                {
                    float a = (float)rng.NextDouble() * 6.283f, d = 40f + (float)rng.NextDouble() * 24f;
                    Island(cx + Mathf.RoundToInt(Mathf.Cos(a) * d), 14 + rng.Next(34), cz + Mathf.RoundToInt(Mathf.Sin(a) * d), 4f + (float)rng.NextDouble() * 8f, 4f + (float)rng.NextDouble() * 7f);
                }
            }
            else if (p.Islands)
                for (int i = 0; i < 16; i++)
                {
                    int x = rng.Next(8, SizeX - 8), z = rng.Next(8, SizeZ - 8);
                    if (Mathf.Abs(x - cx) < 10 && Mathf.Abs(z - cz) < 10) continue;
                    Island(x, Mathf.Min(54, H[x, z] + 13 + rng.Next(14)), z, 3.5f + (float)rng.NextDouble() * 6.5f, 3f + (float)rng.NextDouble() * 6f);
                }

            // Point d'apparition : sol sec le plus proche du centre
            int spx = cx, spz = cz; bool found = false;
            for (int r = 0; r < 50 && !found; r++)
                for (int k = 0; k < Mathf.Max(1, r * 6) && !found; k++)
                {
                    float a = k / (float)Mathf.Max(1, r * 6) * 6.283f;
                    int x = cx + Mathf.RoundToInt(Mathf.Cos(a) * r), z = cz + Mathf.RoundToInt(Mathf.Sin(a) * r);
                    if (x < 6 || z < 6 || x > SizeX - 7 || z > SizeZ - 7) continue;
                    int h = H[x, z];
                    if (h < 1 || (p.Liquid != Liquid.Aucun && h <= W)) continue;
                    int mn = 99, mx = 0;
                    for (int u = -2; u <= 2; u++) for (int v = -2; v <= 2; v++) { int q = H[x + u, z + v]; mn = Mathf.Min(mn, q); mx = Mathf.Max(mx, q); }
                    if (mx - mn <= 2 || r > 32) { spx = x; spz = z; found = true; }
                }
            if (!found)
            {   // monde tout en eau : une petite île au centre
                for (int x = cx - 7; x <= cx + 7; x++) for (int z = cz - 7; z <= cz + 7; z++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)); if (d > 7.2f) continue;
                    int t = W + (d < 4f ? 2 : 1);
                    for (int y = H[x, z] + 1; y <= t; y++) Put(x, y, z, y == t && d < 4f ? top : beach);
                    H[x, z] = Mathf.Max(H[x, z], t);
                }
            }

            // ── Flore ──
            int Ground(int x, int z) { for (int y = Height - 2; y > 0; y--) { byte b = At(x, y, z); if (b != 0 && b != (byte)Block.Water) return y; } return 0; }
            void Ball(int bx, int by, int bz, float r, byte b, float squash = 1f, bool hollow = false)
            {
                int q = Mathf.CeilToInt(r);
                for (int x = -q; x <= q; x++) for (int y = -q; y <= q; y++) for (int z = -q; z <= q; z++)
                {
                    float d = Mathf.Sqrt(x * x + y * y * squash + z * z);
                    if (d > r || (hollow && d < r - 1.1f)) continue;
                    if (!hollow && d > r - 0.6f && ((x * 5 + y * 7 + z * 3) & 3) == 0) continue;
                    PutAir(bx + x, by + y, bz + z, b);
                }
            }
            for (int i = 0; i < p.PlantCount && p.Plants.Count > 0; i++)
            {
                int x = rng.Next(3, SizeX - 3), z = rng.Next(3, SizeZ - 3);
                if ((x - spx) * (x - spx) + (z - spz) * (z - spz) < 42) continue;
                var pl = p.Plants[rng.Next(p.Plants.Count)];
                int g = Ground(x, z); if (g < 1) continue;
                bool under = At(x, g + 1, z) == (byte)Block.Water;
                bool sea = pl.kind == Flora.Corail;
                if (sea != under) { if (!(sea && rng.Next(3) == 0)) continue; }
                byte gb = At(x, g, z);
                if (gb == magma || gb == ice) continue;
                byte st = (byte)Blocks.Find(pl.stem), cap = (byte)Blocks.Find(pl.cap);
                int n = pl.min + rng.Next(pl.max - pl.min + 1);
                n = Mathf.Min(n, Height - 6 - g); if (n < 2) continue;
                int y0 = g + 1;
                switch (pl.kind)
                {
                    case Flora.Arbre:
                    {
                        int lx = 0, lz = 0;
                        for (int y = 0; y < n; y++) { if (y > 2 && rng.Next(5) == 0) { lx += rng.Next(3) - 1; lz += rng.Next(3) - 1; } Put(x + lx, y0 + y, z + lz, st); if (n > 10 && y < 2) { Put(x + 1, y0 + y, z, st); Put(x, y0 + y, z + 1, st); Put(x + 1, y0 + y, z + 1, st); } }
                        Ball(x + lx, y0 + n, z + lz, 2f + n * 0.17f, cap, 1.7f);
                        if (n > 8) { Ball(x + lx + 2, y0 + n - 2, z + lz, 1.8f, cap, 1.6f); Ball(x + lx - 2, y0 + n - 1, z + lz + 1, 2f, cap, 1.6f); }
                        break;
                    }
                    case Flora.Pin:
                        for (int y = 0; y < n; y++) Put(x, y0 + y, z, st);
                        for (int y = 2; y <= n + 1; y++) { float r = (n + 1.5f - y) * 0.42f * (y % 2 == 0 ? 1f : 0.62f); int q = Mathf.CeilToInt(r); for (int a = -q; a <= q; a++) for (int b = -q; b <= q; b++) if (a * a + b * b <= r * r) PutAir(x + a, y0 + y, z + b, cap); }
                        PutAir(x, y0 + n + 1, z, cap);
                        break;
                    case Flora.Palmier:
                    {
                        int dx = rng.Next(3) - 1, dz = dx == 0 ? (rng.Next(2) * 2 - 1) : rng.Next(3) - 1, px = x, pz = z;
                        for (int y = 0; y < n; y++) { if (y > 1 && y % 3 == 0) { px += dx; pz += dz; } Put(px, y0 + y, pz, st); }
                        for (int a = 0; a < 8; a++) { float an = a * 0.785f; for (int s = 1; s <= 4; s++) PutAir(px + Mathf.RoundToInt(Mathf.Cos(an) * s), y0 + n - (s > 2 ? s - 2 : 0), pz + Mathf.RoundToInt(Mathf.Sin(an) * s), cap); }
                        PutAir(px, y0 + n, pz, cap);
                        break;
                    }
                    case Flora.Champignon:
                    {
                        for (int y = 0; y < n; y++) Put(x, y0 + y, z, st);
                        float r = 1.6f + n * 0.3f; int q = Mathf.CeilToInt(r);
                        for (int a = -q; a <= q; a++) for (int b = -q; b <= q; b++)
                        {
                            float d = Mathf.Sqrt(a * a + b * b); if (d > r) continue;
                            int drop = Mathf.RoundToInt(d * d / (r * r) * (1.5f + n * 0.14f));
                            PutAir(x + a, y0 + n - drop, z + b, cap);
                            if (d > r - 1.2f) PutAir(x + a, y0 + n - drop - 1, z + b, cap);
                        }
                        break;
                    }
                    case Flora.Cristal:
                    {
                        int shards = 1 + rng.Next(4);
                        for (int s = 0; s < shards; s++)
                        {
                            float ax = ((float)rng.NextDouble() - 0.5f) * (s == 0 ? 0.35f : 1.3f), az = ((float)rng.NextDouble() - 0.5f) * (s == 0 ? 0.35f : 1.3f);
                            int len = s == 0 ? n : Mathf.Max(2, n / 2);
                            for (int y = -1; y < len; y++)
                            {
                                float w = (1f - y / (float)len) * (len > 8 ? 1.5f : 0.9f);
                                int bx = x + Mathf.RoundToInt(ax * y), bz = z + Mathf.RoundToInt(az * y), q = Mathf.FloorToInt(w);
                                for (int a = -q; a <= q; a++) for (int b = -q; b <= q; b++) if (Mathf.Abs(a) + Mathf.Abs(b) <= q) Put(bx + a, y0 + y, bz + b, y > len * 0.6f ? cap : st);
                            }
                        }
                        break;
                    }
                    case Flora.Cactus:
                        for (int y = 0; y < n; y++) Put(x, y0 + y, z, st);
                        if (n > 3) { int s = rng.Next(2) * 2 - 1; Put(x + s, y0 + n / 2, z, st); Put(x + s * 2, y0 + n / 2, z, st); Put(x + s * 2, y0 + n / 2 + 1, z, st); Put(x + s * 2, y0 + n / 2 + 2, z, cap); }
                        Put(x, y0 + n, z, cap);
                        break;
                    case Flora.Tentacule:
                    {
                        float a = (float)rng.NextDouble() * 6.28f, turn = 0.25f + (float)rng.NextDouble() * 0.35f, r = 0f; float fx = x, fz = z;
                        for (int y = 0; y < n; y++) { Put(Mathf.RoundToInt(fx), y0 + y, Mathf.RoundToInt(fz), st); a += turn; r = Mathf.Min(1f, r + 0.13f); fx += Mathf.Cos(a) * r * 0.8f; fz += Mathf.Sin(a) * r * 0.8f; }
                        Put(Mathf.RoundToInt(fx), y0 + n, Mathf.RoundToInt(fz), cap); Put(Mathf.RoundToInt(fx), y0 + n - 1, Mathf.RoundToInt(fz), cap);
                        break;
                    }
                    case Flora.Corail:
                        for (int b = 0; b < 4; b++)
                        {
                            int bx = x, bz = z;
                            for (int y = 0; y < n; y++) { if (At(bx, y0 + y, bz) == 0 && y0 + y > W) break; Put(bx, y0 + y, bz, y == n - 1 ? cap : st); if (y > 0 && rng.Next(2) == 0) { bx += rng.Next(3) - 1; bz += rng.Next(3) - 1; } }
                        }
                        break;
                    case Flora.Bulle:
                        for (int y = 0; y < n; y++) Put(x, y0 + y, z, st);
                        Ball(x, y0 + n + 1, z, 1.7f + n * 0.16f, cap, 1f, true);
                        PutAir(x, y0 + n + 1, z, (byte)Blocks.Find("Bloc céleste"));
                        break;
                    case Flora.Pilier:
                    {
                        float r0 = 1.1f + n * 0.13f;
                        for (int y = -1; y < n; y++)
                        {
                            float r = r0 * (1f - 0.55f * Mathf.Sin(Mathf.Clamp01(y / (float)n * 1.25f) * Mathf.PI * 0.8f)) + (float)rng.NextDouble() * 0.35f; int q = Mathf.CeilToInt(r);
                            for (int a = -q; a <= q; a++) for (int b = -q; b <= q; b++) if (a * a + b * b <= r * r) Put(x + a, y0 + y, z + b, y >= n - 1 || (pl.cap != pl.stem && y > n - 3) ? cap : st);
                        }
                        break;
                    }
                }
            }

            // ── Temple ancien : pyramide à degrés, escalier qui descend, salle du gardien ──
            Temple = default;
            if (!gas)
            {
                var r2 = new System.Random(p.Seed * 97 + sx * 5 + sz * 11); var st = TempleStyle(p.Type); byte B(string n) => (byte)Blocks.Find(n);
                byte w1 = B(st.wall), w2 = B(st.worn), w3 = B(st.odd), rn = B(st.rune), po = B(st.polish), en = B("Bloc d'énergie");
                var dirs = new[] { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) }; bool wetP = p.Liquid != Liquid.Aucun;
                byte Wl(int a, int y, int b) { int h = ((a + 64) * 7 + y * 13 + (b + 64) * 5 + ((a + 64) * (b + 64) * (y + 3)) % 17) % 19; return h < 4 ? w2 : h == 4 ? w3 : w1; }
                for (int t = 0; t < 90 && !Temple.Ok; t++)
                {
                    int x = r2.Next(14, SizeX - 14), z = r2.Next(14, SizeZ - 14), g = H[x, z]; var s = new TempleSite { C = new Vector3Int(x, g, z), D = dirs[r2.Next(4)], F = g - StairN };
                    if (g < 17 || g > 42 || (wetP && g <= W + 1) || (x - spx) * (x - spx) + (z - spz) * (z - spz) < 24 * 24) continue;
                    int slack = t < 45 ? 3 : 6; bool ok = true;
                    bool In(int a, int b) { var q = s.At(a, 1, b); return q.x >= 2 && q.z >= 2 && q.x < SizeX - 2 && q.z < SizeZ - 2; }
                    int Hh(int a, int b) { var q = s.At(a, 1, b); return H[q.x, q.z]; }
                    foreach (var q in new[] { new Vector2Int(-10, -13), new Vector2Int(10, -13), new Vector2Int(-10, 29), new Vector2Int(10, 29) }) if (!In(q.x, q.y)) ok = false;
                    if (!ok) continue;
                    foreach (var q in new[] { new Vector2Int(-7, -7), new Vector2Int(7, -7), new Vector2Int(-7, 7), new Vector2Int(7, 7), new Vector2Int(0, -12) }) { int h = Hh(q.x, q.y); if (Mathf.Abs(h - g) > slack || (wetP && h <= W)) ok = false; }
                    foreach (int a in new[] { -9, 0, 9 }) foreach (int b in new[] { 11, 19, 28 }) if (Hh(a, b) < g - 3) ok = false;
                    if (!ok) continue;
                    void T(int a, int y, int b, byte v) { var q = s.At(a, y, b); Put(q.x, q.y, q.z, v); }
                    // terrassement et parvis
                    for (int a = -9; a <= 9; a++) for (int b = -13; b <= 9; b++)
                    {
                        if (b < -9 && Mathf.Abs(a) > 6) continue;
                        for (int y = g + 1; y < Mathf.Min(Height, g + 20); y++) T(a, y, b, 0);
                        for (int y = g; y > g - 6 && y > 0; y--) { var q = s.At(a, y, b); if (y == g || At(q.x, q.y, q.z) == 0 || At(q.x, q.y, q.z) == (byte)Block.Water) T(a, y, b, y == g ? (Mathf.Abs(a) <= 7 && b >= -7 || Mathf.Abs(a) <= 1 || b < -7 && (a + b & 3) == 0 ? Wl(a, y, b) : top) : sub); }
                    }
                    for (int k = 0; k <= 6; k++) { int h = 7 - k; for (int a = -h; a <= h; a++) for (int b = -h; b <= h; b++) T(a, g + 1 + k, b, Mathf.Abs(a) == h && Mathf.Abs(b) == h ? rn : Wl(a, g + 1 + k, b)); }
                    T(0, g + 8, 0, rn); T(0, g + 9, 0, en);
                    for (int a = -3; a <= 3; a++) for (int b = -3; b <= 3; b++) for (int y = g + 1; y <= g + 4; y++) T(a, y, b, 0);
                    for (int a = -3; a <= 3; a++) for (int b = -3; b <= 3; b++) T(a, g, b, (a + b & 1) == 0 ? po : w1);
                    for (int a = -1; a <= 1; a++) for (int b = -8; b <= -4; b++) for (int y = g + 1; y <= g + 3; y++) T(a, y, b, 0);
                    // portail et obélisques
                    for (int y = g + 1; y <= g + 4; y++) { T(-2, y, -8, rn); T(2, y, -8, rn); } for (int a = -2; a <= 2; a++) T(a, g + 5, -8, rn); for (int a = -1; a <= 1; a++) T(a, g + 4, -8, rn); T(0, g + 6, -8, en); T(-2, g + 5, -8, en); T(2, g + 5, -8, en);
                    foreach (int a in new[] { -5, 5 }) foreach (int b in new[] { -9, -12 }) { for (int y = g + 1; y <= g + 4; y++) T(a, y, b, y == g + 1 ? rn : w1); T(a, g + 5, b, en); }
                    foreach (int a in new[] { -3, 3 }) foreach (int b in new[] { -3, 3 }) { T(a, g + 1, b, rn); T(a, g + 2, b, glow); }
                    // salle du gardien : coque étanche, puis évidée
                    int F = s.F;
                    for (int a = -9; a <= 9; a++) for (int b = 10; b <= 28; b++) for (int y = F; y <= F + 8; y++)
                    {
                        bool wallC = Mathf.Abs(a) == 9 || b == 10 || b == 28 || y == F || y == F + 8; float dd = Mathf.Sqrt(a * a + (b - 19) * (b - 19));
                        byte v = !wallC ? (byte)0 : y == F ? (dd < 1.3f ? en : dd > 4.4f && dd < 5.5f ? rn : Mathf.Abs(a) == 7 && b > 11 && b < 27 ? glow : (a + b & 1) == 0 ? po : w1) : y == F + 1 || y == F + 7 ? rn : Wl(a, y, b);
                        T(a, y, b, v);
                    }
                    for (int b = 14; b <= 24; b += 5) foreach (int a in new[] { -5, 5 }) for (int y = F + 1; y <= F + 7; y++) T(a, y, b, y == F + 1 || y == F + 7 ? rn : y == F + 4 ? en : w1);
                    foreach (int a in new[] { -9, 9 }) for (int b = 13; b <= 25; b += 4) { T(a, F + 4, b, glow); T(a, F + 5, b, rn); T(a, F + 3, b, rn); }
                    for (int a = -2; a <= 2; a++) for (int b = 25; b <= 27; b++) T(a, F + 1, b, Mathf.Abs(a) == 2 || b == 25 ? rn : po);
                    for (int y = F + 2; y <= F + 6; y++) for (int a = -2; a <= 2; a++) { int q = Mathf.Abs(a) + Mathf.Abs(y - F - 4); if (q == 2 || q == 0) T(a, y, 28, en); }
                    // escalier
                    for (int i = 1; i <= StairN; i++) { int b = i - 1, yf = g - i; for (int a = -2; a <= 2; a++) for (int y = yf; y <= Mathf.Min(g - (b < 4 ? 0 : 1), yf + 5); y++) if (b < 10 && !(b < 4 && y == g)) T(a, y, b, y == yf ? po : Wl(a, y, b)); }
                    for (int i = 1; i <= StairN; i++) { int b = i - 1, yf = g - i; for (int a = -1; a <= 1; a++) for (int y = yf + 1; y <= yf + 4; y++) T(a, y, b, 0); if (i % 4 == 0) { T(-2, yf + 2, b, glow); T(2, yf + 2, b, glow); } }
                    s.Ok = true; Temple = s;
                }
            }
            bool NearTemple(int x, int z) { if (!Temple.Ok) return false; var q = Temple.At(0, 0, 8); return Mathf.Abs(q.x - x) < 30 && Mathf.Abs(q.z - z) < 30; }

            // ── Découvertes : monolithe ancien, avant-poste abandonné ──
            Monolith = new Vector3Int(0, -1, 0);
            if (!gas || rng.Next(2) == 0)
            {
                byte dark = (byte)Blocks.Find("Pierre runique"), core = (byte)Blocks.Find("Bloc d'énergie"), plate = (byte)Blocks.Find("Pierre noire polie");
                for (int t = 0; t < 30; t++)
                {
                    int x = rng.Next(14, SizeX - 14), z = rng.Next(14, SizeZ - 14), g = Ground(x, z);
                    float ds = Mathf.Sqrt((x - spx) * (x - spx) + (z - spz) * (z - spz));
                    if (g < 2 || g > 40 || ds < 16 || At(x, g + 1, z) != 0 || NearTemple(x, z)) continue;
                    for (int a = -4; a <= 4; a++) for (int b = -4; b <= 4; b++)
                    {
                        float d = Mathf.Sqrt(a * a + b * b); if (d > 4.4f) continue;
                        for (int y = g + 1; y < g + 18; y++) if (InBounds(x + a, y, z + b)) Put(x + a, y, z + b, 0);
                        for (int y = Mathf.Max(1, g - 4); y <= g; y++) Put(x + a, y, z + b, y == g ? (d > 3.4f ? dark : plate) : rock);
                    }
                    Monolith = new Vector3Int(x, g, z);
                    for (int y = 1; y <= 13; y++) for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    {
                        if (y > 10 && Mathf.Abs(a) + Mathf.Abs(b) > 13 - y) continue;
                        bool line = a == 0 && b == 0 || (y % 4 == 2 && Mathf.Abs(a) + Mathf.Abs(b) == 1);
                        Put(x + a, g + y, z + b, line ? core : dark);
                    }
                    foreach (var q in new[] { new Vector2Int(3, 3), new Vector2Int(-3, 3), new Vector2Int(3, -3), new Vector2Int(-3, -3) }) { Put(x + q.x, g + 1, z + q.y, dark); Put(x + q.x, g + 2, z + q.y, core); }
                    break;
                }
            }
            if (!gas)
            {
                byte metal = (byte)Blocks.Find("Bloc d'acier"), grid = (byte)Blocks.Find("Fer quadrillé"), glass = (byte)Blocks.Find("Verre"), lamp = (byte)Blocks.Find("Lanterne marine"), mach = (byte)Blocks.Find("Bloc de machine"), solar = (byte)Blocks.Find("Panneau solaire");
                for (int t = 0; t < 40; t++)
                {
                    int x = rng.Next(12, SizeX - 12), z = rng.Next(12, SizeZ - 12), g = Ground(x, z);
                    float ds = Mathf.Sqrt((x - spx) * (x - spx) + (z - spz) * (z - spz));
                    if (g < 2 || g > 34 || ds < 12 || ds > 46 || NearTemple(x, z) || At(x, g + 1, z) != 0 || Mathf.Abs(Ground(x + 4, z) - g) > 2 || Mathf.Abs(Ground(x - 4, z) - g) > 2) continue;
                    for (int a = -5; a <= 5; a++) for (int b = -5; b <= 5; b++)
                    {
                        float d = Mathf.Sqrt(a * a + b * b);
                        if (d < 5.3f) { for (int y = g + 1; y < g + 9; y++) Put(x + a, y, z + b, 0); for (int y = Mathf.Max(1, g - 4); y < g; y++) if (At(x + a, y, z + b) == 0) Put(x + a, y, z + b, rock); Put(x + a, g, z + b, d > 4.3f ? metal : grid); }
                        for (int y = 1; y <= 5; y++)
                        {
                            float r = Mathf.Sqrt(a * a + b * b + y * y * 0.95f);
                            if (r > 5.1f || r < 4.1f) continue;
                            bool door = b <= -3 && Mathf.Abs(a) <= 1 && y <= 3;
                            if (!door) Put(x + a, g + y, z + b, (Mathf.Abs(a) == Mathf.Abs(b) || y == 1) ? metal : glass);
                        }
                    }
                    Put(x, g + 5, z, lamp); Put(x + 2, g + 1, z + 2, mach); Put(x - 2, g + 1, z + 2, mach); Put(x - 2, g + 2, z + 2, solar); Put(x + 3, g + 1, z, (byte)Blocks.Find("Établi")); Put(x - 3, g + 1, z, (byte)Blocks.Find("Bois de caisse"));
                    for (int y = 1; y <= 6; y++) Put(x + 6, g + y, z + 3, metal); Put(x + 6, g + 7, z + 3, lamp);
                    break;
                }
            }
            int sy = Ground(spx, spz) + 1;
            return new Vector3(spx + 0.5f, sy + 0.05f, spz + 0.5f);
        }
    }
}
