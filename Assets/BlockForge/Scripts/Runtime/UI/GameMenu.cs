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
    /// Menu principal en VR (bouton Menu de la manette gauche) : 10 onglets — Jeu, Déplacement, Mains &amp; combat,
    /// Construction, Blocs, Créer, Graphismes, Audio, Monde, Infos. On vise au laser et on clique avec la gâchette.
    /// </summary>
    public sealed class GameMenu : MonoBehaviour
    {
        public static GameMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._root.gameObject.activeSelf;
        /// <summary>Un menu (options ou inventaire) est ouvert : on ne construit pas, on pointe les boutons.</summary>
        public static bool AnyOpen => IsOpen || InventoryMenu.IsOpen || WatchMenu.IsOpen;

        const float W = 1.02f, H = 0.74f;
        const float RowH = 0.06f, RowTop = 0.215f;
        const int RowsPerPage = 8;
        const float LabelX = -0.255f, CtrlX = 0.27f;

        Transform _root, _content;
        readonly List<UIButton> _tabButtons = new List<UIButton>();
        readonly List<Action> _refreshers = new List<Action>();
        int _tab, _page, _gridPages = 1, _blockCat, _animalCat;
        TextMesh _title, _pageText;
        UIButton _prev, _next;
        float _nextRefresh;
        readonly Dictionary<string, float> _confirm = new Dictionary<string, float>();

        static readonly string[] Tabs = { "Jeu", "Déplacement", "Mains & combat", "Construction", "Blocs", "Créer", "Personnages", "Animaux", "Météo & heure", "Graphismes", "Audio", "Maps & monde", "Infos", "Pouvoirs", "Inventaire" };

        delegate void RowBuilder(Transform parent, float y);
        readonly List<RowBuilder> _rows = new List<RowBuilder>();

        public static GameMenu Create()
        {
            var go = new GameObject("GameMenu");
            Instance = go.AddComponent<GameMenu>();
            Instance.Build();
            Instance._root.gameObject.SetActive(false);
            var rig = VRRig.Instance;
            UIPointer.Attach(rig.LeftHand);
            UIPointer.Attach(rig.RightHand);
            return Instance;
        }

        // ───────────────────────── Ouverture ─────────────────────────
        void Update()
        {
            if (XRInput.Left.MenuDown) Toggle();
            if (IsOpen && Time.unscaledTime > _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.5f;
                foreach (var r in _refreshers) r();
            }
        }

        public void Toggle()
        {
            bool open = !IsOpen;
            if (open)
            {
                if (InventoryMenu.IsOpen) InventoryMenu.Instance.Toggle();
                WatchMenu.Close();
                var head = VRRig.Instance.Head;
                var fwd = head.forward; fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = VRRig.Instance.transform.forward;
                fwd.Normalize();
                _root.position = head.position + fwd * 0.8f - Vector3.up * 0.12f;
                _root.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(8f, 0, 0);
                _root.gameObject.SetActive(true);
                ShowTab(_tab);
                if (Settings.PauseInMenu) Time.timeScale = 0f;
            }
            else
            {
                _root.gameObject.SetActive(false);
                Time.timeScale = Settings.TimeScale;
            }
            Sfx.Play2D(open ? "ui/open" : "ui/close", 0.5f);
        }

        // ───────────────────────── Construction du panneau ─────────────────────────
        void Build()
        {
            _root = new GameObject("MenuRoot").transform;
            _root.SetParent(transform, false);
            VRUI.Quad(_root, "Fond", Vector2.zero, new Vector2(W, H), VRUI.Bg);
            VRUI.Quad(_root, "Barre", new Vector2(0, H / 2f - 0.035f), new Vector2(W, 0.07f), VRUI.Panel, 0.5f);
            VRUI.Quad(_root, "Liseré", new Vector2(0, H / 2f - 0.071f), new Vector2(W, 0.003f), VRUI.Accent, 0.6f);
            VRUI.Label(_root, "BLOCKFORGE VR", new Vector2(-W / 2f + 0.03f, H / 2f - 0.035f), 0.0062f, VRUI.Accent);
            _title = VRUI.Label(_root, "", new Vector2(-0.12f, H / 2f - 0.035f), 0.0055f, VRUI.Text);
            VRUI.Button(_root, "Fermer", new Vector2(W / 2f - 0.075f, H / 2f - 0.035f), new Vector2(0.12f, 0.05f), Toggle, VRUI.Danger);

            // Onglets
            VRUI.Quad(_root, "Colonne", new Vector2(-W / 2f + 0.105f, -0.035f), new Vector2(0.21f, H - 0.07f), VRUI.Panel, 0.5f);
            float tabStep = Mathf.Min(0.0475f, (0.272f + H / 2f - 0.030f) / Mathf.Max(1, Tabs.Length - 1));      // tous les onglets tiennent dans la colonne
            for (int i = 0; i < Tabs.Length; i++)
            {
                int idx = i;
                var b = VRUI.Button(_root, Tabs[i], new Vector2(-W / 2f + 0.105f, 0.272f - i * tabStep), new Vector2(0.19f, tabStep - 0.0055f), () => ShowTab(idx), null, 0.0038f);
                _tabButtons.Add(b);
            }

            _content = new GameObject("Contenu").transform;
            _content.SetParent(_root, false);

            _prev = VRUI.Button(_root, "< Page", new Vector2(0.18f, -0.325f), new Vector2(0.12f, 0.045f), () => { _page--; Rebuild(); }, null, 0.0036f);
            _next = VRUI.Button(_root, "Page >", new Vector2(0.44f, -0.325f), new Vector2(0.12f, 0.045f), () => { _page++; Rebuild(); }, null, 0.0036f);
            _pageText = VRUI.Label(_root, "", new Vector2(0.31f, -0.325f), 0.0036f, VRUI.TextDim, TextAnchor.MiddleCenter);
        }

        /// <summary>Ouvre directement une page (raccourcis, captures).</summary>
        public void Show(int tab, int page) { if (!IsOpen) Toggle(); ShowTab(tab); _page = page; Rebuild(); }

        void ShowTab(int tab)
        {
            if (tab == Tabs.Length - 1) { if (IsOpen) Toggle(); InventoryMenu.Instance?.Toggle(); return; } // Inventaire
            if (tab != _tab) _page = 0;
            _tab = tab;
            for (int i = 0; i < _tabButtons.Count; i++) _tabButtons[i].SetColor(i == tab ? VRUI.Accent : VRUI.Btn);
            _title.text = Tabs[tab];
            Rebuild();
        }

        void Rebuild()
        {
            foreach (Transform c in _content) Destroy(c.gameObject);
            _refreshers.Clear();
            _rows.Clear();
            _gridPages = 1;
            bool grid = false;
            switch (_tab)
            {
                case 0: TabGame(); break;
                case 1: TabMove(); break;
                case 2: TabHands(); break;
                case 3: TabBuild(); break;
                case 4: TabBlocks(); grid = true; break;
                case 5: TabSpawn(); grid = true; break;
                case 6: TabCharacters(); grid = true; break;
                case 7: TabAnimals(); grid = true; break;
                case 8: TabWeather(); break;
                case 9: TabGraphics(); break;
                case 10: TabAudio(); break;
                case 11: TabWorld(); break;
                case 12: TabInfo(); grid = true; break;
                case 13: TabPowers(); grid = true; break;
            }
            int pages = grid ? Mathf.Max(1, _gridPages) : Mathf.Max(1, Mathf.CeilToInt(_rows.Count / (float)RowsPerPage));
            _page = Mathf.Clamp(_page, 0, pages - 1);
            if (!grid)
            {
                for (int i = _page * RowsPerPage; i < Mathf.Min(_rows.Count, (_page + 1) * RowsPerPage); i++)
                {
                    float y = RowTop - (i - _page * RowsPerPage) * RowH;
                    if (((i - _page * RowsPerPage) & 1) == 0)
                        VRUI.Quad(_content, "Ligne", new Vector2(0.105f, y), new Vector2(0.79f, RowH - 0.004f), new Color(0.1f, 0.115f, 0.165f), 0.3f);
                    _rows[i](_content, y);
                }
            }
            bool multi = pages > 1;
            _prev.gameObject.SetActive(multi && _page > 0);
            _next.gameObject.SetActive(multi && _page < pages - 1);
            _pageText.text = multi ? "Page " + (_page + 1) + " / " + pages : "";
        }

        // ───────────────────────── Types de lignes ─────────────────────────
        void Toggle(string label, Func<bool> get, Action<bool> set, string hint = null)
        {
            _rows.Add((p, y) =>
            {
                RowLabel(p, label, hint, y);
                UIButton b = null;
                b = VRUI.Button(p, "", new Vector2(CtrlX + 0.12f, y), new Vector2(0.15f, 0.042f), () =>
                {
                    set(!get()); Settings.Notify(); Paint(b, get());
                });
                Paint(b, get());
            });
        }

        static void Paint(UIButton b, bool on) { b.SetColor(on ? VRUI.On : VRUI.Off); b.SetLabel(on ? "OUI" : "NON"); }

        void Slider(string label, float min, float max, float step, Func<float> get, Action<float> set, Func<float, string> fmt, string hint = null)
        {
            _rows.Add((p, y) =>
            {
                RowLabel(p, label, hint, y);
                var val = VRUI.Label(p, fmt(get()), new Vector2(CtrlX + 0.19f, y), 0.0038f, VRUI.Text, TextAnchor.MiddleRight);
                VRUI.Slider(p, new Vector2(CtrlX - 0.03f, y), 0.27f, min, max, step, get, v => { set(v); val.text = fmt(v); Settings.Notify(); });
            });
        }

        void Choice(string label, string[] options, Func<int> get, Action<int> set, string hint = null)
        {
            _rows.Add((p, y) =>
            {
                RowLabel(p, label, hint, y);
                var val = VRUI.Label(p, options[Mathf.Clamp(get(), 0, options.Length - 1)], new Vector2(CtrlX + 0.04f, y), 0.0038f, VRUI.Text, TextAnchor.MiddleCenter);
                VRUI.Button(p, "<", new Vector2(CtrlX - 0.12f, y), new Vector2(0.05f, 0.042f), () =>
                {
                    set((get() - 1 + options.Length) % options.Length); val.text = options[get()]; Settings.Notify();
                });
                VRUI.Button(p, ">", new Vector2(CtrlX + 0.2f, y), new Vector2(0.05f, 0.042f), () =>
                {
                    set((get() + 1) % options.Length); val.text = options[get()]; Settings.Notify();
                });
            });
        }

        void ActionRow(string label, string button, Action act, bool danger = false, string hint = null)
        {
            _rows.Add((p, y) =>
            {
                RowLabel(p, label, hint, y);
                UIButton b = null;
                b = VRUI.Button(p, button, new Vector2(CtrlX + 0.04f, y), new Vector2(0.32f, 0.042f), () =>
                {
                    if (danger)
                    {
                        // Double clic de confirmation pour les actions irréversibles
                        if (!_confirm.TryGetValue(label, out float t) || Time.unscaledTime - t > 3f)
                        {
                            _confirm[label] = Time.unscaledTime;
                            b.SetLabel("Confirmer ?"); b.SetColor(new Color(0.85f, 0.45f, 0.1f));
                            return;
                        }
                        _confirm.Remove(label);
                        b.SetLabel(button); b.SetColor(VRUI.Danger);
                    }
                    act();
                }, danger ? VRUI.Danger : VRUI.Btn, 0.0036f);
            });
        }

        static void RowLabel(Transform p, string label, string hint, float y)
        {
            if (string.IsNullOrEmpty(hint)) VRUI.Label(p, label, new Vector2(LabelX, y), 0.0042f, VRUI.Text);
            else
            {
                VRUI.Label(p, label, new Vector2(LabelX, y + 0.009f), 0.0042f, VRUI.Text);
                VRUI.Label(p, hint, new Vector2(LabelX, y - 0.015f), 0.0027f, VRUI.TextDim);
            }
        }

        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + " %";
        static string X(float v) => "x" + v.ToString("0.0#");
        static string M(float v) => v.ToString("0.#") + " m";

        // ───────────────────────── Onglets ─────────────────────────
        void TabGame()
        {
            Choice("Difficulté", Settings.DifficultyNames, () => Settings.Difficulty, v => Settings.Difficulty = v, "Force et vie des ennemis");
            Toggle("Invincible", () => Settings.Invincible, v => Settings.Invincible = v, "Ne prend plus aucun dégât");
            Toggle("Les ennemis attaquent", () => Settings.EnemiesAttack, v => Settings.EnemiesAttack = v);
            Choice("Apparition auto d'ennemis", Settings.AutoSpawnNames, () => Settings.AutoSpawn, v => Settings.AutoSpawn = v, "Deux fois plus la nuit");
            Slider("Vitesse du temps (ralenti)", 0.1f, 1f, 0.05f, () => Settings.TimeScale, v => Settings.TimeScale = v, Pct, "Effet « bullet time »");
            Slider("Gravité", 0.1f, 2f, 0.05f, () => Settings.Gravity, v => Settings.Gravity = v, X, "0,16 = Lune");
            Slider("Objets maximum", 20f, 150f, 5f, () => Settings.MaxObjects, v => Settings.MaxObjects = Mathf.RoundToInt(v), v => Mathf.RoundToInt(v).ToString(), "Les plus anciens disparaissent");
            Toggle("Pause quand le menu est ouvert", () => Settings.PauseInMenu, v => Settings.PauseInMenu = v);
            ActionRow("Ennemis", "Éliminer tous", () => Sandbox.Instance.KillAllEnemies());
            ActionRow("Objets créés", "Tout supprimer", () => Sandbox.Instance.ClearSpawned(), true);
            ActionRow("Santé", "Soigner", () => VRRig.Instance.Heal());
        }

        void TabMove()
        {
            Slider("Vitesse de marche", 1f, 7f, 0.1f, () => Settings.MoveSpeed, v => Settings.MoveSpeed = v, v => v.ToString("0.0") + " m/s");
            Slider("Course (clic joystick)", 1.2f, 3f, 0.05f, () => Settings.SprintMult, v => Settings.SprintMult = v, X);
            Toggle("Rotation fluide", () => Settings.SmoothTurn, v => Settings.SmoothTurn = v, "Sinon : rotation par crans");
            Choice("Angle des crans", Array.ConvertAll(Settings.SnapAngles, a => a + "°"), () => Math.Max(0, Array.IndexOf(Settings.SnapAngles, Settings.SnapAngle)), v => Settings.SnapAngle = Settings.SnapAngles[v]);
            Slider("Vitesse de rotation fluide", 30f, 360f, 10f, () => Settings.TurnSpeed, v => Settings.TurnSpeed = v, v => Mathf.RoundToInt(v) + "°/s");
            Toggle("Direction du regard", () => Settings.HeadRelativeMove, v => Settings.HeadRelativeMove = v, "Sinon : direction de la main gauche");
            Toggle("Vol libre", () => Settings.FreeFly, v => Settings.FreeFly = v, "Double appui sur A : voler, jusque dans l'espace");
            Toggle("Saut automatique", () => Settings.AutoJump, v => Settings.AutoJump = v, "Monte seul les marches d'un bloc");
            Slider("Puissance du saut", 0.5f, 2.5f, 0.05f, () => Settings.JumpPower, v => Settings.JumpPower = v, X);
            Choice("Vignette de confort", Settings.VignetteNames, () => Settings.Vignette, v => Settings.Vignette = v, "Assombrit les bords en mouvement");
            Toggle("Mode assis", () => Settings.Seated, v => Settings.Seated = v, "Ajoute 50 cm de hauteur");
            Slider("Ajuster la taille", -0.6f, 0.6f, 0.02f, () => Settings.HeightOffset, v => Settings.HeightOffset = v, v => (v >= 0 ? "+" : "") + Mathf.RoundToInt(v * 100f) + " cm");
            Toggle("Bruits de pas", () => Settings.Footsteps, v => Settings.Footsteps = v);
        }

        void TabHands()
        {
            Slider("Force des mains", 0.3f, 3f, 0.05f, () => Settings.HandStrength, v => Settings.HandStrength = v, X, "Rapidité à suivre les manettes");
            Toggle("Poids des objets ressenti", () => Settings.HeavyFeel, v => Settings.HeavyFeel = v, "Les objets lourds traînent");
            Slider("Puissance de lancer", 0.5f, 4f, 0.05f, () => Settings.ThrowPower, v => Settings.ThrowPower = v, X);
            Slider("Portée de saisie", 0.06f, 0.25f, 0.01f, () => Settings.GrabRadius, v => Settings.GrabRadius = v, v => Mathf.RoundToInt(v * 100f) + " cm");
            Toggle("Escalade", () => Settings.Climbing, v => Settings.Climbing = v, "S'agripper aux blocs avec le grip");
            Slider("Vibrations", 0f, 1f, 0.05f, () => Settings.Haptics, v => Settings.Haptics = v, Pct);
            Slider("Dégâts des armes", 0.25f, 5f, 0.05f, () => Settings.WeaponDamage, v => Settings.WeaponDamage = v, X);
            Toggle("Démembrement", () => Settings.Dismember, v => Settings.Dismember = v, "Les lames tranchent les membres");
            Toggle("Coupe réaliste", () => Settings.RealCuts, v => Settings.RealCuts = v, "Frapper du tranchant et assez fort ; sinon la lame entame seulement");
            Toggle("Os brisés", () => Settings.BreakBones, v => Settings.BreakBones = v, "Coups, chutes et torsions à mains nues cassent les os");
            Toggle("Sang", () => Settings.Blood, v => Settings.Blood = v, "Gouttes rouges au lieu de poussière");
            Toggle("Mode ultra gore", () => Settings.Gore, v => Settings.Gore = v, "Os, chair, organes, jets de sang, plaies, éviscération (PNJ et animaux)");
            Choice("Style des mains", Settings.HandNames, () => Settings.HandStyle, v => Settings.HandStyle = v);
            Toggle("Corps complet", () => Settings.ShowBody, v => Settings.ShowBody = v, "Bras, torse et jambes visibles");
            Choice("Apparence du joueur", Settings.LookNames, () => Settings.PlayerLook, v => Settings.PlayerLook = v, "Ton personnage (visible en baissant les yeux)");
        }

        void TabBuild()
        {
            Slider("Portée du laser", 3f, 20f, 0.5f, () => Settings.LaserRange, v => Settings.LaserRange = v, M);
            Toggle("Aperçu du bloc", () => Settings.ShowGhost, v => Settings.ShowGhost = v, "Cube fantôme avant de poser");
            Toggle("Retirer au laser (gauche)", () => Settings.LaserBreak, v => Settings.LaserBreak = v);
            Slider("Force de minage", 0.25f, 6f, 0.05f, () => Settings.MiningPower, v => Settings.MiningPower = v, X, "Coups de poing et outils");
            Toggle("Éclats en cassant", () => Settings.BreakEffects, v => Settings.BreakEffects = v);
            ActionRow("Bloc en main", Blocks.Get(Sandbox.SelectedBlock).Name, () => ShowTab(4), false, "Choisir dans l'onglet Blocs");
        }

        /// <summary>Petite barre « &lt; valeur &gt; » en haut d'une grille (catégorie).</summary>
        void CategoryBar(string[] names, int current, Action<int> set)
        {
            VRUI.Label(_content, names[current], new Vector2(0.105f, 0.265f), 0.0042f, VRUI.Accent, TextAnchor.MiddleCenter);
            VRUI.Button(_content, "<", new Vector2(-0.2f, 0.265f), new Vector2(0.06f, 0.042f), () => { set((current - 1 + names.Length) % names.Length); _page = 0; Rebuild(); });
            VRUI.Button(_content, ">", new Vector2(0.41f, 0.265f), new Vector2(0.06f, 0.042f), () => { set((current + 1) % names.Length); _page = 0; Rebuild(); });
        }

        void TabBlocks()
        {
            CategoryBar(Blocks.Categories, _blockCat, v => _blockCat = v);
            var list = Blocks.InCategory(Blocks.Categories[_blockCat]);
            const int cols = 7, rows = 3, per = cols * rows;
            _gridPages = Mathf.CeilToInt(list.Count / (float)per);
            _page = Mathf.Clamp(_page, 0, Mathf.Max(0, _gridPages - 1));
            var pal = Blocks.Palette;
            for (int k = 0; k < per; k++)
            {
                int li = _page * per + k;
                if (li >= list.Count) break;
                var blk = list[li];
                int idx = Array.IndexOf(pal, blk);
                int cx = k % cols, cy = k / cols;
                var pos = new Vector2(-0.235f + cx * 0.113f, 0.155f - cy * 0.155f);
                var b = VRUI.Button(_content, "", pos, new Vector2(0.105f, 0.145f), () => { Inventory.Give(new Entry(EntryType.Block, idx)); Rebuild(); },
                    Sandbox.SelectedBlock == blk ? VRUI.Accent : VRUI.Btn);
                b.Text.transform.localPosition = new Vector3(0, -0.055f, -2f * VRUI.Z);
                b.Text.characterSize = 0.0024f;
                var name = Blocks.Get(blk).Name;
                b.Text.text = name.Length > 16 ? name.Substring(0, 15) + "." : name;
                var pv = new GameObject("Apercu");
                pv.layer = Layers.UI;
                pv.transform.SetParent(b.transform, false);
                pv.transform.localPosition = new Vector3(0, 0.012f, -0.03f);
                pv.transform.localRotation = Quaternion.Euler(-25f, 45f, 0f);
                pv.transform.localScale = Vector3.one * 0.05f;
                pv.AddComponent<MeshFilter>().sharedMesh = BlockMesh.Get(blk);
                var mr = pv.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Blocks.Get(blk).Transparent ? Mats.VoxelGlass(TextureAtlas.Build()) : Mats.Voxel(TextureAtlas.Build());
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            VRUI.Label(_content, list.Count + " blocs. Clique pour le prendre en main (B en jeu = suivant).", new Vector2(-0.285f, -0.325f), 0.0028f, VRUI.TextDim);
        }

        void TabCharacters()
        {
            var list = CharacterSpec.All;
            int total = list.Count + 3;
            const int cols = 4;
            for (int i = 0; i < total; i++)
            {
                int idx = i;
                string name; Color col;
                if (i < list.Count)
                {
                    var sp = list[i];
                    name = sp.Name;
                    col = sp.Faction == Faction.Villager ? new Color(0.2f, 0.42f, 0.25f) : sp.Faction == Faction.Ally ? new Color(0.2f, 0.35f, 0.6f) : new Color(0.5f, 0.18f, 0.18f);
                }
                else { name = new[] { "Zombie", "Golem", "Mannequin" }[i - list.Count]; col = i - list.Count == 2 ? VRUI.Btn : new Color(0.5f, 0.18f, 0.18f); }
                int cx = i % cols, cy = i / cols;
                VRUI.Button(_content, name, new Vector2(-0.19f + cx * 0.195f, 0.25f - cy * 0.066f), new Vector2(0.185f, 0.056f), () => { Inventory.Give(new Entry(EntryType.Character, idx)); Toggle(); }, col, 0.0034f);
            }
            float y = 0.25f - Mathf.CeilToInt(total / (float)cols) * 0.066f - 0.01f;
            // PNJ extra : modèles ajoutés, uniquement posés par le joueur
            if (CharacterSpec.Extras.Count > 0)
            {
                VRUI.Label(_content, "PNJ extra (n'apparaissent que si tu les poses)", new Vector2(-0.285f, y + 0.005f), 0.003f, VRUI.TextDim);
                y -= 0.04f;
                for (int i = 0; i < CharacterSpec.Extras.Count; i++)
                {
                    int idx = CharacterSpec.ExtraBase + i;
                    int cx = i % cols;
                    VRUI.Button(_content, CharacterSpec.Extras[i].Name, new Vector2(-0.19f + cx * 0.195f, y - (i / cols) * 0.066f), new Vector2(0.185f, 0.056f), () => { Inventory.Give(new Entry(EntryType.Character, idx)); Toggle(); }, new Color(0.45f, 0.3f, 0.55f), 0.0034f);
                }
                y -= Mathf.CeilToInt(CharacterSpec.Extras.Count / (float)cols) * 0.066f + 0.01f;
            }
            VRUI.Button(_content, "Faire revenir les villageois", new Vector2(-0.1f, y), new Vector2(0.36f, 0.05f), () => Sandbox.Instance.SpawnVillagers(), VRUI.Btn, 0.0034f);
            VRUI.Button(_content, "Éliminer les ennemis", new Vector2(0.3f, y), new Vector2(0.36f, 0.05f), () => Sandbox.Instance.KillAllEnemies(), VRUI.Danger, 0.0034f);
            VRUI.Label(_content, "Clique : le personnage va dans ta main. Vise avec la gâchette droite pour le poser au sol.\nVert = villageois, bleu = alliés, rouge = ennemis.", new Vector2(-0.285f, y - 0.06f), 0.0028f, VRUI.TextDim);
        }

        int _powerCat; string _powerInfo = "";
        void TabPowers()
        {
            CategoryBar(Powers.Categories, _powerCat, v => _powerCat = v);
            var list = Powers.All.FindAll(p => p.Category == Powers.Categories[_powerCat]);
            const int cols = 2, rows = 7, per = cols * rows;
            _gridPages = Mathf.CeilToInt(list.Count / (float)per);
            _page = Mathf.Clamp(_page, 0, Mathf.Max(0, _gridPages - 1));
            for (int k = 0; k < per; k++)
            {
                int li = _page * per + k;
                if (li >= list.Count) break;
                var p = list[li];
                int cx = k % cols, cy = k / cols;
                bool on = Powers.Has(p.Id);
                string label = (on ? "● " : "○ ") + p.Name + (p.Kind == PowerKind.Hand ? "  [main]" : "");
                VRUI.Button(_content, label, new Vector2(-0.09f + cx * 0.395f, 0.205f - cy * 0.058f), new Vector2(0.385f, 0.05f),
                    () => { Powers.Toggle(p.Id); _powerInfo = p.Name + " : " + p.Info; if (Powers.Has(p.Id) && p.Kind == PowerKind.Hand) { Powers.PowerMode = true; Powers.Save(); } Rebuild(); },
                    on ? VRUI.On : VRUI.Btn, 0.0031f);
            }
            var info = string.IsNullOrEmpty(_powerInfo) ? "Clique sur un pouvoir pour l'activer / le désactiver. Tu peux en cumuler autant que tu veux.\n[main] = se lance avec la gâchette en mode pouvoirs (B maintenu). B / Y : pouvoir suivant." : _powerInfo;
            VRUI.Label(_content, Wrap(info, 95), new Vector2(-0.285f, -0.215f), 0.0026f, VRUI.TextDim);
            VRUI.Button(_content, Powers.PowerMode ? "Mode pouvoirs : ON" : "Mode pouvoirs : OFF", new Vector2(-0.12f, -0.272f), new Vector2(0.3f, 0.045f), () => { Powers.PowerMode = !Powers.PowerMode; Powers.Save(); Rebuild(); }, Powers.PowerMode ? VRUI.On : VRUI.Off, 0.0032f);
            VRUI.Button(_content, "Tout désactiver (" + Powers.Count + ")", new Vector2(0.22f, -0.272f), new Vector2(0.3f, 0.045f), () => { Powers.Clear(); Rebuild(); }, VRUI.Danger, 0.0032f);
        }

        static string Wrap(string s, int width)
        {
            var sb = new System.Text.StringBuilder(); int col = 0;
            foreach (var w in s.Split(' '))
            {
                if (w.Contains("\n")) { sb.Append(w); col = 0; sb.Append(' '); continue; }
                if (col + w.Length > width) { sb.Append('\n'); col = 0; }
                sb.Append(w).Append(' '); col += w.Length + 1;
            }
            return sb.ToString();
        }

        static readonly string[] AnimalCats = { "Tous les animaux", "Terrestres", "Marins", "Volants", "Prédateurs & dangereux", "Compagnons & paisibles" };

        void TabAnimals()
        {
            CategoryBar(AnimalCats, _animalCat, v => _animalCat = v);
            var list = new List<int>();
            for (int i = 0; i < Species.All.Count; i++)
            {
                var sp = Species.All[i];
                bool ok = _animalCat == 0
                          || (_animalCat == 1 && (sp.Habitat == Habitat.Land || sp.Habitat == Habitat.Amphibious))
                          || (_animalCat == 2 && (sp.Habitat == Habitat.Water || sp.Habitat == Habitat.Amphibious))
                          || (_animalCat == 3 && sp.Habitat == Habitat.Air)
                          || (_animalCat == 4 && (sp.Temper == Temper.Hostile || sp.Temper == Temper.Neutral))
                          || (_animalCat == 5 && (sp.Temper == Temper.Passive || sp.Temper == Temper.Companion));
                if (ok) list.Add(i);
            }
            const int cols = 4, rows = 7, per = cols * rows;
            _gridPages = Mathf.CeilToInt(list.Count / (float)per);
            _page = Mathf.Clamp(_page, 0, Mathf.Max(0, _gridPages - 1));
            for (int k = 0; k < per; k++)
            {
                int li = _page * per + k;
                if (li >= list.Count) break;
                int idx = list[li];
                var sp = Species.All[idx];
                int cx = k % cols, cy = k / cols;
                var col = sp.Temper == Temper.Hostile ? new Color(0.5f, 0.18f, 0.18f) : sp.Temper == Temper.Neutral ? new Color(0.5f, 0.38f, 0.15f)
                        : sp.Temper == Temper.Companion ? new Color(0.2f, 0.4f, 0.55f) : new Color(0.2f, 0.42f, 0.25f);
                VRUI.Button(_content, sp.Name, new Vector2(-0.19f + cx * 0.195f, 0.2f - cy * 0.068f), new Vector2(0.185f, 0.058f), () => { Inventory.Give(new Entry(EntryType.Animal, idx)); Toggle(); }, col, 0.0036f);
            }
            VRUI.Label(_content, "Clique puis vise avec la gâchette droite. Vert = paisible, ocre = neutre, rouge = prédateur, bleu = compagnon.", new Vector2(-0.285f, -0.29f), 0.0028f, VRUI.TextDim);
        }

        void TabSpawn()
        {
            var names = Sandbox.SpawnNames;
            const int cols = 4;
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                int cx = i % cols, cy = i / cols;
                bool enemy = i >= (int)ItemKind.Count && i < (int)ItemKind.Count + 3;
                bool animal = i >= (int)ItemKind.Count + 3;
                var pos = new Vector2(-0.19f + cx * 0.195f, 0.2f - cy * 0.075f);
                VRUI.Button(_content, names[i], pos, new Vector2(0.185f, 0.065f), () => Sandbox.Instance.Spawn(idx),
                    enemy ? new Color(0.45f, 0.2f, 0.25f) : animal ? new Color(0.2f, 0.42f, 0.25f) : VRUI.Btn, 0.004f);
            }
            float y = 0.2f - Mathf.CeilToInt(names.Length / (float)cols) * 0.075f - 0.02f;
            VRUI.Button(_content, "Supprimer tous les objets", new Vector2(-0.1f, y), new Vector2(0.36f, 0.055f), () => Sandbox.Instance.ClearSpawned(), VRUI.Danger, 0.0036f);
            VRUI.Button(_content, "Éliminer les ennemis", new Vector2(0.3f, y), new Vector2(0.36f, 0.055f), () => Sandbox.Instance.KillAllEnemies(), VRUI.Danger, 0.0036f);
            VRUI.Label(_content, "Les objets apparaissent devant toi. En jeu : Y = choisir, X = créer.", new Vector2(-0.285f, y - 0.06f), 0.0032f, VRUI.TextDim);
        }

        static string Hour(float v) { int m = Mathf.RoundToInt(v * 60f) % 1440; return (m / 60).ToString("00") + "h" + (m % 60).ToString("00"); }

        void TabWeather()
        {
            Choice("Météo", WeatherSystem.Names, () => Settings.Weather, v => Settings.Weather = v);
            Toggle("Météo changeante", () => Settings.WeatherAuto, v => Settings.WeatherAuto = v, "Change toute seule de temps en temps");
            Slider("Intensité (pluie, neige…)", 0.1f, 1.5f, 0.05f, () => Settings.WeatherIntensity, v => Settings.WeatherIntensity = v, Pct);
            Toggle("Nuages", () => Settings.Clouds, v => Settings.Clouds = v);
            Toggle("Nuages en cubes", () => Settings.CubeClouds, v => Settings.CubeClouds = v, "À la place des nuages réalistes");
            Slider("Heure", 0f, 23.75f, 0.25f, () => Settings.TimeOfDay, v => Settings.TimeOfDay = v, Hour);
            _rows.Add((p, y) =>
            {
                RowLabel(p, "Heure rapide", null, y);
                string[] n = { "Aube", "Midi", "Soir", "Nuit" };
                float[] h = { 6.5f, 12f, 18.5f, 0f };
                for (int i = 0; i < 4; i++)
                {
                    float hour = h[i];
                    VRUI.Button(p, n[i], new Vector2(CtrlX - 0.12f + i * 0.105f, y), new Vector2(0.095f, 0.042f), () => { Settings.TimeOfDay = hour; Settings.Notify(); Rebuild(); }, null, 0.0034f);
                }
            });
            Toggle("Cycle jour / nuit", () => Settings.DayCycle, v => Settings.DayCycle = v, "Le temps passe tout seul");
            Slider("Durée d'une journée", 2f, 60f, 1f, () => Settings.DayMinutes, v => Settings.DayMinutes = v, v => Mathf.RoundToInt(v) + " min");
        }

        void TabGraphics()
        {
            Toggle("Herbe en 3D", () => Settings.Grass, v => Settings.Grass = v, "Brins d'herbe et fleurs autour de toi");
            Toggle("Fluidité automatique", () => Settings.AutoPerf, v => Settings.AutoPerf = v, "Allège un peu l'image si le casque ralentit");
            Toggle("Rendu fovéal", () => Settings.Foveated, v => Settings.Foveated = v, "Bords de l'image allégés : plus fluide");
            Slider("Résolution de rendu", 0.7f, 1.5f, 0.05f, () => Settings.RenderScale, v => Settings.RenderScale = v, Pct, "Plus haut = plus net, moins fluide");
            Choice("Anticrénelage (MSAA)", new[] { "Non", "2x", "4x" }, () => Math.Max(0, Array.IndexOf(Settings.MsaaValues, Settings.Msaa)), v => Settings.Msaa = Settings.MsaaValues[v]);
            Choice("Ombres", new[] { "Non", "Nettes", "Douces" }, () => Settings.Shadows, v => Settings.Shadows = v);
            Toggle("Rendu cinéma", () => Settings.Cinematic, v => Settings.Cinematic = v, "Tonemapping et couleurs réalistes");
            Toggle("Planètes au nom des donateurs", () => Settings.DonorPlanets, v => Settings.DonorPlanets = v, "Les meilleurs fans donnent leur nom aux planètes");
            Toggle("Pirates de l'espace", () => Settings.Pirates, v => Settings.Pirates = v, "Attaques de vaisseaux quand tu voyages");
            Toggle("Encyclopédie", () => Settings.Scan, v => Settings.Scan = v, "Regarde un animal pour l'analyser et gagner des crédits");
            Toggle("Vie sauvage", () => Settings.Wildlife, v => Settings.Wildlife = v, "Oiseaux, papillons, lucioles, poissons");
            Toggle("Textures HD", () => Settings.HdTextures, v => Settings.HdTextures = v, "Textures lissées en relief (au prochain lancement)");
            Toggle("Occlusion ambiante", () => Settings.AmbientOcclusion, v => Settings.AmbientOcclusion = v, "Coins des blocs ombrés (au prochain lancement)");
            Toggle("Effondrements", () => Settings.Collapse, v => Settings.Collapse = v, "Les blocs non soutenus tombent");
            Toggle("Physique de l'eau", () => Settings.WaterPhysics, v => Settings.WaterPhysics = v, "Flottaison, freinage, éclaboussures");
            Slider("Distance d'affichage", 40f, 200f, 5f, () => Settings.FogDistance, v => Settings.FogDistance = v, v => Mathf.RoundToInt(v) + " m", "Distance du brouillard");
            Slider("Particules", 0f, 2f, 0.1f, () => Settings.Particles, v => Settings.Particles = v, Pct);
            Toggle("Montre au poignet", () => Settings.ShowWrist, v => Settings.ShowWrist = v);
            Toggle("Compteur d'images (FPS)", () => Settings.ShowFps, v => Settings.ShowFps = v, "Affiché sur la montre");
            Toggle("Panneau d'aide", () => Settings.ShowSign, v => Settings.ShowSign = v);
        }

        void TabAudio()
        {
            Slider("Volume général", 0f, 1f, 0.05f, () => Settings.MasterVolume, v => Settings.MasterVolume = v, Pct);
            Slider("Effets sonores", 0f, 1f, 0.05f, () => Settings.SfxVolume, v => Settings.SfxVolume = v, Pct);
            Slider("Musique", 0f, 1f, 0.05f, () => Settings.MusicVolume, v => Settings.MusicVolume = v, Pct, "0 = pas de musique (pratique en live avec ta propre musique)");
            Slider("Ambiance (vent, oiseaux)", 0f, 1f, 0.05f, () => Settings.AmbienceVolume, v => Settings.AmbienceVolume = v, Pct);
            Toggle("Bruits de pas", () => Settings.Footsteps, v => Settings.Footsteps = v);
            ActionRow("Tester le son", "Jouer", () => Sfx.Play("combat/clang", VRRig.Instance.Head.position + VRRig.Instance.Head.forward, 1f, 1f));
        }

        static readonly string[] TowerNames = { "Tour de verre (300)", "Escalade (120)", "Trampolines (200)", "Mouvante (150)", "Échelles (160)", "Labyrinthe (120)", "Poutres (150)", "Fragile (150)" };
        int _towerPick;

        void LoadMap()
        {
            VoxelWorld.Instance.Regenerate();
            Sandbox.Instance.ClearSpawned();
            VRRig.Instance.Respawn();
            Sandbox.Instance.RebuildStart();
            Settings.Save();
            Toggle();
        }

        void TabWorld()
        {
            // Sélecteur de map
            Choice("Map", Settings.MapNames, () => Settings.MapType, v => Settings.MapType = v, "Puis « Charger la map »");
            ActionRow("Charger la map", "Charger", LoadMap, true, "Remplace le monde actuel");
            Toggle("Arène indestructible", () => Settings.ArenaIndestructible, v => Settings.ArenaIndestructible = v, "Les blocs de l'arène ne cassent pas");
            Toggle("Tour : points de passage", () => Settings.TowerCheckpoints, v => Settings.TowerCheckpoints = v, "Paliers dorés tous les 50 blocs");
            ActionRow("Tour : dernier palier", "Y aller", () => { if (TowerCourse.Instance != null) { TowerCourse.Instance.GoToCheckpoint(); Toggle(); } }, false, "Map Tour du ciel");
            ActionRow("Tour : recommencer", "En bas", () => { if (TowerCourse.Instance != null) { TowerCourse.Instance.Restart(); Toggle(); } }, false, "Repart du pied de la tour la plus proche");
            Choice("Tour : aller à", TowerNames, () => _towerPick, v => _towerPick = v, "Choisis puis « Y aller »");
            ActionRow("Tour : téléporter", "Y aller", () => { if (TowerCourse.Instance != null) { TowerCourse.Instance.GoToCourse(_towerPick); Toggle(); } }, false, "Map Tour du ciel");
            Choice("Type du prochain monde", Settings.WorldNames, () => Settings.WorldType, v => Settings.WorldType = v);
            ActionRow("Nouveau monde ouvert", "Créer", () => { Settings.MapType = 0; LoadMap(); }, true, "Efface le monde actuel");
            ActionRow("Sauvegarde", "Sauvegarder", () => { VoxelWorld.Instance.Save(true); Stats.Save(); }, false, "Automatique en quittant");
            ActionRow("Point de départ", "Y retourner", () => { VRRig.Instance.Respawn(); Toggle(); });
            ActionRow("Armurerie de départ", "Refaire apparaître", () => Sandbox.Instance.RebuildStart());
            ActionRow("Options", "Tout réinitialiser", () => { Settings.ResetAll(); Rebuild(); }, true);
            ActionRow("Statistiques", "Remettre à zéro", () => { Stats.BlocksBroken = Stats.BlocksPlaced = Stats.Kills = Stats.ItemsSpawned = Stats.Explosions = Stats.Deaths = 0; Stats.PlaySeconds = 0f; Stats.Save(); }, true);
        }

        /// <summary>Guide du jeu : une page par thème, après les commandes et les statistiques.</summary>
        static readonly (string title, (string, string)[] lines)[] Guide =
        {
            ("COMBAT", new[]
            {
                ("Parer", "mets ton arme sur la trajectoire du coup : l'ennemi reste ouvert un instant"),
                ("Trancher", "frappe vite et du tranchant ; le plat de la lame ne coupe pas"),
                ("Entailles", "plusieurs coups au même endroit : le membre finit par céder"),
                ("Briser les os", "armes lourdes et coups puissants : un bras cassé lâche son arme, une jambe cassée boite"),
                ("Tordre", "attrape un bras, une jambe ou la tête et tourne franchement"),
                ("Reddition", "un ennemi à bout s'agenouille : dans l'arène, le public décide de son sort"),
                ("Rayons X", "pouvoir « Vision rayons X » : les os fêlés en orange, les os brisés en rouge"),
                ("Réglages", "onglet « Mains & combat » : coupe réaliste, os brisés"),
            }),
            ("EAU, ESCALADE ET NATURE", new[]
            {
                ("Nager", "fais de vraies brasses, mains ouvertes : l'eau te pousse à l'opposé du mouvement"),
                ("Grimper", "poignée contre un bloc, un mur ou une façade, puis tire-toi vers le haut"),
                ("Flotter", "le bois et les objets légers flottent, le métal et la pierre coulent"),
                ("Encyclopédie", "regarde un animal quelques instants : chaque nouvelle espèce rapporte des crédits"),
                ("Caresser", "passe doucement la main ouverte sur un animal"),
                ("Missions", "montre → Succès : aventure guidée et trois missions chaque jour"),
            }),
            ("VOLER ET EXPLORER L'ESPACE", new[]
            {
                ("Décoller", "double appui sur A, dans tous les mondes"),
                ("Foncer", "bras tendus devant toi ; X : turbo"),
                ("Une planète", "regarde-la et pousse le joystick gauche, ou montre → Espace pour le pilote automatique"),
                ("Vaisseau", "montre → Espace : approche-toi du cockpit et appuie sur A ; gâchettes : lasers"),
                ("Station", "pose-toi dans le hangar : la boutique améliore ton équipement"),
                ("Temples", "descends l'escalier, renvoie les tirs du gardien, ouvre le coffre : un cœur de vie en plus"),
                ("Épaves", "un signal de détresse ? Fouille la caisse à côté du vaisseau écrasé"),
                ("Hyperespace", "montre → Espace : d'autres systèmes, d'autres planètes"),
            }),
            ("MOTO VOLANTE « FRELON »", new[]
            {
                ("L'appeler", "montre → Espace → Moto volante ; A pour l'enfourcher"),
                ("Aux joysticks", "gauche : avancer et freiner ; droit : tourner"),
                ("Aux mains", "attrape le guidon à deux mains ; gâchette droite : accélérer"),
                ("Turbo et saut", "A en roulant"),
                ("Descendre", "A à l'arrêt"),
                ("Où ?", "partout : terre, sable, eau et toutes les planètes"),
            }),
            ("LIVE TIKTOK", new[]
            {
                ("Règles", "montre → Live → Règles : ce que déclenche chaque cadeau, commentaire, like ou abonnement"),
                ("Essayer", "montre → Live → Tests : lance n'importe quelle interaction sans être en direct"),
                ("Affichage", "panneau des cadeaux à déplacer dans le monde, commentaires sur la montre"),
                ("Familiers", "chiens et chats des abonnés : ils restent, toi seul peux les retirer"),
                ("Panthéon", "les meilleurs donateurs et les autres champions, dans chaque monde"),
                ("Arène", "tes spectateurs s'assoient au premier rang avec leur photo et leurs messages"),
                ("Verdict", "ennemi à genoux : 1 dans le chat pour la grâce, 2 pour le combat"),
                ("Commandes", "!duel  !gladiateur  !crochepied  !bravo  !moto  !aurore  !vote"),
            }),
        };

        void TabGuide(int k)
        {
            var (title, lines) = Guide[k]; VRUI.Label(_content, title, new Vector2(-0.285f, 0.235f), 0.0046f, new Color(1f, 0.82f, 0.4f)); const float h = 0.0575f;
            for (int i = 0; i < lines.Length; i++)
            {
                float y = 0.185f - i * h; if ((i & 1) == 0) VRUI.Quad(_content, "Ligne", new Vector2(0.105f, y), new Vector2(0.79f, h - 0.004f), new Color(0.1f, 0.115f, 0.165f), 0.3f);
                VRUI.Quad(_content, "Repère", new Vector2(-0.287f, y), new Vector2(0.004f, h - 0.018f), VRUI.Accent, 0.6f);
                VRUI.Label(_content, lines[i].Item1, new Vector2(-0.275f, y), 0.0038f, VRUI.Text, TextAnchor.MiddleLeft, 2f, 0.155f);
                var t = VRUI.Label(_content, lines[i].Item2, new Vector2(-0.112f, y), 0.0033f, VRUI.TextDim); float w = VRUI.Width(t); const float max = 0.60f;
                if (w > max)
                {   // trop long pour une ligne : coupé en deux, au plus près du milieu
                    var s = lines[i].Item2; int best = -1; for (int c = 0; c < s.Length; c++) if (s[c] == ' ' && (best < 0 || Mathf.Abs(c - s.Length / 2) < Mathf.Abs(best - s.Length / 2)) && !(c + 1 < s.Length && ":;?!»".IndexOf(s[c + 1]) >= 0)) best = c;
                    if (best > 0) { t.text = s.Substring(0, best) + "\n" + s.Substring(best + 1); t.lineSpacing = 0.9f; } VRUI.Fit(t, max);
                }
            }
        }

        void TabInfo()
        {
            _gridPages = 1 + Guide.Length; _page = Mathf.Clamp(_page, 0, _gridPages - 1); if (_page > 0) { TabGuide(_page - 1); return; }
            var t = VRUI.Label(_content, "", new Vector2(-0.285f, 0.22f), 0.0038f, VRUI.Text, TextAnchor.UpperLeft);
            var help = VRUI.Label(_content,
                "COMMANDES\n" +
                "Joystick G : marcher (clic = courir)\n" +
                "Joystick D : tourner   A : sauter\n" +
                "Grip : attraper / grimper\n" +
                "Gâchette main vide :\n  D = poser, G = retirer\n" +
                "B : case suivante de la barre\nClic joystick droit : inventaire\n" +
                "Y : choisir objet   X : créer\n" +
                "Gâchette en tenant : utiliser\n" +
                "Menu (G) : ce menu\n\n<color=#ffd166>Page > : le guide du jeu</color>",
                new Vector2(0.14f, 0.22f), 0.0034f, VRUI.TextDim, TextAnchor.UpperLeft);
            Action refresh = () =>
            {
                int s = Mathf.FloorToInt(Stats.PlaySeconds);
                t.text =
                    "BlockForge VR  v0.30  <color=#8a93a6>(" + Application.version + ")</color>\n\n" +
                    "Images/s : " + Mathf.RoundToInt(FpsCounter.Fps) + "\n" +
                    "Graine du monde : " + VoxelWorld.Instance.Seed + "\n" +
                    "Objets en jeu : " + Sandbox.Instance.SpawnedCount + "\n" +
                    "Ennemis en vie : " + Sandbox.Instance.AliveEnemies + "\n\n" +
                    "STATISTIQUES\n" +
                    "Temps de jeu : " + (s / 3600) + "h" + (s / 60 % 60).ToString("00") + "\n" +
                    "Blocs cassés : " + Stats.BlocksBroken + "\n" +
                    "Blocs posés : " + Stats.BlocksPlaced + "\n" +
                    "Ennemis vaincus : " + Stats.Kills + "   Os brisés : " + Stats.Bones + "\n" +
                    "Objets créés : " + Stats.ItemsSpawned + "\n" +
                    "Explosions : " + Stats.Explosions + "\n" +
                    "Morts : " + Stats.Deaths;
            };
            refresh();
            _refreshers.Add(refresh);
        }
    }

    /// <summary>Mesure des images par seconde (lissée).</summary>
    public sealed class FpsCounter : MonoBehaviour
    {
        public static float Fps = 72f;
        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f) Fps = Mathf.Lerp(Fps, 1f / dt, 0.05f);
        }
    }
}
