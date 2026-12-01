using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Grande arène romaine elliptique (inspirée des amphithéâtres antiques) : piste de sable, mur du podium
    /// avec lanternes, gradins en marches (cavea) coupés par des allées, façade de trois étages d'arcades
    /// surmontée d'un attique à oriflammes, deux grandes portes sur le grand axe et la loge de l'empereur.
    /// </summary>
    public static class ArenaBuilder
    {
        public const int Ground = 20;
        const float A0 = 26f, B0 = 18f;   // piste (demi-axes)
        const float A1 = 46f, B1 = 36f;   // extérieur de la façade
        const int FacadeH = 26;

        public static void Build(VoxelWorld w, int seed)
        {
            var rng = new System.Random(seed);
            int cx = VoxelWorld.SizeX / 2, cz = VoxelWorld.SizeZ / 2;
            int g = Ground;
            Block gres = Blocks.Find("Grès"), lisse = Blocks.Find("Pierre lisse"), quartz = Blocks.Find("Quartz sculpté"), pilier = Blocks.Find("Pilier de quartz");
            Block lamp = Block.Glow, red = Block.WoolRed, yellow = Block.WoolYellow, gold = Block.Gold, sand = Block.Sand, gravel = Block.Gravel;
            Block briques = Blocks.Find("Briques de pierre");

            // Terrain plat tout autour
            for (int x = 0; x < VoxelWorld.SizeX; x++)
                for (int z = 0; z < VoxelWorld.SizeZ; z++)
                    for (int y = 0; y <= g; y++)
                        w.SetRaw(x, y, z, y == 0 ? Block.Bedrock : y < g - 3 ? Block.Stone : y < g ? Block.Dirt : Block.Grass);

            for (int x = 0; x < VoxelWorld.SizeX; x++)
                for (int z = 0; z < VoxelWorld.SizeZ; z++)
                {
                    float dx = x + 0.5f - cx, dz = z + 0.5f - cz;
                    float rIn = Mathf.Sqrt(dx * dx / (A0 * A0) + dz * dz / (B0 * B0));
                    if (rIn <= 1f)
                    {
                        // Piste de sable
                        w.SetRaw(x, g, z, sand);
                        w.SetRaw(x, g - 1, z, sand);
                        continue;
                    }
                    float t = EllipseT(dx, dz);
                    if (t > 1f) continue;

                    // Angle le long de la façade (pour les arcades et les pilastres)
                    float ang = Mathf.Atan2(dz / B1, dx / A1);
                    float cell = (ang + Mathf.PI) / (2f * Mathf.PI) * 72f;
                    float u = cell - Mathf.Floor(cell);

                    if (t < 0.06f)
                    {
                        // Mur du podium (4 blocs) avec une lanterne de temps en temps
                        for (int y = g; y <= g + 3; y++) w.SetRaw(x, y, z, lisse);
                        w.SetRaw(x, g + 4, z, quartz);
                        if (u < 0.12f && Mathf.FloorToInt(cell) % 3 == 0) w.SetRaw(x, g + 3, z, lamp);
                    }
                    else if (t < 0.86f)
                    {
                        // Gradins : une marche d'un bloc par rangée, allée de circulation tous les 5 rangs
                        int k = Mathf.FloorToInt((t - 0.06f) / 0.8f * 16f);
                        int top = g + 4 + k;
                        for (int y = g; y < top; y++) w.SetRaw(x, y, z, gres);
                        w.SetRaw(x, top, z, k % 5 == 4 ? lisse : gres);
                    }
                    else
                    {
                        // Façade : trois étages d'arcades + attique
                        bool outer = t > 0.95f;
                        for (int y = g; y <= g + FacadeH; y++)
                        {
                            int ly = y - g;
                            int story = ly / 7, sy = ly % 7;
                            Block b = gres;
                            if (sy == 0 && ly > 0) b = lisse;                 // corniche entre les étages
                            if (ly >= 21) b = sy == 0 ? lisse : gres;          // attique
                            if (ly == FacadeH) b = quartz;
                            bool pilaster = u < 0.14f || u > 0.86f;
                            if (outer && pilaster && ly < 21 && sy != 0) b = pilier;
                            bool opening = story < 3 && sy >= 1 && sy <= 5 && u > 0.24f && u < 0.76f;
                            if (opening && sy == 5 && (u < 0.32f || u > 0.68f)) opening = false; // arrondi de l'arche
                            if (ly >= 21 && sy >= 2 && sy <= 3 && u > 0.42f && u < 0.58f && outer) opening = true; // petites fenêtres de l'attique
                            if (opening && t > 0.89f) b = Block.Air;
                            if (b != Block.Air) w.SetRaw(x, y, z, b);
                        }
                        // Oriflammes sur l'attique
                        if (outer && Mathf.FloorToInt(cell) % 6 == 0 && u > 0.45f && u < 0.55f)
                            for (int y = g + FacadeH + 1; y <= g + FacadeH + 4; y++) w.SetRaw(x, y, z, y >= g + FacadeH + 3 ? yellow : red);
                    }
                }

            // Grandes portes sur le grand axe (tunnels de 5 de large et 6 de haut) et chemins de gravier
            foreach (int side in new[] { -1, 1 })
            {
                for (int x = 0; x < VoxelWorld.SizeX; x++)
                {
                    float dx = x + 0.5f - cx;
                    if (Mathf.Sign(dx) != side) continue;
                    for (int dz = -2; dz <= 2; dz++)
                    {
                        int z = cz + dz;
                        float rIn = Mathf.Abs(dx) / A0;
                        if (rIn <= 1f) continue;
                        float t = EllipseT(dx, dz + 0.5f);
                        if (t <= 1.02f)
                        {
                            for (int y = g + 1; y <= g + 6; y++) w.SetRaw(x, y, z, Block.Air);
                            w.SetRaw(x, g, z, sand);
                            // Linteau de l'arche
                            w.SetRaw(x, g + 7, z, quartz);
                        }
                        else w.SetRaw(x, g, z, gravel);
                    }
                }
                // Bannières au-dessus de la porte, côté extérieur
                int gx = cx + side * Mathf.RoundToInt(A1) - side;
                for (int dz = -3; dz <= 3; dz += 6)
                    for (int y = g + 8; y <= g + 14; y++) w.SetRaw(gx + side, y, cz + dz, y == g + 14 ? yellow : red);
            }

            // Loge de l'empereur (côté nord), dorée, sous un dais rouge
            int lz = cz + Mathf.RoundToInt(B0) + 2;
            for (int x = cx - 4; x <= cx + 4; x++)
                for (int z = lz; z <= lz + 4; z++)
                {
                    for (int y = g + 1; y <= g + 6; y++) w.SetRaw(x, y, z, briques);
                    w.SetRaw(x, g + 7, z, gold);
                    for (int y = g + 8; y <= g + 10; y++) w.SetRaw(x, y, z, Block.Air);
                    if ((x == cx - 4 || x == cx + 4) && (z == lz || z == lz + 4)) for (int y = g + 8; y <= g + 10; y++) w.SetRaw(x, y, z, pilier);
                    w.SetRaw(x, g + 11, z, red);
                }
            w.SetRaw(cx, g + 8, lz + 3, gold); // trône

            // Quelques colonnes et obstacles sur la piste pour les combats
            foreach (var p in new[] { new Vector2Int(-12, 0), new Vector2Int(12, 0), new Vector2Int(0, -9), new Vector2Int(0, 9) })
            {
                for (int y = g + 1; y <= g + 4; y++) w.SetRaw(cx + p.x, y, cz + p.y, pilier);
                w.SetRaw(cx + p.x, g + 5, cz + p.y, lamp);
            }

            // Cyprès et arbres autour de l'arène
            var log = Blocks.Find("Bois de sapin"); var leaves = Blocks.Find("Feuilles de sapin");
            for (int i = 0; i < 60; i++)
            {
                int x = rng.Next(3, VoxelWorld.SizeX - 3), z = rng.Next(3, VoxelWorld.SizeZ - 3);
                if (EllipseT(x + 0.5f - cx, z + 0.5f - cz) < 1.15f || Mathf.Abs(z - cz) < 5) continue;
                int h = 4 + rng.Next(3);
                for (int y = g + 1; y <= g + h; y++) w.SetRaw(x, y, z, log);
                for (int y = g + 2; y <= g + h + 2; y++)
                    for (int ox = -1; ox <= 1; ox++)
                        for (int oz = -1; oz <= 1; oz++)
                            if ((ox == 0 && oz == 0 && y <= g + h) || (Mathf.Abs(ox) + Mathf.Abs(oz) == 2 && y > g + h)) continue;
                            else if (w.Get(x + ox, y, z + oz) == Block.Air) w.SetRaw(x + ox, y, z + oz, leaves);
            }
        }

        /// <summary>Position radiale entre la piste (0) et l'extérieur de la façade (1) : ellipses intermédiaires.</summary>
        public static float EllipseT(float dx, float dz)
        {
            float lo = 0f, hi = 1.6f;
            for (int i = 0; i < 18; i++)
            {
                float t = (lo + hi) * 0.5f;
                float a = Mathf.Lerp(A0, A1, t), b = Mathf.Lerp(B0, B1, t);
                if (dx * dx / (a * a) + dz * dz / (b * b) > 1f) lo = t; else hi = t;
            }
            float res = (lo + hi) * 0.5f;
            if (res >= 1.59f) res = 2f;
            // Entre la piste et t = 0 : renvoie une valeur négative
            if (dx * dx / (A0 * A0) + dz * dz / (B0 * B0) <= 1f) return -1f;
            return res;
        }
    }
}
