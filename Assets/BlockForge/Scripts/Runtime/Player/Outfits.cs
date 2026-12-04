using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>Tenue d'un personnage réaliste : quelles pièces de vêtements sont portées, et leurs couleurs.</summary>
    public sealed class Outfit
    {
        public string Name;
        public (string piece, Color color)[] Pieces;
        public bool WomenOnly;
        /// <summary>Teintes possibles pour la première pièce (variété entre deux PNJ portant la même tenue).</summary>
        public Color[] Variants;
    }

    public static class Outfits
    {
        static Color C(float r, float g, float b) => new Color(r, g, b);

        /// <summary>Pièces de vêtements que contiennent les modèles réalistes (sous-maillages).</summary>
        public static readonly string[] Garments = { "TShirt", "LongSleeve", "Tank", "Jacket", "Vest", "Pants", "Shorts", "Skirt", "Shoes", "Boots", "Gloves", "Helmet", "Beanie" };

        public static readonly Outfit[] All =
        {
            new Outfit { Name = "Décontracté", Pieces = new[] { ("TShirt", C(0.28f, 0.36f, 0.52f)), ("Pants", C(0.17f, 0.24f, 0.4f)), ("Shoes", C(0.9f, 0.9f, 0.88f)) },
                         Variants = new[] { C(0.28f, 0.36f, 0.52f), C(0.75f, 0.2f, 0.2f), C(0.9f, 0.9f, 0.88f), C(0.15f, 0.15f, 0.16f), C(0.3f, 0.55f, 0.3f), C(0.95f, 0.75f, 0.2f) } },
            new Outfit { Name = "Costume", Pieces = new[] { ("LongSleeve", C(0.93f, 0.93f, 0.93f)), ("Jacket", C(0.13f, 0.14f, 0.18f)), ("Pants", C(0.13f, 0.14f, 0.18f)), ("Shoes", C(0.07f, 0.05f, 0.04f)) } },
            new Outfit { Name = "Sport", Pieces = new[] { ("Tank", C(0.8f, 0.15f, 0.15f)), ("Shorts", C(0.1f, 0.1f, 0.12f)), ("Shoes", C(0.92f, 0.92f, 0.9f)) },
                         Variants = new[] { C(0.8f, 0.15f, 0.15f), C(0.15f, 0.4f, 0.85f), C(0.95f, 0.95f, 0.95f), C(0.2f, 0.7f, 0.4f) } },
            new Outfit { Name = "Militaire", Pieces = new[] { ("LongSleeve", C(0.33f, 0.37f, 0.23f)), ("Pants", C(0.33f, 0.37f, 0.23f)), ("Vest", C(0.24f, 0.26f, 0.18f)), ("Boots", C(0.16f, 0.12f, 0.09f)), ("Helmet", C(0.29f, 0.33f, 0.21f)), ("Gloves", C(0.12f, 0.12f, 0.11f)) } },
            new Outfit { Name = "Police", Pieces = new[] { ("LongSleeve", C(0.18f, 0.27f, 0.5f)), ("Pants", C(0.1f, 0.1f, 0.12f)), ("Vest", C(0.08f, 0.08f, 0.09f)), ("Boots", C(0.06f, 0.06f, 0.06f)), ("Beanie", C(0.1f, 0.12f, 0.25f)) } },
            new Outfit { Name = "Robe", WomenOnly = true, Pieces = new[] { ("Tank", C(0.6f, 0.16f, 0.36f)), ("Skirt", C(0.6f, 0.16f, 0.36f)), ("Shoes", C(0.07f, 0.05f, 0.04f)) },
                         Variants = new[] { C(0.6f, 0.16f, 0.36f), C(0.1f, 0.1f, 0.12f), C(0.15f, 0.3f, 0.65f), C(0.85f, 0.85f, 0.8f), C(0.7f, 0.12f, 0.12f) } },
            new Outfit { Name = "Hiver", Pieces = new[] { ("Jacket", C(0.7f, 0.12f, 0.1f)), ("LongSleeve", C(0.5f, 0.5f, 0.52f)), ("Pants", C(0.17f, 0.24f, 0.4f)), ("Boots", C(0.3f, 0.2f, 0.12f)), ("Beanie", C(0.15f, 0.15f, 0.17f)), ("Gloves", C(0.15f, 0.15f, 0.17f)) },
                         Variants = new[] { C(0.7f, 0.12f, 0.1f), C(0.12f, 0.14f, 0.2f), C(0.25f, 0.35f, 0.2f), C(0.85f, 0.55f, 0.1f) } },
            new Outfit { Name = "Médecin", Pieces = new[] { ("Jacket", C(0.95f, 0.95f, 0.95f)), ("LongSleeve", C(0.35f, 0.62f, 0.62f)), ("Pants", C(0.35f, 0.62f, 0.62f)), ("Shoes", C(0.9f, 0.9f, 0.9f)) } },
            new Outfit { Name = "Ouvrier", Pieces = new[] { ("TShirt", C(0.9f, 0.45f, 0.1f)), ("Vest", C(0.95f, 0.85f, 0.1f)), ("Pants", C(0.17f, 0.24f, 0.4f)), ("Boots", C(0.3f, 0.2f, 0.12f)), ("Helmet", C(0.95f, 0.78f, 0.1f)), ("Gloves", C(0.6f, 0.45f, 0.25f)) } },
            new Outfit { Name = "Tenue noire", Pieces = new[] { ("LongSleeve", C(0.05f, 0.05f, 0.06f)), ("Pants", C(0.05f, 0.05f, 0.06f)), ("Vest", C(0.08f, 0.08f, 0.09f)), ("Boots", C(0.04f, 0.04f, 0.04f)), ("Gloves", C(0.04f, 0.04f, 0.04f)), ("Beanie", C(0.05f, 0.05f, 0.06f)) } },
        };

        public static int Random(bool female)
        {
            for (int k = 0; k < 20; k++)
            {
                int i = UnityEngine.Random.Range(0, All.Length);
                if (!All[i].WomenOnly || female) return i;
            }
            return 0;
        }
    }

    /// <summary>Réglages appliqués aux prochains PNJ posés depuis la montre (tenue, arme, camp).</summary>
    public static class NpcLoadout
    {
        /// <summary>-1 = au hasard.</summary>
        public static int Outfit = -1;
        /// <summary>Indice dans Weapons (0 = aucune, 1 = au hasard).</summary>
        public static int Weapon;
        /// <summary>0 = selon le personnage, 1 = ami, 2 = neutre, 3 = ennemi.</summary>
        public static int Camp;

        public static readonly (string name, Items.ItemKind kind)[] Weapons =
        {
            ("Aucune", Items.ItemKind.Count), ("Au hasard", Items.ItemKind.Count),
            ("Couteau", Items.ItemKind.RDagger), ("Épée", Items.ItemKind.RSword), ("Katana", Items.ItemKind.RKatana), ("Hache", Items.ItemKind.RAxe),
            ("Hache de guerre", Items.ItemKind.RBattleAxe), ("Masse", Items.ItemKind.RMace), ("Lance", Items.ItemKind.RSpear), ("Marteau", Items.ItemKind.RHammer),
            ("Pistolet", Items.ItemKind.RPistol), ("Revolver", Items.ItemKind.RRevolver), ("Mitraillette", Items.ItemKind.RSmg),
            ("Fusil d'assaut", Items.ItemKind.RRifle), ("Fusil à pompe", Items.ItemKind.RShotgun), ("Sniper", Items.ItemKind.RSniper),
        };
        public static readonly string[] CampNames = { "Selon le perso", "Ami", "Neutre", "Ennemi" };

        public static string OutfitName => Outfit < 0 ? "Au hasard" : Outfits.All[Outfit].Name;

        public static Items.ItemKind PickWeapon()
        {
            if (Weapon == 1) return Weapons[UnityEngine.Random.Range(2, Weapons.Length)].kind;
            return Weapons[Mathf.Clamp(Weapon, 0, Weapons.Length - 1)].kind;
        }
    }
}
