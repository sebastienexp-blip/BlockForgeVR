using System;
using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>
    /// Inventaire (clic du joystick droit) : à gauche la silhouette du joueur avec ses emplacements d'équipement
    /// (tête, torse, jambes, pieds, dos), à droite le catalogue complet (blocs, objets, personnages, animaux,
    /// armures et vêtements), en bas la barre rapide de 9 cases. Cliquer un élément du catalogue le met dans la
    /// case choisie ; ensuite, gâchette droite = le poser / le faire apparaître là où l'on vise.
    /// </summary>
    public sealed class InventoryMenu : MonoBehaviour
    {
        public static InventoryMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._root != null && Instance._root.gameObject.activeSelf;

        const float W = 1.22f, H = 0.82f;
        static readonly string[] Cats = { "Blocs", "Objets", "Personnages", "Animaux", "Armures & habits" };
        static readonly string[] AnimalCats = { "Tous", "Terrestres", "Marins", "Volants", "Dangereux", "Paisibles" };
        static readonly string[] ItemCats = { "Tous", "Style cubique", "Réalistes" };
        static readonly string[] SlotCats = { "Tout", "Tête", "Torse", "Jambes", "Pieds", "Dos" };

        Transform _root, _content, _mannequin;
        int _cat, _sub, _page;
        float _spin;

        public static void Create()
        {
            var go = new GameObject("Inventaire");
            Instance = go.AddComponent<InventoryMenu>();
            Instance._root = new GameObject("InvRoot").transform;
            Instance._root.SetParent(go.transform, false);
            Instance._root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (XRInput.Right.StickClickDown) Toggle();
            if (IsOpen && _mannequin != null)
            {
                _spin += Time.unscaledDeltaTime;
                _mannequin.localRotation = Quaternion.Euler(0f, 180f + Mathf.Sin(_spin * 0.6f) * 35f, 0f);
            }
        }

        public void Toggle()
        {
            bool open = !IsOpen;
            if (open)
            {
                if (GameMenu.IsOpen) GameMenu.Instance.Toggle();
                WatchMenu.Close();
                var head = VRRig.Instance.Head;
                var fwd = head.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = VRRig.Instance.transform.forward;
                fwd.Normalize();
                _root.position = head.position + fwd * 0.85f - Vector3.up * 0.15f;
                _root.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(10f, 0, 0);
                _root.gameObject.SetActive(true);
                Rebuild();
            }
            else _root.gameObject.SetActive(false);
            Sfx.Play2D(open ? "ui/open" : "ui/close", 0.5f);
        }

        // ───────────────────────── Construction ─────────────────────────
        void Rebuild()
        {
            foreach (Transform c in _root) Destroy(c.gameObject);
            _content = _root;
            VRUI.Quad(_root, "Fond", Vector2.zero, new Vector2(W, H), VRUI.Bg);
            VRUI.Quad(_root, "Barre", new Vector2(0, H / 2f - 0.035f), new Vector2(W, 0.07f), VRUI.Panel, 0.5f);
            VRUI.Quad(_root, "Liseré", new Vector2(0, H / 2f - 0.071f), new Vector2(W, 0.003f), VRUI.Accent, 0.6f);
            VRUI.Label(_root, "INVENTAIRE", new Vector2(-W / 2f + 0.03f, H / 2f - 0.035f), 0.0062f, VRUI.Accent);
            VRUI.Label(_root, "Choisis une case en bas, puis un élément du catalogue. Gâchette droite = poser / faire apparaître en visant.",
                new Vector2(-0.33f, H / 2f - 0.035f), 0.0025f, VRUI.TextDim);
            VRUI.Button(_root, "Fermer", new Vector2(W / 2f - 0.07f, H / 2f - 0.035f), new Vector2(0.11f, 0.05f), Toggle, VRUI.Danger);

            BuildSilhouette();
            BuildCatalog();
            BuildHotbar();
        }

        // ── Silhouette et équipement ──
        void BuildSilhouette()
        {
            VRUI.Quad(_root, "ZoneCorps", new Vector2(-0.43f, 0.035f), new Vector2(0.34f, 0.56f), VRUI.Panel, 0.4f);
            _mannequin = new GameObject("Silhouette").transform;
            _mannequin.SetParent(_root, false);
            _mannequin.localPosition = new Vector3(-0.51f, -0.215f, -0.06f);
            _mannequin.localScale = Vector3.one * 0.26f;
            _mannequin.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Mannequin.Build(_mannequin);

            for (int s = 0; s < 5; s++)
            {
                int slot = s;
                var piece = Inventory.EquippedPiece((ArmorSlot)s);
                var b = VRUI.Button(_root, Inventory.SlotNames[s] + "\n" + (piece != null ? Short(piece.Name, 18) : "—"),
                    new Vector2(-0.335f, 0.24f - s * 0.085f), new Vector2(0.135f, 0.075f),
                    () => { _cat = 4; _sub = slot + 1; _page = 0; Rebuild(); },
                    piece != null ? new Color(piece.Color.r * 0.6f, piece.Color.g * 0.6f, piece.Color.b * 0.6f) : VRUI.Btn, 0.0024f);
                if (piece != null)
                    VRUI.Button(_root, "x", new Vector2(-0.258f, 0.265f - s * 0.085f), new Vector2(0.026f, 0.026f),
                        () => { Inventory.Unequip((ArmorSlot)slot); Rebuild(); }, VRUI.Danger, 0.0028f);
            }
            float pts = Inventory.ArmorPoints;
            VRUI.Label(_root, "Protection : " + Mathf.RoundToInt(pts) + "  (−" + Mathf.RoundToInt((1f - Inventory.DamageFactor) * 100f) + " % de dégâts)",
                new Vector2(-0.59f, -0.215f), 0.0026f, VRUI.Text);
        }

        // ── Catalogue ──
        void BuildCatalog()
        {
            for (int i = 0; i < Cats.Length; i++)
            {
                int idx = i;
                VRUI.Button(_root, Cats[i], new Vector2(-0.175f + i * 0.152f, 0.29f), new Vector2(0.145f, 0.045f),
                    () => { _cat = idx; _sub = 0; _page = 0; Rebuild(); }, i == _cat ? VRUI.Accent : VRUI.Btn, 0.0032f);
            }
            string[] subs = _cat == 0 ? Blocks.Categories : _cat == 1 ? ItemCats : _cat == 3 ? AnimalCats : _cat == 4 ? SlotCats : null;
            if (subs != null)
            {
                _sub = Mathf.Clamp(_sub, 0, subs.Length - 1);
                VRUI.Label(_root, subs[_sub], new Vector2(0.13f, 0.237f), 0.0036f, VRUI.Accent, TextAnchor.MiddleCenter);
                VRUI.Button(_root, "<", new Vector2(-0.12f, 0.237f), new Vector2(0.05f, 0.036f), () => { _sub = (_sub - 1 + subs.Length) % subs.Length; _page = 0; Rebuild(); });
                VRUI.Button(_root, ">", new Vector2(0.38f, 0.237f), new Vector2(0.05f, 0.036f), () => { _sub = (_sub + 1) % subs.Length; _page = 0; Rebuild(); });
            }

            var entries = new List<Entry>();
            var armor = new List<int>();
            switch (_cat)
            {
                case 0:
                    var pal = Blocks.Palette;
                    foreach (var b in Blocks.InCategory(Blocks.Categories[_sub])) entries.Add(new Entry(EntryType.Block, Array.IndexOf(pal, b)));
                    break;
                case 1: for (int i = 0; i < (int)ItemKind.Count; i++) { bool real = ItemFactory.IsReal((ItemKind)i); if (_sub == 0 || (_sub == 1 && !real) || (_sub == 2 && real)) entries.Add(new Entry(EntryType.Item, i)); } break;
                case 2: for (int i = 0; i < Inventory.CharacterCount; i++) entries.Add(new Entry(EntryType.Character, i)); for (int i = 0; i < CharacterSpec.Extras.Count; i++) entries.Add(new Entry(EntryType.Character, CharacterSpec.ExtraBase + i)); break;
                case 3:
                    for (int i = 0; i < Species.All.Count; i++)
                    {
                        var sp = Species.All[i];
                        bool ok = _sub == 0
                                  || (_sub == 1 && (sp.Habitat == Habitat.Land || sp.Habitat == Habitat.Amphibious))
                                  || (_sub == 2 && (sp.Habitat == Habitat.Water || sp.Habitat == Habitat.Amphibious))
                                  || (_sub == 3 && sp.Habitat == Habitat.Air)
                                  || (_sub == 4 && (sp.Temper == Temper.Hostile || sp.Temper == Temper.Neutral))
                                  || (_sub == 5 && (sp.Temper == Temper.Passive || sp.Temper == Temper.Companion));
                        if (ok) entries.Add(new Entry(EntryType.Animal, i));
                    }
                    break;
                case 4:
                    for (int i = 0; i < Inventory.Armor.Count; i++) if (_sub == 0 || (int)Inventory.Armor[i].Slot == _sub - 1) armor.Add(i);
                    break;
            }

            const int cols = 5, rows = 4, per = cols * rows;
            int count = _cat == 4 ? armor.Count : entries.Count;
            int pages = Mathf.Max(1, Mathf.CeilToInt(count / (float)per));
            _page = Mathf.Clamp(_page, 0, pages - 1);
            var pal2 = Blocks.Palette;
            for (int k = 0; k < per; k++)
            {
                int li = _page * per + k;
                if (li >= count) break;
                int cx = k % cols, cy = k / cols;
                var pos = new Vector2(-0.15f + cx * 0.143f, 0.17f - cy * 0.098f);
                var size = new Vector2(0.135f, 0.09f);
                if (_cat == 4)
                {
                    int ai = armor[li];
                    var a = Inventory.Armor[ai];
                    bool worn = Inventory.Equipped[(int)a.Slot] == ai;
                    var b = VRUI.Button(_root, Short(a.Name, 20) + (a.Points > 0 ? "\n+" + a.Points.ToString("0.#") : "\nvêtement"), pos, size,
                        () => { Inventory.Equip(ai); Sfx.Play2D("ui/equip", 0.5f); Rebuild(); }, worn ? VRUI.Accent : new Color(a.Color.r * 0.55f, a.Color.g * 0.55f, a.Color.b * 0.55f), 0.0024f);
                    VRUI.Quad(b.transform, "Couleur", new Vector2(-0.052f, 0.028f), new Vector2(0.022f, 0.022f), a.Color, 3f);
                }
                else
                {
                    var e = entries[li];
                    var cur = Inventory.Hotbar[Inventory.Selected];
                    bool sel = cur.Type == e.Type && cur.Index == e.Index;
                    var b = VRUI.Button(_root, "", pos, size, () => { Inventory.Put(e); Rebuild(); }, sel ? VRUI.Accent : e.Tint, 0.0024f);
                    b.Text.text = Short(e.Name, 20);
                    if (e.Type == EntryType.Block)
                    {
                        b.Text.transform.localPosition = new Vector3(0, -0.032f, -2f * VRUI.Z);
                        AddBlockPreview(b.transform, pal2[Mathf.Clamp(e.Index, 0, pal2.Length - 1)], new Vector3(0, 0.01f, -0.025f), 0.034f);
                    }
                }
            }
            if (pages > 1)
            {
                VRUI.Button(_root, "< Page", new Vector2(0.0f, -0.215f), new Vector2(0.11f, 0.04f), () => { _page--; Rebuild(); }, _page > 0 ? VRUI.Btn : VRUI.Panel, 0.0032f);
                VRUI.Label(_root, (_page + 1) + " / " + pages, new Vector2(0.13f, -0.215f), 0.0034f, VRUI.TextDim, TextAnchor.MiddleCenter);
                VRUI.Button(_root, "Page >", new Vector2(0.26f, -0.215f), new Vector2(0.11f, 0.04f), () => { _page++; Rebuild(); }, _page < pages - 1 ? VRUI.Btn : VRUI.Panel, 0.0032f);
            }
            VRUI.Label(_root, count + (_cat == 4 ? " pièces" : " éléments"), new Vector2(0.47f, -0.205f), 0.0028f, VRUI.TextDim, TextAnchor.MiddleCenter);
        }

        // ── Barre rapide ──
        void BuildHotbar()
        {
            VRUI.Quad(_root, "ZoneBarre", new Vector2(0f, -0.318f), new Vector2(W - 0.04f, 0.12f), VRUI.Panel, 0.4f);
            var pal = Blocks.Palette;
            for (int i = 0; i < Inventory.HotbarSize; i++)
            {
                int slot = i;
                var e = Inventory.Hotbar[i];
                bool sel = i == Inventory.Selected;
                var pos = new Vector2(-0.52f + i * 0.13f, -0.318f);
                var b = VRUI.Button(_root, "", pos, new Vector2(0.12f, 0.1f), () => { Inventory.Select(slot); Rebuild(); }, sel ? VRUI.Accent : e.Tint, 0.0023f);
                b.Text.text = (i + 1) + ". " + Short(e.Name, 15);
                b.Text.transform.localPosition = new Vector3(0, -0.036f, -2f * VRUI.Z);
                if (e.Type == EntryType.Block) AddBlockPreview(b.transform, pal[Mathf.Clamp(e.Index, 0, pal.Length - 1)], new Vector3(0, 0.008f, -0.025f), 0.036f);
            }
            VRUI.Button(_root, "Vider la case choisie", new Vector2(0.47f, -0.246f), new Vector2(0.2f, 0.024f),
                () => { Inventory.Put(Inventory.Selected, Entry.Empty); Rebuild(); }, VRUI.Danger, 0.0026f);
        }

        static void AddBlockPreview(Transform parent, Block blk, Vector3 localPos, float scale)
        {
            var pv = new GameObject("Apercu");
            pv.layer = Layers.UI;
            pv.transform.SetParent(parent, false);
            pv.transform.localPosition = localPos;
            pv.transform.localRotation = Quaternion.Euler(-25f, 45f, 0f);
            pv.transform.localScale = Vector3.one * scale;
            pv.AddComponent<MeshFilter>().sharedMesh = BlockMesh.Get(blk);
            var mr = pv.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Blocks.Get(blk).Transparent ? Mats.VoxelGlass(TextureAtlas.Build()) : Mats.Voxel(TextureAtlas.Build());
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static string Short(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length > n ? s.Substring(0, n - 1) + "." : s;
    }

    /// <summary>Petite silhouette en cubes du joueur avec l'équipement porté (inventaire).</summary>
    public static class Mannequin
    {
        static readonly Color Skin = new Color(0.86f, 0.66f, 0.52f), Tunic = new Color(0.22f, 0.42f, 0.3f), Pants = new Color(0.36f, 0.28f, 0.2f), Boots = new Color(0.25f, 0.17f, 0.1f);

        public static void Build(Transform root)
        {
            // Corps de base (hauteur 1,8 environ)
            B(root, new Vector3(0, 1.62f, 0), new Vector3(0.32f, 0.32f, 0.32f), Skin);
            B(root, new Vector3(-0.07f, 1.65f, 0.161f), new Vector3(0.06f, 0.05f, 0.01f), new Color(0.15f, 0.2f, 0.35f));
            B(root, new Vector3(0.07f, 1.65f, 0.161f), new Vector3(0.06f, 0.05f, 0.01f), new Color(0.15f, 0.2f, 0.35f));
            B(root, new Vector3(0, 1.79f, -0.02f), new Vector3(0.33f, 0.06f, 0.3f), new Color(0.3f, 0.2f, 0.12f)); // cheveux
            B(root, new Vector3(0, 1.15f, 0), new Vector3(0.4f, 0.6f, 0.22f), Tunic);
            foreach (var x in new[] { -0.28f, 0.28f })
            {
                B(root, new Vector3(x, 1.3f, 0), new Vector3(0.14f, 0.3f, 0.14f), Tunic);
                B(root, new Vector3(x, 0.99f, 0), new Vector3(0.13f, 0.32f, 0.13f), Skin);
            }
            foreach (var x in new[] { -0.1f, 0.1f })
            {
                B(root, new Vector3(x, 0.45f, 0), new Vector3(0.18f, 0.8f, 0.18f), Pants);
                B(root, new Vector3(x, 0.05f, 0.03f), new Vector3(0.19f, 0.1f, 0.26f), Boots);
            }

            // Équipement
            var h = Inventory.EquippedPiece(ArmorSlot.Head);
            if (h != null)
            {
                if (h.Name.Contains("paille")) { B(root, new Vector3(0, 1.8f, 0), new Vector3(0.6f, 0.04f, 0.6f), h.Color, h); B(root, new Vector3(0, 1.88f, 0), new Vector3(0.34f, 0.14f, 0.34f), h.Color, h); B(root, new Vector3(0, 1.83f, 0), new Vector3(0.35f, 0.04f, 0.35f), h.Trim, h); }
                else if (h.Name.Contains("Couronne")) { B(root, new Vector3(0, 1.84f, 0), new Vector3(0.34f, 0.1f, 0.34f), h.Color, h); foreach (var x in new[] { -0.12f, 0f, 0.12f }) B(root, new Vector3(x, 1.92f, 0.16f), new Vector3(0.05f, 0.08f, 0.03f), h.Color, h); B(root, new Vector3(0, 1.84f, 0.172f), new Vector3(0.05f, 0.05f, 0.01f), h.Trim, h); }
                else if (h.Name.Contains("sorcier")) { B(root, new Vector3(0, 1.8f, 0), new Vector3(0.5f, 0.04f, 0.5f), h.Color, h); B(root, new Vector3(0, 1.95f, 0), new Vector3(0.26f, 0.26f, 0.26f), h.Color, h); B(root, new Vector3(0, 2.13f, -0.03f), new Vector3(0.13f, 0.14f, 0.13f), h.Color, h); B(root, new Vector3(0, 1.84f, 0), new Vector3(0.27f, 0.04f, 0.27f), h.Trim, h); }
                else if (h.Name.Contains("Capuche")) { B(root, new Vector3(0, 1.65f, -0.02f), new Vector3(0.37f, 0.38f, 0.35f), h.Color, h); B(root, new Vector3(0, 1.62f, 0.165f), new Vector3(0.3f, 0.3f, 0.01f), new Color(0.1f, 0.1f, 0.1f)); }
                else { B(root, new Vector3(0, 1.66f, 0), new Vector3(0.37f, 0.27f, 0.37f), h.Color, h); B(root, new Vector3(0, 1.53f, 0.17f), new Vector3(0.05f, 0.1f, 0.04f), h.Trim, h); }
            }
            var c = Inventory.EquippedPiece(ArmorSlot.Chest);
            if (c != null)
            {
                B(root, new Vector3(0, 1.15f, 0), new Vector3(0.44f, 0.62f, 0.26f), c.Color, c);
                B(root, new Vector3(0, 0.88f, 0), new Vector3(0.45f, 0.06f, 0.27f), c.Trim, c);
                foreach (var x in new[] { -0.28f, 0.28f }) B(root, new Vector3(x, 1.33f, 0), new Vector3(0.18f, 0.26f, 0.18f), c.Color, c);
            }
            var l = Inventory.EquippedPiece(ArmorSlot.Legs);
            if (l != null)
            {
                B(root, new Vector3(0, 0.82f, 0), new Vector3(0.43f, 0.14f, 0.24f), l.Color, l);
                foreach (var x in new[] { -0.1f, 0.1f }) B(root, new Vector3(x, 0.5f, 0), new Vector3(0.21f, 0.66f, 0.21f), l.Color, l);
            }
            var f = Inventory.EquippedPiece(ArmorSlot.Feet);
            if (f != null) foreach (var x in new[] { -0.1f, 0.1f }) B(root, new Vector3(x, 0.09f, 0.03f), new Vector3(0.22f, 0.2f, 0.3f), f.Color, f);
            var k = Inventory.EquippedPiece(ArmorSlot.Back);
            if (k != null)
            {
                B(root, new Vector3(0, 0.98f, -0.14f), new Vector3(0.42f, 0.9f, 0.03f), k.Color, k);
                B(root, new Vector3(0, 1.42f, -0.1f), new Vector3(0.44f, 0.06f, 0.1f), k.Trim, k);
            }
        }

        static void B(Transform root, Vector3 pos, Vector3 size, Color c, ArmorPiece shine = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.layer = Layers.UI;
            g.transform.SetParent(root, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            c.a = 1f;
            bool s = shine != null && shine.Shiny;
            g.GetComponent<Renderer>().sharedMaterial = Mats.Lit(c, s ? 0.65f : 0.15f, s ? 0.5f : 0f);
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
