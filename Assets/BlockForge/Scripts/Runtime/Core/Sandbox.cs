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
        public static Block SelectedBlock => Blocks.Palette[_blockIndex];

        static int _blockIndex;
        static readonly List<GameObject> Spawned = new List<GameObject>();

        public int SpawnIndex { get; private set; }
        public int Kills { get; private set; }

        public static readonly string[] SpawnNames;
        static readonly int ItemCount = (int)ItemKind.Count;

        static Sandbox()
        {
            var list = new List<string>();
            for (int i = 0; i < (int)ItemKind.Count; i++) list.Add(ItemFactory.Name((ItemKind)i));
            list.Add("Zombie"); list.Add("Golem"); list.Add("Mannequin");
            list.AddRange(Animal.Names);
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
        public int AliveEnemies { get { int n = 0; foreach (var e in RagdollEnemy.All) if (e != null && e.Alive && e.Kind != EnemyKind.Dummy) n++; return n; } }

        public void SelectBlock(int index) => _blockIndex = Mathf.Clamp(index, 0, Blocks.Palette.Length - 1);

        public void Spawn(int index)
        {
            SpawnIndex = Mathf.Clamp(index, 0, SpawnNames.Length - 1);
            SpawnSelected();
        }

        public void KillAllEnemies()
        {
            foreach (var e in RagdollEnemy.All.ToArray()) if (e != null) e.Kill();
        }

        /// <summary>Refait apparaître l'armurerie et le mannequin près du point de départ.</summary>
        public void RebuildStart()
        {
            var spawn = VoxelWorld.Instance.SpawnPoint();
            BuildArmory(spawn, Vector3.forward);
            SpawnAnimals(6);
        }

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
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 1, VoxelWorld.SizeX - 2), z = Mathf.Clamp(Mathf.FloorToInt(p.z), 1, VoxelWorld.SizeZ - 2);
            var feet = new Vector3(x + 0.5f, w.SurfaceY(x, z) + 0.05f, z + 0.5f);
            var kind = Random.value < (Settings.Difficulty >= 2 ? 0.25f : 0.1f) ? EnemyKind.Golem : EnemyKind.Zombie;
            RagdollEnemy.Spawn(kind, feet, Quaternion.LookRotation(-dir).eulerAngles.y);
            FX.Poof(feet + Vector3.up, new Color(0.4f, 0.4f, 0.4f), 20);
        }

        void Update()
        {
            AutoSpawn();
            if (UI.GameMenu.IsOpen) return;
            var L = XRInput.Left; var R = XRInput.Right;
            if (R.SecondaryDown)
            {
                _blockIndex = (_blockIndex + 1) % Blocks.Palette.Length;
                R.Haptic(0.2f, 0.03f);
                Sfx.Play(Sfx.Pop, VRRig.Instance.RightHand.transform.position, 0.3f, 1.3f);
            }
            if (L.SecondaryDown)
            {
                SpawnIndex = (SpawnIndex + 1) % SpawnNames.Length;
                L.Haptic(0.2f, 0.03f);
                Sfx.Play(Sfx.Pop, VRRig.Instance.LeftHand.transform.position, 0.3f, 1.1f);
            }
            if (L.PrimaryDown) SpawnSelected();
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
            else if (SpawnIndex >= ItemCount + 3)
            {
                var p = rig.Head.position + fwd * 3f;
                var w = VoxelWorld.Instance;
                int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 1, VoxelWorld.SizeX - 2), z = Mathf.Clamp(Mathf.FloorToInt(p.z), 1, VoxelWorld.SizeZ - 2);
                var feet = new Vector3(x + 0.5f, w.SurfaceY(x, z) + 0.05f, z + 0.5f);
                Animal.Spawn((AnimalKind)(SpawnIndex - ItemCount - 3), feet);
                FX.Poof(feet + Vector3.up * 0.5f, Color.white, 15);
            }
            else
            {
                var kind = (EnemyKind)(SpawnIndex - ItemCount);
                var p = rig.Head.position + fwd * 5f;
                var w = VoxelWorld.Instance;
                int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 1, VoxelWorld.SizeX - 2), z = Mathf.Clamp(Mathf.FloorToInt(p.z), 1, VoxelWorld.SizeZ - 2);
                var feet = new Vector3(x + 0.5f, w.SurfaceY(x, z) + 0.05f, z + 0.5f);
                float yaw = Quaternion.LookRotation(-fwd).eulerAngles.y;
                RagdollEnemy.Spawn(kind, feet, yaw);
                FX.Poof(feet + Vector3.up, Color.white, 25);
            }
            Sfx.Play(Sfx.Pop, rig.Head.position + fwd, 0.6f, 0.9f);
            XRInput.Left.Haptic(0.4f, 0.05f);
            Stats.ItemsSpawned++;
        }

        /// <summary>Quelques animaux répartis sur l'herbe autour du point de départ.</summary>
        public void SpawnAnimals(int count)
        {
            var w = VoxelWorld.Instance;
            var c = w.SpawnPoint();
            int placed = 0;
            for (int tries = 0; tries < count * 12 && placed < count; tries++)
            {
                var p = c + new Vector3(Random.Range(-28f, 28f), 0, Random.Range(-28f, 28f));
                if (Vector3.Distance(p, c) < 6f) continue;
                int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 1, VoxelWorld.SizeX - 2), z = Mathf.Clamp(Mathf.FloorToInt(p.z), 1, VoxelWorld.SizeZ - 2);
                int y = w.SurfaceY(x, z);
                if (w.Get(x, y - 1, z) != Block.Grass) continue;
                Animal.Spawn((AnimalKind)(placed % 3), new Vector3(x + 0.5f, y + 0.05f, z + 0.5f));
                placed++;
            }
        }

        /// <summary>Armurerie de départ : quelques objets posés devant le joueur + un mannequin d'entraînement.</summary>
        public void BuildArmory(Vector3 spawn, Vector3 forward)
        {
            var right = Vector3.Cross(Vector3.up, forward);
            var kinds = new[] { ItemKind.Sword, ItemKind.Axe, ItemKind.Pickaxe, ItemKind.Hammer, ItemKind.Spear, ItemKind.Bow, ItemKind.Torch, ItemKind.Blaster, ItemKind.Tnt, ItemKind.Tnt, ItemKind.Ball };
            for (int i = 0; i < kinds.Length; i++)
            {
                float off = (i - (kinds.Length - 1) / 2f) * 0.55f;
                var p = spawn + forward * 1.6f + right * off;
                int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
                p.y = VoxelWorld.Instance.SurfaceY(x, z) + 0.35f;
                ItemFactory.Spawn(kinds[i], p, Quaternion.LookRotation(forward) * Quaternion.Euler(0, 0, 90));
            }
            var dp = spawn + forward * 4f + right * 2.5f;
            int dx = Mathf.FloorToInt(dp.x), dz = Mathf.FloorToInt(dp.z);
            RagdollEnemy.Spawn(EnemyKind.Dummy, new Vector3(dx + 0.5f, VoxelWorld.Instance.SurfaceY(dx, dz) + 0.05f, dz + 0.5f), Quaternion.LookRotation(-forward).eulerAngles.y);
        }
    }
}
