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
        const int MaxSpawned = 70;

        public int SpawnIndex { get; private set; }
        public int Kills { get; private set; }

        public static readonly string[] SpawnNames;
        static readonly int ItemCount = (int)ItemKind.Count;

        static Sandbox()
        {
            var list = new List<string>();
            for (int i = 0; i < (int)ItemKind.Count; i++) list.Add(ItemFactory.Name((ItemKind)i));
            list.Add("Zombie"); list.Add("Golem"); list.Add("Mannequin");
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
            while (Spawned.Count > MaxSpawned)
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

        void Update()
        {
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
        }

        /// <summary>Armurerie de départ : quelques objets posés devant le joueur + un mannequin d'entraînement.</summary>
        public void BuildArmory(Vector3 spawn, Vector3 forward)
        {
            var right = Vector3.Cross(Vector3.up, forward);
            var kinds = new[] { ItemKind.Sword, ItemKind.Axe, ItemKind.Pickaxe, ItemKind.Hammer, ItemKind.Spear, ItemKind.Blaster, ItemKind.Tnt, ItemKind.Tnt, ItemKind.Ball };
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
