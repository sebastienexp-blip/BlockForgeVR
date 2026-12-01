using System;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Atlas de textures « pixel art » 16×16 entièrement dessiné par code (aucun fichier image, aucune texture copiée) :
    /// 32×32 tuiles dans une image 512×512. Chaque bloc demande ses tuiles via les peintres ci-dessous.
    /// </summary>
    public static class TextureAtlas
    {
        public const int Tile = 16;
        public const int Tiles = 32;
        public const int Size = Tile * Tiles;
        public static Texture2D Texture { get; private set; }

        static System.Random _rng = new System.Random(1234);
        static Color32[] _px;
        static int _next;

        /// <summary>Construit (une seule fois) l'atlas : force l'enregistrement de tous les blocs.</summary>
        public static Texture2D Build()
        {
            Blocks.EnsureBuilt();
            return Texture;
        }

        internal static void Begin()
        {
            _px = new Color32[Size * Size];
            _next = 0;
        }

        internal static void End()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "BlockForgeAtlas"
            };
            tex.SetPixels32(_px);
            tex.Apply(false, true);
            Texture = tex;
            _px = null;
        }

        /// <summary>Réserve une tuile et la peint.</summary>
        public static int New(Action<int> painter)
        {
            int t = Mathf.Min(_next++, Tiles * Tiles - 1);
            painter(t);
            return t;
        }

        /// <summary>Coin bas-gauche (UV) d'une tuile.</summary>
        public static Vector2 Uv(int tile)
        {
            int tx = tile % Tiles, ty = tile / Tiles;
            return new Vector2(tx / (float)Tiles, 1f - (ty + 1) / (float)Tiles);
        }

        // ───────────── Outils de dessin ─────────────
        static float R() => (float)_rng.NextDouble();

        public static void Set(int tile, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Tile || y >= Tile) return;
            int tx = tile % Tiles, ty = tile / Tiles;
            int px = tx * Tile + x;
            int py = (Tiles - 1 - ty) * Tile + y;
            _px[py * Size + px] = c;
        }

        static Color Vary(Color c, float amount)
        {
            float v = 1f + (R() - 0.5f) * 2f * amount;
            return new Color(Mathf.Clamp01(c.r * v), Mathf.Clamp01(c.g * v), Mathf.Clamp01(c.b * v), c.a);
        }

        static Color Shade(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

        // ───────────── Peintres ─────────────
        public static Action<int> Noise(Color c, float amount) => t =>
        {
            for (int y = 0; y < Tile; y++) for (int x = 0; x < Tile; x++) Set(t, x, y, Vary(c, amount));
        };

        public static Action<int> Speckled(Color c, Color s, int count, float amount = 0.1f) => t =>
        {
            Noise(c, amount)(t);
            for (int i = 0; i < count; i++) Set(t, _rng.Next(Tile), _rng.Next(Tile), Vary(s, 0.1f));
        };

        /// <summary>Pierre veinée (granite, marbre…).</summary>
        public static Action<int> Veined(Color c, Color vein, float amount = 0.08f) => t =>
        {
            Noise(c, amount)(t);
            for (int v = 0; v < 3; v++)
            {
                int x = _rng.Next(Tile);
                for (int y = 0; y < Tile; y++) { Set(t, x, y, Vary(vein, 0.08f)); if (R() < 0.4f) x += _rng.Next(3) - 1; }
            }
        };

        public static Action<int> Smooth(Color c, float border = 0.82f) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool e = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
                    Set(t, x, y, Vary(e ? Shade(c, border) : c, 0.025f));
                }
        };

        public static Action<int> Ore(Color stone, Color ore, int clusters = 5) => t =>
        {
            Speckled(stone, Shade(stone, 0.8f), 14)(t);
            for (int i = 0; i < clusters; i++)
            {
                int cx = 2 + _rng.Next(Tile - 4), cy = 2 + _rng.Next(Tile - 4);
                Set(t, cx, cy, ore); Set(t, cx + 1, cy, Shade(ore, 0.85f)); Set(t, cx, cy + 1, Shade(ore, 1.15f));
                if (R() < 0.6f) Set(t, cx + 1, cy + 1, Shade(ore, 0.7f));
            }
        };

        public static Action<int> MetalBlock(Color c) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool e = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
                    bool shine = (x + y) % 9 == 3 && x > 2 && x < 13;
                    Set(t, x, y, e ? Shade(c, 0.7f) : shine ? Color.Lerp(c, Color.white, 0.45f) : Vary(c, 0.04f));
                }
        };

        public static Action<int> Gem(Color c) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool e = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
                    bool facet = (x / 4 + y / 4) % 2 == 0;
                    Set(t, x, y, e ? Shade(c, 0.65f) : Vary(facet ? c : Shade(c, 0.85f), 0.05f));
                }
            for (int i = 0; i < 6; i++) Set(t, 2 + _rng.Next(12), 2 + _rng.Next(12), Color.Lerp(c, Color.white, 0.7f));
        };

        public static Action<int> Cobble(Color c) => t =>
        {
            Noise(Shade(c, 0.85f), 0.1f)(t);
            for (int i = 0; i < 9; i++)
            {
                int cx = _rng.Next(Tile), cy = _rng.Next(Tile), r = 2 + _rng.Next(3);
                var cc = Vary(Shade(c, 1.1f), 0.12f);
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                        if (x * x + y * y <= r * r) Set(t, (cx + x + Tile) % Tile, (cy + y + Tile) % Tile, Vary(cc, 0.05f));
            }
            for (int i = 0; i < 20; i++) Set(t, _rng.Next(Tile), _rng.Next(Tile), Shade(c, 0.6f));
        };

        public static Action<int> Mossy(Action<int> baseP, Color moss) => t =>
        {
            baseP(t);
            for (int i = 0; i < 70; i++) { int x = _rng.Next(Tile), y = _rng.Next(Tile); if ((x + y * 3) % 5 < 3) Set(t, x, y, Vary(moss, 0.15f)); }
        };

        public static Action<int> Cracked(Action<int> baseP, Color crack) => t =>
        {
            baseP(t);
            for (int k = 0; k < 2; k++)
            {
                int x = _rng.Next(Tile), y = _rng.Next(Tile);
                for (int i = 0; i < 10; i++) { Set(t, x, y, crack); x += _rng.Next(3) - 1; y += 1; }
            }
        };

        public static Action<int> Bricks(Color brick, Color mortar, int rowH = 4, int brickW = 8) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int row = y / rowH;
                    bool m = y % rowH == rowH - 1 || ((x + (row % 2 == 0 ? 0 : brickW / 2)) % brickW == brickW - 1);
                    Set(t, x, y, m ? Vary(mortar, 0.04f) : Vary(brick, 0.09f));
                }
        };

        public static Action<int> Tiles4(Color c) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool m = x % 8 == 0 || y % 8 == 0;
                    Set(t, x, y, m ? Shade(c, 0.72f) : Vary(c, 0.05f));
                }
        };

        public static Action<int> Chiseled(Color c) => t =>
        {
            Smooth(c)(t);
            for (int i = 3; i <= 12; i++) { Set(t, i, 3, Shade(c, 0.7f)); Set(t, i, 12, Shade(c, 0.7f)); Set(t, 3, i, Shade(c, 0.7f)); Set(t, 12, i, Shade(c, 0.7f)); }
            for (int i = 6; i <= 9; i++) for (int j = 6; j <= 9; j++) Set(t, i, j, Shade(c, 1.15f));
        };

        public static Action<int> Planks(Color c) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool seam = y % 4 == 0 || (x == ((y / 4) % 2 == 0 ? 5 : 12));
                    Set(t, x, y, Vary(seam ? Shade(c, 0.7f) : c, 0.06f));
                }
        };

        public static Action<int> LogSide(Color bark, bool stripes = true, Color? mark = null) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    float k = stripes && x % 4 == 0 ? 0.75f : 1f;
                    var c = Vary(Shade(bark, k), 0.1f);
                    if (mark.HasValue && R() < 0.12f && x % 4 != 0) c = mark.Value;
                    Set(t, x, y, c);
                }
        };

        public static Action<int> LogTop(Color bark, Color wood) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    float d = Mathf.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f));
                    bool edge = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
                    Set(t, x, y, Vary(edge ? bark : ((int)d % 3 == 0 ? Shade(wood, 0.85f) : wood), 0.05f));
                }
        };

        public static Action<int> Leaves(Color c) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(t, x, y, R() < 0.18f ? Shade(c, 0.45f) : Vary(c, 0.25f));
        };

        public static Action<int> Wool(Color c) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(t, x, y, Vary(((x + y) % 3 == 0) ? Shade(c, 0.88f) : c, 0.05f));
        };

        public static Action<int> Concrete(Color c) => Noise(c, 0.02f);

        public static Action<int> Terracotta(Color c) => t =>
        {
            Noise(c, 0.05f)(t);
            for (int x = 0; x < Tile; x++) { Set(t, x, 5, Shade(c, 0.9f)); Set(t, x, 11, Shade(c, 0.92f)); }
        };

        public static Action<int> Glass(Color tint) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool e = x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1;
                    bool glint = (x - y == 4 || x - y == 6) && x > 3 && x < 12;
                    var c = e ? new Color(tint.r * 0.9f, tint.g * 0.9f, tint.b * 0.9f, 0.95f)
                          : glint ? new Color(1f, 1f, 1f, 0.55f) : new Color(tint.r, tint.g, tint.b, 0.22f);
                    Set(t, x, y, c);
                }
        };

        public static Action<int> Lamp(Color c) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(t, x, y, R() < 0.3f ? Color.Lerp(c, Color.white, 0.6f) : Vary(c, 0.12f));
        };

        public static Action<int> Grid(Color c, Color line, int step = 4) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(t, x, y, (x % step == 0 || y % step == 0) ? line : Vary(c, 0.05f));
        };

        public static Action<int> TopStrip(Color top, Color side, int h = 4) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int edge = Tile - h - (int)(R() * 2f);
                    Set(t, x, y, y >= edge ? Vary(top, 0.12f) : Vary(side, 0.15f));
                }
        };

        public static Action<int> Ring(Color c, Color center) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    float d = Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f);
                    Set(t, x, y, Vary(d < 3 ? center : c, 0.05f));
                }
        };

        public static Action<int> Stripes(Color a, Color b, int width = 2, bool vertical = true) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(t, x, y, Vary(((vertical ? x : y) / width) % 2 == 0 ? a : b, 0.05f));
        };

        public static Action<int> Band(Color body, Color band, Color text) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool bd = y >= 5 && y <= 10;
                    Set(t, x, y, Vary(bd ? band : ((x % 4 == 0) ? Shade(body, 0.78f) : body), 0.04f));
                }
            foreach (int x in new[] { 2, 3, 4, 7, 9, 11, 12, 13 }) for (int y = 6; y <= 9; y++) Set(t, x, y, text);
        };

        public static Action<int> Shelf(Color wood) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    bool board = y < 2 || y > 13 || y == 7 || y == 8;
                    Color c;
                    if (board) c = Vary(wood, 0.05f);
                    else
                    {
                        int book = x / 2;
                        float h = (book * 37 % 7) / 7f;
                        c = Color.HSVToRGB(h, 0.55f, 0.6f);
                        if (x % 2 == 1) c = Shade(c, 0.8f);
                    }
                    Set(t, x, y, c);
                }
        };

        public static Action<int> Face(Color body, Color face, bool lit) => t =>
        {
            Smooth(body, 0.75f)(t);
            for (int y = 3; y < 7; y++) for (int x = 4; x < 12; x++) Set(t, x, y, lit ? new Color(1f, 0.6f, 0.15f) : Shade(face, 0.4f));
            for (int x = 4; x < 12; x++) Set(t, x, 10, Shade(body, 0.6f));
        };

        public static Action<int> Pumpkin(Color c, bool face) => t =>
        {
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                    Set(t, x, y, Vary(x % 4 == 0 ? Shade(c, 0.8f) : c, 0.05f));
            if (face)
            {
                var d = new Color(0.25f, 0.12f, 0.02f);
                Set(t, 4, 10, d); Set(t, 5, 10, d); Set(t, 10, 10, d); Set(t, 11, 10, d);
                for (int x = 4; x < 12; x++) Set(t, x, 5, d);
                Set(t, 5, 6, d); Set(t, 8, 6, d); Set(t, 11, 6, d);
            }
        };

        public static Action<int> Crafting(Color wood) => t =>
        {
            Planks(wood)(t);
            var tool = new Color(0.55f, 0.55f, 0.58f);
            for (int i = 3; i < 13; i++) { Set(t, i, i, tool); Set(t, 15 - i, i, Shade(wood, 0.6f)); }
        };

        public static Action<int> Cactus(bool top) => t =>
        {
            var c = new Color(0.25f, 0.55f, 0.2f);
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    var col = top ? (Mathf.Abs(x - 7.5f) + Mathf.Abs(y - 7.5f) < 4 ? Shade(c, 1.2f) : c) : (x % 4 == 1 ? Shade(c, 0.75f) : c);
                    Set(t, x, y, Vary(col, 0.06f));
                }
            if (!top) for (int i = 0; i < 8; i++) Set(t, _rng.Next(Tile), _rng.Next(Tile), new Color(0.9f, 0.9f, 0.7f));
        };
    }
}
