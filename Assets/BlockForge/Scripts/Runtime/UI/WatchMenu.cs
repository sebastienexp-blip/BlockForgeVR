using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>
    /// Menu de la montre (inspiré des tablettes de Bonelab / du livre de Blade &amp; Sorcery) : un panneau carré qui
    /// apparaît devant soi et reste en place. On l'ouvre en touchant la montre avec l'index droit ou avec Y.
    /// Onglets en haut, grille de grandes vignettes carrées, barre du bas (pages + « Créer »).
    /// On choisit en touchant du doigt ou au laser (gâchette). Tout ce qu'on choisit va dans la case active de la main.
    /// </summary>
    public sealed partial class WatchMenu : MonoBehaviour
    {
        public static WatchMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._root != null && Instance._root.gameObject.activeSelf;

        const float S = 0.46f;                 // côté du panneau (carré)
        const int Cols = 4, Rows = 3, Per = Cols * Rows;
        const float Tile = 0.096f, Gap = 0.006f;
        static readonly string[] TabIcons = { "◆", "⚔", "■", "♥", "♚", "▶", "★", "✦" };
        static readonly string[] Tabs = { "Main", "Objets", "Blocs", "Êtres", "Joueur", "Live", "Succès", "Espace" };
        static readonly string[] ItemSubs = { "Tous", "Réalistes", "Cubiques", "Armes à feu", "Nourriture", "Gadgets" };
        static readonly string[] CreatureSubs = { "Réalistes", "Personnages", "Extras", "Monstres", "Animaux" };

        static readonly Color Frame = new Color(0.035f, 0.04f, 0.055f);
        static readonly Color Face = new Color(0.075f, 0.085f, 0.11f);
        static readonly Color TabOff = new Color(0.13f, 0.15f, 0.2f);
        static readonly Color Gold = new Color(1f, 0.78f, 0.3f);

        Transform _root;
        int _tab, _sub, _page;
        readonly Dictionary<Collider, float> _poked = new Dictionary<Collider, float>();

        public static void Create()
        {
            var go = new GameObject("Menu montre");
            Instance = go.AddComponent<WatchMenu>();
            Instance._root = new GameObject("MontreRoot").transform;
            Instance._root.SetParent(go.transform, false);
            Instance._root.gameObject.SetActive(false);
        }

        /// <summary>Pour les captures : affiche un onglet précis.</summary>
        public static void ShowTab(int tab, int sub) { if (Instance == null) return; if (!IsOpen) Instance.Open(); Instance._tab = tab; Instance._sub = sub; Instance._page = 0; Instance.Rebuild(); }

        public static void Toggle() { if (Instance == null) return; if (IsOpen) Close(); else Instance.Open(); }

        public static void Close()
        {
            if (!IsOpen) return;
            Instance._root.gameObject.SetActive(false);
            Sfx.Play2D("ui/close", 0.4f);
        }

        void Open()
        {
            if (GameMenu.IsOpen) GameMenu.Instance.Toggle();
            if (InventoryMenu.IsOpen) InventoryMenu.Instance.Toggle();
            Place(true);
            _root.gameObject.SetActive(true);
            Rebuild();
            Sfx.Play2D("ui/open", 0.45f);
            XRInput.Left.Haptic(0.3f, 0.04f);
        }

        /// <summary>Devant le visage, un peu en dessous, incliné vers les yeux ; ne bouge plus ensuite.</summary>
        void Place(bool snap)
        {
            var head = VRRig.Instance.Head;
            var fwd = head.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = VRRig.Instance.transform.forward;
            fwd.Normalize();
            var pos = head.position + fwd * 0.5f - Vector3.up * 0.2f;
            var rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(28f, 0, 0);
            if (snap) { _root.SetPositionAndRotation(pos, rot); return; }
            _root.position = Vector3.Lerp(_root.position, pos, Time.unscaledDeltaTime * 4f);
            _root.rotation = Quaternion.Slerp(_root.rotation, rot, Time.unscaledDeltaTime * 4f);
        }

        bool _following;

        void Update()
        {
            if (XRInput.Left.SecondaryDown && !Powers.PowerMode && !GameMenu.IsOpen && !InventoryMenu.IsOpen) Toggle();
            if (!IsOpen) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            // On s'éloigne ou on se retourne : le panneau revient doucement devant soi
            var to = _root.position - rig.Head.position; to.y = 0f;
            var f = rig.Head.forward; f.y = 0f;
            float ang = f.sqrMagnitude > 0.01f && to.sqrMagnitude > 0.001f ? Vector3.Angle(f, to) : 0f;
            if (to.magnitude > 1.1f || ang > 70f) _following = true;
            if (_following) { Place(false); if (to.magnitude < 0.6f && ang < 15f) _following = false; }
            Poke(rig.RightHand); Poke(rig.LeftHand);
            LiveTick();
        }

        /// <summary>Appui direct avec le bout de l'index (une fois par contact).</summary>
        void Poke(PhysicsHand h)
        {
            if (h == null || h.Held != null) return;
            var tip = h.IndexTip;
            var hits = Physics.OverlapSphere(tip, 0.011f, Layers.UIMask, QueryTriggerInteraction.Collide);
            float now = Time.unscaledTime;
            foreach (var c in hits)
            {
                if (c == null || !c.transform.IsChildOf(_root)) continue;
                bool fresh = !_poked.TryGetValue(c, out float last) || now - last > 0.12f;
                _poked[c] = now;
                if (!fresh) continue;
                var w = c.GetComponent<UIWidget>();
                if (w == null) continue;
                w.Press(w.transform.InverseTransformPoint(tip));
                w.Release();
                h.Ctrl.Haptic(0.35f, 0.025f);
                return;
            }
        }

        // ───────────────────────── Construction ─────────────────────────
        void Rebuild()
        {
            int old = _root.childCount; foreach (Transform c in _root) Destroy(c.gameObject);   // (détruits à la fin de l'image)
            _poked.Clear();
            // Cadre épais et écran
            VRUI.Quad(_root, "Cadre", Vector2.zero, new Vector2(S + 0.02f, S + 0.02f), Frame, -0.5f);
            VRUI.Quad(_root, "Écran", Vector2.zero, new Vector2(S, S), Face);
            VRUI.Quad(_root, "Liseré", new Vector2(0, S / 2f - 0.058f), new Vector2(S - 0.02f, 0.002f), VRUI.Accent, 0.5f);

            // Onglets
            float tw = (S - 0.02f - 0.05f - Gap * Tabs.Length) / Tabs.Length;
            for (int i = 0; i < Tabs.Length; i++)
            {
                int idx = i;
                float x = -S / 2f + 0.01f + tw / 2f + i * (tw + Gap);
                VRUI.Button(_root, "<size=84>" + TabIcons[i] + "</size>\n" + Tabs[i], new Vector2(x, S / 2f - 0.03f), new Vector2(tw, 0.042f),
                    () => { _tab = idx; _sub = 0; _page = 0; _editRule = -1; _sysPick = -1; Rebuild(); }, i == _tab ? (idx == 5 ? new Color(0.85f, 0.2f, 0.4f) : idx == 7 ? new Color(0.42f, 0.34f, 0.85f) : idx == 6 ? new Color(0.75f, 0.55f, 0.12f) : VRUI.Accent) : TabOff, 0.0023f);
            }
            VRUI.Button(_root, "X", new Vector2(S / 2f - 0.035f, S / 2f - 0.03f), new Vector2(0.042f, 0.042f), Close, VRUI.Danger, 0.0045f);

            switch (_tab)
            {
                case 0: BuildHand(); break;
                case 1: BuildCatalog(ItemSubs, ItemEntries()); break;
                case 2: BuildCatalog(Blocks.Categories, BlockEntries()); break;
                case 3: BuildCatalog(CreatureSubs, CreatureEntries()); break;
                case 4: BuildPlayer(); break;
                case 5: BuildLive(); break;
                case 6: BuildAchievements(); break;
                case 7: BuildSpace(); break;
            }
            VRUI.Tidy(_root, S, old);
        }

        static Vector2 TilePos(int k)
        {
            int cx = k % Cols, cy = k / Cols;
            float x0 = -(Cols * Tile + (Cols - 1) * Gap) / 2f + Tile / 2f;
            return new Vector2(x0 + cx * (Tile + Gap), 0.085f - cy * (Tile + Gap));
        }

        // ── Onglet Main : les 9 cases de la main, en grand ──
        void BuildHand()
        {
            VRUI.Label(_root, "Case active de la main droite (B = case suivante)", new Vector2(0, S / 2f - 0.075f), 0.0027f, VRUI.TextDim, TextAnchor.MiddleCenter);
            const float t = 0.098f;
            for (int i = 0; i < Inventory.HotbarSize; i++)
            {
                int slot = i;
                var e = Inventory.Hotbar[i];
                var pos = new Vector2((i % 3 - 1) * (t + Gap) - 0.055f, 0.085f - (i / 3) * (t + Gap));
                MakeTile(pos, new Vector2(t, t), e, i == Inventory.Selected, () => { Inventory.Select(slot); Rebuild(); }, (i + 1).ToString());
            }
            // Colonne de droite : actions sur la case active
            float x = 0.165f;
            VRUI.Button(_root, "Créer\ndevant moi", new Vector2(x, 0.085f), new Vector2(0.11f, 0.098f), SpawnCurrent, VRUI.On, 0.0033f);
            VRUI.Button(_root, "Vider\nla case", new Vector2(x, -0.021f), new Vector2(0.11f, 0.098f), () => { Inventory.Put(Inventory.Selected, Entry.Empty); Rebuild(); }, VRUI.Danger, 0.0033f);
            VRUI.Button(_root, "Inventaire\ncomplet", new Vector2(x, -0.127f), new Vector2(0.11f, 0.098f), () => { Close(); InventoryMenu.Instance?.Toggle(); }, TabOff, 0.0033f);
            Footer(null, 0, 0);
        }

        // ── Onglets catalogue ──
        void BuildCatalog(string[] subs, List<Entry> entries)
        {
            // Sous-catégories : flèches + nom (les blocs en ont beaucoup)
            _sub = Mathf.Clamp(_sub, 0, subs.Length - 1);
            if (subs.Length <= 5)
            {
                float w = (S - 0.02f - Gap * (subs.Length - 1)) / subs.Length;
                for (int i = 0; i < subs.Length; i++)
                {
                    int idx = i;
                    VRUI.Button(_root, subs[i], new Vector2(-S / 2f + 0.01f + w / 2f + i * (w + Gap), S / 2f - 0.078f), new Vector2(w, 0.03f),
                        () => { _sub = idx; _page = 0; Rebuild(); }, i == _sub ? new Color(0.2f, 0.42f, 0.7f) : TabOff, 0.0026f);
                }
            }
            else
            {
                VRUI.Button(_root, "<", new Vector2(-S / 2f + 0.035f, S / 2f - 0.078f), new Vector2(0.05f, 0.03f), () => { _sub = (_sub - 1 + subs.Length) % subs.Length; _page = 0; Rebuild(); }, TabOff, 0.004f);
                VRUI.Label(_root, subs[_sub] + "   (" + (_sub + 1) + "/" + subs.Length + ")", new Vector2(0, S / 2f - 0.078f), 0.0032f, VRUI.Text, TextAnchor.MiddleCenter);
                VRUI.Button(_root, ">", new Vector2(S / 2f - 0.035f, S / 2f - 0.078f), new Vector2(0.05f, 0.03f), () => { _sub = (_sub + 1) % subs.Length; _page = 0; Rebuild(); }, TabOff, 0.004f);
            }
            int per = _tab == 3 ? Cols * 2 : Per;
            int pages = Mathf.Max(1, Mathf.CeilToInt(entries.Count / (float)per));
            _page = Mathf.Clamp(_page, 0, pages - 1);
            var cur = Inventory.Current;
            if (_tab == 3) LoadoutRow();
            for (int k = 0; k < per; k++)
            {
                int li = _page * per + k;
                if (li >= entries.Count) break;
                var e = entries[li];
                bool sel = cur.Type == e.Type && cur.Index == e.Index;
                MakeTile(TilePos(k), new Vector2(Tile, Tile), e, sel, () => { Inventory.Put(e); Sfx.Play2D("ui/equip", 0.35f); Rebuild(); }, null);
            }
            Footer(entries, pages, entries.Count);
        }

        /// <summary>Réglages des PNJ posés ensuite (personnages importés) : tenue, arme, camp. Toucher = valeur suivante.</summary>
        void LoadoutRow()
        {
            float y = -S / 2f + 0.098f;
            float w = (S - 0.02f - Gap * 2) / 3f;
            VRUI.Label(_root, "Prochains PNJ réalistes / importés :", new Vector2(-S / 2f + 0.012f, y + 0.038f), 0.0022f, VRUI.TextDim);
            VRUI.Button(_root, "Tenue\n" + Player.NpcLoadout.OutfitName, new Vector2(-S / 2f + 0.01f + w / 2f, y), new Vector2(w, 0.05f),
                () => { Player.NpcLoadout.Outfit = Player.NpcLoadout.Outfit + 1 >= Player.Outfits.All.Length ? -1 : Player.NpcLoadout.Outfit + 1; Rebuild(); }, new Color(0.25f, 0.3f, 0.45f), 0.0026f);
            VRUI.Button(_root, "Arme\n" + Player.NpcLoadout.Weapons[Player.NpcLoadout.Weapon].name, new Vector2(0, y), new Vector2(w, 0.05f),
                () => { Player.NpcLoadout.Weapon = (Player.NpcLoadout.Weapon + 1) % Player.NpcLoadout.Weapons.Length; Rebuild(); }, new Color(0.45f, 0.25f, 0.22f), 0.0026f);
            VRUI.Button(_root, "Camp\n" + Player.NpcLoadout.CampNames[Player.NpcLoadout.Camp], new Vector2(S / 2f - 0.01f - w / 2f, y), new Vector2(w, 0.05f),
                () => { Player.NpcLoadout.Camp = (Player.NpcLoadout.Camp + 1) % Player.NpcLoadout.CampNames.Length; Rebuild(); }, new Color(0.22f, 0.4f, 0.28f), 0.0026f);
        }

        /// <summary>Barre du bas : pages, case active, bouton « Créer ».</summary>
        void Footer(List<Entry> entries, int pages, int count)
        {
            float y = -S / 2f + 0.032f;
            VRUI.Quad(_root, "Bas", new Vector2(0, y), new Vector2(S - 0.02f, 0.05f), Frame, 0.3f);
            if (pages > 1)
            {
                VRUI.Button(_root, "<", new Vector2(-S / 2f + 0.04f, y), new Vector2(0.055f, 0.04f), () => { _page = (_page - 1 + pages) % pages; Rebuild(); }, TabOff, 0.0045f);
                VRUI.Label(_root, (_page + 1) + "/" + pages, new Vector2(-S / 2f + 0.098f, y), 0.003f, VRUI.TextDim, TextAnchor.MiddleCenter);
                VRUI.Button(_root, ">", new Vector2(-S / 2f + 0.156f, y), new Vector2(0.055f, 0.04f), () => { _page = (_page + 1) % pages; Rebuild(); }, TabOff, 0.0045f);
            }
            var cur = Inventory.Current;
            string nm = cur.Type == EntryType.None ? "(case vide)" : Short(cur.Name, pages > 1 ? 15 : 24);
            VRUI.Label(_root, "Main : " + nm, new Vector2(pages > 1 ? -0.04f : -S / 2f + 0.025f, y), 0.0024f, Gold, TextAnchor.MiddleLeft, 2f, pages > 1 ? 0.14f : 0.3f);
            bool canSpawn = cur.Type == EntryType.Item || cur.Type == EntryType.Character || cur.Type == EntryType.Animal;
            VRUI.Button(_root, canSpawn ? "Créer" : "Gâchette : poser", new Vector2(S / 2f - 0.065f, y), new Vector2(0.11f, 0.04f),
                canSpawn ? (System.Action)SpawnCurrent : () => { }, canSpawn ? VRUI.On : TabOff, canSpawn ? 0.0034f : 0.0024f);
        }

        void MakeTile(Vector2 pos, Vector2 size, Entry e, bool selected, System.Action click, string corner)
        {
            var b = VRUI.Button(_root, "", pos, size, click, e.Type == EntryType.None ? new Color(0.1f, 0.11f, 0.14f) : e.Type == EntryType.Item ? new Color(0.17f, 0.22f, 0.31f) : Darken(e.Tint), 0.0024f);
            if (selected)
            {
                // Contour doré bien visible
                VRUI.Quad(b.transform, "Sel", Vector2.zero, size + new Vector2(0.008f, 0.008f), Gold, -0.4f);
            }
            if (e.Type == EntryType.None) { b.Text.text = "vide"; b.Text.color = VRUI.TextDim; }
            else
            {
                b.Text.text = Wrap(e.Name, 13);
                b.Text.characterSize = 0.0023f; VRUI.Fit(b.Text, size.x * 0.94f);
                b.Text.transform.localPosition = new Vector3(0, -size.y * 0.3f, -2f * VRUI.Z);
                if (e.Type == EntryType.Block) BlockPreview(b.transform, Blocks.Palette[Mathf.Clamp(e.Index, 0, Blocks.Palette.Length - 1)], new Vector3(0, size.y * 0.1f, -0.02f), size.x * 0.36f);
                else if (e.Type == EntryType.Item)
                {
                    // Miniature 3D de l'objet lui-même
                    var pv = ItemFactory.Preview((ItemKind)e.Index, b.transform, size.x * 0.56f, Layers.UI);
                    pv.transform.localPosition = new Vector3(0, size.y * 0.11f, -0.03f);
                    if (ItemFactory.IsReal((ItemKind)e.Index)) VRUI.Label(b.transform, "réaliste", new Vector2(size.x / 2f - 0.006f, size.y / 2f - 0.008f), 0.0018f, Gold, TextAnchor.MiddleRight, 3f);
                }
                else
                {
                    // Portrait dessiné d'après la fiche du personnage ou de l'animal
                    float ps = Mathf.Min(size.x * 0.62f, size.y * 0.62f); VRUI.Quad(b.transform, "Fond", new Vector2(0, size.y * 0.115f), new Vector2(ps * 1.16f, ps * 1.08f), Color.Lerp(e.Tint, new Color(0.62f, 0.72f, 0.85f), 0.28f), 1f); Portraits.Make(b.transform, e.Type, e.Index, new Vector3(0, size.y * 0.115f, -3f * VRUI.Z), ps);
                }
            }
            if (corner != null) VRUI.Label(b.transform, corner, new Vector2(-size.x / 2f + 0.009f, size.y / 2f - 0.01f), 0.0028f, selected ? Gold : VRUI.TextDim, TextAnchor.MiddleCenter, 3f);
        }

        static string Kind(Entry e)
        {
            switch (e.Type)
            {
                case EntryType.Item:
                    var k = (ItemKind)e.Index;
                    if (ItemFactory.IsReal(k)) return "RÉEL";
                    if (k >= ItemKind.Pistol && k <= ItemKind.Sniper) return "TIR";
                    if (k >= ItemKind.Apple && k <= ItemKind.Bread || k == ItemKind.Watermelon || k == ItemKind.Pumpkin || ItemFactory.IsFish(k)) return "MIAM";
                    if (k >= ItemKind.Grapple && k <= ItemKind.FireworkLauncher) return "GADGET";
                    return "ARME";
                case EntryType.Character: return "PERSO";
                case EntryType.Animal: return "ANIMAL";
                default: return "";
            }
        }

        // ── Onglet Joueur ──
        void BuildPlayer()
        {
            var rig = VRRig.Instance;
            float y = S / 2f - 0.070f;
            VRUI.Label(_root, "APPARENCE", new Vector2(-S / 2f + 0.014f, y), 0.0022f, Gold);
            for (int i = 0; i < Settings.LookNames.Length; i++)
            {
                int idx = i;
                var pos = new Vector2(-S / 2f + 0.01f + 0.0715f + (i % 3) * 0.1485f, y - 0.034f - (i / 3) * 0.040f);
                VRUI.Button(_root, Settings.LookNames[i], pos, new Vector2(0.143f, 0.036f),
                    () => { Settings.PlayerLook = idx; Settings.Save(); Settings.Notify(); Rebuild(); }, i == Settings.PlayerLook ? VRUI.Accent : TabOff, 0.0026f);
            }
            y -= 0.034f + ((Settings.LookNames.Length - 1) / 3) * 0.040f + 0.041f;
            var sb = Sandbox.Instance; float w3 = (S - 0.02f - Gap * 2) / 3f, hp = Mathf.Clamp01(rig.Health / VRRig.MaxHealth);
            // jauges
            void Stat(int k, string t, float f, Color c) { float x = -S / 2f + 0.01f + w3 / 2f + k * (w3 + Gap); VRUI.Quad(_root, "Fiche", new Vector2(x, y), new Vector2(w3, 0.034f), new Color(0.1f, 0.11f, 0.15f), 0.2f); VRUI.Label(_root, t, new Vector2(x, y + 0.005f), 0.0026f, VRUI.Text, TextAnchor.MiddleCenter, 2f, w3 * 0.9f); if (f >= 0f) { VRUI.Quad(_root, "Barre", new Vector2(x, y - 0.0115f), new Vector2(w3 * 0.86f, 0.005f), new Color(0.05f, 0.05f, 0.07f), 0.4f); if (f > 0.02f) VRUI.Quad(_root, "Plein", new Vector2(x - w3 * 0.43f * (1f - f), y - 0.0115f), new Vector2(w3 * 0.86f * f, 0.005f), c, 0.6f); } }
            Stat(0, "Vie " + Mathf.CeilToInt(rig.Health) + " / " + Mathf.RoundToInt(VRRig.MaxHealth), hp, Color.Lerp(new Color(0.9f, 0.2f, 0.15f), new Color(0.3f, 0.85f, 0.4f), hp)); Stat(1, "Armure " + Mathf.RoundToInt(Inventory.ArmorPoints), Mathf.Clamp01(Inventory.ArmorPoints / 20f), new Color(0.45f, 0.7f, 1f)); Stat(2, "Vaincus " + (sb != null ? sb.Kills : 0), -1f, Color.white);
            y -= 0.040f;
            float bw = (S - 0.02f - Gap * 2) / 3f;
            VRUI.Button(_root, "Soigner", new Vector2(-S / 2f + 0.01f + bw / 2f, y), new Vector2(bw, 0.038f), () => { rig.Heal(); Rebuild(); }, VRUI.On, 0.003f);
            VRUI.Button(_root, "Tout supprimer", new Vector2(0, y), new Vector2(bw, 0.038f), () => sb?.ClearSpawned(), VRUI.Danger, 0.003f);
            VRUI.Button(_root, "Menu du jeu", new Vector2(S / 2f - 0.01f - bw / 2f, y), new Vector2(bw, 0.038f), () => { Close(); GameMenu.Instance?.Toggle(); }, TabOff, 0.003f);
            y -= 0.041f;
            VRUI.Button(_root, PowerSystem.Flying ? "▼ Se poser" : "▲ Voler (double A)", new Vector2(-S / 4f + 0.0035f, y), new Vector2(S / 2f - 0.013f, 0.038f), () => { bool on = !PowerSystem.Flying; if (on) Settings.FreeFly = true; Close(); PowerSystem.SetFlying(on); }, new Color(0.16f, 0.45f, 0.72f), 0.003f);
            VRUI.Button(_root, (Settings.Drone ? "✓ " : "") + "Drone compagnon", new Vector2(S / 4f - 0.0035f, y), new Vector2(S / 2f - 0.013f, 0.038f), () => { if (PlayerPrefs.GetInt("bf_up_drone", 0) == 0) Toast.Show("DRONE COMPAGNON", "À acheter à la station", "Montre → Espace → Station   (300 ◆)", new Color(1f, 0.75f, 0.35f), 3.5f, "◆"); else { Settings.Drone = !Settings.Drone; Settings.Save(); Rebuild(); } }, Settings.Drone ? VRUI.On : TabOff, 0.003f);
            y -= 0.030f;
            VRUI.Label(_root, "MODE SURVIE", new Vector2(-S / 2f + 0.014f, y), 0.0022f, Gold);
            VRUI.Label(_root, "record : vague " + SurvivalMode.BestWave + "  ·  " + SurvivalMode.BestScore + " pts", new Vector2(S / 2f - 0.014f, y), 0.0021f, VRUI.TextDim, TextAnchor.MiddleRight);
            y -= 0.028f;
            bool surv = SurvivalMode.Running;
            VRUI.Button(_root, surv ? "■ Arrêter la survie (vague " + SurvivalMode.Wave + ")" : "▶ Lancer le mode survie (vagues d'ennemis)", new Vector2(0, y), new Vector2(S - 0.02f, 0.038f),
                () => { SurvivalMode.Toggle(); Close(); }, surv ? VRUI.Danger : VRUI.On, 0.003f);
            Footer(null, 0, 0);
        }

        // ── Contenu des catalogues ──
        List<Entry> ItemEntries()
        {
            var l = new List<Entry>();
            for (int i = 0; i < (int)ItemKind.Count; i++)
            {
                var k = (ItemKind)i;
                bool real = ItemFactory.IsReal(k);
                var b = ItemFactory.BaseOf(k);
                bool gun = b >= ItemKind.Pistol && b <= ItemKind.Sniper;
                bool food = (b >= ItemKind.Apple && b <= ItemKind.Bread) || b == ItemKind.Watermelon || b == ItemKind.Pumpkin || ItemFactory.IsFish(b);
                bool gadget = b >= ItemKind.Grapple && b <= ItemKind.FireworkLauncher;
                bool ok = _sub == 0 || (_sub == 1 && real) || (_sub == 2 && !real) || (_sub == 3 && gun) || (_sub == 4 && food) || (_sub == 5 && gadget);
                if (ok) l.Add(new Entry(EntryType.Item, i));
            }
            return l;
        }

        List<Entry> BlockEntries()
        {
            var l = new List<Entry>();
            var pal = Blocks.Palette;
            foreach (var b in Blocks.InCategory(Blocks.Categories[Mathf.Clamp(_sub, 0, Blocks.Categories.Length - 1)])) l.Add(new Entry(EntryType.Block, System.Array.IndexOf(pal, b)));
            return l;
        }

        List<Entry> CreatureEntries()
        {
            var l = new List<Entry>();
            int n = CharacterSpec.All.Count;
            switch (_sub)
            {
                case 0: for (int i = 0; i < CharacterSpec.Extras.Count; i++) if (CharacterSpec.Extras[i].Real) l.Add(new Entry(EntryType.Character, CharacterSpec.ExtraBase + i)); break;
                case 1: for (int i = 0; i < n; i++) l.Add(new Entry(EntryType.Character, i)); break;
                case 2: for (int i = 0; i < CharacterSpec.Extras.Count; i++) if (!CharacterSpec.Extras[i].Real) l.Add(new Entry(EntryType.Character, CharacterSpec.ExtraBase + i)); break;
                case 3: for (int i = 0; i < Inventory.EnemyKinds.Length; i++) l.Add(new Entry(EntryType.Character, n + i)); break;
                case 4: for (int i = 0; i < Species.All.Count; i++) l.Add(new Entry(EntryType.Animal, i)); break;
            }
            return l;
        }

        /// <summary>Fait apparaître la case active à 1,2 m devant le joueur.</summary>
        public static void SpawnCurrent()
        {
            var e = Inventory.Current;
            var sb = Sandbox.Instance;
            var rig = VRRig.Instance;
            if (sb == null || rig == null || e.Type == EntryType.None || e.Type == EntryType.Block) return;
            var fwd = rig.Head.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            float dist = e.Type == EntryType.Item ? 0.9f : 2.2f;
            var feet = VoxelWorld.Instance != null ? VoxelWorld.Instance.FeetAt(rig.Head.position + fwd * dist, rig.transform.position.y, 3) : rig.transform.position + fwd * dist;
            if (e.Type == EntryType.Item) feet.y = Mathf.Max(feet.y, rig.Head.position.y - 0.9f);
            sb.SpawnEntryAt(e, feet, Quaternion.LookRotation(-fwd).eulerAngles.y);
            XRInput.Right.Haptic(0.3f, 0.04f);
        }

        static void BlockPreview(Transform parent, Block blk, Vector3 localPos, float scale)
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

        static Color Darken(Color c) => new Color(c.r * 0.55f + 0.03f, c.g * 0.55f + 0.03f, c.b * 0.55f + 0.04f);
        static string Short(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length > n ? s.Substring(0, n - 1) + "." : s;

        /// <summary>Coupe un nom sur deux lignes au maximum.</summary>
        static string Wrap(string s, int n)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= n) return s;
            int cut = s.LastIndexOf(' ', Mathf.Min(n, s.Length - 1));
            if (cut <= 0) return Short(s, n);
            var a = s.Substring(0, cut); var b = s.Substring(cut + 1);
            return a + "\n" + Short(b, n);
        }
    }
}
