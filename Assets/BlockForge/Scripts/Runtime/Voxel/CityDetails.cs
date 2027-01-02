using System.Collections.Generic;
using BlockForge.Player;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Manhattan, finitions : façades détaillées dont les fenêtres s'allument le soir, vitrines au rez-de-chaussée, sols texturés,
    /// passages piétons, lampadaires qui éclairent la rue et circulation (les voitures freinent et klaxonnent devant le joueur).
    /// </summary>
    public sealed partial class CityBuilder
    {
        // ───────────────────────── Textures ─────────────────────────
        const float BayUv = 0.125f;                       // 8 × 8 travées par texture
        static readonly List<(Material m, float k)> _nightM = new List<(Material, float)>();

        static float Hash(int x, int y, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + s * 69069); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; }
        static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static float Box01(float v, float a, float b) => v >= a && v < b ? 1f : 0f;

        static Texture2D Tex(int w, int h, Color32[] px, string name) { var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = name }; t.SetPixels32(px); t.Apply(true, true); return t; }

        static Material Textured(string name, Texture2D tex, float smooth, float metal, Texture2D emit = null, float k = 1f)
        {
            var m = new Material(Mats.Lit(Color.white, smooth, metal)) { name = name }; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); m.mainTexture = tex;
            if (emit != null) { m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", emit); m.SetColor("_EmissionColor", Color.black); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; _nightM.Add((m, k)); } return m;
        }

        /// <summary>Teinte d'une pièce éclairée, vue de la rue.</summary>
        static Color RoomLight(float r) => r < 0.45f ? new Color(1f, 0.74f, 0.42f) : r < 0.75f ? new Color(1f, 0.88f, 0.68f) : r < 0.94f ? new Color(0.80f, 0.91f, 1f) : new Color(0.40f, 0.55f, 1f);

        static Material PaintFacade(Style s)
        {
            const int B = 64, N = B * 8; var px = new Color32[N * N]; var em = new Color32[N * N]; int sd = (int)s * 131 + 17; Color wall, glass, frame; float litK;
            switch (s)
            {
                case Style.Glass: wall = new Color(0.30f, 0.38f, 0.46f); glass = new Color(0.24f, 0.38f, 0.52f); frame = new Color(0.66f, 0.71f, 0.76f); litK = 0.42f; break;
                case Style.DarkGlass: wall = new Color(0.055f, 0.065f, 0.08f); glass = new Color(0.075f, 0.10f, 0.14f); frame = new Color(0.19f, 0.20f, 0.22f); litK = 0.34f; break;
                case Style.Brick: wall = new Color(0.50f, 0.25f, 0.18f); glass = new Color(0.10f, 0.13f, 0.17f); frame = new Color(0.86f, 0.84f, 0.78f); litK = 0.42f; break;
                case Style.Stone: wall = new Color(0.76f, 0.69f, 0.56f); glass = new Color(0.11f, 0.15f, 0.19f); frame = new Color(0.33f, 0.28f, 0.20f); litK = 0.34f; break;
                default: wall = new Color(0.60f, 0.60f, 0.58f); glass = new Color(0.13f, 0.18f, 0.24f); frame = new Color(0.40f, 0.41f, 0.42f); litK = 0.44f; break;
            }
            for (int by = 0; by < 8; by++) for (int bx = 0; bx < 8; bx++)
            {
                float r0 = Hash(bx, by, sd), r1 = Hash(bx, by, sd + 1), r2 = Hash(bx, by, sd + 2), r3 = Hash(bx, by, sd + 3); bool lit = r0 < litK; var room = RoomLight(r1); float blind = r2 < 0.28f ? 0.25f + r3 * 0.6f : 0f; bool curtain = r2 > 0.62f && (s == Style.Brick || s == Style.Stone); float tone = 0.86f + 0.28f * r3;
                for (int y = 0; y < B; y++) for (int x = 0; x < B; x++)
                {
                    float fx = (x + 0.5f) / B, fy = (y + 0.5f) / B; int X = bx * B + x, Y = by * B + y; float n = Hash(X, Y, sd + 9), n2 = Hash(X / 7, Y / 5, sd + 10); Color c; float win = 0f, wx = 0f, wy = 0f; bool fr = false;
                    switch (s)
                    {
                        case Style.Glass: case Style.DarkGlass:
                            if (fx < 0.035f || fy > 0.975f) { fr = true; } else if (fy < 0.15f) { } else if (Mathf.Abs(fy - 0.155f) < 0.012f || Mathf.Abs(fx - 0.52f) < 0.010f) fr = true; else { win = 1f; wx = (fx - 0.035f) / 0.965f; wy = (fy - 0.165f) / 0.81f; } break;
                        case Style.Concrete:
                            if (fy > 0.36f && fy < 0.84f) { float q = Mathf.Repeat(fx, 0.25f) * 4f; if (q < 0.07f || fy < 0.385f || fy > 0.82f) fr = true; else { win = 1f; wx = q; wy = (fy - 0.385f) / 0.435f; } } break;
                        case Style.Stone:
                            if (fx > 0.29f && fx < 0.71f && fy > 0.13f && fy < 0.86f) { if (fx < 0.325f || fx > 0.675f || fy < 0.155f || fy > 0.835f || Mathf.Abs(fx - 0.5f) < 0.012f || Mathf.Abs(fy - 0.60f) < 0.012f) fr = true; else { win = 1f; wx = (fx - 0.325f) / 0.35f; wy = (fy - 0.155f) / 0.68f; } } break;
                        default:
                            if (fx > 0.24f && fx < 0.76f && fy > 0.24f && fy < 0.80f) { if (fx < 0.275f || fx > 0.725f || fy < 0.27f || fy > 0.77f || Mathf.Abs(fy - 0.52f) < 0.014f) fr = true; else { win = 1f; wx = (fx - 0.275f) / 0.45f; wy = (fy - 0.27f) / 0.50f; } } break;
                    }
                    var e = Color.black;
                    if (win > 0f)
                    {
                        // verre : reflet du ciel en haut, ombre de l'encadrement, stores ou rideaux
                        float rec = Mathf.Min(1f, 0.55f + 4f * Mathf.Min(1f - wy, wx * 1.3f)); c = Mul(Color.Lerp(glass, new Color(0.42f, 0.56f, 0.70f), wy * wy * (s <= Style.Glass ? 0.35f : 0.22f)), tone * rec); bool cov = false; float fold = 0.86f + 0.14f * Mathf.Sin(wx * 46f);
                        if (blind > 0f && wy > 1f - blind) { c = Mul(new Color(0.72f, 0.69f, 0.62f), (Y % 4 == 0 ? 0.70f : 0.92f) * rec); cov = true; } else if (curtain && (wx < 0.24f || wx > 0.76f)) { c = Mul(Color.HSVToRGB(r3, 0.25f, 0.70f), fold * rec); cov = true; }
                        if (lit) { float deep = 0.42f + 0.58f * Mathf.SmoothStep(0f, 1f, wy * 1.25f); float furn = wy < 0.20f + 0.16f * Hash(bx * 5 + Mathf.FloorToInt(wx * 5f), by, sd + 4) ? 0.35f : 1f; e = Mul(room, cov ? 0.50f * fold : deep * furn); }
                    }
                    else if (fr) c = Mul(frame, 0.90f + 0.12f * n);
                    else
                    {
                        float k = 0.93f + 0.10f * n + 0.06f * (n2 - 0.5f);
                        switch (s)
                        {
                            case Style.Brick:
                            {
                                int row = Y / 4; int off = (row & 1) * 4; bool mortar = Y % 4 == 0 || (X + off) % 8 == 0; k *= 0.86f + 0.26f * Hash((X + off) / 8, row, sd + 5); c = mortar ? Mul(new Color(0.56f, 0.50f, 0.45f), 0.9f) : Mul(wall, k);
                                if (fx > 0.20f && fx < 0.80f && (fy > 0.80f && fy < 0.875f || fy > 0.195f && fy < 0.24f)) c = Mul(new Color(0.74f, 0.70f, 0.62f), 0.9f + 0.1f * n);          // linteau et appui en pierre
                                if (fx > 0.20f && fx < 0.80f && fy > 0.155f && fy <= 0.195f) c = Mul(c, 0.62f); break;
                            }
                            case Style.Stone:
                            {
                                bool joint = Y % 16 == 0 || (X + (Y / 16 & 1) * 16) % 32 == 0; c = Mul(wall, k * (joint ? 0.78f : 1f)); if (fx < 0.09f || fx > 0.91f) c = Mul(c, fx < 0.02f || fx > 0.98f ? 0.74f : 1.07f); if (fx > 0.25f && fx < 0.75f && fy >= 0.86f && fy < 0.92f) c = Mul(wall, 1.12f); if (fx > 0.25f && fx < 0.75f && fy > 0.075f && fy <= 0.13f) c = Mul(wall, fy < 0.09f ? 0.66f : 1.10f); break;
                            }
                            case Style.Concrete: { bool seam = X % 64 < 1 || fy > 0.985f; float streak = Hash(X / 2, 3, sd + 6) * Mathf.Clamp01((0.36f - fy) * 3f) * 0.20f; c = Mul(wall, k * (seam ? 0.72f : 1f) * (1f - streak)); if (fy >= 0.84f && fy < 0.875f) c = Mul(c, 0.72f); break; }
                            default: c = Mul(wall, k * (0.9f + 0.2f * fy)); break;
                        }
                    }
                    px[Y * N + X] = c; em[Y * N + X] = e;
                }
            }
            bool gl = s == Style.Glass || s == Style.DarkGlass; return Textured("Façade " + s, Tex(N, N, px, "Façade " + s), gl ? 0.86f : 0.22f, gl ? 0.28f : 0f, Tex(N, N, em, "Fenêtres " + s), gl ? 1.15f : 1.35f);
        }

        static Material _shopM, _asphaltM, _walkM, _plazaM, _roofM, _tarM, _lawnM;
        const float ShopH = 4.3f, ShopW = 5f;

        /// <summary>Huit vitrines différentes côte à côte : soubassement, baie vitrée, porte, bandeau d'enseigne lumineux.</summary>
        static Material Shops()
        {
            if (_shopM != null) return _shopM; const int W = 1024, H = 128, S = 128; var px = new Color32[W * H]; var em = new Color32[W * H];
            for (int i = 0; i < 8; i++)
            {
                var col = Color.HSVToRGB(Mathf.Repeat(i * 0.381f + 0.02f, 1f), i == 3 ? 0.1f : 0.72f, i == 5 ? 0.16f : 0.62f); var room = RoomLight(Hash(i, 1, 3) * 0.9f); bool doorL = (i & 1) == 0;
                for (int y = 0; y < H; y++) for (int x = 0; x < S; x++)
                {
                    float fx = (x + 0.5f) / S, fy = (y + 0.5f) / H, n = Hash(i * S + x, y, 5); Color c, e = Color.black; float dx = doorL ? fx - 0.06f : 0.94f - fx; bool door = dx > 0f && dx < 0.20f && fy < 0.64f;
                    if (fx < 0.03f || fx > 0.97f) c = Mul(new Color(0.34f, 0.33f, 0.32f), 0.9f + 0.15f * n);
                    else if (fy > 0.70f && fy < 0.92f)
                    {   // enseigne : bande colorée et lettres stylisées
                        c = Mul(col, 0.92f + 0.1f * n); e = Mul(col, 0.55f); float lx = (fx - 0.22f) / 0.56f; int cell = Mathf.FloorToInt(lx * 9f); float cx = Mathf.Repeat(lx * 9f, 1f), cy = (fy - 0.755f) / 0.11f; if (lx > 0f && lx < 1f && cy > 0f && cy < 1f && Hash(i, cell, 8) > 0.12f && cx > 0.14f && cx < 0.86f) { bool on = Hash(cell * 3 + Mathf.FloorToInt(cx * 3.2f), Mathf.FloorToInt(cy * 4f) + i * 7, 11) > 0.36f; if (on) { c = new Color(0.97f, 0.96f, 0.92f); e = new Color(1f, 0.97f, 0.90f); } }
                    }
                    else if (fy >= 0.92f || fy > 0.64f) c = Mul(new Color(0.20f, 0.20f, 0.21f), (fy > 0.985f ? 0.5f : 1f) * (0.9f + 0.15f * n));
                    else if (fy < 0.10f && !door) c = Mul(new Color(0.23f, 0.22f, 0.22f), 0.85f + 0.25f * n);
                    else
                    {
                        bool mull = door ? dx < 0.012f || dx > 0.188f || fy > 0.62f || Mathf.Abs(fy - 0.07f) < 0.012f : fy < 0.115f || fy > 0.62f || Mathf.Abs(Mathf.Repeat(fx - 0.03f, 0.235f) - 0.1175f) > 0.111f;
                        if (mull) c = Mul(new Color(0.15f, 0.15f, 0.16f), 1f + 0.2f * n);
                        else
                        {   // intérieur : étagères, articles colorés, plafonniers
                            float sh = Mathf.Repeat(fy * 7f, 1f); int ix = Mathf.FloorToInt(fx * 26f), iy = Mathf.FloorToInt(fy * 7f); float h = Hash(ix + i * 31, iy, 13); bool item = !door && fy < 0.48f && sh < 0.35f + h * 0.45f && h > 0.25f; var ob = item ? Color.HSVToRGB(Hash(ix, iy + i * 9, 14), 0.45f, 0.5f) : new Color(0.16f, 0.15f, 0.14f); if (!door && fy < 0.48f && sh > 0.93f) ob = new Color(0.30f, 0.26f, 0.22f);
                            c = Color.Lerp(ob, new Color(0.34f, 0.44f, 0.54f), 0.22f + 0.25f * fy); float li = 0.45f + 0.75f * fy; e = new Color(room.r * li * (0.35f + ob.r), room.g * li * (0.35f + ob.g), room.b * li * (0.35f + ob.b), 1f); if (fy > 0.575f && Mathf.Repeat(fx * 9f, 1f) < 0.5f) e = Mul(room, 1f);
                        }
                    }
                    px[y * W + i * S + x] = c; em[y * W + i * S + x] = e;
                }
            }
            _shopM = Textured("Vitrines", Tex(W, H, px, "Vitrines"), 0.72f, 0f, Tex(W, H, em, "Vitrines allumées"), 1.35f); var st = new Vector4(1f, 8f, 0f, -Mathf.Repeat((GroundY + 0.16f) / ShopH, 1f)); _shopM.SetVector("_BaseMap_ST", st); return _shopM;
        }

        static Material Ground(ref Material cache, string name, float smooth, System.Func<float, float, int, int, Color> f)
        {
            if (cache != null) return cache; const int N = 512; var px = new Color32[N * N]; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) px[y * N + x] = f(x * 10f / N, y * 10f / N, x, y); return cache = Textured(name, Tex(N, N, px, name), smooth, 0f);
        }
        /// <summary>Bruit doux qui se répète tous les 10 m (pas de raccord visible).</summary>
        static float Loop(float x, float y, float cells, int s) { float u = x / 10f * cells, v = y / 10f * cells; int c = Mathf.RoundToInt(cells), ix = Mathf.FloorToInt(u), iy = Mathf.FloorToInt(v); float fx = Mathf.SmoothStep(0, 1, u - ix), fy = Mathf.SmoothStep(0, 1, v - iy); float H(int a, int b) => Hash((a % c + c) % c, (b % c + c) % c, s); return Mathf.Lerp(Mathf.Lerp(H(ix, iy), H(ix + 1, iy), fx), Mathf.Lerp(H(ix, iy + 1), H(ix + 1, iy + 1), fx), fy); }

        static Material Asphalt() => Ground(ref _asphaltM, "Asphalte", 0.30f, (x, y, i, j) => { float k = 0.135f + 0.030f * Loop(x, y, 5, 1) + 0.022f * Loop(x, y, 21, 2) + 0.050f * (Hash(i, j, 3) - 0.5f) + (Hash(i, j, 4) > 0.985f ? 0.10f : 0f); float cr = Mathf.Abs(Loop(x, y, 4, 7) + 0.25f * Loop(x, y, 17, 8) - 0.62f); if (cr < 0.006f) k *= 0.55f; return new Color(k, k, k * 1.04f); });
        static Material Walk() => Ground(ref _walkM, "Trottoir", 0.18f, (x, y, i, j) => { const float S = 1.25f; int a = Mathf.FloorToInt(x / S), b = Mathf.FloorToInt(y / S); float u = Mathf.Repeat(x, S), v = Mathf.Repeat(y, S), e = Mathf.Min(Mathf.Min(u, S - u), Mathf.Min(v, S - v)); float k = (0.50f + 0.07f * Hash(a, b, 21)) * (0.90f + 0.16f * Loop(x, y, 13, 22)) + 0.05f * (Hash(i, j, 23) - 0.5f); if (e < 0.018f) k *= 0.52f; else if (e < 0.05f) k *= 1.06f; if (Hash(Mathf.FloorToInt(x * 11f), Mathf.FloorToInt(y * 11f), 24) > 0.992f) k *= 0.70f; return new Color(k, k * 0.985f, k * 0.94f); });
        static Material Plaza() => Ground(ref _plazaM, "Dallage", 0.42f, (x, y, i, j) => { float u = Mathf.Repeat(x, 5f), v = Mathf.Repeat(y, 5f); bool band = u < 0.42f || v < 0.42f; float S = band ? 0.42f : 0.625f; float p = Mathf.Repeat(x - (band ? 0f : 0.42f), S), q = Mathf.Repeat(y - (band ? 0f : 0.42f), S), e = Mathf.Min(Mathf.Min(p, S - p), Mathf.Min(q, S - q)); int a = Mathf.FloorToInt((x - (band ? 0f : 0.42f)) / S), b = Mathf.FloorToInt((y - (band ? 0f : 0.42f)) / S); float g = 0.10f * (Hash(i, j, 31) - 0.5f) + 0.05f * (Hash(i / 2, j / 2, 32) - 0.5f), t = 0.92f + 0.16f * Hash(a, b, 33); var c = band ? new Color(0.24f, 0.23f, 0.24f) : ((a + b) & 1) == 0 ? new Color(0.56f, 0.51f, 0.47f) : new Color(0.49f, 0.45f, 0.43f); float k = t * (e < 0.010f ? 0.5f : 1f); return new Color(c.r * k + g, c.g * k + g, c.b * k + g); });
        static Material RoofGravel(bool tar) => tar ? Ground(ref _tarM, "Toit goudronné", 0.12f, (x, y, i, j) => { float k = 0.17f + 0.04f * Loop(x, y, 7, 41) + 0.04f * (Hash(i, j, 42) - 0.5f); if (Mathf.Repeat(x, 2.5f) < 0.05f) k *= 1.45f; return new Color(k, k, k * 1.03f); }) : Ground(ref _roofM, "Toit gravillonné", 0.10f, (x, y, i, j) => { float k = 0.30f + 0.06f * Loop(x, y, 6, 51) + 0.16f * (Hash(i, j, 52) - 0.5f); return new Color(k, k * 0.99f, k * 0.96f); });
        static Material Lawn() => Ground(ref _lawnM, "Pelouse", 0.10f, (x, y, i, j) => { float k = 0.72f + 0.35f * Loop(x, y, 6, 61) + 0.30f * (Hash(i, j, 62) - 0.5f) + 0.18f * (Loop(x, y, 31, 63) - 0.5f); return new Color(0.17f * k, 0.33f * k, 0.085f * k); });

        // ───────────────────────── Vitrines (quatre grands maillages) ─────────────────────────
        sealed class Shop { public Bld B; public Vector3 Min, Max; public float U; }
        readonly List<Shop>[] _shops = { new List<Shop>(), new List<Shop>(), new List<Shop>(), new List<Shop>() }; readonly GameObject[] _shopGo = new GameObject[4]; int _shopDirty;

        void AddShop(Bld b, Vector3 min, Vector3 max, int u)
        {
            int q = (min.x > VoxelWorld.SizeX / 2f ? 1 : 0) + (min.z > VoxelWorld.SizeZ / 2f ? 2 : 0); _shops[q].Add(new Shop { B = b, Min = new Vector3(min.x - 0.07f, min.y, min.z - 0.07f), Max = new Vector3(max.x + 0.07f, min.y + ShopH, max.z + 0.07f), U = u * BayUv }); _shopDirty |= 1 << q;
        }

        /// <summary>Un bâtiment touché près du sol perd ses vitrines.</summary>
        void BreakShop(Bld b, float y) { for (int q = 0; q < 4; q++) for (int i = _shops[q].Count - 1; i >= 0; i--) { var s = _shops[q][i]; if (s.B != b || y > s.Max.y + 1f) continue; _shops[q].RemoveAt(i); _shopDirty |= 1 << q; Sfx.Play("blocks/break_glass", (s.Min + s.Max) * 0.5f, 1f, 0.8f); } }

        void BuildShops()
        {
            for (int q = 0; q < 4; q++)
            {
                if ((_shopDirty & 1 << q) == 0) continue; if (_shopGo[q] != null) Destroy(_shopGo[q]); var g = _shopGo[q] = new GameObject("Vitrines " + q); g.transform.SetParent(transform, false); var keep = _target; var kb = _bld; _bld = null; _target = new Dictionary<Material, MeshAcc>(); var led = RoofGravel(true);
                foreach (var s in _shops[q]) Box(s.Min, s.Max, Shops(), new Vector2(ShopW, ShopH), led, false, s.U); Emit(_target, g.transform); _target = keep; _bld = kb;
            }
            _shopDirty = 0;
        }

        // ───────────────────────── Rue la nuit : lampadaires ─────────────────────────
        readonly List<Vector3> _lamps = new List<Vector3>(); readonly Light[] _near = new Light[3]; Material _poolM, _lampM; float _nextNear, _nightK = -1f;

        void BuildLamps()
        {
            _poolM = Mats.Fx(true, null, true, false, false, 1f); _lampM = Mats.Fx(true, Mats.GlowTex, true, false, false, 1f); var v = new List<Vector3>(); var u = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>(); var v2 = new List<Vector3>(); var u2 = new List<Vector2>(); var c2 = new List<Color>(); var t2 = new List<int>();
            void Q(List<Vector3> V, List<Vector2> U, List<Color> C, List<int> T, Vector3 o, Vector3 a, Vector3 b) { int k = V.Count; V.Add(o - a - b); V.Add(o + a - b); V.Add(o + a + b); V.Add(o - a + b); U.Add(Vector2.zero); U.Add(Vector2.right); U.Add(Vector2.one); U.Add(Vector2.up); for (int i = 0; i < 4; i++) C.Add(Color.white); T.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3, k, k + 2, k + 1, k, k + 3, k + 2 }); }
            // flaque de lumière : disque dégradé (centre, deux anneaux)
            void Disc(Vector3 o) { const int N = 20; float[] rr = { 0f, 2.6f, 5.6f, 9.5f }; float[] al = { 1f, 0.72f, 0.26f, 0f }; int k = v.Count; for (int i = 0; i <= N; i++) { float an = i * Mathf.PI * 2f / N; var d = new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)); for (int q = 0; q < 4; q++) { v.Add(o + d * rr[q]); u.Add(Vector2.zero); c.Add(new Color(1, 1, 1, al[q])); } } for (int i = 0; i < N; i++) for (int q = 0; q < 3; q++) { int a = k + i * 4 + q; t.AddRange(new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5 }); } }
            foreach (var l in _lamps) { Disc(new Vector3(l.x, GroundY + 0.225f, l.z)); Q(v2, u2, c2, t2, l + Vector3.down * 0.05f, Vector3.right * 0.9f, Vector3.up * 0.9f); Q(v2, u2, c2, t2, l + Vector3.down * 0.05f, Vector3.forward * 0.9f, Vector3.up * 0.9f); }
            void M(string n, List<Vector3> V, List<Vector2> U, List<Color> C, List<int> T, Material m) { var me = new Mesh { name = n, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; me.SetVertices(V); me.SetUVs(0, U); me.SetColors(C); me.SetTriangles(T, 0); me.RecalculateBounds(); var g = new GameObject(n); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = me; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            M("Halos au sol", v, u, c, t, _poolM); M("Halos des lampadaires", v2, u2, c2, t2, _lampM);
            for (int i = 0; i < 3; i++) { var l = _near[i] = new GameObject("Lampadaire proche").AddComponent<Light>(); l.transform.SetParent(transform, false); l.type = LightType.Point; l.range = 17f; l.color = new Color(1f, 0.80f, 0.54f); l.intensity = 0f; l.shadows = LightShadows.None; l.enabled = false; }
        }

        void NightUpdate(Vector3 eye)
        {
            float n = Mathf.Clamp01(EnvironmentController.Night * 1.5f - 0.25f);
            if (Mathf.Abs(n - _nightK) > 0.004f) { _nightK = n; foreach (var (m, k) in _nightM) if (m != null) m.SetColor("_EmissionColor", Color.white * (n * k)); _poolM.SetColor("_BaseColor", new Color(1f, 0.74f, 0.44f) * (n * 0.52f)); _lampM.SetColor("_BaseColor", new Color(1f, 0.84f, 0.58f) * (0.05f + n * 0.95f)); foreach (var c in _cars) c.Lights(n); }
            if (Time.time < _nextNear) return; _nextNear = Time.time + 0.4f; if (n < 0.05f) { foreach (var l in _near) l.enabled = false; return; }
            int a = -1, b = -1, d = -1; float da = 45f * 45f, db = da, dd = da; for (int i = 0; i < _lamps.Count; i++) { float q = (_lamps[i] - eye).sqrMagnitude; if (q < da) { dd = db; d = b; db = da; b = a; da = q; a = i; } else if (q < db) { dd = db; d = b; db = q; b = i; } else if (q < dd) { dd = q; d = i; } }
            void Put(int s, int i) { var l = _near[s]; l.enabled = i >= 0; if (i < 0) return; l.transform.position = _lamps[i] + Vector3.down * 0.6f; l.intensity = n * 42f; } Put(0, a); Put(1, b); Put(2, d);
        }

        // ───────────────────────── Circulation ─────────────────────────
        readonly List<CityCar> _cars = new List<CityCar>();

        void BuildTraffic(Vector3 o, float cityD, System.Random rng)
        {
            var paints = new[] { new Color(0.98f, 0.76f, 0.10f), new Color(0.98f, 0.76f, 0.10f), new Color(0.60f, 0.07f, 0.07f), new Color(0.10f, 0.20f, 0.42f), new Color(0.80f, 0.81f, 0.83f), new Color(0.07f, 0.07f, 0.08f), new Color(0.16f, 0.34f, 0.24f), new Color(0.44f, 0.46f, 0.49f) };
            int mid = AvenuesX / 2; for (int i = 0; i < 14; i++)
            {
                int av = Mathf.Clamp(mid - 2 + i % 5, 0, AvenuesX); bool up = (i & 1) == 0; float x = o.x + av * (BlockW + Avenue) + (up ? 11.4f : 6.6f); var p = new Vector3(x, GroundY, o.z + (float)rng.NextDouble() * cityD);
                var c = CityCar.Make(transform, p, up ? 1f : -1f, paints[rng.Next(paints.Length)], 8f + (float)rng.NextDouble() * 5f, o.z - 30f, o.z + cityD + 30f, i < 2 || rng.Next(4) == 0); _cars.Add(c);
            }
        }
    }

    /// <summary>Voiture qui roule le long d'une avenue : elle suit sa file, freine devant un obstacle, klaxonne si c'est le joueur.</summary>
    public sealed class CityCar : MonoBehaviour
    {
        float _skid, _dir, _max, _v, _z0, _z1, _honk, _look, _lim = 1f; Rigidbody _rb; AudioSource _horn, _eng; Transform[] _wheels; Renderer _beams, _brake; Material _beamM; static Mesh _body, _glassMesh, _wheel, _front, _rear; static AudioClip _hornClip; static readonly Collider[] _one = new Collider[1]; static readonly RaycastHit[] _hits = new RaycastHit[6];

        static void Slab(List<Vector3> v, List<int> t, (float z, float y, float w)[] low, (float z, float y, float w)[] top)
        {   // volume en tranches : chaque tranche a un bas et un haut (profil de carrosserie)
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { int k = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            Vector3 P((float z, float y, float w) q, float s) => new Vector3(q.w * s, q.y, q.z);
            for (int i = 0; i < low.Length - 1; i++) { Quad(P(low[i], 1), P(top[i], 1), P(top[i + 1], 1), P(low[i + 1], 1)); Quad(P(low[i + 1], -1), P(top[i + 1], -1), P(top[i], -1), P(low[i], -1)); Quad(P(top[i], -1), P(top[i + 1], -1), P(top[i + 1], 1), P(top[i], 1)); }
            int n = low.Length - 1; Quad(P(low[0], -1), P(top[0], -1), P(top[0], 1), P(low[0], 1)); Quad(P(low[n], 1), P(top[n], 1), P(top[n], -1), P(low[n], -1));
        }
        static Mesh Bake(List<Vector3> v, List<int> t, string n) { var m = new Mesh { name = n }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; }

        static void Meshes()
        {
            if (_body != null) return; var v = new List<Vector3>(); var t = new List<int>();
            Slab(v, t, new[] { (-2.30f, 0.42f, 0.84f), (-2.10f, 0.30f, 0.93f), (-0.9f, 0.27f, 0.95f), (1.1f, 0.27f, 0.95f), (2.05f, 0.30f, 0.92f), (2.32f, 0.42f, 0.80f) }, new[] { (-2.30f, 0.86f, 0.80f), (-2.10f, 0.98f, 0.88f), (-0.9f, 1.00f, 0.91f), (1.1f, 0.95f, 0.91f), (2.05f, 0.80f, 0.86f), (2.32f, 0.66f, 0.74f) });
            Slab(v, t, new[] { (-1.20f, 1.40f, 0.66f), (-0.95f, 1.43f, 0.68f), (0.18f, 1.43f, 0.68f), (0.40f, 1.39f, 0.66f) }, new[] { (-1.20f, 1.44f, 0.64f), (-0.95f, 1.50f, 0.66f), (0.18f, 1.50f, 0.66f), (0.40f, 1.43f, 0.64f) }); _body = Bake(v, t, "Carrosserie");
            v.Clear(); t.Clear(); Slab(v, t, new[] { (-1.82f, 0.98f, 0.84f), (-1.20f, 0.99f, 0.86f), (0.40f, 0.97f, 0.86f), (1.12f, 0.94f, 0.84f) }, new[] { (-1.70f, 1.02f, 0.80f), (-1.20f, 1.41f, 0.67f), (0.40f, 1.40f, 0.67f), (1.02f, 0.99f, 0.80f) }); _glassMesh = Bake(v, t, "Vitres");
            v.Clear(); t.Clear(); const int N = 18; for (int s = -1; s <= 1; s += 2) { int c = v.Count; v.Add(new Vector3(s * 0.11f, 0, 0)); for (int i = 0; i <= N; i++) { float a = i * Mathf.PI * 2f / N; v.Add(new Vector3(s * 0.11f, Mathf.Cos(a) * 0.33f, Mathf.Sin(a) * 0.33f)); } for (int i = 0; i < N; i++) { if (s > 0) { t.Add(c); t.Add(c + 1 + i); t.Add(c + 2 + i); } else { t.Add(c); t.Add(c + 2 + i); t.Add(c + 1 + i); } } } for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N, b = (i + 1) * Mathf.PI * 2f / N; int k = v.Count; v.Add(new Vector3(-0.11f, Mathf.Cos(a) * 0.33f, Mathf.Sin(a) * 0.33f)); v.Add(new Vector3(-0.11f, Mathf.Cos(b) * 0.33f, Mathf.Sin(b) * 0.33f)); v.Add(new Vector3(0.11f, Mathf.Cos(b) * 0.33f, Mathf.Sin(b) * 0.33f)); v.Add(new Vector3(0.11f, Mathf.Cos(a) * 0.33f, Mathf.Sin(a) * 0.33f)); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); } _wheel = Bake(v, t, "Roue");
            Mesh Pair(float z, float y, float w, float h, float x, float n) { v.Clear(); t.Clear(); foreach (float s in new[] { -1f, 1f }) { int k = v.Count; v.Add(new Vector3(s * x - w, y - h, z)); v.Add(new Vector3(s * x + w, y - h, z)); v.Add(new Vector3(s * x + w, y + h, z)); v.Add(new Vector3(s * x - w, y + h, z)); t.AddRange(n > 0 ? new[] { k, k + 1, k + 2, k, k + 2, k + 3 } : new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); } return Bake(v, t, "Feux"); } _front = Pair(2.335f, 0.56f, 0.15f, 0.065f, 0.56f, 1f); _rear = Pair(-2.315f, 0.72f, 0.16f, 0.06f, 0.58f, -1f);
            const int R = 22050; var d = new float[R * 45 / 100]; for (int i = 0; i < d.Length; i++) { float q = i / (float)R, en = Mathf.Min(1f, q * 60f) * Mathf.Min(1f, (0.45f - q) * 25f); float w = Mathf.Sin(q * 2f * Mathf.PI * 392f) + Mathf.Sin(q * 2f * Mathf.PI * 494f); w = Mathf.Clamp(w * 1.6f, -1f, 1f) * 0.6f + 0.25f * Mathf.Sin(q * 2f * Mathf.PI * 1176f); d[i] = w * en * 0.55f; } _hornClip = AudioClip.Create("Klaxon", d.Length, 1, R, false); _hornClip.SetData(d, 0);
        }

        static Material _tint, _tyre, _headM, _tailM, _headOff, _tailOff;
        /// <summary>Voiture garée : mêmes carrosseries que la circulation, sans script (toute une avenue est ensuite fusionnée en un seul dessin).</summary>
        public static void Parked(Transform root, Vector3 p, float yaw, Color paint, bool cab)
        {
            Meshes(); if (_headOff == null) { _headOff = Mats.Lit(new Color(0.72f, 0.74f, 0.76f), 0.92f, 0.2f); _tailOff = Mats.Lit(new Color(0.34f, 0.03f, 0.03f), 0.85f, 0f); } if (_tint == null) { _tint = Mats.Lit(new Color(0.03f, 0.04f, 0.05f), 0.95f, 0.1f); _tyre = Mats.Lit(new Color(0.045f, 0.045f, 0.05f), 0.25f); _headM = Mats.Unlit(new Color(1f, 0.97f, 0.88f)); _tailM = Mats.Unlit(new Color(0.75f, 0.05f, 0.04f)); }
            var q = Quaternion.Euler(0f, yaw, 0f); void P(Mesh m, Material mat, Vector3 l) { var k = new GameObject("Garée"); k.layer = Layers.World; k.transform.SetParent(root, false); k.transform.SetPositionAndRotation(p + q * l, q); k.AddComponent<MeshFilter>().sharedMesh = m; k.AddComponent<MeshRenderer>().sharedMaterial = mat; }
            P(_body, Mats.Lit(paint, 0.82f, 0.1f), Vector3.zero); P(_glassMesh, _tint, Vector3.zero); P(_front, _headOff, Vector3.zero); P(_rear, _tailOff, Vector3.zero); for (int i = 0; i < 4; i++) P(_wheel, _tyre, new Vector3((i & 1) == 0 ? -0.86f : 0.86f, 0.33f, i < 2 ? 1.42f : -1.42f));
            if (cab) { var s = GameObject.CreatePrimitive(PrimitiveType.Cube); DestroyImmediate(s.GetComponent<Collider>()); s.layer = Layers.World; s.transform.SetParent(root, false); s.transform.SetPositionAndRotation(p + q * new Vector3(0f, 1.56f, -0.4f), q); s.transform.localScale = new Vector3(0.44f, 0.14f, 0.18f); s.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.85f, 0.82f, 0.68f), 0.5f); }
        }

        public static CityCar Make(Transform parent, Vector3 p, float dir, Color paint, float speed, float z0, float z1, bool cab)
        {
            Meshes(); if (_tint == null) { _tint = Mats.Lit(new Color(0.03f, 0.04f, 0.05f), 0.95f, 0.1f); _tyre = Mats.Lit(new Color(0.045f, 0.045f, 0.05f), 0.25f); _headM = Mats.Unlit(new Color(1f, 0.97f, 0.88f)); _tailM = Mats.Unlit(new Color(0.75f, 0.05f, 0.04f)); }
            var g = new GameObject("Voiture"); g.layer = Layers.World; g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(p, Quaternion.Euler(0, dir > 0 ? 0f : 180f, 0)); var c = g.AddComponent<CityCar>(); c._dir = dir; c._max = speed; c._v = speed; c._z0 = z0; c._z1 = z1; if (cab) paint = new Color(0.98f, 0.76f, 0.10f);
            Renderer P(string n, Mesh m, Material mat, Vector3 q, bool sh = true) { var k = new GameObject(n); k.layer = Layers.World; k.transform.SetParent(g.transform, false); k.transform.localPosition = q; k.AddComponent<MeshFilter>().sharedMesh = m; var r = k.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = sh ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; return r; }
            P("Carrosserie", _body, Mats.Lit(paint, 0.86f, 0.15f), Vector3.zero); P("Vitres", _glassMesh, _tint, Vector3.zero, false); P("Phares", _front, _headM, Vector3.zero, false); c._brake = P("Feux arrière", _rear, _tailM, Vector3.zero, false); c._wheels = new Transform[4]; for (int i = 0; i < 4; i++) c._wheels[i] = P("Roue", _wheel, _tyre, new Vector3((i & 1) == 0 ? -0.86f : 0.86f, 0.33f, i < 2 ? 1.42f : -1.42f), false).transform;
            if (cab) { var s = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(s.GetComponent<Collider>()); s.name = "Lumineux taxi"; s.transform.SetParent(g.transform, false); s.transform.localPosition = new Vector3(0, 1.58f, -0.4f); s.transform.localScale = new Vector3(0.44f, 0.14f, 0.18f); s.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(1f, 0.93f, 0.72f)); }
            // faisceaux des phares (visibles la nuit)
            c._beamM = Mats.Fx(true, Mats.GlowTex, true, false, false, 1f); var bm = new Mesh { name = "Faisceaux" }; bm.SetVertices(new List<Vector3> { new Vector3(-2.3f, 0.06f, 2.2f), new Vector3(2.3f, 0.06f, 2.2f), new Vector3(3.2f, 0.06f, 14f), new Vector3(-3.2f, 0.06f, 14f) }); bm.SetUVs(0, new List<Vector2> { new Vector2(0, 0.30f), new Vector2(1, 0.30f), new Vector2(1, 1), new Vector2(0, 1) }); bm.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white }); bm.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0); bm.RecalculateBounds(); c._beams = P("Faisceaux", bm, c._beamM, Vector3.zero, false); c._beams.enabled = false;
            var bc = g.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.66f, 0); bc.size = new Vector3(1.86f, 0.78f, 4.6f); var b2 = g.AddComponent<BoxCollider>(); b2.center = new Vector3(0, 1.22f, -0.35f); b2.size = new Vector3(1.5f, 0.52f, 2.2f); c._rb = g.AddComponent<Rigidbody>(); c._rb.isKinematic = true; c._rb.interpolation = RigidbodyInterpolation.Interpolate;
            c._horn = g.AddComponent<AudioSource>(); c._horn.clip = _hornClip; c._horn.spatialBlend = 1f; c._horn.minDistance = 6f; c._horn.maxDistance = 90f; c._horn.playOnAwake = false; c._eng = g.AddComponent<AudioSource>(); c._eng.clip = Sfx.First("vehicle/car_loop") ?? Sfx.First("ship/engine_loop"); c._eng.loop = true; c._eng.spatialBlend = 1f; c._eng.minDistance = 2.5f; c._eng.maxDistance = 38f; c._eng.volume = 0f; if (c._eng.clip != null) c._eng.Play(); BodyProxy.Attach(g, 24f); return c;
        }

        public float Speed => _v; public static CityCar Nearest(Vector3 p) { CityCar b = null; float d = 1e9f; foreach (var c in FindObjectsByType<CityCar>(FindObjectsSortMode.None)) { float q = (c.transform.position - p).sqrMagnitude; if (q < d) { d = q; b = c; } } return b; }

        public void Lights(float n) { if (_beams == null) return; _beams.enabled = n > 0.03f; _beamM.SetColor("_BaseColor", new Color(1f, 0.94f, 0.80f) * (n * 0.42f)); }

        void FixedUpdate()
        {
            var rig = VRRig.Instance; if (rig == null) return; float dt = Time.fixedDeltaTime; var p = _rb.position; float far = (p - rig.transform.position).sqrMagnitude;
            if (far > 320f * 320f && Time.frameCount % 4 != 0) { }
            else if (Time.time > _look)
            {
                _look = Time.time + 0.12f; _lim = 1f; var f = new Vector3(0, 0, _dir); int n = Physics.BoxCastNonAlloc(p + Vector3.up * 0.75f + f * 2.5f, new Vector3(0.85f, 0.35f, 0.1f), f, _hits, Quaternion.identity, 4f + _v * 1.1f, ~((1 << Layers.Hands) | (1 << Layers.UI) | (1 << Layers.Debris) | (1 << Layers.Held)), QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++) { var h = _hits[i]; if (h.rigidbody == _rb) continue; _lim = Mathf.Min(_lim, Mathf.Clamp01((h.distance - 2.2f) / 8f)); if (h.collider.gameObject.layer == Layers.Player && h.distance < 7f && Time.time > _honk) { _honk = Time.time + Random.Range(1.6f, 3.2f); if (Sfx.Has("vehicle/car_horn")) Sfx.Play("vehicle/car_horn", p + f * 2f + Vector3.up, 1f); else { _horn.pitch = Random.Range(0.92f, 1.08f); _horn.volume = 0.8f * Settings.SfxVolume; _horn.Play(); } } }
                if (_lim < 0.25f && _v > 6.5f && far < 60f * 60f && Time.time > _skid) { _skid = Time.time + 2.5f; Sfx.Play("vehicle/car_skid", p, 0.55f, 1f); }
            }
            float want = _max * _lim; _v = Mathf.MoveTowards(_v, want, (want < _v ? 13f : 3.2f) * dt); p.z += _dir * _v * dt; if (_dir > 0 && p.z > _z1) { p.z = _z0; _rb.position = p; } else if (_dir < 0 && p.z < _z0) { p.z = _z1; _rb.position = p; } _rb.MovePosition(p);
            if (far < 90f * 90f) foreach (var w in _wheels) w.Rotate(_v * dt / 0.33f * Mathf.Rad2Deg, 0, 0, Space.Self); _eng.volume = Mathf.MoveTowards(_eng.volume, far < 42f * 42f ? (0.05f + 0.11f * _v / _max) * Settings.SfxVolume : 0f, dt); _eng.pitch = 0.55f + 0.45f * _v / _max;
        }

        /// <summary>Explosion tout près : la voiture saute, puis une autre revient plus loin.</summary>
        public void Boom()
        {
            var p = transform.position; FX.Explosion(p + Vector3.up * 0.8f, 2.4f); Sfx.Play("combat/explosion", p, 1f, 0.9f); Sfx.Play("vehicle/car_crash", p, 1f, 1f); var w = new GameObject("Carcasse"); w.layer = Layers.Props; w.transform.SetPositionAndRotation(p + Vector3.up * 0.4f, transform.rotation); w.AddComponent<MeshFilter>().sharedMesh = _body; w.AddComponent<MeshRenderer>().sharedMaterial = Mats.Lit(new Color(0.06f, 0.055f, 0.05f), 0.3f, 0.3f); var bc = w.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.66f, 0); bc.size = new Vector3(1.8f, 0.75f, 4.5f); var rb = w.AddComponent<Rigidbody>(); rb.mass = 700f; rb.linearVelocity = new Vector3(Random.Range(-2f, 2f), 8f, _dir * _v * 0.5f); rb.angularVelocity = Random.insideUnitSphere * 4f; w.AddComponent<AutoDestroy>().Init(20f);
            p.z = _dir > 0 ? _z0 : _z1; _rb.position = p; transform.position = p; _v = _max;
        }
    }
}
