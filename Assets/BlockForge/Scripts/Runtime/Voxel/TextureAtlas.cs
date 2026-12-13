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
            Texture2D tex;
            if (Settings.HdTextures)
            {
                try { tex = BuildHd(_px, _next); }
                catch (Exception e) { Debug.LogWarning("[BlockForge] Atlas HD impossible : " + e.Message); tex = BuildPixel(); }
            }
            else tex = BuildPixel();
            Texture = tex;
            _px = null;
        }

        static Texture2D BuildPixel()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "BlockForgeAtlas"
            };
            tex.SetPixels32(_px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Facteur d'agrandissement de l'atlas HD (tuiles de 64 px).</summary>
        public const int HdScale = 4;

        /// <summary>
        /// Atlas « réaliste » : chaque tuile 16 px est agrandie ×4 avec un lissage doux (sans flou de bord entre tuiles),
        /// reçoit un grain fin procédural et un relief (éclairage rasant calculé depuis la luminosité). Mipmaps limités
        /// à 3 niveaux pour éviter le scintillement au loin sans faire déborder les tuiles voisines.
        /// </summary>
        static Texture2D BuildHd(Color32[] src, int tilesUsed)
        {
            const int S = HdScale, T = Tile, HT = Tile * HdScale, HS = Size * HdScale;
            var dst = new Color32[HS * HS];
            var r = new float[HT * HT]; var g = new float[HT * HT]; var b = new float[HT * HT]; var a = new float[HT * HT];
            var h = new float[HT * HT];
            // Poids d'interpolation : S positions fractionnaires seulement (agrandissement entier)
            var i0 = new int[S]; var wt = new float[S];
            for (int k = 0; k < S; k++)
            {
                float u = (k + 0.5f) / S - 0.5f;
                int fl = Mathf.FloorToInt(u);
                float f = u - fl;
                f = Mathf.Lerp(f, f * f * (3f - 2f * f), 0.65f);   // lissage « net » : garde la structure
                i0[k] = fl; wt[k] = f;
            }
            int count = Mathf.Min(tilesUsed, Tiles * Tiles);
            uint seed = 2166136261u;
            for (int tile = 0; tile < count; tile++)
            {
                int tx = tile % Tiles, ty = tile / Tiles;
                int bx = tx * T, by = (Tiles - 1 - ty) * T;
                bool any = false;
                for (int y = 0; y < T && !any; y++) for (int x = 0; x < T; x++) if (src[(by + y) * Size + bx + x].a > 0) { any = true; break; }
                if (!any) continue;

                for (int y = 0; y < HT; y++)
                {
                    int sy = y / S, ky = y % S;
                    int y0 = (sy + i0[ky] + T) % T, y1 = (y0 + 1) % T;
                    float fy = wt[ky];
                    for (int x = 0; x < HT; x++)
                    {
                        int sx = x / S, kx = x % S;
                        int x0 = (sx + i0[kx] + T) % T, x1 = (x0 + 1) % T;
                        float fx = wt[kx];
                        var c00 = src[(by + y0) * Size + bx + x0]; var c10 = src[(by + y0) * Size + bx + x1];
                        var c01 = src[(by + y1) * Size + bx + x0]; var c11 = src[(by + y1) * Size + bx + x1];
                        float w00 = (1 - fx) * (1 - fy), w10 = fx * (1 - fy), w01 = (1 - fx) * fy, w11 = fx * fy;
                        int j = y * HT + x;
                        r[j] = c00.r * w00 + c10.r * w10 + c01.r * w01 + c11.r * w11;
                        g[j] = c00.g * w00 + c10.g * w10 + c01.g * w01 + c11.g * w11;
                        b[j] = c00.b * w00 + c10.b * w10 + c01.b * w01 + c11.b * w11;
                        a[j] = c00.a * w00 + c10.a * w10 + c01.a * w01 + c11.a * w11;
                        // grain fin (2 octaves) : aspect de matière réelle
                        seed = seed * 1664525u + 1013904223u;
                        float n1 = ((seed >> 9) & 0xFFFF) / 65535f - 0.5f;
                        float n2 = Hash(tile, x >> 1, y >> 1) - 0.5f;
                        float grain = 1f + n1 * 0.07f + n2 * 0.09f;
                        r[j] *= grain; g[j] *= grain; b[j] *= grain;
                        h[j] = (r[j] * 0.3f + g[j] * 0.59f + b[j] * 0.11f) / 255f;
                    }
                }
                // Relief : lumière rasante venant du haut-gauche
                for (int y = 0; y < HT; y++)
                    for (int x = 0; x < HT; x++)
                    {
                        int j = y * HT + x;
                        float hl = h[y * HT + (x - 1 + HT) % HT], hr = h[y * HT + (x + 1) % HT];
                        float hu = h[((y + 1) % HT) * HT + x], hd = h[((y - 1 + HT) % HT) * HT + x];
                        float shade = Mathf.Clamp(1f + ((hu - hd) - (hr - hl)) * 1.35f, 0.82f, 1.18f);
                        int ox = bx * S + x, oy = by * S + y;
                        dst[oy * HS + ox] = new Color32(B8(r[j] * shade), B8(g[j] * shade), B8(b[j] * shade), B8(a[j]));
                    }
            }
            var tex = new Texture2D(HS, HS, TextureFormat.RGBA32, 3, false)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                wrapMode = TextureWrapMode.Clamp,
                mipMapBias = -0.3f,
                name = "BlockForgeAtlasHD"
            };
            tex.SetPixels32(dst, 0);
            tex.Apply(true, true);
            return tex;
        }

        static byte B8(float v) => (byte)(v < 0f ? 0 : v > 255f ? 255 : v);

        static float Hash(int t, int x, int y)
        {
            uint hsh = (uint)(t * 73856093) ^ (uint)(x * 19349663) ^ (uint)(y * 83492791);
            hsh ^= hsh >> 13; hsh *= 0x5bd1e995; hsh ^= hsh >> 15;
            return (hsh & 0xFFFF) / 65535f;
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
