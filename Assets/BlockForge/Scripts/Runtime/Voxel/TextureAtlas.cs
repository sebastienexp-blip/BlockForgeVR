using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Atlas de textures « pixel art » 16×16 généré par code (aucun fichier image) : 8×8 tuiles dans une image 128×128.
    /// </summary>
    public static class TextureAtlas
    {
        public const int Tile = 16;
        public const int Tiles = 8;
        public const int Size = Tile * Tiles;
        public static Texture2D Texture { get; private set; }

        static System.Random _rng;
        static Color32[] _px;

        public static Texture2D Build()
        {
            if (Texture != null) return Texture;
            _px = new Color32[Size * Size];
            _rng = new System.Random(1234);

            Noise(Blocks.TGrassTop, new Color(0.36f, 0.62f, 0.24f), 0.16f);
            GrassSide(Blocks.TGrassSide);
            Noise(Blocks.TDirt, new Color(0.47f, 0.32f, 0.2f), 0.18f);
            Noise(Blocks.TStone, new Color(0.5f, 0.5f, 0.52f), 0.12f); Speckle(Blocks.TStone, new Color(0.4f, 0.4f, 0.42f), 18);
            Cobble(Blocks.TCobble);
            Noise(Blocks.TSand, new Color(0.87f, 0.81f, 0.57f), 0.07f);
            LogSide(Blocks.TLogSide);
            LogTop(Blocks.TLogTop);
            Planks(Blocks.TPlanks);
            Leaves(Blocks.TLeaves);
            Bricks(Blocks.TBrick);
            Noise(Blocks.TBedrock, new Color(0.22f, 0.22f, 0.23f), 0.35f);
            Noise(Blocks.TSnow, new Color(0.95f, 0.97f, 1f), 0.03f);
            SnowSide(Blocks.TSnowSide);
            Ore(Blocks.TGold, new Color(0.98f, 0.8f, 0.22f));
            Ore(Blocks.TIron, new Color(0.84f, 0.84f, 0.87f));
            Noise(Blocks.TObsidian, new Color(0.13f, 0.07f, 0.22f), 0.15f); Speckle(Blocks.TObsidian, new Color(0.35f, 0.2f, 0.5f), 10);
            Glow(Blocks.TGlow);
            Wool(Blocks.TWoolRed, new Color(0.75f, 0.18f, 0.16f));
            Wool(Blocks.TWoolBlue, new Color(0.2f, 0.3f, 0.75f));
            Wool(Blocks.TWoolYellow, new Color(0.95f, 0.85f, 0.2f));
            Wool(Blocks.TWoolWhite, new Color(0.92f, 0.92f, 0.92f));
            Wool(Blocks.TWoolBlack, new Color(0.12f, 0.12f, 0.14f));
            TntSide(Blocks.TTntSide);
            TntTop(Blocks.TTntTop);
            Noise(Blocks.TGravel, new Color(0.55f, 0.52f, 0.5f), 0.25f);
            Noise(Blocks.TWater, new Color(0.25f, 0.45f, 0.85f), 0.08f);

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "BlockForgeAtlas"
            };
            tex.SetPixels32(_px);
            tex.Apply(false, true);
            Texture = tex;
            return tex;
        }

        /// <summary>Coin bas-gauche (UV) d'une tuile.</summary>
        public static Vector2 Uv(int tile)
        {
            int tx = tile % Tiles, ty = tile / Tiles;
            return new Vector2(tx / (float)Tiles, 1f - (ty + 1) / (float)Tiles);
        }

        // ───────────── Outils de dessin ─────────────
        static float R() => (float)_rng.NextDouble();

        static void Set(int tile, int x, int y, Color c)
        {
            int tx = tile % Tiles, ty = tile / Tiles;
            int px = tx * Tile + x;
            int py = (Tiles - 1 - ty) * Tile + y; // y = 0 en bas de la tuile
            _px[py * Size + px] = c;
        }

        static Color Vary(Color c, float amount)
        {
            float v = 1f + (R() - 0.5f) * 2f * amount;
            return new Color(Mathf.Clamp01(c.r * v), Mathf.Clamp01(c.g * v), Mathf.Clamp01(c.b * v), 1f);
        }

        static void Noise(int tile, Color c, float amount)
        {
            for (int y = 0; y < Tile; y++) for (int x = 0; x < Tile; x++) Set(tile, x, y, Vary(c, amount));
        }

        static void Speckle(int tile, Color c, int count)
        {
            for (int i = 0; i < count; i++) Set(tile, _rng.Next(Tile), _rng.Next(Tile), Vary(c, 0.1f));
        }

        static void GrassSide(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int edge = 12 - (int)(R() * 3f);
                    Set(tile, x, y, y >= edge ? Vary(new Color(0.36f, 0.62f, 0.24f), 0.15f) : Vary(new Color(0.47f, 0.32f, 0.2f), 0.18f));
                }
        }

        static void SnowSide(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int edge = 12 - (int)(R() * 3f);
                    Set(tile, x, y, y >= edge ? Vary(new Color(0.95f, 0.97f, 1f), 0.03f) : Vary(new Color(0.47f, 0.32f, 0.2f), 0.18f));
                }
        }

        static void Cobble(int tile)
        {
            Noise(tile, new Color(0.42f, 0.42f, 0.43f), 0.1f);
            for (int i = 0; i < 9; i++)
            {
                int cx = _rng.Next(Tile), cy = _rng.Next(Tile), r = 2 + _rng.Next(3);
                var c = Vary(new Color(0.55f, 0.55f, 0.56f), 0.12f);
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                        if (x * x + y * y <= r * r) Set(tile, (cx + x + Tile) % Tile, (cy + y + Tile) % Tile, Vary(c, 0.05f));
            }
            for (int i = 0; i < 20; i++) Set(tile, _rng.Next(Tile), _rng.Next(Tile), new Color(0.3f, 0.3f, 0.3f));
        }

        static void LogSide(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    float stripe = (x % 4 == 0) ? 0.75f : 1f;
                    Set(tile, x, y, Vary(new Color(0.4f, 0.28f, 0.15f) * stripe, 0.1f));
                }
        }

        static void LogTop(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    float d = Mathf.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f));
                    bool bark = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
                    var c = bark ? new Color(0.35f, 0.24f, 0.13f) : ((int)d % 3 == 0 ? new Color(0.62f, 0.48f, 0.28f) : new Color(0.72f, 0.57f, 0.34f));
                    Set(tile, x, y, Vary(c, 0.05f));
                }
        }

        static void Planks(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool seam = y % 4 == 0 || (x == ((y / 4) % 2 == 0 ? 5 : 12));
                    Set(tile, x, y, Vary(seam ? new Color(0.5f, 0.37f, 0.2f) : new Color(0.72f, 0.56f, 0.33f), 0.06f));
                }
        }

        static void Leaves(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(tile, x, y, R() < 0.18f ? new Color(0.1f, 0.28f, 0.1f) : Vary(new Color(0.22f, 0.52f, 0.2f), 0.25f));
        }

        static void Bricks(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int row = y / 4;
                    bool mortar = y % 4 == 3 || ((x + (row % 2 == 0 ? 0 : 4)) % 8 == 7);
                    Set(tile, x, y, mortar ? Vary(new Color(0.75f, 0.72f, 0.68f), 0.04f) : Vary(new Color(0.62f, 0.28f, 0.22f), 0.1f));
                }
        }

        static void Ore(int tile, Color c)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool border = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
                    Set(tile, x, y, Vary(border ? c * 0.7f : c, 0.07f));
                }
            for (int i = 0; i < 12; i++) Set(tile, 1 + _rng.Next(Tile - 2), 1 + _rng.Next(Tile - 2), Color.Lerp(c, Color.white, 0.6f));
        }

        static void Glow(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(tile, x, y, R() < 0.3f ? new Color(1f, 0.97f, 0.75f) : Vary(new Color(0.95f, 0.78f, 0.35f), 0.12f));
        }

        static void Wool(int tile, Color c)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(tile, x, y, Vary(((x + y) % 3 == 0) ? c * 0.88f : c, 0.05f));
        }

        static void TntSide(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool band = y >= 5 && y <= 10;
                    var c = band ? new Color(0.95f, 0.95f, 0.92f) : ((x % 4 == 0) ? new Color(0.65f, 0.12f, 0.1f) : new Color(0.85f, 0.2f, 0.15f));
                    Set(tile, x, y, Vary(c, 0.04f));
                }
            // « TNT » stylisé sur la bande blanche
            int[] letters = { 2, 3, 4, 7, 9, 11, 12, 13 };
            foreach (int x in letters) for (int y = 6; y <= 9; y++) Set(tile, x, y, new Color(0.1f, 0.1f, 0.1f));
        }

        static void TntTop(int tile)
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    float d = Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f);
                    Set(tile, x, y, Vary(d < 3 ? new Color(0.25f, 0.25f, 0.25f) : new Color(0.85f, 0.2f, 0.15f), 0.05f));
                }
        }
    }
}
