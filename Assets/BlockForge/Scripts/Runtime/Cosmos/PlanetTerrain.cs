using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// Relief des planètes : une fonction pure (graine + coordonnées → hauteur). Les blocs autour du joueur et le paysage
    /// lointain utilisent la même, si bien que l'horizon prolonge exactement le terrain sur lequel on marche.
    /// </summary>
    public static class PlanetTerrain
    {
        public const int Sea = VoxelWorld.SeaLevel;

        static float N(float x, float z) => Mathf.PerlinNoise(x + 5000f, z + 5000f);

        static float Fbm(float x, float z, int oct)
        {
            float s = 0f, a = 1f, n = 0f;
            for (int i = 0; i < oct; i++) { s += a * N(x + i * 37.1f, z - i * 21.7f); n += a; a *= 0.5f; x *= 2.03f; z *= 2.03f; }
            return s / n;
        }

        static float Ridge(float x, float z, int oct)
        {
            float s = 0f, a = 1f, n = 0f;
            for (int i = 0; i < oct; i++) { float r = 1f - Mathf.Abs(N(x + i * 13.7f, z + i * 41.3f) * 2f - 1f); s += a * r * r; n += a; a *= 0.5f; x *= 2.1f; z *= 2.1f; }
            return s / n;
        }

        static float Hash(int x, int z, int seed)
        {
            unchecked { uint h = (uint)(x * 374761393 + z * 668265263 + seed * 974711); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xffffff) / 16777215f; }
        }

        /// <summary>Hauteur du sol (en blocs). e = distance au-delà du bord du monde en blocs (les montagnes grandissent au loin).</summary>
        public static float Height(PlanetDef p, float x, float z, float e = 0f)
        {
            float k = p.Freq, ox = p.Seed % 977 * 3.1f, oz = p.Seed % 631 * 5.7f;
            float X = x * k + ox, Z = z * k + oz;
            // déformation du domaine : des formes moins régulières
            float wx = (N(X * 0.011f, Z * 0.011f) - 0.5f) * 34f, wz = (N(X * 0.011f + 77f, Z * 0.011f - 31f) - 0.5f) * 34f;
            X += wx; Z += wz;
            float n = Fbm(X * 0.014f, Z * 0.014f, 5);
            float h = Sea + 3.2f + (n - 0.46f) * 2.4f * p.Amp;
            if (p.Type == PlanetType.Ocean) h = Sea - 6.5f + Mathf.Max(0f, Fbm(X * 0.02f, Z * 0.02f, 4) - 0.50f) * 62f + (n - 0.5f) * 5f;
            float big = N(X * 0.0052f + 9f, Z * 0.0052f + 3f);
            float m = Ridge(X * 0.0125f, Z * 0.0125f, 4);
            float mask = Mathf.SmoothStep(0f, 1f, (big - 0.38f) * 3.2f);
            h += m * m * mask * p.Mount * 1.5f;
            if (p.Mesa > 0f)
            {
                float q = Fbm(X * 0.017f + 40f, Z * 0.017f - 12f, 3);
                float s1 = Mathf.SmoothStep(0f, 1f, (q - 0.52f) * 22f), s2 = Mathf.SmoothStep(0f, 1f, (q - 0.60f) * 24f);
                h += s1 * p.Mesa * 0.6f + s2 * p.Mesa * 0.4f;
            }
            if (p.Dune > 0f)
            {
                float d = Mathf.Sin(X * 0.16f + Fbm(X * 0.03f, Z * 0.03f, 2) * 9f);
                h += (1f - Mathf.Abs(d)) * p.Dune;
            }
            if (p.Crater > 0f)
            {
                for (int l = 0; l < 2; l++)
                {
                    float cs = l == 0 ? 46f : 19f; float cxf = X / cs, czf = Z / cs;
                    int ix = Mathf.FloorToInt(cxf), iz = Mathf.FloorToInt(czf);
                    for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    {
                        int gx = ix + a, gz = iz + b;
                        if (Hash(gx, gz, p.Seed + l * 7) < 0.45f) continue;
                        float px = gx + 0.3f + 0.4f * Hash(gx, gz, p.Seed + 1), pz = gz + 0.3f + 0.4f * Hash(gx, gz, p.Seed + 2);
                        float rr = 0.22f + 0.26f * Hash(gx, gz, p.Seed + 3);
                        float d = Mathf.Sqrt((cxf - px) * (cxf - px) + (czf - pz) * (czf - pz)) / rr;
                        float dep = p.Crater * (l == 0 ? 1f : 0.4f) * (rr / 0.4f);
                        if (d < 1f) h += dep * (d * d * 1.25f - 1f);
                        else if (d < 1.7f) h += dep * 0.25f * (1.7f - d) / 0.7f;
                    }
                }
            }
            if (e > 0f && p.FarMount > 0f)
            {
                float fr = Ridge(X * 0.0031f + 50f, Z * 0.0031f, 4);
                h += fr * fr * fr * Mathf.SmoothStep(0f, 1f, (e - 90f) / 700f) * p.FarMount * 2.2f;
                h += (Fbm(X * 0.004f, Z * 0.004f, 3) - 0.45f) * Mathf.Clamp01((e - 60f) / 900f) * 50f;
                return h;
            }
            return e > 0f ? h : Mathf.Clamp(h, 4f, 47f);
        }
    }
}
