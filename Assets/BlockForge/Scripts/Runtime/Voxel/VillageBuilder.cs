using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Village généré près du point de départ : place aplanie, puits central, 4 maisons (pierre, planches, vitres, toit),
    /// une forge, un champ irrigué, des chemins et des lampadaires.
    /// </summary>
    public static class VillageBuilder
    {
        const int Half = 13;

        /// <summary>Choisit un terrain assez plat à 26–40 blocs du centre. Renvoie faux si aucun ne convient.</summary>
        public static bool FindSite(VoxelWorld w, int[,] heights, out Vector3Int center)
        {
            center = default;
            float best = float.MaxValue;
            int cx0 = VoxelWorld.SizeX / 2, cz0 = VoxelWorld.SizeZ / 2;
            for (int a = 0; a < 360; a += 20)
                for (int r = 26; r <= 40; r += 4)
                {
                    int cx = cx0 + Mathf.RoundToInt(Mathf.Cos(a * Mathf.Deg2Rad) * r);
                    int cz = cz0 + Mathf.RoundToInt(Mathf.Sin(a * Mathf.Deg2Rad) * r);
                    if (cx - Half < 2 || cz - Half < 2 || cx + Half >= VoxelWorld.SizeX - 2 || cz + Half >= VoxelWorld.SizeZ - 2) continue;
                    float sum = 0, sum2 = 0; int n = 0; bool wet = false;
                    for (int x = -Half; x <= Half; x += 3)
                        for (int z = -Half; z <= Half; z += 3)
                        {
                            int h = heights[cx + x, cz + z];
                            if (h <= VoxelWorld.SeaLevel + 1) wet = true;
                            sum += h; sum2 += h * h; n++;
                        }
                    if (wet) continue;
                    float mean = sum / n, varc = sum2 / n - mean * mean;
                    if (varc < best) { best = varc; center = new Vector3Int(cx, Mathf.RoundToInt(mean), cz); }
                }
            Debug.Log("[Village] meilleur site " + center + " variance " + best);
            return best < 40f;
        }

        public static void Build(VoxelWorld w, Vector3Int c)
        {
            int y0 = c.y;
            Block grass = Block.Grass, dirt = Block.Dirt;
            Block cobble = Block.Cobble, planks = Block.Planks, log = Block.Log;
            Block glass = Blocks.Find("Verre"), path = Blocks.Find("Chemin de terre"), farm = Blocks.Find("Terre labourée");
            Block lamp = Blocks.Find("Lampe"), brick = Block.Brick, stoneBricks = Blocks.Find("Briques de pierre");
            Block darkPlanks = Blocks.Find("Planches de chêne noir"), spruce = Blocks.Find("Planches de sapin"), hay = Blocks.Find("Botte de foin");
            Block furnace = Blocks.Find("Fourneau"), table = Blocks.Find("Établi"), shelf = Blocks.Find("Bibliothèque"), pumpkin = Blocks.Find("Citrouille");

            // 1) Aplanir la place
            for (int x = -Half; x <= Half; x++)
                for (int z = -Half; z <= Half; z++)
                {
                    int bx = c.x + x, bz = c.z + z;
                    for (int y = Mathf.Max(1, y0 - 4); y < y0; y++) if (!Blocks.Solid(w.Get(bx, y, bz))) w.SetRaw(bx, y, bz, dirt);
                    w.SetRaw(bx, y0 - 1, bz, grass);
                    for (int y = y0; y < y0 + 14; y++) w.SetRaw(bx, y, bz, Block.Air);
                }

            // 2) Chemins en croix et puits central
            for (int i = -Half; i <= Half; i++) { w.SetRaw(c.x + i, y0 - 1, c.z, path); w.SetRaw(c.x, y0 - 1, c.z + i, path); w.SetRaw(c.x + i, y0 - 1, c.z + 1, path); w.SetRaw(c.x + 1, y0 - 1, c.z + i, path); }
            for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                {
                    bool ring = Mathf.Abs(x) == 2 || Mathf.Abs(z) == 2;
                    w.SetRaw(c.x + x, y0 - 1, c.z + z, ring ? cobble : Block.Water);
                    w.SetRaw(c.x + x, y0 - 2, c.z + z, ring ? cobble : Block.Water);
                    if (ring) w.SetRaw(c.x + x, y0, c.z + z, cobble);
                }
            foreach (var p in new[] { new Vector2Int(-2, -2), new Vector2Int(2, -2), new Vector2Int(-2, 2), new Vector2Int(2, 2) })
                for (int y = 1; y <= 2; y++) w.SetRaw(c.x + p.x, y0 + y, c.z + p.y, log);
            for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++) w.SetRaw(c.x + x, y0 + 3, c.z + z, planks);

            // 3) Maisons aux quatre coins (porte tournée vers le puits)
            House(w, c.x - 9, y0, c.z - 9, 1, 1, cobble, planks, log, glass, spruce, table, shelf);
            House(w, c.x + 5, y0, c.z - 9, -1, 1, cobble, spruce, log, glass, darkPlanks, table, shelf);
            House(w, c.x - 9, y0, c.z + 5, 1, -1, stoneBricks, planks, log, glass, brick, furnace, shelf);

            // 4) Forge (ouverte) au 4e coin
            for (int x = 5; x <= 9; x++)
                for (int z = 5; z <= 9; z++)
                {
                    w.SetRaw(c.x + x, y0 - 1, c.z + z, cobble);
                    bool corner = (x == 5 || x == 9) && (z == 5 || z == 9);
                    if (corner) for (int y = 0; y < 3; y++) w.SetRaw(c.x + x, y0 + y, c.z + z, log);
                    w.SetRaw(c.x + x, y0 + 3, c.z + z, x == 7 && z == 7 ? lamp : brick);
                }
            w.SetRaw(c.x + 8, y0, c.z + 8, furnace); w.SetRaw(c.x + 8, y0 + 1, c.z + 8, furnace);
            w.SetRaw(c.x + 7, y0, c.z + 8, Blocks.Find("Bloc de fer")); w.SetRaw(c.x + 6, y0, c.z + 8, table);

            // 5) Champ irrigué
            for (int x = -12; x <= -6; x++)
                for (int z = -3; z <= 3; z++)
                {
                    if (z == 0) { w.SetRaw(c.x + x, y0 - 1, c.z + z, Block.Water); continue; }
                    w.SetRaw(c.x + x, y0 - 1, c.z + z, farm);
                    if ((x + z) % 4 == 0) w.SetRaw(c.x + x, y0, c.z + z, (x % 2 == 0) ? pumpkin : hay);
                }

            // 6) Lampadaires
            foreach (var p in new[] { new Vector2Int(4, 4), new Vector2Int(-4, 4), new Vector2Int(4, -4), new Vector2Int(-4, -4), new Vector2Int(12, 0), new Vector2Int(-12, 5), new Vector2Int(0, 12), new Vector2Int(0, -12) })
            {
                for (int y = 0; y < 3; y++) w.SetRaw(c.x + p.x, y0 + y, c.z + p.y, Blocks.Find("Bois de chêne noir"));
                w.SetRaw(c.x + p.x, y0 + 3, c.z + p.y, lamp);
            }
        }

        static void House(VoxelWorld w, int x0, int y0, int z0, int doorDirX, int doorDirZ, Block baseB, Block wall, Block log, Block glass, Block roof, Block furniture, Block shelf)
        {
            const int S = 5, H = 4;
            for (int x = 0; x < S; x++)
                for (int z = 0; z < S; z++)
                {
                    w.SetRaw(x0 + x, y0 - 1, z0 + z, baseB);
                    bool edge = x == 0 || z == 0 || x == S - 1 || z == S - 1;
                    bool corner = (x == 0 || x == S - 1) && (z == 0 || z == S - 1);
                    for (int y = 0; y < H; y++)
                    {
                        Block b = Block.Air;
                        if (edge) b = corner ? log : (y == 0 ? baseB : wall);
                        if (edge && !corner && y == 1 && (x == 2 || z == 2)) b = glass;
                        w.SetRaw(x0 + x, y0 + y, z0 + z, b);
                    }
                }
            // Porte (2 blocs de haut) du côté du puits
            int dx = doorDirX > 0 ? S - 1 : 0, dz = 2;
            if (doorDirZ != 0 && doorDirX == 0) { dx = 2; dz = doorDirZ > 0 ? S - 1 : 0; }
            w.SetRaw(x0 + dx, y0, z0 + dz, Block.Air);
            w.SetRaw(x0 + dx, y0 + 1, z0 + dz, Block.Air);
            // Mobilier
            w.SetRaw(x0 + 1, y0, z0 + 1, furniture);
            w.SetRaw(x0 + 3, y0, z0 + 1, shelf);
            w.SetRaw(x0 + 3, y0, z0 + 3, Blocks.Find("Laine rouge"));
            w.SetRaw(x0 + 2, y0 + H + 1, z0 + 2, Blocks.Find("Lampe"));   // suspendue sous le toit : intérieur chaleureux, fenêtres éclairées la nuit
            // Toit en pyramide
            for (int l = 0; l < 3; l++)
                for (int x = -1 + l; x <= S - l; x++)
                    for (int z = -1 + l; z <= S - l; z++)
                        if (x == -1 + l || z == -1 + l || x == S - l || z == S - l || l == 2)
                            w.SetRaw(x0 + x, y0 + H + l, z0 + z, roof);
        }
    }
}
