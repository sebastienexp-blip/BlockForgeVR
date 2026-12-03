using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Règles du bac à sable : bloc choisi (B), menu d'apparition (Y = changer, X = faire apparaître),
    /// liste des objets créés (limite pour garder le jeu fluide), armurerie de départ.
    /// </summary>
    public sealed class Sandbox : MonoBehaviour
    {
        public static Sandbox Instance { get; private set; }
        public static Block SelectedBlock { get { if (_blockIndex < 0) _blockIndex = Mathf.Max(0, System.Array.IndexOf(Blocks.Palette, Block.Planks)); return Blocks.Palette[_blockIndex]; } }

        static int _blockIndex = -1;
        static readonly List<GameObject> Spawned = new List<GameObject>();

        public int SpawnIndex { get; private set; }
        public int Kills { get; private set; }

        public static readonly string[] SpawnNames;
        static readonly int ItemCount = (int)ItemKind.Count;

        static Sandbox()
        {
            var list = new List<string>();
            for (int i = 0; i < (int)ItemKind.Count; i++) list.Add(ItemFactory.Name((ItemKind)i));
            SpawnNames = list.ToArray();
        }

        public string SpawnName => SpawnNames[SpawnIndex];

        public static Sandbox Create()
        {
            var go = new GameObject("Sandbox");
            Instance = go.AddComponent<Sandbox>();
            return Instance;
        }

        public static void Register(GameObject go)
        {
            Spawned.RemoveAll(g => g == null);
            Spawned.Add(go);
            if (Bodies.Count > 300) Bodies.Clear();
            while (Spawned.Count > Settings.MaxObjects)
            {
                var old = Spawned[0];
                Spawned.RemoveAt(0);
                if (old != null) { FX.Poof(old.transform.position, Color.white, 8); Destroy(old); }
            }
        }

        public void ClearSpawned()
        {
            foreach (var g in Spawned) if (g != null) Destroy(g);
            Spawned.Clear();
        }

        public void OnEnemyKilled() => Kills++;

        static readonly Dictionary<GameObject, Rigidbody[]> Bodies = new Dictionary<GameObject, Rigidbody[]>();

        /// <summary>Flottaison : les objets et corps dans l'eau remontent doucement et sont freinés.</summary>
        void FixedUpdate()
        {
            var w = VoxelWorld.Instance;
            if (w == null) return;
            float dt = Time.fixedDeltaTime;
            foreach (var go in Spawned)
            {
                if (go == null) continue;
                if (!Bodies.TryGetValue(go, out var rbs) || rbs == null) { rbs = go.GetComponentsInChildren<Rigidbody>(); Bodies[go] = rbs; }
                foreach (var rb in rbs)
                {
                    if (rb == null || rb.isKinematic) continue;
                    var c = rb.worldCenterOfMass;
                    if (!w.IsWater(c)) continue;
                    float depth = Mathf.Clamp01((Mathf.Floor(c.y) + 0.88f - c.y) * 2f + 0.3f);
                    rb.AddForce(-Physics.gravity * (1.0f + 0.5f * depth), ForceMode.Acceleration);
                    rb.linearVelocity *= 1f - 2.5f * dt;
                    rb.angularVelocity *= 1f - 2f * dt;
                }
            }
        }

        public int SpawnedCount { get { Spawned.RemoveAll(g => g == null); return Spawned.Count; } }
        public int AliveEnemies { get { int n = 0; foreach (var e in RagdollEnemy.All) if (e != null && e.Alive && e.IsHostile) n++; return n; } }

        /// <summary>Les habitants du village : villageois de tous les métiers et deux gardes.</summary>
        public void SpawnVillagers()
        {
            var w = VoxelWorld.Instance;
            if (w == null || !w.HasVillage) return;
            var c = w.VillageCenter;
            var home = new Vector3(c.x + 0.5f, c.y, c.z + 0.5f);
            string[] people = { "Fermier", "Forgeron", "Bibliothécaire", "Marchand", "Boulanger", "Pêcheur", "Bûcheron", "Médecin", "Garde du village", "Garde du village" };
            for (int i = 0; i < people.Length; i++)
            {
                var sp = CharacterSpec.Find(people[i]);
                if (sp == null) continue;
                float a = i * 36f;
                var p = home + Quaternion.Euler(0, a, 0) * Vector3.forward * Random.Range(3.5f, 7f);
                RagdollEnemy.SpawnCharacter(sp, w.FeetAt(p, c.y), Random.Range(0f, 360f), home);
            }
        }

        /// <summary>Fait apparaître un personnage (ou un monstre) devant le joueur.</summary>
        public void SpawnCharacter(int index)
        {
            var rig = VRRig.Instance;
            var fwd = rig.Head.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            var feet = VoxelWorld.Instance.FeetAt(rig.Head.position + fwd * 3.5f, rig.transform.position.y, 3);
            SpawnCharacterAt(index, feet, Quaternion.LookRotation(-fwd).eulerAngles.y);
        }

        /// <summary>Personnage (ou monstre) posé exactement à cet endroit (pieds au sol).</summary>
        public void SpawnCharacterAt(int index, Vector3 feet, float yaw)
        {
            int n = CharacterSpec.All.Count;
            if (index >= CharacterSpec.ExtraBase) RagdollEnemy.SpawnCharacter(CharacterSpec.Extras[Mathf.Clamp(index - CharacterSpec.ExtraBase, 0, CharacterSpec.Extras.Count - 1)], feet, yaw);
            else if (index < n) RagdollEnemy.SpawnCharacter(CharacterSpec.All[index], feet, yaw);
            else RagdollEnemy.Spawn((EnemyKind)Mathf.Clamp(index - n, 0, 2), feet, yaw);
            FX.Poof(feet + Vector3.up, Color.white, 25);
            Sfx.Play(Sfx.Pop, feet, 0.6f, 0.9f);
            Stats.ItemsSpawned++;
        }

        /// <summary>Fait apparaître ce que contient une case d'inventaire à l'endroit visé.</summary>
        public void SpawnEntryAt(Entry e, Vector3 feet, float yaw)
        {
            switch (e.Type)
            {
                case EntryType.Character: SpawnCharacterAt(e.Index, feet, yaw); break;
                case EntryType.Animal:
                {
                    var sp = Species.All[Mathf.Clamp(e.Index, 0, Species.All.Count - 1)];
                    var pos = feet + (sp.Habitat == Habitat.Air ? Vector3.up * 1.2f : Vector3.zero);
                    var a = Animal.Spawn(sp, pos);
                    a.transform.rotation = Quaternion.Euler(0, yaw, 0);
                    FX.Poof(pos + Vector3.up * 0.5f, Color.white, 15);
                    Sfx.Play(Sfx.Pop, pos, 0.6f, 0.9f);
                    Stats.ItemsSpawned++;
                    break;
                }
                case EntryType.Item:
                {
                    var pos = feet + Vector3.up * 0.35f;
                    ItemFactory.Spawn((ItemKind)e.Index, pos, Quaternion.Euler(0, yaw, 0));
                    FX.Poof(pos, Color.white, 10);
                    Sfx.Play(Sfx.Pop, pos, 0.5f, 1f);
                    Stats.ItemsSpawned++;
                    break;
                }
            }
        }

        public void SelectBlock(int index) => _blockIndex = Mathf.Clamp(index, 0, Blocks.Palette.Length - 1);

        public void Spawn(int index)
        {
            SpawnIndex = Mathf.Clamp(index, 0, SpawnNames.Length - 1);
            SpawnSelected();
        }

        public void KillAllEnemies()
        {
            foreach (var e in RagdollEnemy.All.ToArray()) if (e != null && (e.IsHostile || e.Kind == EnemyKind.Dummy)) e.Kill();
        }

        /// <summary>Refait apparaître l'armurerie et le mannequin près du point de départ.</summary>
        public void RebuildStart()
        {
            var spawn = VoxelWorld.Instance.SpawnPoint();
            BuildArmory(spawn, VoxelWorld.Instance.SpawnForward);
            SpawnAnimals(AnimalsForMap);
            SpawnVillagers();
        }

        /// <summary>Animaux au démarrage : beaucoup en monde ouvert, quelques-uns autour de la tour, aucun dans l'arène.</summary>
        public static int AnimalsForMap { get { int m = VoxelWorld.Instance != null ? VoxelWorld.Instance.CurrentMap : 0; return m == 0 ? 40 : m == 2 ? 12 : 0; } }

        float _nextAutoSpawn = 20f;

        /// <summary>Apparition automatique d'ennemis (réglage « Apparition auto »), deux fois plus la nuit.</summary>
        void AutoSpawn()
        {
            if (Settings.AutoSpawn <= 0) return;
            _nextAutoSpawn -= Time.deltaTime * (EnvironmentController.IsNight ? 2f : 1f);
            if (_nextAutoSpawn > 0f) return;
            float[] delays = { 0f, 40f, 20f, 8f };
            int[] caps = { 0, 3, 6, 14 };
            _nextAutoSpawn = delays[Settings.AutoSpawn] * Random.Range(0.7f, 1.3f);
            if (AliveEnemies >= caps[Settings.AutoSpawn]) return;
            var rig = VRRig.Instance;
            var w = VoxelWorld.Instance;
            var dir = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward;
            var p = rig.Head.position + dir * Random.Range(12f, 20f);
            var feet = w.FeetAt(p, rig.transform.position.y, 3);
            if (Mathf.Abs(feet.y - rig.transform.position.y) > 12f) return; // pas de place correcte : on réessaiera
            float yaw = Quaternion.LookRotation(-dir).eulerAngles.y;
            float r = Random.value;
            bool night = EnvironmentController.IsNight;
            if (night && r < 0.25f) RagdollEnemy.SpawnCharacter(CharacterSpec.Find("Squelette archer"), feet, yaw);
            else if (!night && r < 0.2f) RagdollEnemy.SpawnCharacter(CharacterSpec.Find("Bandit"), feet, yaw);
            else if (r < 0.28f && Settings.Difficulty >= 2) RagdollEnemy.SpawnCharacter(CharacterSpec.Find("Mage noir"), feet, yaw);
            else RagdollEnemy.Spawn(Random.value < (Settings.Difficulty >= 2 ? 0.25f : 0.1f) ? EnemyKind.Golem : EnemyKind.Zombie, feet, yaw);
            FX.Poof(feet + Vector3.up, new Color(0.4f, 0.4f, 0.4f), 20);
        }

        void Update()
        {
            AutoSpawn();
            if (UI.GameMenu.AnyOpen || Powers.PowerMode) return;
            var L = XRInput.Left; var R = XRInput.Right;
            var rig = VRRig.Instance;
            if (R.SecondaryDown && !UI.HandPicker.IsOpen)
            {
                // B maintenu : la barre d'inventaire s'affiche en roue autour de la main droite ; on va vers l'objet voulu et on relâche.
                // Appui bref : case suivante (comme avant).
                var items = new List<UI.PickItem>();
                for (int i = 0; i < Inventory.HotbarSize; i++)
                {
                    var e = Inventory.Hotbar[i];
                    var blk = e.Type == EntryType.Block ? Blocks.Palette[Mathf.Clamp(e.Index, 0, Blocks.Palette.Length - 1)] : Block.Air;
                    items.Add(new UI.PickItem(e.Name, e.Tint, blk));
                }
                UI.HandPicker.Open(R, rig.RightHand, true, items, Inventory.Selected, "Dans la main",
                    i => Inventory.Select(i),
                    () => { Inventory.Select(Inventory.Selected + 1); R.Haptic(0.2f, 0.03f); Sfx.Play("ui/click", rig.RightHand.transform.position, 0.35f, 1.2f); });
            }
            if (L.SecondaryDown && !UI.HandPicker.IsOpen)
            {
                // Y maintenu : tous les objets en grille autour de la main gauche ; relâcher sur un objet le choisit (X = le créer)
                var items = new List<UI.PickItem>();
                for (int i = 0; i < SpawnNames.Length; i++) items.Add(new UI.PickItem(SpawnNames[i], ItemColor((Items.ItemKind)i)));
                UI.HandPicker.Open(L, rig.LeftHand, true, items, SpawnIndex, "Objet à créer (X)",
                    i => SpawnIndex = i,
                    () => { SpawnIndex = (SpawnIndex + 1) % SpawnNames.Length; L.Haptic(0.2f, 0.03f); Sfx.Play("ui/click", rig.LeftHand.transform.position, 0.35f, 1f); });
            }
            if (L.PrimaryDown && !UI.HandPicker.IsOpen) SpawnSelected();
        }

        /// <summary>Couleur de la famille d'objet (armes blanches, armes à feu, outils, nourriture, décor).</summary>
        static Color ItemColor(Items.ItemKind k)
        {
            switch (k)
            {
                case Items.ItemKind.Pistol: case Items.ItemKind.Revolver: case Items.ItemKind.Smg: case Items.ItemKind.Rifle: case Items.ItemKind.Shotgun: case Items.ItemKind.Sniper:
                    return new Color(0.25f, 0.25f, 0.3f);
                case Items.ItemKind.Apple: case Items.ItemKind.Pear: case Items.ItemKind.Banana: case Items.ItemKind.Orange: case Items.ItemKind.Grapes:
                case Items.ItemKind.Carrot: case Items.ItemKind.Potato: case Items.ItemKind.Tomato: case Items.ItemKind.Bread: case Items.ItemKind.Watermelon: case Items.ItemKind.Pumpkin:
                    return new Color(0.25f, 0.45f, 0.2f);
                case Items.ItemKind.Pickaxe: case Items.ItemKind.Shovel: case Items.ItemKind.Axe: case Items.ItemKind.Torch: case Items.ItemKind.Lantern:
                    return new Color(0.42f, 0.33f, 0.18f);
                case Items.ItemKind.Tnt: case Items.ItemKind.Crate: case Items.ItemKind.Ball: case Items.ItemKind.Barrel: case Items.ItemKind.Chair:
                    return new Color(0.35f, 0.25f, 0.4f);
                default: return new Color(0.5f, 0.2f, 0.18f);
            }
        }

        void SpawnSelected()
        {
            var rig = VRRig.Instance;
            var fwd = rig.Head.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            if (SpawnIndex < ItemCount)
            {
                var pos = rig.Head.position + fwd * 0.7f - Vector3.up * 0.25f;
                // Si la place est prise par un bloc, on le fait apparaître juste devant le visage
                if (Physics.CheckSphere(pos, 0.25f, Layers.WorldMask)) pos = rig.Head.position + fwd * 0.35f;
                ItemFactory.Spawn((ItemKind)SpawnIndex, pos, Quaternion.LookRotation(fwd));
                FX.Poof(pos, Color.white, 10);
            }
            else
            {
                var kind = (EnemyKind)(SpawnIndex - ItemCount);
                var feet = VoxelWorld.Instance.FeetAt(rig.Head.position + fwd * 5f, rig.transform.position.y, 3);
                float yaw = Quaternion.LookRotation(-fwd).eulerAngles.y;
                RagdollEnemy.Spawn(kind, feet, yaw);
                FX.Poof(feet + Vector3.up, Color.white, 25);
            }
            Sfx.Play(Sfx.Pop, rig.Head.position + fwd, 0.6f, 0.9f);
            XRInput.Left.Haptic(0.4f, 0.05f);
            Stats.ItemsSpawned++;
        }

        /// <summary>
        /// Faune du monde : animaux terrestres selon le sol (herbe, désert, neige), poissons et mammifères marins dans l'eau,
        /// oiseaux dans le ciel. Les prédateurs n'apparaissent jamais près du point de départ.
        /// </summary>
        public void SpawnAnimals(int count)
        {
            var w = VoxelWorld.Instance;
            var c = w.SpawnPoint();
            var all = Species.All;
            int land = Mathf.RoundToInt(count * 0.55f), water = Mathf.RoundToInt(count * 0.3f), air = count - land - water;
            for (int tries = 0, placed = 0; tries < land * 15 && placed < land; tries++)
            {
                var sp = all[Random.Range(0, all.Count)];
                if (sp.Habitat == Habitat.Water || sp.Habitat == Habitat.Air) continue;
                float r = sp.Temper == Temper.Hostile ? Random.Range(30f, 60f) : Random.Range(6f, 45f);
                var p = c + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * r;
                int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 2, VoxelWorld.SizeX - 3), z = Mathf.Clamp(Mathf.FloorToInt(p.z), 2, VoxelWorld.SizeZ - 3);
                int y = Mathf.RoundToInt(w.GroundNear(x, z, 999f));
                var ground = w.Get(x, y - 1, z);
                if (w.Get(x, y, z) == Block.Water) continue;
                bool ok = sp.Biome == Biome.Any
                          || (sp.Biome == Biome.Grass && ground == Block.Grass)
                          || (sp.Biome == Biome.Desert && ground == Block.Sand)
                          || (sp.Biome == Biome.Snow && (ground == Block.Snow || y > 34))
                          || (sp.Biome == Biome.Water && (ground == Block.Sand || ground == Block.Grass) && y <= VoxelWorld.SeaLevel + 3);
                if (!ok) continue;
                Animal.Spawn(sp, new Vector3(x + 0.5f, y + 0.05f, z + 0.5f));
                placed++;
                if (sp.Name == "Mouton" || sp.Name == "Vache" || sp.Name == "Poule") { Animal.Spawn(sp, w.FeetAt(new Vector3(x + 1.5f, 0, z + 0.5f), y)); placed++; }
            }
            for (int tries = 0, placed = 0; tries < water * 25 && placed < water; tries++)
            {
                var sp = all[Random.Range(0, all.Count)];
                if (sp.Habitat != Habitat.Water) continue;
                int x = Random.Range(2, VoxelWorld.SizeX - 2), z = Random.Range(2, VoxelWorld.SizeZ - 2);
                int floor = w.SurfaceY(x, z);
                float depth = VoxelWorld.SeaLevel + 1 - floor;
                if (depth < sp.Body.y + 0.6f) continue;
                if (sp.Temper == Temper.Hostile && Vector3.Distance(new Vector3(x, 0, z), new Vector3(c.x, 0, c.z)) < 25f) continue;
                Animal.Spawn(sp, new Vector3(x + 0.5f, floor + Mathf.Min(depth * 0.5f, depth - sp.Body.y * 0.6f), z + 0.5f));
                placed++;
            }
            for (int placed = 0, tries = 0; tries < 60 && placed < air; tries++)
            {
                var sp = all[Random.Range(0, all.Count)];
                if (sp.Habitat != Habitat.Air) continue;
                var p = c + new Vector3(Random.Range(-30f, 30f), 0, Random.Range(-30f, 30f));
                int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 1, VoxelWorld.SizeX - 2), z = Mathf.Clamp(Mathf.FloorToInt(p.z), 1, VoxelWorld.SizeZ - 2);
                Animal.Spawn(sp, new Vector3(x + 0.5f, w.SurfaceY(x, z) + Random.Range(3f, 8f), z + 0.5f));
                placed++;
            }
        }

        /// <summary>Fait apparaître un animal devant le joueur (dans l'eau la plus proche pour les animaux marins).</summary>
        public void SpawnAnimal(int speciesIndex)
        {
            var sp = Species.All[Mathf.Clamp(speciesIndex, 0, Species.All.Count - 1)];
            var rig = VRRig.Instance;
            var w = VoxelWorld.Instance;
            var fwd = rig.Head.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : Vector3.forward;
            float dist = 2.5f + sp.Body.z * 0.6f;
            Vector3 pos;
            if (sp.Habitat == Habitat.Air) pos = rig.Head.position + fwd * 2f;
            else if (sp.Habitat == Habitat.Water && FindWaterNear(rig.Head.position, 30, sp.Body.y + 0.6f, out var wp)) pos = wp;
            else
            {
                var p = rig.Head.position + fwd * dist;
                pos = w.FeetAt(p, rig.transform.position.y, Mathf.Max(1, Mathf.CeilToInt(sp.Body.y + sp.LegHeight)));
            }
            var a = Animal.Spawn(sp, pos);
            a.transform.rotation = Quaternion.LookRotation(-fwd);
            FX.Poof(pos + Vector3.up * 0.5f, Color.white, 15);
            Sfx.Play(Sfx.Pop, pos, 0.6f, 0.9f);
            Stats.ItemsSpawned++;
        }

        static bool FindWaterNear(Vector3 from, int radius, float minDepth, out Vector3 pos)
        {
            var w = VoxelWorld.Instance;
            pos = from;
            for (int r = 2; r <= radius; r += 2)
                for (int a = 0; a < 360; a += 20)
                {
                    var p = from + Quaternion.Euler(0, a, 0) * Vector3.forward * r;
                    int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
                    if (!VoxelWorld.InBounds(x, 1, z)) continue;
                    int floor = w.SurfaceY(x, z);
                    float depth = VoxelWorld.SeaLevel + 1 - floor;
                    if (depth >= minDepth) { pos = new Vector3(x + 0.5f, floor + depth * 0.5f, z + 0.5f); return true; }
                }
            return false;
        }

        /// <summary>Armurerie de départ : quelques objets posés devant le joueur + un mannequin d'entraînement.</summary>
        public void BuildArmory(Vector3 spawn, Vector3 forward)
        {
            var right = Vector3.Cross(Vector3.up, forward);
            var kinds = new[] { ItemKind.Sword, ItemKind.Katana, ItemKind.Dagger, ItemKind.Axe, ItemKind.BattleAxe, ItemKind.Mace, ItemKind.Hammer, ItemKind.Spear, ItemKind.Halberd, ItemKind.Scythe, ItemKind.Shield, ItemKind.Bow, ItemKind.ThrowingKnife, ItemKind.ThrowingKnife, ItemKind.Pickaxe, ItemKind.Torch, ItemKind.Tnt, ItemKind.Watermelon, ItemKind.Pumpkin };
            for (int i = 0; i < kinds.Length; i++)
            {
                // Deux rangées d'armes et d'objets devant le joueur
                int row = i < 10 ? 0 : 1, col = row == 0 ? i : i - 10, cols = row == 0 ? 10 : kinds.Length - 10;
                float off = (col - (cols - 1) / 2f) * 0.5f;
                var p = spawn + forward * (1.6f + row * 0.9f) + right * off;
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
                p.y = VoxelWorld.Instance.SurfaceY(x, z) + 0.35f;
                ItemFactory.Spawn(kinds[i], p, Quaternion.LookRotation(forward) * Quaternion.Euler(0, 0, 90));
            }
            // Panier de fruits et légumes (à manger ou à donner aux animaux et aux villageois)
            var foods = new[] { ItemKind.Apple, ItemKind.Apple, ItemKind.Pear, ItemKind.Banana, ItemKind.Orange, ItemKind.Grapes, ItemKind.Carrot, ItemKind.Carrot, ItemKind.Potato, ItemKind.Tomato, ItemKind.Bread };
            for (int i = 0; i < foods.Length; i++)
            {
                var p = spawn - right * 2.2f + forward * (0.6f + (i % 4) * 0.25f) - right * (i / 4) * 0.25f;
                p.y = VoxelWorld.Instance.SurfaceY(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z)) + 0.15f;
                ItemFactory.Spawn(foods[i], p, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
            }
            var dp = spawn + forward * 4f + right * 2.5f;
            int dx = Mathf.FloorToInt(dp.x), dz = Mathf.FloorToInt(dp.z);
            RagdollEnemy.Spawn(EnemyKind.Dummy, VoxelWorld.Instance.FeetAt(new Vector3(dx + 0.5f, 0, dz + 0.5f), spawn.y, 3), Quaternion.LookRotation(-forward).eulerAngles.y);
        }
    }
}
