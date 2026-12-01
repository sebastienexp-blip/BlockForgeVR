using System;
using System.Collections;
using System.IO;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Mode « captures d'écran » (version PC de test, sans casque) : lancé avec -bfcapture DOSSIER.
    /// Place la caméra comme un joueur, simule les manettes, fait apparaître des ennemis et photographie
    /// plusieurs scènes du vrai rendu Unity, puis quitte.
    /// </summary>
    public sealed class CaptureDirector : MonoBehaviour
    {
        string _out;

        public static bool TryStart()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-bfcapture")
                {
                    var go = new GameObject("CaptureDirector");
                    var d = go.AddComponent<CaptureDirector>();
                    d._out = args[i + 1];
                    Directory.CreateDirectory(d._out);
                    return true;
                }
            return false;
        }

        IEnumerator Start()
        {
            Settings.Vignette = 0; Settings.DayCycle = false; Settings.TimeOfDay = 10.5f; Settings.ShowSign = true;
            Settings.AutoSpawn = 0; Settings.Particles = 1.2f; Settings.Invincible = true;
            Settings.Notify();
            var rig = VRRig.Instance;
            var cam = rig.Cam;
            cam.fieldOfView = 88f;
            var head = rig.Head;
            var R = XRInput.Right; var L = XRInput.Left;

            // Pose « joueur debout » et manettes simulées
            Vector3 headLocal = new Vector3(0, 1.62f, 0);
            Action pose = () =>
            {
                head.localPosition = headLocal;
                head.localRotation = Quaternion.Euler(14f, 0f, 0f);
                R.Position = headLocal + new Vector3(0.22f, -0.38f, 0.32f);
                R.Rotation = Quaternion.Euler(-35f, -8f, -10f);
                L.Position = headLocal + new Vector3(-0.2f, -0.34f, 0.3f);
                L.Rotation = Quaternion.Euler(-20f, 25f, 70f);
            };
            pose();
            yield return new WaitForSeconds(1.5f);
            pose();
            rig.LeftHand.Teleport(); rig.RightHand.Teleport();
            yield return new WaitForSeconds(0.5f);

            // Épée dans la main droite
            var sword = ItemFactory.Spawn(ItemKind.Sword, rig.RightHand.transform.position, rig.RightHand.transform.rotation);
            yield return new WaitForFixedUpdate();
            rig.RightHand.ForceGrab(sword.GetComponent<Rigidbody>());
            var bow = ItemFactory.Spawn(ItemKind.Bow, rig.LeftHand.transform.position, rig.LeftHand.transform.rotation);
            yield return new WaitForFixedUpdate();
            rig.LeftHand.ForceGrab(bow.GetComponent<Rigidbody>());
            Sandbox.Instance.SelectBlock(0);

            // Ennemis qui approchent
            var w = VoxelWorld.Instance;
            var basePos = rig.transform.position;
            Spawn(EnemyKind.Zombie, basePos + new Vector3(-1.2f, 0, 6.5f));
            Spawn(EnemyKind.Zombie, basePos + new Vector3(1.8f, 0, 8f));
            Spawn(EnemyKind.Golem, basePos + new Vector3(-3.5f, 0, 10f));

            // Un petit mur de planches construit à gauche
            var b = VoxelWorld.ToBlock(basePos);
            for (int x = -6; x <= -3; x++)
                for (int y = 0; y < 3; y++)
                {
                    int sy = w.SurfaceY(b.x + x, b.z + 3);
                    w.Set(new Vector3Int(b.x + x, sy, b.z + 3), y == 2 ? Block.Brick : Block.Planks);
                }
            for (int i = 0; i < 40; i++) { pose(); yield return null; }

            // 1) Vue à la première personne
            for (float t = 0; t < 2f; t += Time.deltaTime) { pose(); yield return null; }
            yield return Shot("1_premiere_personne.png", pose);

            // 2) Les ennemis de plus près
            for (float t = 0; t < 2.5f; t += Time.deltaTime) { pose(); yield return null; }
            yield return Shot("2_ennemis.png", pose);

            // 3) Vue d'ensemble du monde (caméra en hauteur)
            head.localRotation = Quaternion.Euler(22f, 35f, 0f);
            head.localPosition = new Vector3(-8f, 16f, -14f);
            yield return null; yield return null;
            yield return Shot("3_vue_ensemble.png", null);

            // 4) Explosion de TNT
            pose();
            var tnt = ItemFactory.Spawn(ItemKind.Tnt, basePos + new Vector3(1.2f, 0.6f, 4.5f), Quaternion.identity);
            yield return new WaitForSeconds(0.6f);
            Explosion.Detonate(tnt.transform.position, 4f, 1f);
            Destroy(tnt);
            for (int i = 0; i < 5; i++) { pose(); yield return null; }
            yield return Shot("4_explosion.png", pose);

            // 5) Menu des options
            for (float t = 0; t < 2f; t += Time.deltaTime) { pose(); yield return null; }
            head.localRotation = Quaternion.Euler(6f, 0f, 0f);
            GameMenu.Instance.Toggle();
            head.localRotation = Quaternion.Euler(6f, 0f, 0f);
            for (int i = 0; i < 10; i++) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(6f, 0f, 0f); yield return null; }
            yield return Shot("5_menu_options.png", null);

            // 6) Coucher de soleil
            GameMenu.Instance.Toggle();
            Settings.TimeOfDay = 18.6f; Settings.Notify();
            head.localPosition = headLocal; head.localRotation = Quaternion.Euler(4f, 160f, 0f);
            yield return null; yield return null;
            yield return Shot("6_coucher_soleil.png", null);

            // 7) Orage
            Settings.TimeOfDay = 14f; Settings.Weather = 3; Settings.Notify();
            head.localPosition = headLocal; head.localRotation = Quaternion.Euler(0f, 20f, 0f);
            for (float t = 0; t < 7f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(0f, 20f, 0f); yield return null; }
            yield return Shot("7_orage.png", null);

            // 8) Neige
            Settings.Weather = 4; Settings.Notify();
            for (float t = 0; t < 7f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(-5f, -40f, 0f); yield return null; }
            yield return Shot("8_neige.png", null);

            // 9) Lac et animaux
            Settings.Weather = 0; Settings.TimeOfDay = 9.5f; Settings.Notify();
            if (FindWater(out var shore, out var lookDir))
            {
                rig.transform.position = shore;
                Physics.SyncTransforms();
                rig.LeftHand.Teleport(); rig.RightHand.Teleport();
                var side = Vector3.Cross(Vector3.up, lookDir);
                Animal.Spawn(AnimalKind.Sheep, Ground(shore + lookDir * 2.5f - side * 1.5f));
                Animal.Spawn(AnimalKind.Pig, Ground(shore + lookDir * 3f + side * 1.8f));
                Animal.Spawn(AnimalKind.Chicken, Ground(shore + lookDir * 1.8f + side * 0.3f));
                float yaw = Quaternion.LookRotation(lookDir).eulerAngles.y;
                for (float t = 0; t < 4f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(18f, yaw, 0f); yield return null; }
                yield return Shot("9_lac_animaux.png", null);

                // 10) Sous l'eau
                var under = shore + lookDir * 6f;
                int ux = Mathf.FloorToInt(under.x), uz = Mathf.FloorToInt(under.z);
                if (VoxelWorld.Instance.Get(ux, VoxelWorld.SeaLevel, uz) == Block.Water)
                {
                    rig.transform.position = new Vector3(ux + 0.5f, VoxelWorld.SeaLevel - 1.4f, uz + 0.5f);
                    Physics.SyncTransforms();
                    for (float t = 0; t < 1.5f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(-10f, yaw, 0f); yield return null; }
                    yield return Shot("10_sous_l_eau.png", null);
                }
            }

            // 11) Nuit et torches
            rig.Respawn();
            yield return null;
            Settings.TimeOfDay = 23f; Settings.Notify();
            var c0 = rig.transform.position;
            for (int i = 0; i < 4; i++)
                ItemFactory.Spawn(ItemKind.Torch, c0 + Quaternion.Euler(0, i * 50f - 75f, 0) * Vector3.forward * (2.5f + i * 0.8f) + Vector3.up * 1.2f, Quaternion.Euler(-80f, 0, 0));
            for (float t = 0; t < 3f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(20f, 0f, 0f); yield return null; }
            yield return Shot("11_nuit_torches.png", null);

            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        static Vector3 Ground(Vector3 p)
        {
            var w = VoxelWorld.Instance;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            return new Vector3(x + 0.5f, w.SurfaceY(x, z) + 0.05f, z + 0.5f);
        }

        /// <summary>Cherche une rive : un bloc de terre ferme au bord d'au moins 6 blocs d'eau.</summary>
        static bool FindWater(out Vector3 shore, out Vector3 dir)
        {
            var w = VoxelWorld.Instance;
            var c = w.SpawnPoint();
            shore = c; dir = Vector3.forward;
            for (int r = 4; r < 60; r += 2)
                for (int a = 0; a < 360; a += 15)
                {
                    var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                    var p = c + d * r;
                    int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
                    if (!VoxelWorld.InBounds(x, 1, z)) continue;
                    int y = w.SurfaceY(x, z);
                    if (y <= VoxelWorld.SeaLevel || w.Get(x, y, z) == Block.Water) continue;
                    int wet = 0;
                    for (int k = 2; k <= 8; k++)
                    {
                        var q = p + d * k;
                        if (w.Get(Mathf.FloorToInt(q.x), VoxelWorld.SeaLevel, Mathf.FloorToInt(q.z)) == Block.Water) wet++;
                    }
                    if (wet >= 6) { shore = new Vector3(x + 0.5f, y + 0.05f, z + 0.5f); dir = d; return true; }
                }
            return false;
        }

        void Spawn(EnemyKind k, Vector3 p)
        {
            var w = VoxelWorld.Instance;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            RagdollEnemy.Spawn(k, new Vector3(x + 0.5f, w.SurfaceY(x, z) + 0.05f, z + 0.5f), 180f);
        }

        IEnumerator Shot(string name, Action pose)
        {
            pose?.Invoke();
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_out, name));
            yield return null;
            yield return null;
            Debug.Log("[Capture] " + name);
        }
    }
}
