using System;
using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    public enum EntryType { None, Block, Item, Character, Animal }
    public enum ArmorSlot { Head, Chest, Legs, Feet, Back }

    /// <summary>Une case d'inventaire : un bloc, un objet, un personnage ou un animal (avec son index).</summary>
    [Serializable]
    public struct Entry
    {
        public EntryType Type;
        public int Index;
        public Entry(EntryType t, int i) { Type = t; Index = i; }
        public static readonly Entry Empty = new Entry(EntryType.None, 0);

        public string Name
        {
            get
            {
                switch (Type)
                {
                    case EntryType.Block: return Blocks.Get(Blocks.Palette[Mathf.Clamp(Index, 0, Blocks.Palette.Length - 1)]).Name;
                    case EntryType.Item: return ItemFactory.Name((ItemKind)Index);
                    case EntryType.Character: return Inventory.CharacterName(Index);
                    case EntryType.Animal: return Species.All[Mathf.Clamp(Index, 0, Species.All.Count - 1)].Name;
                    default: return "(vide)";
                }
            }
        }

        public Color Tint
        {
            get
            {
                switch (Type)
                {
                    case EntryType.Block: return new Color(0.22f, 0.3f, 0.42f);
                    case EntryType.Item: return new Color(0.4f, 0.32f, 0.18f);
                    case EntryType.Character:
                        if (Index >= CharacterSpec.ExtraBase) return new Color(0.45f, 0.3f, 0.55f);
                        if (Index < CharacterSpec.All.Count)
                        {
                            var f = CharacterSpec.All[Index].Faction;
                            return f == Faction.Villager ? new Color(0.2f, 0.42f, 0.25f) : f == Faction.Ally ? new Color(0.2f, 0.35f, 0.6f) : new Color(0.5f, 0.18f, 0.18f);
                        }
                        return Index - CharacterSpec.All.Count == 2 ? new Color(0.35f, 0.33f, 0.3f) : new Color(0.5f, 0.18f, 0.18f);
                    case EntryType.Animal: return new Color(0.25f, 0.4f, 0.22f);
                    default: return new Color(0.15f, 0.16f, 0.2f);
                }
            }
        }
    }

    /// <summary>Pièce d'armure ou vêtement que l'on peut porter (silhouette de l'inventaire).</summary>
    public sealed class ArmorPiece
    {
        public string Name;
        public ArmorSlot Slot;
        public Color Color, Trim;
        public float Points;     // protection (chaque point retire 4 % des dégâts)
        public bool Shiny;
    }

    /// <summary>
    /// Inventaire du joueur : barre rapide de 9 cases (B = case suivante), sélection d'une case,
    /// et équipement porté (tête, torse, jambes, pieds, dos). Sauvegardé entre les parties.
    /// </summary>
    public static class Inventory
    {
        public const int HotbarSize = 9;
        public static readonly Entry[] Hotbar = new Entry[HotbarSize];
        public static int Selected;
        public static readonly int[] Equipped = { -1, -1, -1, -1, -1 }; // index dans Armor, par emplacement
        public static event Action Changed;

        public static Entry Current => Hotbar[Mathf.Clamp(Selected, 0, HotbarSize - 1)];

        public static readonly string[] SlotNames = { "Tête", "Torse", "Jambes", "Pieds", "Dos" };
        public static readonly string[] EnemyKinds = { "Zombie", "Golem", "Mannequin" };

        public static string CharacterName(int index)
        {
            int n = CharacterSpec.All.Count;
            if (index >= CharacterSpec.ExtraBase) return CharacterSpec.Extras[Mathf.Clamp(index - CharacterSpec.ExtraBase, 0, CharacterSpec.Extras.Count - 1)].Name;
            return index < n ? CharacterSpec.All[Mathf.Max(0, index)].Name : EnemyKinds[Mathf.Clamp(index - n, 0, 2)];
        }
        public static int CharacterCount => CharacterSpec.All.Count + EnemyKinds.Length;

        // ───────────────────────── Armures et vêtements ─────────────────────────
        public static readonly List<ArmorPiece> Armor = BuildArmor();

        static List<ArmorPiece> BuildArmor()
        {
            var l = new List<ArmorPiece>();
            // Matériaux : nom, couleur, liseré, protection de base, brillant
            var mats = new (string n, Color c, Color t, float p, bool s)[]
            {
                ("cuir", new Color(0.55f, 0.36f, 0.2f), new Color(0.38f, 0.24f, 0.13f), 1f, false),
                ("mailles", new Color(0.58f, 0.6f, 0.63f), new Color(0.35f, 0.36f, 0.4f), 2f, true),
                ("fer", new Color(0.82f, 0.83f, 0.86f), new Color(0.6f, 0.62f, 0.66f), 2.5f, true),
                ("or", new Color(1f, 0.82f, 0.3f), new Color(0.85f, 0.6f, 0.15f), 2f, true),
                ("diamant", new Color(0.4f, 0.92f, 0.95f), new Color(0.2f, 0.7f, 0.8f), 3.5f, true),
                ("obsidienne", new Color(0.18f, 0.12f, 0.25f), new Color(0.5f, 0.25f, 0.7f), 4f, true),
                ("cuivre", new Color(0.8f, 0.45f, 0.28f), new Color(0.35f, 0.65f, 0.55f), 2.2f, true),
            };
            foreach (var m in mats)
            {
                string de = m.n == "or" || m.n == "obsidienne" ? "d'" : "de ";
                if (m.n == "mailles") de = "de ";
                l.Add(new ArmorPiece { Name = (m.n == "cuir" ? "Bonnet " : "Casque ") + de + m.n, Slot = ArmorSlot.Head, Color = m.c, Trim = m.t, Points = m.p * 0.8f, Shiny = m.s });
                l.Add(new ArmorPiece { Name = (m.n == "cuir" ? "Tunique " : "Plastron ") + de + m.n, Slot = ArmorSlot.Chest, Color = m.c, Trim = m.t, Points = m.p * 1.6f, Shiny = m.s });
                l.Add(new ArmorPiece { Name = "Jambières " + de + m.n, Slot = ArmorSlot.Legs, Color = m.c, Trim = m.t, Points = m.p * 1.2f, Shiny = m.s });
                l.Add(new ArmorPiece { Name = "Bottes " + de + m.n, Slot = ArmorSlot.Feet, Color = m.c, Trim = m.t, Points = m.p * 0.6f, Shiny = m.s });
            }
            // Vêtements (sans protection)
            void Cloth(string n, ArmorSlot s, Color c, Color t) => l.Add(new ArmorPiece { Name = n, Slot = s, Color = c, Trim = t, Points = 0f });
            Cloth("Chapeau de paille", ArmorSlot.Head, new Color(0.9f, 0.8f, 0.45f), new Color(0.7f, 0.25f, 0.2f));
            Cloth("Couronne", ArmorSlot.Head, new Color(1f, 0.82f, 0.25f), new Color(0.8f, 0.1f, 0.2f));
            Cloth("Capuche de rôdeur", ArmorSlot.Head, new Color(0.2f, 0.35f, 0.2f), new Color(0.15f, 0.25f, 0.15f));
            Cloth("Chapeau de sorcier", ArmorSlot.Head, new Color(0.3f, 0.15f, 0.45f), new Color(0.9f, 0.8f, 0.2f));
            Cloth("Chemise de lin", ArmorSlot.Chest, new Color(0.92f, 0.9f, 0.82f), new Color(0.6f, 0.5f, 0.4f));
            Cloth("Veste rouge", ArmorSlot.Chest, new Color(0.7f, 0.15f, 0.15f), new Color(0.95f, 0.8f, 0.3f));
            Cloth("Robe de mage", ArmorSlot.Chest, new Color(0.2f, 0.25f, 0.6f), new Color(0.9f, 0.8f, 0.3f));
            Cloth("Pantalon de toile", ArmorSlot.Legs, new Color(0.3f, 0.35f, 0.55f), new Color(0.2f, 0.22f, 0.35f));
            Cloth("Pantalon noir", ArmorSlot.Legs, new Color(0.12f, 0.12f, 0.14f), new Color(0.3f, 0.3f, 0.32f));
            Cloth("Sandales", ArmorSlot.Feet, new Color(0.6f, 0.45f, 0.28f), new Color(0.4f, 0.28f, 0.16f));
            Cloth("Cape rouge", ArmorSlot.Back, new Color(0.7f, 0.1f, 0.12f), new Color(0.95f, 0.8f, 0.3f));
            Cloth("Cape bleue", ArmorSlot.Back, new Color(0.15f, 0.3f, 0.7f), new Color(0.9f, 0.9f, 0.95f));
            Cloth("Cape noire", ArmorSlot.Back, new Color(0.1f, 0.1f, 0.12f), new Color(0.5f, 0.1f, 0.1f));
            Cloth("Cape verte", ArmorSlot.Back, new Color(0.15f, 0.45f, 0.2f), new Color(0.8f, 0.7f, 0.3f));
            return l;
        }

        public static ArmorPiece EquippedPiece(ArmorSlot s) { int i = Equipped[(int)s]; return i >= 0 && i < Armor.Count ? Armor[i] : null; }

        public static float ArmorPoints
        {
            get { float p = 0f; for (int s = 0; s < Equipped.Length; s++) { var a = EquippedPiece((ArmorSlot)s); if (a != null) p += a.Points; } return p; }
        }

        /// <summary>Part des dégâts qui passent à travers l'armure (1 = aucune protection).</summary>
        public static float DamageFactor => Mathf.Clamp(1f - ArmorPoints * 0.04f, 0.25f, 1f);

        public static void Equip(int armorIndex)
        {
            if (armorIndex < 0 || armorIndex >= Armor.Count) return;
            int s = (int)Armor[armorIndex].Slot;
            Equipped[s] = Equipped[s] == armorIndex ? -1 : armorIndex; // re-cliquer = retirer
            Save();
        }

        public static void Unequip(ArmorSlot s) { Equipped[(int)s] = -1; Save(); }

        // ───────────────────────── Barre rapide ─────────────────────────
        public static void Select(int slot)
        {
            Selected = (slot % HotbarSize + HotbarSize) % HotbarSize;
            Sync();
            Save();
        }

        public static void Put(Entry e) => Put(Selected, e);

        public static void Put(int slot, Entry e)
        {
            Hotbar[Mathf.Clamp(slot, 0, HotbarSize - 1)] = e;
            Selected = Mathf.Clamp(slot, 0, HotbarSize - 1);
            Sync();
            Save();
        }

        /// <summary>Met un objet dans la barre : dans une case vide (ou la case choisie) et la sélectionne.</summary>
        public static void Give(Entry e)
        {
            for (int i = 0; i < HotbarSize; i++) if (Hotbar[i].Type == e.Type && Hotbar[i].Index == e.Index) { Select(i); return; }
            Put(Selected, e);
        }

        /// <summary>Le bloc de construction suit la case choisie quand c'est un bloc.</summary>
        static void Sync()
        {
            var c = Current;
            if (c.Type == EntryType.Block && Sandbox.Instance != null) Sandbox.Instance.SelectBlock(c.Index);
            Changed?.Invoke();
        }

        // ───────────────────────── Sauvegarde ─────────────────────────
        public static void Load()
        {
            var pal = Blocks.Palette;
            int I(string n) => Mathf.Max(0, Array.IndexOf(pal, Blocks.Find(n)));
            // Barre par défaut : de quoi construire, se battre et peupler le monde
            Hotbar[0] = new Entry(EntryType.Block, I("Planches de chêne"));
            Hotbar[1] = new Entry(EntryType.Block, Mathf.Max(0, Array.IndexOf(pal, Block.Cobble)));
            Hotbar[2] = new Entry(EntryType.Block, Mathf.Max(0, Array.IndexOf(pal, Block.Brick)));
            Hotbar[3] = new Entry(EntryType.Block, I("Verre"));
            Hotbar[4] = new Entry(EntryType.Item, (int)ItemKind.Torch);
            Hotbar[5] = new Entry(EntryType.Character, CharacterSpec.All.Count); // zombie
            Hotbar[6] = new Entry(EntryType.Character, Mathf.Max(0, CharacterSpec.All.FindIndex(c => c.Name == "Fermier")));
            Hotbar[7] = new Entry(EntryType.Animal, Mathf.Max(0, Species.All.FindIndex(s => s.Name == "Mouton")));
            Hotbar[8] = new Entry(EntryType.Item, (int)ItemKind.Tnt);
            for (int i = 0; i < HotbarSize; i++)
            {
                string k = "inv" + i;
                if (!PlayerPrefs.HasKey(k)) continue;
                int v = PlayerPrefs.GetInt(k);
                var e = new Entry((EntryType)(v >> 16), v & 0xFFFF);
                if (Valid(e)) Hotbar[i] = e;
            }
            Selected = Mathf.Clamp(PlayerPrefs.GetInt("invSel", 0), 0, HotbarSize - 1);
            for (int s = 0; s < Equipped.Length; s++)
            {
                int a = PlayerPrefs.GetInt("armor" + s, -1);
                Equipped[s] = a >= 0 && a < Armor.Count && (int)Armor[a].Slot == s ? a : -1;
            }
            Sync();
        }

        static bool Valid(Entry e)
        {
            switch (e.Type)
            {
                case EntryType.None: return true;
                case EntryType.Block: return e.Index < Blocks.Palette.Length;
                case EntryType.Item: return e.Index < (int)ItemKind.Count;
                case EntryType.Character: return e.Index < CharacterCount || (e.Index >= CharacterSpec.ExtraBase && e.Index < CharacterSpec.ExtraBase + CharacterSpec.Extras.Count);
                case EntryType.Animal: return e.Index < Species.All.Count;
            }
            return false;
        }

        public static void Save()
        {
            for (int i = 0; i < HotbarSize; i++) PlayerPrefs.SetInt("inv" + i, ((int)Hotbar[i].Type << 16) | (Hotbar[i].Index & 0xFFFF));
            PlayerPrefs.SetInt("invSel", Selected);
            for (int s = 0; s < Equipped.Length; s++) PlayerPrefs.SetInt("armor" + s, Equipped[s]);
            Changed?.Invoke();
        }
    }
}
