using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Map « Île tropicale » : un océan tout autour, une grande île avec plages de sable blanc, jungle de palmiers,
    /// un volcan avec un lac de lave au sommet, un ponton de pêche, un bateau pirate, des paillotes, des récifs de corail
    /// et de petits îlots. Idéale pour la pêche, la nage et le grappin.
    /// </summary>
    public sealed partial class VoxelWorld
    {
        public const int IslandMap = 6;

        void GenerateIsland(int seed)
        {
            var rng = new System.Random(seed);
            int W = SeaLevel;
            int cx = SizeX / 2, cz = SizeZ / 2;
            Block palmLog = Blocks.Find("Bois de palmier"), palmLeaves = Blocks.Find("Feuilles de palmier"), palmPlanks = Blocks.Find("Planches de palmier");
            Block jungleLog = Blocks.Find("Bois de jungle"), jungleLeaves = Blocks.Find("Feuilles de jungle");
            Block darkPlanks = Blocks.Find("Planches de chêne noir"), darkLog = Blocks.Find("Bois de chêne noir");
            Block magma = Blocks.Find("Magma"), hay = Blocks.Find("Botte de foin"), lantern = Blocks.Find("Lanterne marine");
            Block coralR = Blocks.Find("Corail rouge"), coralB = Blocks.Find("Corail bleu"), coralP = Blocks.Find("Corail rose");
            Block basalt = Blocks.Find("Roche infernale"), moss = Blocks.Find("Mousse"), sandstone = Blocks.Find("Grès");
            if (palmLog == Block.Air) palmLog = Block.Log; if (palmLeaves == Block.Air) palmLeaves = Block.Leaves; if (palmPlanks == Block.Air) palmPlanks = Block.Planks;
            if (jungleLog == Block.Air) jungleLog = Block.Log; if (jungleLeaves == Block.Air) jungleLeaves = Block.Leaves;
            if (darkPlanks == Block.Air) darkPlanks = Block.Planks; if (darkLog == Block.Air) darkLog = Block.Log;
            if (magma == Block.Air) magma = Block.Glow; if (hay == Block.Air) hay = Block.WoolYellow; if (lantern == Block.Air) lantern = Block.Glow;
            if (basalt == Block.Air) basalt = Block.Obsidian; if (moss == Block.Air) moss = Block.Grass; if (sandstone == Block.Air) sandstone = Block.Sand;

            float off1 = seed % 113, off2 = seed % 71 + 17.3f;
            int vx = cx + 16, vz = cz + 14;          // volcan (nord-est de l'île)
            var heights = new int[SizeX, SizeZ];
            var kind = new byte[SizeX, SizeZ];       // 0 mer, 1 plage, 2 herbe, 3 roche volcanique
            for (int x = 0; x < SizeX; x++)
                for (int z = 0; z < SizeZ; z++)
                {
                    // rayon de l'île déformé par du bruit
                    float ang = Mathf.Atan2(z - cz, x - cx);
                    float r = 36f + (Mathf.PerlinNoise(Mathf.Cos(ang) * 1.7f + off1, Mathf.Sin(ang) * 1.7f + off2) - 0.5f) * 18f;
                    float d = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz));
                    float t = d / r;                  // < 1 : île
                    int h;
                    if (t < 1f)
                    {
                        float inland = Mathf.Clamp01((1f - t) / 0.35f);
                        float n = Mathf.PerlinNoise(x * 0.08f + off1, z * 0.08f + off2);
                        h = W + 1 + Mathf.RoundToInt(inland * (2f + n * 5f));
                        kind[x, z] = (byte)(inland < 0.22f ? 1 : 2);
                    }
                    else
                    {
                        // fond marin qui descend, avec quelques hauts-fonds
                        float deep = Mathf.Clamp01((t - 1f) / 0.6f);
                        float n = Mathf.PerlinNoise(x * 0.11f + off2, z * 0.11f + off1);
                        h = W - 1 - Mathf.RoundToInt(deep * 9f) + Mathf.RoundToInt((n - 0.5f) * 3f);
                        kind[x, z] = 0;
                    }
                    // volcan
                    float dv = Vector2.Distance(new Vector2(x, z), new Vector2(vx, vz));
                    if (dv < 20f)
                    {
                        float k = 1f - dv / 20f;
                        int cone = W + 2 + Mathf.RoundToInt(k * k * 26f + k * 6f);
                        if (dv < 4.5f) cone = W + 26 - Mathf.RoundToInt((4.5f - dv) * 1.2f);   // cratère
                        if (cone > h) { h = cone; if (k > 0.35f) kind[x, z] = 3; }
                    }
                    heights[x, z] = Mathf.Clamp(h, 3, Height - 4);
                }
            // petits îlots
            var islets = new[] { new Vector2Int(14, 18), new Vector2Int(112, 24), new Vector2Int(20, 108), new Vector2Int(108, 110) };
            foreach (var il in islets)
                for (int x = il.x - 5; x <= il.x + 5; x++) for (int z = il.y - 5; z <= il.y + 5; z++)
                {
                    if (!InBounds(x, 0, z)) continue;
                    float d = Vector2.Distance(new Vector2(x, z), il);
                    if (d > 4.6f) continue;
                    heights[x, z] = W + (d < 2.5f ? 2 : 1); kind[x, z] = 1;
                }
            // remplissage
            for (int x = 0; x < SizeX; x++)
                for (int z = 0; z < SizeZ; z++)
                {
                    int h = heights[x, z];
                    for (int y = 0; y <= h; y++)
                    {
                        Block b;
                        if (y == 0) b = Block.Bedrock;
                        else if (kind[x, z] == 3) b = y >= h - 1 ? ((x * 7 + z * 3 + y) % 5 == 0 ? Block.Obsidian : basalt) : Block.Stone;
                        else if (kind[x, z] == 2) b = y == h ? Block.Grass : y >= h - 3 ? Block.Dirt : Block.Stone;
                        else b = y >= h - 3 ? Block.Sand : y >= h - 5 ? sandstone : Block.Stone;
                        _blocks[Idx(x, y, z)] = (byte)b;
                    }
                    for (int y = h + 1; y <= W; y++) _blocks[Idx(x, y, z)] = (byte)Block.Water;
                }
            // lave dans le cratère
            for (int x = vx - 5; x <= vx + 5; x++) for (int z = vz - 5; z <= vz + 5; z++)
            {
                float d = Vector2.Distance(new Vector2(x, z), new Vector2(vx, vz));
                if (d > 4.2f) continue;
                int top = heights[x, z];
                Put(x, top, z, magma);
                if (d < 3f) Put(x, top - 1, z, magma);
            }
            // coulée de lave figée qui descend vers la mer
            for (int i = 0; i < 26; i++)
            {
                int x = vx + 3 + i, z = vz + Mathf.RoundToInt(Mathf.Sin(i * 0.4f) * 2f);
                if (!InBounds(x, 0, z)) break;
                int top = SurfaceY(x, z) - 1;
                if (top < W) break;
                Put(x, top, z, i % 3 == 0 ? magma : Block.Obsidian);
                Put(x, top, z + 1, Block.Obsidian);
            }
            // récifs de corail
            for (int i = 0; i < 160; i++)
            {
                int x = rng.Next(2, SizeX - 2), z = rng.Next(2, SizeZ - 2);
                if (kind[x, z] != 0) continue;
                int floor = heights[x, z];
                if (floor > W - 3) continue;
                var c = i % 3 == 0 ? coralR : i % 3 == 1 ? coralB : coralP;
                int hh = 1 + rng.Next(3);
                for (int y = 1; y <= hh && floor + y < W - 1; y++) Put(x, floor + y, z, c);
            }
            // palmiers (tronc penché + palmes) et arbres de jungle
            void Palm(int x, int z)
            {
                int y = SurfaceY(x, z);
                if (y <= W + 1 || y + 9 >= Height) return;
                int dx = rng.Next(2) == 0 ? 1 : -1, dz = rng.Next(2) == 0 ? 1 : -1;
                int hgt = 5 + rng.Next(3);
                int px = x, pz = z;
                for (int i = 0; i < hgt; i++)
                {
                    if (i == hgt / 2) px += dx;
                    if (i == hgt - 2) pz += dz;
                    Put(px, y + i, pz, palmLog);
                }
                int ty = y + hgt;
                Put(px, ty, pz, palmLeaves);
                for (int a = 0; a < 4; a++)
                {
                    int ax = a == 0 ? 1 : a == 1 ? -1 : 0, az = a == 2 ? 1 : a == 3 ? -1 : 0;
                    for (int s = 1; s <= 3; s++) Put(px + ax * s, ty - (s == 3 ? 1 : 0), pz + az * s, palmLeaves);
                    Put(px + (ax != 0 ? ax : 1) * 1, ty, pz + (az != 0 ? az : 1) * 1, palmLeaves);
                }
                if (rng.Next(3) == 0) Put(px + 1, ty - 1, pz, darkLog);   // noix de coco
            }
            for (int i = 0; i < 95; i++)
            {
                int x = rng.Next(4, SizeX - 4), z = rng.Next(4, SizeZ - 4);
                byte k = kind[x, z];
                if (k == 0 || k == 3) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(cx + 3, cz - 30)) < 6f) continue;   // point d'apparition dégagé
                if (k == 2 && rng.Next(3) == 0) Tree(x, SurfaceY(x, z), z, 6 + rng.Next(4), rng, jungleLog, jungleLeaves);
                else Palm(x, z);
            }
            foreach (var il in islets) Palm(il.x, il.y);
            // ponton de pêche au sud
            int pxs = cx + 3, pz0 = cz - 34;
            int beachZ = pz0;
            while (beachZ > 2 && _blocks[Idx(pxs, W + 1, beachZ)] != 0) beachZ--;
            for (int z = beachZ + 3; z >= Mathf.Max(2, beachZ - 18); z--)
                for (int x = pxs - 1; x <= pxs + 1; x++)
                {
                    Put(x, W + 1, z, palmPlanks);
                    if ((x == pxs - 1 || x == pxs + 1) && z % 4 == 0) { for (int y = heights[x, z] + 1; y <= W; y++) Put(x, y, z, palmLog); Put(x, W + 2, z, palmLog); }
                }
            int endZ = Mathf.Max(2, beachZ - 18);
            Put(pxs - 1, W + 3, endZ, lantern); Put(pxs + 1, W + 3, endZ, lantern);
            Put(pxs - 1, W + 2, endZ, palmLog); Put(pxs + 1, W + 2, endZ, palmLog);
            // paillotes sur la plage
            void Hut(int hx, int hz)
            {
                int y = SurfaceY(hx, hz);
                for (int x = hx - 2; x <= hx + 2; x++) for (int z = hz - 2; z <= hz + 2; z++)
                {
                    Put(x, y - 1, z, palmPlanks);
                    for (int yy = y; yy < y + 4; yy++) Put(x, yy, z, Block.Air);
                    bool corner = Mathf.Abs(x - hx) == 2 && Mathf.Abs(z - hz) == 2;
                    if (corner) for (int yy = y; yy < y + 3; yy++) Put(x, yy, z, palmLog);
                    Put(x, y + 3, z, hay);
                }
                for (int x = hx - 1; x <= hx + 1; x++) for (int z = hz - 1; z <= hz + 1; z++) Put(x, y + 4, z, hay);
                Put(hx, y + 5, hz, hay);
                Put(hx, y + 2, hz, lantern);
            }
            Hut(cx - 10, cz - 27); Hut(cx + 16, cz - 25); Hut(cx - 24, cz - 14);
            // bateau pirate à l'ouest
            int sx = 12, sz = cz - 4, L = 22;
            for (int i = 0; i < L; i++)
            {
                int z = sz + i;
                float f = i / (float)(L - 1);
                int half = Mathf.RoundToInt(Mathf.Lerp(1f, 3f, Mathf.Sin(f * Mathf.PI) * 1.2f));
                half = Mathf.Clamp(half, 1, 3);
                for (int y = W - 2; y <= W + 2; y++)
                    for (int x = sx - half; x <= sx + half; x++)
                    {
                        bool wall = Mathf.Abs(x - sx) == half || i == 0 || i == L - 1;
                        if (y == W - 2) Put(x, y, z, darkPlanks);
                        else if (y == W + 1 && !wall) Put(x, y, z, darkPlanks);       // pont
                        else if (wall) Put(x, y, z, y == W + 2 && (x + z) % 2 == 0 ? Block.Air : darkPlanks);
                        else Put(x, y, z, Block.Air);
                    }
            }
            // mâts et voiles
            foreach (int mz in new[] { sz + 7, sz + 15 })
            {
                for (int y = W + 2; y < W + 16; y++) Put(sx, y, mz, darkLog);
                for (int y = W + 6; y < W + 14; y++) for (int x = sx - 4; x <= sx + 4; x++) Put(x, y, mz + 1, (y == W + 13 || y == W + 6) ? darkLog : Block.WoolWhite);
            }
            Put(sx, W + 16, sz + 15, Block.WoolBlack); Put(sx + 1, W + 16, sz + 15, Block.WoolBlack);   // drapeau
            // coffre au trésor sur l'îlot du sud-ouest (bloc d'or enterré)
            Put(14, W + 2, 18, Block.Gold);
            _changedSinceSave = true;
            Debug.Log("[BlockForge] Île tropicale générée");
        }
    }
}
