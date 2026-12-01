using UnityEngine;

namespace BlockForge.Voxel
{
    public enum Block : byte
    {
        Air = 0, Grass, Dirt, Stone, Cobble, Sand, Log, Planks, Leaves, Brick,
        Bedrock, Snow, Gold, Iron, Obsidian, Glow, WoolRed, WoolBlue, WoolYellow, WoolWhite, WoolBlack, Tnt, Gravel, Water,
        Count
    }

    /// <summary>Caractéristiques de chaque bloc : solidité, textures (index de tuile de l'atlas), couleur des éclats.</summary>
    public static class Blocks
    {
        public struct Info
        {
            public string Name;
            public float Hardness;    // points de « dégâts de minage » pour le casser (infini = incassable)
            public int Top, Side, Bottom;
            public Color Debris;
            public bool Placeable;
        }

        // Index des tuiles dans l'atlas (voir TextureAtlas)
        public const int TGrassTop = 0, TGrassSide = 1, TDirt = 2, TStone = 3, TCobble = 4, TSand = 5, TLogSide = 6, TLogTop = 7,
            TPlanks = 8, TLeaves = 9, TBrick = 10, TBedrock = 11, TSnow = 12, TSnowSide = 13, TGold = 14, TIron = 15, TObsidian = 16,
            TGlow = 17, TWoolRed = 18, TWoolBlue = 19, TWoolYellow = 20, TWoolWhite = 21, TWoolBlack = 22, TTntSide = 23, TTntTop = 24, TGravel = 25, TWater = 26;

        static readonly Info[] Table = Build();

        static Info I(string n, float h, int top, int side, int bottom, Color c, bool placeable = true)
            => new Info { Name = n, Hardness = h, Top = top, Side = side, Bottom = bottom, Debris = c, Placeable = placeable };

        static Info[] Build()
        {
            var t = new Info[(int)Block.Count];
            t[(int)Block.Air] = I("Air", 0, 0, 0, 0, Color.clear, false);
            t[(int)Block.Grass] = I("Herbe", 3.5f, TGrassTop, TGrassSide, TDirt, new Color(0.35f, 0.6f, 0.25f));
            t[(int)Block.Dirt] = I("Terre", 3f, TDirt, TDirt, TDirt, new Color(0.45f, 0.3f, 0.18f));
            t[(int)Block.Stone] = I("Pierre", 9f, TStone, TStone, TStone, new Color(0.5f, 0.5f, 0.52f));
            t[(int)Block.Cobble] = I("Pavés", 10f, TCobble, TCobble, TCobble, new Color(0.45f, 0.45f, 0.45f));
            t[(int)Block.Sand] = I("Sable", 2.5f, TSand, TSand, TSand, new Color(0.86f, 0.8f, 0.55f));
            t[(int)Block.Log] = I("Bois", 6f, TLogTop, TLogSide, TLogTop, new Color(0.4f, 0.28f, 0.15f));
            t[(int)Block.Planks] = I("Planches", 5f, TPlanks, TPlanks, TPlanks, new Color(0.7f, 0.55f, 0.32f));
            t[(int)Block.Leaves] = I("Feuilles", 1f, TLeaves, TLeaves, TLeaves, new Color(0.2f, 0.5f, 0.18f));
            t[(int)Block.Brick] = I("Briques", 11f, TBrick, TBrick, TBrick, new Color(0.62f, 0.28f, 0.22f));
            t[(int)Block.Bedrock] = I("Roche-mère", float.PositiveInfinity, TBedrock, TBedrock, TBedrock, new Color(0.2f, 0.2f, 0.2f), false);
            t[(int)Block.Snow] = I("Neige", 2f, TSnow, TSnowSide, TDirt, new Color(0.95f, 0.97f, 1f));
            t[(int)Block.Gold] = I("Or", 12f, TGold, TGold, TGold, new Color(0.98f, 0.82f, 0.25f));
            t[(int)Block.Iron] = I("Fer", 14f, TIron, TIron, TIron, new Color(0.82f, 0.82f, 0.85f));
            t[(int)Block.Obsidian] = I("Obsidienne", 40f, TObsidian, TObsidian, TObsidian, new Color(0.15f, 0.08f, 0.25f));
            t[(int)Block.Glow] = I("Pierre lumineuse", 4f, TGlow, TGlow, TGlow, new Color(1f, 0.9f, 0.5f));
            t[(int)Block.WoolRed] = I("Laine rouge", 2f, TWoolRed, TWoolRed, TWoolRed, new Color(0.75f, 0.18f, 0.16f));
            t[(int)Block.WoolBlue] = I("Laine bleue", 2f, TWoolBlue, TWoolBlue, TWoolBlue, new Color(0.2f, 0.3f, 0.75f));
            t[(int)Block.WoolYellow] = I("Laine jaune", 2f, TWoolYellow, TWoolYellow, TWoolYellow, new Color(0.95f, 0.85f, 0.2f));
            t[(int)Block.WoolWhite] = I("Laine blanche", 2f, TWoolWhite, TWoolWhite, TWoolWhite, new Color(0.92f, 0.92f, 0.92f));
            t[(int)Block.WoolBlack] = I("Laine noire", 2f, TWoolBlack, TWoolBlack, TWoolBlack, new Color(0.1f, 0.1f, 0.12f));
            t[(int)Block.Tnt] = I("TNT", 1.5f, TTntTop, TTntSide, TTntTop, new Color(0.85f, 0.2f, 0.15f));
            t[(int)Block.Gravel] = I("Gravier", 3f, TGravel, TGravel, TGravel, new Color(0.55f, 0.52f, 0.5f));
            t[(int)Block.Water] = I("Eau", float.PositiveInfinity, TWater, TWater, TWater, new Color(0.3f, 0.5f, 0.85f));
            return t;
        }

        public static Info Get(Block b) => Table[(int)b];

        /// <summary>Bloc plein (ni air ni eau) : il a une collision et cache les faces voisines.</summary>
        public static bool Solid(Block b) => b != Block.Air && b != Block.Water;

        /// <summary>Blocs proposés en construction (bouton B pour changer).</summary>
        public static readonly Block[] Palette =
        {
            Block.Planks, Block.Cobble, Block.Stone, Block.Brick, Block.Log, Block.Dirt, Block.Grass, Block.Sand, Block.Gravel,
            Block.Leaves, Block.Glow, Block.Gold, Block.Iron, Block.Obsidian, Block.Snow,
            Block.WoolRed, Block.WoolBlue, Block.WoolYellow, Block.WoolWhite, Block.WoolBlack, Block.Tnt, Block.Water
        };
    }
}
