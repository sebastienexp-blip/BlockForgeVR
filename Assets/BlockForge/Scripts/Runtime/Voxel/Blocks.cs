using System;
using System.Collections.Generic;
using UnityEngine;
using P = BlockForge.Voxel.TextureAtlas;

namespace BlockForge.Voxel
{
    /// <summary>Blocs de base (identifiants fixes, utilisés par la génération et les sauvegardes). Les autres sont numérotés à la suite.</summary>
    public enum Block : byte
    {
        Air = 0, Grass, Dirt, Stone, Cobble, Sand, Log, Planks, Leaves, Brick,
        Bedrock, Snow, Gold, Iron, Obsidian, Glow, WoolRed, WoolBlue, WoolYellow, WoolWhite, WoolBlack, Tnt, Gravel, Water
    }

    /// <summary>
    /// Catalogue de tous les blocs (≈ 230) : pierres, minerais, métaux, gemmes, bois, feuillages, terres, couleurs (laine,
    /// béton, terre cuite, verre), décoration, mondes étranges et matériaux « de mods ». Textures originales dessinées par code.
    /// </summary>
    public static class Blocks
    {
        public struct Info
        {
            public string Name, Category;
            public float Hardness;          // dégâts de minage pour le casser (infini = incassable)
            public int Top, Side, Bottom;
            public Color Debris;
            public bool Placeable, Transparent;
            public int Tool;                // 0 aucun, 1 pioche, 2 hache, 3 pelle
        }

        public const int ToolNone = 0, ToolPick = 1, ToolAxe = 2, ToolShovel = 3;

        static readonly List<Info> Table = new List<Info>();
        static readonly Dictionary<string, Block> ByName = new Dictionary<string, Block>();
        static bool _built;

        public static readonly string[] Categories =
            { "Tout", "Pierres", "Minerais", "Métaux & gemmes", "Bois", "Nature", "Terres & sables", "Laine", "Béton", "Terre cuite", "Verre", "Décoration", "Mondes étranges", "Mods" };

        /// <summary>Blocs proposés en construction (bouton B / menu Blocs).</summary>
        public static Block[] Palette { get { EnsureBuilt(); return _palette; } }
        static Block[] _palette;

        public static int Count { get { EnsureBuilt(); return Table.Count; } }

        public static Info Get(Block b)
        {
            EnsureBuilt();
            int i = (int)b;
            return i < Table.Count ? Table[i] : Table[0];
        }

        public static Block Find(string name) { EnsureBuilt(); return ByName.TryGetValue(name, out var b) ? b : Block.Stone; }

        /// <summary>Bloc plein (ni air ni eau) : il a une collision.</summary>
        public static bool Solid(Block b) => b != Block.Air && b != Block.Water;

        /// <summary>Bloc plein et non transparent : il cache les faces de ses voisins.</summary>
        public static bool Opaque(Block b) => Solid(b) && !Get(b).Transparent;

        public static bool IsTransparent(Block b) => Solid(b) && Get(b).Transparent;

        static bool[] _leaves;
        /// <summary>Feuillage (on n'y fait jamais apparaître de créature : elle tomberait de l'arbre).</summary>
        public static bool IsLeaves(Block b)
        {
            if (_leaves == null)
            {
                EnsureBuilt();
                _leaves = new bool[256];
                for (int i = 0; i < Table.Count && i < 256; i++) _leaves[i] = Table[i].Name != null && Table[i].Name.StartsWith("Feuilles");
            }
            return _leaves[(int)b & 255];
        }

        public static List<Block> InCategory(string cat)
        {
            var l = new List<Block>();
            foreach (var b in Palette) if (cat == "Tout" || Get(b).Category == cat) l.Add(b);
            return l;
        }

        // ───────────────────────── Enregistrement ─────────────────────────
        static Block Add(string name, string cat, float hard, Color debris, int tool, Action<int> top, Action<int> side = null, bool transparent = false, bool placeable = true)
        {
            if (Table.Count >= 256) { Debug.LogWarning("[BlockForge] Trop de blocs, ignoré : " + name); return Block.Stone; }
            int tt = P.New(top);
            int ts = side != null ? P.New(side) : tt;
            var id = (Block)Table.Count;
            Table.Add(new Info { Name = name, Category = cat, Hardness = hard, Top = tt, Side = ts, Bottom = tt, Debris = debris, Placeable = placeable, Transparent = transparent, Tool = tool });
            ByName[name] = id;
            return id;
        }

        static void SetBottom(Block id, int tile) { var i = Table[(int)id]; i.Bottom = tile; Table[(int)id] = i; }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        static readonly string[] DyeNames = { "blanc", "gris clair", "gris", "noir", "marron", "rouge", "orange", "jaune", "vert clair", "vert", "cyan", "bleu clair", "bleu", "violet", "magenta", "rose" };
        static readonly Color[] Dyes =
        {
            C(0.93f, 0.93f, 0.93f), C(0.62f, 0.62f, 0.6f), C(0.33f, 0.35f, 0.37f), C(0.1f, 0.1f, 0.12f), C(0.45f, 0.3f, 0.18f), C(0.68f, 0.17f, 0.15f),
            C(0.92f, 0.45f, 0.1f), C(0.96f, 0.8f, 0.18f), C(0.45f, 0.75f, 0.15f), C(0.3f, 0.45f, 0.12f), C(0.1f, 0.55f, 0.6f), C(0.35f, 0.65f, 0.88f),
            C(0.2f, 0.25f, 0.65f), C(0.45f, 0.2f, 0.65f), C(0.72f, 0.25f, 0.65f), C(0.93f, 0.55f, 0.68f)
        };

        public static void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            P.Begin();
            BuildCore();
            BuildCatalog();
            P.End();
            var pal = new List<Block>();
            for (int i = 1; i < Table.Count; i++) if (Table[i].Placeable) pal.Add((Block)i);
            _palette = pal.ToArray();
        }

        // Les blocs de base, dans l'ordre exact de l'énumération Block (compatibilité des sauvegardes).
        static void BuildCore()
        {
            var inf = float.PositiveInfinity;
            var dirt = C(0.47f, 0.32f, 0.2f);
            var grassC = C(0.36f, 0.62f, 0.24f);
            var stone = C(0.5f, 0.5f, 0.52f);
            Add("Air", "", 0, Color.clear, 0, P.Noise(Color.clear, 0), placeable: false);
            var g = Add("Herbe", "Terres & sables", 3.5f, grassC, ToolShovel, P.Noise(grassC, 0.16f), P.TopStrip(grassC, dirt));
            var d = Add("Terre", "Terres & sables", 3f, dirt, ToolShovel, P.Noise(dirt, 0.18f));
            int dirtTile = Get(d).Top;
            SetBottom(g, dirtTile);
            Add("Pierre", "Pierres", 9f, stone, ToolPick, P.Speckled(stone, C(0.4f, 0.4f, 0.42f), 18, 0.12f));
            Add("Pavés", "Pierres", 10f, C(0.45f, 0.45f, 0.45f), ToolPick, P.Cobble(C(0.5f, 0.5f, 0.51f)));
            Add("Sable", "Terres & sables", 2.5f, C(0.86f, 0.8f, 0.55f), ToolShovel, P.Noise(C(0.87f, 0.81f, 0.57f), 0.07f));
            Add("Bois de chêne", "Bois", 6f, C(0.4f, 0.28f, 0.15f), ToolAxe, P.LogTop(C(0.35f, 0.24f, 0.13f), C(0.72f, 0.57f, 0.34f)), P.LogSide(C(0.4f, 0.28f, 0.15f)));
            Add("Planches de chêne", "Bois", 5f, C(0.7f, 0.55f, 0.32f), ToolAxe, P.Planks(C(0.72f, 0.56f, 0.33f)));
            Add("Feuilles de chêne", "Nature", 1f, C(0.2f, 0.5f, 0.18f), ToolNone, P.Leaves(C(0.22f, 0.52f, 0.2f)));
            Add("Briques", "Décoration", 11f, C(0.62f, 0.28f, 0.22f), ToolPick, P.Bricks(C(0.62f, 0.28f, 0.22f), C(0.75f, 0.72f, 0.68f)));
            Add("Roche-mère", "Pierres", inf, C(0.2f, 0.2f, 0.2f), ToolPick, P.Noise(C(0.22f, 0.22f, 0.23f), 0.35f), placeable: false);
            var snow = Add("Neige", "Terres & sables", 2f, C(0.95f, 0.97f, 1f), ToolShovel, P.Noise(C(0.95f, 0.97f, 1f), 0.03f), P.TopStrip(C(0.95f, 0.97f, 1f), dirt));
            SetBottom(snow, dirtTile);
            Add("Bloc d'or", "Métaux & gemmes", 12f, C(0.98f, 0.82f, 0.25f), ToolPick, P.MetalBlock(C(0.98f, 0.8f, 0.22f)));
            Add("Bloc de fer", "Métaux & gemmes", 14f, C(0.82f, 0.82f, 0.85f), ToolPick, P.MetalBlock(C(0.84f, 0.84f, 0.87f)));
            Add("Obsidienne", "Pierres", 40f, C(0.15f, 0.08f, 0.25f), ToolPick, P.Speckled(C(0.13f, 0.07f, 0.22f), C(0.35f, 0.2f, 0.5f), 10, 0.15f));
            Add("Pierre lumineuse", "Décoration", 4f, C(1f, 0.9f, 0.5f), ToolPick, P.Lamp(C(0.95f, 0.78f, 0.35f)));
            Add("Laine rouge", "Laine", 2f, Dyes[5], ToolNone, P.Wool(Dyes[5]));
            Add("Laine bleue", "Laine", 2f, Dyes[12], ToolNone, P.Wool(Dyes[12]));
            Add("Laine jaune", "Laine", 2f, Dyes[7], ToolNone, P.Wool(Dyes[7]));
            Add("Laine blanche", "Laine", 2f, Dyes[0], ToolNone, P.Wool(Dyes[0]));
            Add("Laine noire", "Laine", 2f, Dyes[3], ToolNone, P.Wool(Dyes[3]));
            Add("TNT", "Décoration", 1.5f, C(0.85f, 0.2f, 0.15f), ToolNone, P.Ring(C(0.85f, 0.2f, 0.15f), C(0.25f, 0.25f, 0.25f)), P.Band(C(0.85f, 0.2f, 0.15f), C(0.95f, 0.95f, 0.92f), C(0.1f, 0.1f, 0.1f)));
            Add("Gravier", "Terres & sables", 3f, C(0.55f, 0.52f, 0.5f), ToolShovel, P.Noise(C(0.55f, 0.52f, 0.5f), 0.25f));
            Add("Eau", "Nature", inf, C(0.3f, 0.5f, 0.85f), ToolNone, P.Noise(C(0.25f, 0.45f, 0.85f), 0.08f));
        }

        static void BuildCatalog()
        {
            const string S = "Pierres", O = "Minerais", M = "Métaux & gemmes", W = "Bois", N = "Nature", E = "Terres & sables", D = "Décoration", X = "Mondes étranges", MOD = "Mods";
            var stone = C(0.5f, 0.5f, 0.52f);
            var deep = C(0.28f, 0.28f, 0.31f);

            // ── Pierres
            void StoneSet(string n, Color c, Action<int> raw, float h = 9f, bool bricks = true)
            {
                Add(n, S, h, c, ToolPick, raw);
                Add(n + " polie", S, h, c, ToolPick, P.Smooth(c));
                if (bricks) Add("Briques de " + n.ToLower(), S, h + 1f, c, ToolPick, P.Bricks(c, c * 0.72f));
            }
            StoneSet("Granite", C(0.62f, 0.42f, 0.36f), P.Speckled(C(0.62f, 0.42f, 0.36f), C(0.45f, 0.28f, 0.24f), 30));
            StoneSet("Diorite", C(0.8f, 0.8f, 0.8f), P.Speckled(C(0.8f, 0.8f, 0.8f), C(0.45f, 0.45f, 0.45f), 30));
            StoneSet("Andésite", C(0.53f, 0.53f, 0.53f), P.Speckled(C(0.53f, 0.53f, 0.53f), C(0.42f, 0.42f, 0.42f), 40));
            StoneSet("Ardoise des profondeurs", deep, P.Stripes(deep, deep * 0.85f, 2, false), 12f, false);
            StoneSet("Calcaire", C(0.85f, 0.82f, 0.72f), P.Noise(C(0.85f, 0.82f, 0.72f), 0.06f), 9f, false);
            StoneSet("Marbre", C(0.95f, 0.95f, 0.93f), P.Veined(C(0.95f, 0.95f, 0.93f), C(0.7f, 0.7f, 0.75f)));
            StoneSet("Basalte", C(0.3f, 0.3f, 0.33f), P.Stripes(C(0.3f, 0.3f, 0.33f), C(0.25f, 0.25f, 0.28f), 3), 10f, false);
            StoneSet("Tuf", C(0.42f, 0.43f, 0.38f), P.Speckled(C(0.42f, 0.43f, 0.38f), C(0.55f, 0.55f, 0.5f), 25), 9f, false);
            StoneSet("Pierre noire", C(0.16f, 0.14f, 0.17f), P.Speckled(C(0.16f, 0.14f, 0.17f), C(0.28f, 0.25f, 0.3f), 20), 11f);
            Add("Pierre lisse", S, 9f, stone, ToolPick, P.Smooth(stone, 0.75f));
            Add("Briques de pierre", S, 10f, stone, ToolPick, P.Bricks(stone, stone * 0.7f));
            Add("Briques de pierre moussues", S, 10f, stone, ToolPick, P.Mossy(P.Bricks(stone, stone * 0.7f), C(0.3f, 0.5f, 0.2f)));
            Add("Briques de pierre fissurées", S, 9f, stone, ToolPick, P.Cracked(P.Bricks(stone, stone * 0.7f), stone * 0.4f));
            Add("Pierre sculptée", S, 10f, stone, ToolPick, P.Chiseled(stone));
            Add("Pavés moussus", S, 10f, stone, ToolPick, P.Mossy(P.Cobble(stone), C(0.3f, 0.5f, 0.2f)));
            Add("Grès", S, 6f, C(0.88f, 0.82f, 0.6f), ToolPick, P.Smooth(C(0.88f, 0.82f, 0.6f)), P.Stripes(C(0.88f, 0.82f, 0.6f), C(0.82f, 0.75f, 0.55f), 3, false));
            Add("Grès rouge", S, 6f, C(0.75f, 0.42f, 0.2f), ToolPick, P.Smooth(C(0.75f, 0.42f, 0.2f)), P.Stripes(C(0.75f, 0.42f, 0.2f), C(0.68f, 0.36f, 0.16f), 3, false));

            // ── Minerais (jeu de base et mods)
            void OreSet(string n, Color ore, string cat = O, bool deepToo = false)
            {
                string de = "aeiouéèôuo".IndexOf(n[0]) >= 0 ? "d'" : "de ";
                Add("Minerai " + de + n, cat, 12f, ore, ToolPick, P.Ore(stone, ore));
                if (deepToo) Add("Minerai " + de + n + " profond", cat, 15f, ore, ToolPick, P.Ore(deep, ore));
            }
            OreSet("charbon", C(0.1f, 0.1f, 0.1f), O, true);
            OreSet("fer", C(0.85f, 0.7f, 0.58f), O, true);
            OreSet("cuivre", C(0.85f, 0.5f, 0.3f));
            OreSet("or", C(0.98f, 0.85f, 0.25f));
            OreSet("diamant", C(0.4f, 0.95f, 0.92f), O, true);
            OreSet("émeraude", C(0.2f, 0.85f, 0.35f));
            OreSet("lapis", C(0.15f, 0.3f, 0.8f));
            OreSet("rubis", C(0.9f, 0.1f, 0.2f));
            OreSet("étain", C(0.82f, 0.85f, 0.9f), MOD);
            OreSet("argent", C(0.9f, 0.92f, 0.98f), MOD);
            OreSet("plomb", C(0.4f, 0.42f, 0.55f), MOD);
            OreSet("nickel", C(0.85f, 0.85f, 0.7f), MOD);
            OreSet("uranium", C(0.4f, 0.95f, 0.2f), MOD);
            OreSet("platine", C(0.75f, 0.85f, 0.95f), MOD);
            OreSet("zinc", C(0.7f, 0.8f, 0.75f), MOD);
            OreSet("osmium", C(0.55f, 0.65f, 0.8f), MOD);
            OreSet("saphir", C(0.2f, 0.35f, 0.95f), MOD);
            OreSet("titane", C(0.75f, 0.75f, 0.8f), MOD);

            // ── Métaux et gemmes
            foreach (var (n, c, gem) in new[]
            {
                ("Bloc de cuivre", C(0.85f, 0.5f, 0.32f), false), ("Cuivre oxydé", C(0.35f, 0.65f, 0.55f), false), ("Bloc de diamant", C(0.4f, 0.92f, 0.9f), true),
                ("Bloc d'émeraude", C(0.2f, 0.8f, 0.35f), true), ("Bloc de lapis", C(0.15f, 0.3f, 0.75f), true), ("Bloc de rubis", C(0.85f, 0.12f, 0.2f), true),
                ("Bloc de charbon", C(0.1f, 0.1f, 0.11f), false), ("Bloc de quartz", C(0.93f, 0.9f, 0.86f), false), ("Bloc de netherite", C(0.27f, 0.24f, 0.25f), false),
                ("Bloc d'acier", C(0.55f, 0.58f, 0.62f), false), ("Bloc de bronze", C(0.75f, 0.5f, 0.25f), false), ("Bloc d'étain", C(0.82f, 0.85f, 0.9f), false),
                ("Bloc d'argent", C(0.88f, 0.9f, 0.95f), false), ("Bloc d'uranium", C(0.35f, 0.85f, 0.2f), false),
                ("Bloc de platine", C(0.75f, 0.85f, 0.95f), false), ("Bloc de saphir", C(0.2f, 0.35f, 0.9f), true),
                ("Bloc d'améthyste", C(0.6f, 0.4f, 0.85f), true),
            })
                Add(n, M, gem ? 15f : 16f, c, ToolPick, gem ? P.Gem(c) : P.MetalBlock(c));

            // ── Bois (jeu de base et mods)
            void Wood(string n, Color bark, Color wood, Color leaves, string cat = W, Color? mark = null)
            {
                Add("Bois de " + n, cat, 6f, bark, ToolAxe, P.LogTop(bark, wood), P.LogSide(bark, true, mark));
                Add("Planches de " + n, cat, 5f, wood, ToolAxe, P.Planks(wood));
                if (cat == W) Add("Feuilles de " + n, N, 1f, leaves, ToolNone, P.Leaves(leaves));
            }
            Wood("bouleau", C(0.88f, 0.88f, 0.84f), C(0.85f, 0.77f, 0.55f), C(0.4f, 0.6f, 0.25f), W, C(0.15f, 0.15f, 0.15f));
            Wood("sapin", C(0.3f, 0.22f, 0.14f), C(0.5f, 0.36f, 0.2f), C(0.18f, 0.35f, 0.22f));
            Wood("jungle", C(0.4f, 0.32f, 0.15f), C(0.7f, 0.5f, 0.35f), C(0.2f, 0.6f, 0.15f));
            Wood("acacia", C(0.42f, 0.38f, 0.34f), C(0.75f, 0.4f, 0.2f), C(0.4f, 0.55f, 0.15f));
            Wood("chêne noir", C(0.25f, 0.18f, 0.1f), C(0.3f, 0.2f, 0.1f), C(0.15f, 0.4f, 0.12f));
            Wood("palétuvier", C(0.35f, 0.26f, 0.2f), C(0.48f, 0.2f, 0.18f), C(0.3f, 0.55f, 0.2f));
            Wood("cerisier", C(0.25f, 0.15f, 0.18f), C(0.92f, 0.7f, 0.68f), C(0.95f, 0.65f, 0.8f));
            Wood("bambou", C(0.65f, 0.7f, 0.25f), C(0.85f, 0.78f, 0.35f), C(0.4f, 0.65f, 0.2f));
            Wood("séquoia", C(0.45f, 0.22f, 0.15f), C(0.6f, 0.32f, 0.22f), C(0.15f, 0.38f, 0.2f), MOD);
            Wood("érable", C(0.45f, 0.35f, 0.25f), C(0.78f, 0.6f, 0.4f), C(0.85f, 0.35f, 0.1f), MOD);
            Wood("palmier", C(0.6f, 0.5f, 0.35f), C(0.82f, 0.68f, 0.45f), C(0.3f, 0.65f, 0.2f), MOD);
            Wood("saule", C(0.4f, 0.4f, 0.3f), C(0.65f, 0.6f, 0.45f), C(0.45f, 0.6f, 0.3f), MOD);
            Wood("ébène", C(0.12f, 0.1f, 0.1f), C(0.18f, 0.14f, 0.13f), C(0.2f, 0.3f, 0.15f), MOD);
            Wood("baobab", C(0.55f, 0.45f, 0.38f), C(0.75f, 0.62f, 0.5f), C(0.35f, 0.5f, 0.2f), MOD);
            Wood("arbre magique", C(0.35f, 0.25f, 0.5f), C(0.55f, 0.45f, 0.75f), C(0.65f, 0.4f, 0.9f), MOD);
            Wood("arbre carmin", C(0.45f, 0.12f, 0.18f), C(0.55f, 0.2f, 0.3f), C(0.7f, 0.1f, 0.12f), X);
            Wood("arbre bleu-vert", C(0.12f, 0.35f, 0.38f), C(0.2f, 0.5f, 0.5f), C(0.1f, 0.6f, 0.55f), X);

            // ── Nature
            Add("Cactus", N, 2f, C(0.25f, 0.55f, 0.2f), ToolNone, P.Cactus(true), P.Cactus(false));
            Add("Citrouille", N, 3f, C(0.9f, 0.55f, 0.1f), ToolAxe, P.Pumpkin(C(0.9f, 0.55f, 0.1f), false));
            Add("Citrouille sculptée", N, 3f, C(0.9f, 0.55f, 0.1f), ToolAxe, P.Pumpkin(C(0.9f, 0.55f, 0.1f), false), P.Pumpkin(C(0.9f, 0.55f, 0.1f), true));
            Add("Pastèque", N, 3f, C(0.4f, 0.6f, 0.15f), ToolAxe, P.Stripes(C(0.45f, 0.65f, 0.18f), C(0.3f, 0.48f, 0.12f), 2));
            Add("Botte de foin", N, 2f, C(0.85f, 0.7f, 0.2f), ToolNone, P.Ring(C(0.85f, 0.7f, 0.2f), C(0.6f, 0.4f, 0.15f)), P.Stripes(C(0.88f, 0.72f, 0.22f), C(0.75f, 0.58f, 0.15f), 1, false));
            Add("Mousse", N, 1.5f, C(0.35f, 0.55f, 0.2f), ToolNone, P.Noise(C(0.35f, 0.55f, 0.2f), 0.2f));
            Add("Champignon rouge", N, 1.5f, C(0.75f, 0.15f, 0.12f), ToolAxe, P.Speckled(C(0.75f, 0.15f, 0.12f), Color.white, 14, 0.05f));
            Add("Glace", N, 3f, C(0.6f, 0.75f, 0.95f), ToolPick, P.Glass(C(0.6f, 0.78f, 0.98f)), transparent: true);
            Add("Glace compacte", N, 4f, C(0.55f, 0.7f, 0.95f), ToolPick, P.Noise(C(0.6f, 0.75f, 0.95f), 0.05f));
            Add("Corail rouge", N, 2f, C(0.85f, 0.2f, 0.3f), ToolPick, P.Speckled(C(0.85f, 0.2f, 0.3f), C(0.95f, 0.5f, 0.6f), 25));
            Add("Corail bleu", N, 2f, C(0.2f, 0.4f, 0.9f), ToolPick, P.Speckled(C(0.2f, 0.4f, 0.9f), C(0.5f, 0.7f, 1f), 25));
            Add("Corail rose", N, 2f, C(0.95f, 0.5f, 0.75f), ToolPick, P.Speckled(C(0.95f, 0.5f, 0.75f), C(1f, 0.75f, 0.9f), 25));
            Add("Éponge", N, 1.5f, C(0.85f, 0.8f, 0.3f), ToolNone, P.Speckled(C(0.85f, 0.8f, 0.3f), C(0.6f, 0.55f, 0.15f), 40));
            Add("Bloc de slime", N, 1f, C(0.45f, 0.85f, 0.35f), ToolNone, P.Smooth(C(0.45f, 0.85f, 0.35f), 0.7f));
            Add("Bloc de miel", N, 1f, C(0.95f, 0.65f, 0.15f), ToolNone, P.Smooth(C(0.95f, 0.65f, 0.15f), 0.75f));
            Add("Bloc d'os", N, 5f, C(0.9f, 0.88f, 0.8f), ToolPick, P.Ring(C(0.9f, 0.88f, 0.8f), C(0.75f, 0.72f, 0.65f)), P.Stripes(C(0.9f, 0.88f, 0.8f), C(0.82f, 0.8f, 0.72f), 4));

            // ── Terres et sables
            var dirtTile = Get(Block.Dirt).Top;
            Add("Terre grossière", E, 3f, C(0.42f, 0.3f, 0.2f), ToolShovel, P.Speckled(C(0.45f, 0.32f, 0.2f), C(0.35f, 0.25f, 0.15f), 40));
            SetBottom(Add("Podzol", E, 3f, C(0.42f, 0.3f, 0.15f), ToolShovel, P.Speckled(C(0.45f, 0.32f, 0.15f), C(0.6f, 0.45f, 0.2f), 30), P.TopStrip(C(0.45f, 0.32f, 0.15f), C(0.47f, 0.32f, 0.2f))), dirtTile);
            SetBottom(Add("Mycélium", E, 3f, C(0.5f, 0.42f, 0.5f), ToolShovel, P.Speckled(C(0.48f, 0.4f, 0.48f), C(0.65f, 0.6f, 0.65f), 30), P.TopStrip(C(0.48f, 0.4f, 0.48f), C(0.47f, 0.32f, 0.2f))), dirtTile);
            Add("Boue", E, 2f, C(0.3f, 0.26f, 0.24f), ToolShovel, P.Noise(C(0.3f, 0.26f, 0.24f), 0.08f));
            Add("Argile", E, 2.5f, C(0.62f, 0.65f, 0.72f), ToolShovel, P.Noise(C(0.62f, 0.65f, 0.72f), 0.05f));
            Add("Sable rouge", E, 2.5f, C(0.75f, 0.42f, 0.2f), ToolShovel, P.Noise(C(0.75f, 0.42f, 0.2f), 0.07f));
            SetBottom(Add("Terre labourée", E, 3f, C(0.35f, 0.22f, 0.12f), ToolShovel, P.Stripes(C(0.35f, 0.22f, 0.12f), C(0.28f, 0.17f, 0.09f), 2, false), P.Noise(C(0.47f, 0.32f, 0.2f), 0.15f)), dirtTile);
            SetBottom(Add("Chemin de terre", E, 3f, C(0.6f, 0.5f, 0.3f), ToolShovel, P.Noise(C(0.6f, 0.5f, 0.3f), 0.1f), P.TopStrip(C(0.6f, 0.5f, 0.3f), C(0.47f, 0.32f, 0.2f), 2)), dirtTile);
            Add("Neige poudreuse", E, 1.5f, C(0.97f, 0.98f, 1f), ToolShovel, P.Noise(C(0.97f, 0.98f, 1f), 0.02f));

            // ── Couleurs : laine, béton, poudre, terre cuite, verre teinté
            for (int i = 0; i < Dyes.Length; i++)
            {
                if (i != 0 && i != 3 && i != 5 && i != 7 && i != 12) Add("Laine " + DyeNames[i], "Laine", 2f, Dyes[i], ToolNone, P.Wool(Dyes[i]));
                Add("Béton " + DyeNames[i], "Béton", 9f, Dyes[i], ToolPick, P.Concrete(Dyes[i]));
                var tc = Color.Lerp(Dyes[i], C(0.6f, 0.38f, 0.28f), 0.45f);
                Add("Terre cuite " + DyeNames[i], "Terre cuite", 7f, tc, ToolPick, P.Terracotta(tc));
                Add("Verre " + DyeNames[i], "Verre", 1f, Dyes[i], ToolNone, P.Glass(Dyes[i]), transparent: true);
            }
            Add("Terre cuite", "Terre cuite", 7f, C(0.6f, 0.38f, 0.28f), ToolPick, P.Terracotta(C(0.6f, 0.38f, 0.28f)));
            Add("Verre", "Verre", 1f, C(0.8f, 0.9f, 0.95f), ToolNone, P.Glass(C(0.85f, 0.95f, 1f)), transparent: true);

            // ── Décoration
            var oak = C(0.72f, 0.56f, 0.33f);
            Add("Bibliothèque", D, 4f, oak, ToolAxe, P.Planks(oak), P.Shelf(oak));
            Add("Établi", D, 5f, oak, ToolAxe, P.Crafting(oak), P.Planks(oak));
            Add("Fourneau", D, 10f, stone, ToolPick, P.Smooth(stone, 0.7f), P.Face(stone, stone, false));
            Add("Lanterne marine", D, 4f, C(0.75f, 0.9f, 0.9f), ToolPick, P.Lamp(C(0.7f, 0.88f, 0.88f)));
            Add("Lampe", D, 3f, C(0.95f, 0.75f, 0.35f), ToolPick, P.Grid(C(0.95f, 0.75f, 0.35f), C(0.45f, 0.3f, 0.15f), 5));
            Add("Quartz sculpté", D, 8f, C(0.93f, 0.9f, 0.86f), ToolPick, P.Chiseled(C(0.93f, 0.9f, 0.86f)));
            Add("Pilier de quartz", D, 8f, C(0.93f, 0.9f, 0.86f), ToolPick, P.Smooth(C(0.93f, 0.9f, 0.86f)), P.Stripes(C(0.93f, 0.9f, 0.86f), C(0.85f, 0.82f, 0.78f), 4));
            Add("Carrelage blanc", D, 6f, C(0.92f, 0.92f, 0.9f), ToolPick, P.Tiles4(C(0.92f, 0.92f, 0.9f)));
            Add("Damier", D, 6f, C(0.5f, 0.5f, 0.5f), ToolPick, t => { for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) P.Set(t, x, y, ((x / 4 + y / 4) % 2 == 0) ? C(0.9f, 0.9f, 0.9f) : C(0.12f, 0.12f, 0.12f)); });
            Add("Prisme marin", D, 8f, C(0.4f, 0.65f, 0.6f), ToolPick, P.Veined(C(0.4f, 0.65f, 0.6f), C(0.3f, 0.5f, 0.55f)));
            Add("Briques de prisme marin", D, 9f, C(0.4f, 0.65f, 0.6f), ToolPick, P.Bricks(C(0.42f, 0.68f, 0.62f), C(0.3f, 0.5f, 0.48f)));
            Add("Bloc pourpre", D, 8f, C(0.65f, 0.45f, 0.65f), ToolPick, P.Tiles4(C(0.65f, 0.45f, 0.65f)));
            Add("Bois de caisse", D, 4f, C(0.6f, 0.45f, 0.28f), ToolAxe, P.Grid(C(0.65f, 0.5f, 0.3f), C(0.4f, 0.28f, 0.15f), 15));
            Add("Fer quadrillé", D, 14f, C(0.6f, 0.6f, 0.62f), ToolPick, P.Grid(C(0.65f, 0.65f, 0.68f), C(0.4f, 0.4f, 0.42f), 4));
            Add("Rayures jaune-noir", D, 10f, C(0.9f, 0.8f, 0.1f), ToolPick, t => { for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) P.Set(t, x, y, ((x + y) / 4 % 2 == 0) ? C(0.95f, 0.8f, 0.1f) : C(0.1f, 0.1f, 0.1f)); });

            // ── Mondes étranges (enfer, néant…)
            var rack = C(0.45f, 0.18f, 0.18f);
            Add("Roche infernale", X, 3f, rack, ToolPick, P.Speckled(rack, C(0.3f, 0.1f, 0.1f), 50));
            Add("Briques infernales", X, 10f, C(0.25f, 0.1f, 0.12f), ToolPick, P.Bricks(C(0.25f, 0.1f, 0.12f), C(0.15f, 0.06f, 0.08f)));
            Add("Magma", X, 4f, C(0.85f, 0.35f, 0.1f), ToolPick, P.Speckled(C(0.35f, 0.12f, 0.08f), C(1f, 0.55f, 0.1f), 50, 0.1f));
            Add("Pierre du vide", X, 9f, C(0.88f, 0.88f, 0.65f), ToolPick, P.Speckled(C(0.88f, 0.88f, 0.65f), C(0.75f, 0.75f, 0.5f), 30));
            Add("Briques du vide", X, 10f, C(0.88f, 0.88f, 0.65f), ToolPick, P.Bricks(C(0.88f, 0.88f, 0.65f), C(0.72f, 0.72f, 0.5f)));
            Add("Cristal sombre", X, 12f, C(0.15f, 0.25f, 0.35f), ToolPick, P.Gem(C(0.15f, 0.3f, 0.4f)));
            Add("Mousse des abysses", X, 2f, C(0.05f, 0.15f, 0.2f), ToolNone, P.Speckled(C(0.05f, 0.12f, 0.16f), C(0.2f, 0.8f, 0.85f), 18));
            Add("Pierre lunaire", X, 9f, C(0.75f, 0.75f, 0.78f), ToolPick, P.Speckled(C(0.75f, 0.75f, 0.78f), C(0.5f, 0.5f, 0.55f), 25));
            Add("Bloc céleste", X, 6f, C(0.6f, 0.75f, 1f), ToolPick, P.Lamp(C(0.55f, 0.7f, 1f)));

            // ── Matériaux de mods (machines, technologie, magie)
            Add("Bloc de machine", MOD, 14f, C(0.5f, 0.52f, 0.55f), ToolPick, P.Grid(C(0.55f, 0.57f, 0.6f), C(0.3f, 0.32f, 0.35f), 5), P.Face(C(0.55f, 0.57f, 0.6f), C(0.2f, 0.6f, 0.9f), false));
            Add("Panneau solaire", MOD, 8f, C(0.15f, 0.2f, 0.4f), ToolPick, P.Grid(C(0.15f, 0.22f, 0.45f), C(0.6f, 0.65f, 0.7f), 4), P.Smooth(C(0.5f, 0.52f, 0.55f)));
            Add("Bloc de circuit", MOD, 10f, C(0.15f, 0.45f, 0.2f), ToolPick, P.Grid(C(0.12f, 0.42f, 0.18f), C(0.85f, 0.7f, 0.25f), 3));
            Add("Bloc d'énergie", MOD, 8f, C(0.3f, 0.85f, 1f), ToolPick, P.Lamp(C(0.25f, 0.8f, 1f)));
            Add("Pierre runique", MOD, 12f, C(0.35f, 0.33f, 0.45f), ToolPick, P.Chiseled(C(0.35f, 0.33f, 0.45f)));
            Add("Bloc de mana", MOD, 6f, C(0.4f, 0.6f, 1f), ToolPick, P.Gem(C(0.35f, 0.55f, 1f)));
            Add("Brique elfique", MOD, 10f, C(0.6f, 0.85f, 0.7f), ToolPick, P.Bricks(C(0.65f, 0.88f, 0.72f), C(0.45f, 0.65f, 0.55f)));
            Add("Acier renforcé", MOD, 30f, C(0.35f, 0.37f, 0.4f), ToolPick, P.Grid(C(0.4f, 0.42f, 0.45f), C(0.25f, 0.26f, 0.28f), 8));
            Add("Bloc de caoutchouc", MOD, 3f, C(0.15f, 0.15f, 0.15f), ToolNone, P.Smooth(C(0.15f, 0.15f, 0.16f), 0.6f));
            Add("Bloc de graphite", MOD, 9f, C(0.2f, 0.2f, 0.22f), ToolPick, P.Stripes(C(0.22f, 0.22f, 0.24f), C(0.3f, 0.3f, 0.33f), 2, false));
            Add("Bloc radioactif", MOD, 12f, C(0.3f, 0.9f, 0.2f), ToolPick, P.Lamp(C(0.3f, 0.85f, 0.2f)));
        }
    }
}
