using System;
using System.Collections;
using Random = UnityEngine.Random;
using System.IO;
using System.Collections.Generic;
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
    public sealed partial class CaptureDirector : MonoBehaviour
    {
        string _out;
        bool _quick;
        string _only = "";

        public static bool TryStart()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-bfcapture")
                {
                    var go = new GameObject("CaptureDirector");
                    var d = go.AddComponent<CaptureDirector>();
                    d._out = args[i + 1];
                    d._quick = System.Array.IndexOf(args, "-bfquick") >= 0;
                    int oi = System.Array.IndexOf(args, "-bfonly"); if (oi >= 0 && oi + 1 < args.Length) d._only = args[oi + 1];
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
                L.Position = headLocal + new Vector3(-0.24f, -0.3f, 0.42f);
                L.Rotation = Quaternion.LookRotation(new Vector3(0.05f, 1f, 0.15f), Vector3.back); // arc tenu droit dans la main gauche (poignée verticale)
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

            // 0) Nouveautés (armes réalistes, animaux, foule de PNJ, montre)
            yield return News(rig, head, headLocal, pose);
            if (_quick) { yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }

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

            // 5b) Inventaire : silhouette équipée, catalogue des personnages
            GameMenu.Instance.Toggle();
            foreach (var nm in new[] { "Casque de fer", "Plastron de fer", "Jambières de fer", "Bottes de fer", "Cape rouge" })
            {
                int ai = Inventory.Armor.FindIndex(a => a.Name == nm);
                if (ai >= 0 && Inventory.Equipped[(int)Inventory.Armor[ai].Slot] != ai) Inventory.Equip(ai);
            }
            InventoryMenu.Instance.Toggle();
            for (int i = 0; i < 10; i++) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(8f, 0f, 0f); yield return null; }
            yield return Shot("5b_inventaire.png", null);
            InventoryMenu.Instance.Toggle();

            // 6) Coucher de soleil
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
                rig.TeleportTo(shore);
                var side = Vector3.Cross(Vector3.up, lookDir);
                Animal.Spawn(Sp("Mouton"), Ground(shore - lookDir * 1.5f - side * 2.5f));
                Animal.Spawn(Sp("Vache"), Ground(shore - lookDir * 0.5f + side * 3f));
                Animal.Spawn(Sp("Canard") ?? Sp("Poule"), Ground(shore + side * 1.2f));
                // Animaux marins dans le lac
                foreach (var n in new[] { "Dauphin", "Poisson tropical", "Poisson", "Saumon", "Tortue", "Raie manta" })
                {
                    var wp = shore + lookDir * Random.Range(4f, 9f) + side * Random.Range(-3f, 3f);
                    wp.y = VoxelWorld.SeaLevel - 0.8f;
                    if (VoxelWorld.Instance.IsWater(wp)) Animal.Spawn(Sp(n), wp);
                }
                float yaw = Quaternion.LookRotation(lookDir).eulerAngles.y;
                for (float t = 0; t < 4f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(18f, yaw, 0f); yield return null; }
                yield return Shot("9_lac_animaux.png", null);

                // 10) Sous l'eau
                var under = shore + lookDir * 6f;
                int ux = Mathf.FloorToInt(under.x), uz = Mathf.FloorToInt(under.z);
                if (VoxelWorld.Instance.Get(ux, VoxelWorld.SeaLevel, uz) == Block.Water)
                {
                    rig.TeleportTo(new Vector3(ux + 0.5f, VoxelWorld.SeaLevel - 1.4f, uz + 0.5f));
                    for (float t = 0; t < 1.5f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(-10f, yaw, 0f); yield return null; }
                    yield return Shot("10_sous_l_eau.png", null);
                }
            }

            // 12) Zoo : une rangée d'animaux terrestres
            rig.Respawn();
            yield return null;
            Settings.TimeOfDay = 10f; Settings.Weather = 0; Settings.Notify();
            var zc = rig.transform.position;
            // Le zoo se fait dos au lac : on cherche la direction la plus sèche
            float bestDry = -1f, bestYaw = 0f;
            for (int yaw = 0; yaw < 360; yaw += 30)
            {
                int dry = 0;
                for (int r = 5; r <= 13; r += 2) { var q = zc + Quaternion.Euler(0, yaw, 0) * Vector3.forward * r; if (!VoxelWorld.Instance.IsWater(new Vector3(q.x, VoxelWorld.SeaLevel + 0.5f, q.z))) dry++; }
                if (dry > bestDry) { bestDry = dry; bestYaw = yaw; }
            }
            rig.TeleportTo(rig.transform.position, Quaternion.Euler(0, bestYaw, 0));
            string[] zoo = { "Lion", "Girafe", "Éléphant", "Zèbre", "Panda", "Ours polaire", "Cheval", "Kangourou", "Autruche", "Tigre", "Rhinocéros", "Chien" };
            for (int i = 0; i < zoo.Length; i++)
            {
                float ang = bestYaw + Mathf.Lerp(-60f, 60f, i / (float)(zoo.Length - 1));
                float r = 7f + (i % 2) * 4f;
                var a = Animal.Spawn(Sp(zoo[i]), Ground(zc + Quaternion.Euler(0, ang, 0) * Vector3.forward * r));
                a.transform.rotation = Quaternion.Euler(0, ang + 180f, 0);
            }
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { head.localPosition = headLocal + Vector3.up * 2.5f; head.localRotation = Quaternion.Euler(15f, 0f, 0f); yield return null; }
            yield return Shot("12_zoo.png", null);

            // 13) Mur de blocs (catalogue)
            var pal = Blocks.Palette;
            var wb = VoxelWorld.ToBlock(zc) + new Vector3Int(-8, 0, 5);
            int baseY = VoxelWorld.Instance.SurfaceY(wb.x, wb.z);
            int k = 0;
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 17; x++)
                {
                    k = (k + 1) % pal.Length;
                    var bb = pal[(y * 17 + x) * pal.Length / (8 * 17)];
                    VoxelWorld.Instance.Set(new Vector3Int(wb.x + x, baseY + y, wb.z), bb);
                }
            foreach (var an in Animal.All.ToArray()) if (an != null) Destroy(an.gameObject);
            rig.TeleportTo(new Vector3(wb.x + 8.5f, baseY, wb.z - 6.5f), Quaternion.identity);
            for (float t = 0; t < 1f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(-12f, 0f, 0f); yield return null; }
            yield return Shot("13_blocs.png", null);

            // 14) Arc bandé : arc dans la main gauche, corde tirée par la main droite
            rig.Respawn();
            yield return null;
            rig.RightHand.ReleaseAll();
            if (sword != null) Destroy(sword);
            if (rig.LeftHand.Held == null) { var b2 = ItemFactory.Spawn(ItemKind.Bow, rig.LeftHand.transform.position, Quaternion.identity); yield return new WaitForFixedUpdate(); rig.LeftHand.ForceGrab(b2.GetComponent<Rigidbody>()); }
            var bowPose = Quaternion.LookRotation(new Vector3(0, 1f, 0.12f), Vector3.back); // manette tenue droite, poignet vers le joueur
            Action bowFrame = () =>
            {
                head.localPosition = headLocal; head.localRotation = Quaternion.Euler(4f, 12f, 0f);
                L.Position = headLocal + new Vector3(-0.05f, -0.12f, 0.55f);
                L.Rotation = bowPose;
            };
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { bowFrame(); yield return null; }
            var bowT = rig.LeftHand.Held != null ? rig.LeftHand.Held.transform : null;
            if (bowT != null)
            {
                var nockWorld = bowT.TransformPoint(new Vector3(0, 0, -0.13f));
                R.Position = rig.transform.InverseTransformPoint(nockWorld);
                R.Rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
                rig.RightHand.Teleport();
                yield return new WaitForFixedUpdate();
                Bow.TryDraw(rig.RightHand);
                var pulled = headLocal + new Vector3(0.02f, -0.1f, 0.08f);
                var start = R.Position;
                for (float t = 0; t < 1f; t += Time.deltaTime) { bowFrame(); R.Position = Vector3.Lerp(start, pulled, t); yield return null; }
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { bowFrame(); R.Position = pulled; yield return null; }
            }
            yield return Shot("14_arc_bande.png", bowFrame);
            // Vue de côté pour vérifier la tenue de l'arc
            // Le corps reste là où était la tête du joueur ; seule la caméra se déplace
            bowFrame();
            PlayerAvatar.SetHeadOverride(head.position, head.rotation);
            head.localPosition = headLocal + new Vector3(1.4f, 0.1f, 0.4f); head.localRotation = Quaternion.Euler(5f, -90f, 0f);
            yield return null;
            yield return Shot("15_arc_vue_de_cote.png", null);
            head.localPosition = headLocal + new Vector3(0.5f, -0.25f, 2.3f); head.localRotation = Quaternion.Euler(6f, 192f, 0f);
            yield return null;
            yield return Shot("15b_corps_de_face.png", null);
            PlayerAvatar.ClearHeadOverride();

            // 16) Le village et ses habitants
            var vw = VoxelWorld.Instance;
            Debug.Log("[Capture] village=" + vw.HasVillage + " centre=" + vw.VillageCenter + " départ=" + vw.SpawnPoint());
            if (vw.HasVillage)
            {
                foreach (var en in RagdollEnemy.All.ToArray()) if (en != null && en.IsHostile) Destroy(en.gameObject);
                var vc = vw.VillageCenter;
                rig.TeleportTo(Ground(new Vector3(vc.x + 0.5f, 0, vc.z - 17.5f)), Quaternion.identity);
                Sandbox.Instance.SpawnVillagers();
                RagdollEnemy.Peaceful = true;
                float camY = vc.y + 9f - rig.transform.position.y;
                for (float t = 0; t < 2.5f; t += Time.deltaTime) { head.localPosition = new Vector3(0, camY, 0); head.localRotation = Quaternion.Euler(26f, 0f, 0f); yield return null; }
                yield return Shot("16_village.png", null);
            }

            // 17) Galerie de personnages (sur la place plate du village si possible)
            var gc = vw.HasVillage ? new Vector3(vw.VillageCenter.x + 0.5f, vw.VillageCenter.y + 0.05f, vw.VillageCenter.z - 7.5f) : vw.SpawnPoint();
            foreach (var en in RagdollEnemy.All.ToArray()) if (en != null) Destroy(en.gameObject);
            rig.TeleportTo(Ground(gc), Quaternion.Euler(0, 180f, 0));
            yield return null;
            gc = rig.transform.position;
            string[] gal = { "Chevalier", "Archère", "Roi", "Garde du village", "Forgeron", "Fermier", "Bibliothécaire", "Pêcheur", "Bandit", "Pirate", "Squelette archer", "Mage noir" };
            var gal3 = new List<RagdollEnemy>();
            for (int i = 0; i < gal.Length; i++)
            {
                var pos = gc + new Vector3(5.5f - i, 0, -3.5f - (i % 2) * 1.2f);
                gal3.Add(RagdollEnemy.SpawnCharacter(CharacterSpec.Find(gal[i]), Ground(pos), 0f));
            }
            RagdollEnemy.Peaceful = true;
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { head.localPosition = headLocal + Vector3.up * 0.4f; head.localRotation = Quaternion.Euler(10f, 0f, 0f); yield return null; }
            yield return Shot("17_personnages.png", null);
            foreach (var g3 in gal3) if (g3 != null) Destroy(g3.gameObject);
            RagdollEnemy.Peaceful = false;

            // 11) Nuit et torches
            rig.Respawn();
            yield return null;
            Settings.TimeOfDay = 23f; Settings.Notify();
            var c0 = rig.transform.position;
            for (int i = 0; i < 4; i++)
                ItemFactory.Spawn(ItemKind.Torch, c0 + Quaternion.Euler(0, i * 50f - 75f, 0) * Vector3.forward * (2.5f + i * 0.8f) + Vector3.up * 1.2f, Quaternion.Euler(-80f, 0, 0));
            for (float t = 0; t < 3f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(20f, 0f, 0f); yield return null; }
            yield return Shot("11_nuit_torches.png", null);

            // 18) Map « Arène romaine »
            Settings.TimeOfDay = 14f; Settings.Notify();
            Settings.MapType = 1;
            VoxelWorld.Instance.Regenerate(); Sandbox.Instance.ClearSpawned(); rig.Respawn(); Sandbox.Instance.RebuildStart();
            yield return null;
            int mcx = VoxelWorld.SizeX / 2, mcz = VoxelWorld.SizeZ / 2;
            rig.TeleportTo(new Vector3(mcx + 0.5f, ArenaBuilder.Ground + 1f, mcz - 58f), Quaternion.identity);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { head.localPosition = new Vector3(0, 34f, 0); head.localRotation = Quaternion.Euler(28f, 0f, 0f); yield return null; }
            yield return Shot("18_arene.png", null);
            rig.Respawn();
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(-6f, 90f, 0f); yield return null; }
            yield return Shot("18b_arene_piste.png", null);

            // 19) Map « Tour du ciel » : du pied de la tour, puis depuis le sommet (l'espace)
            Settings.TimeOfDay = 12f; Settings.Notify();
            Settings.MapType = 2;
            VoxelWorld.Instance.Regenerate(); Sandbox.Instance.ClearSpawned(); rig.Respawn(); Sandbox.Instance.RebuildStart();
            yield return null; yield return null;
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { head.localPosition = headLocal + new Vector3(0, 0, -6f); head.localRotation = Quaternion.Euler(-38f, 0f, 0f); yield return null; }
            yield return Shot("19_tour.png", null);
            if (TowerCourse.Instance != null)
            {
                rig.TeleportTo(TowerCourse.Instance.SummitPosition + Vector3.up * 0.1f, Quaternion.identity);
                for (float t = 0; t < 2f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(-12f, 32f, 0f); yield return null; }
                yield return Shot("19b_tour_espace.png", null);
                for (float t = 0; t < 0.5f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(38f, 200f, 0f); yield return null; }
                yield return Shot("19c_tour_vue_en_bas.png", null);
                // Vue d'ensemble des six tours
                rig.TeleportTo(new Vector3(VoxelWorld.SizeX / 2f, 120f, VoxelWorld.SizeZ / 2f - 75f), Quaternion.identity);
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(28f, 0f, 0f); yield return null; }
                yield return Shot("19d_toutes_les_tours.png", null);
            }

            // 20) Découpe réaliste : zombie, villageois, mouton et pastèque tranchés en biais
            rig.Respawn();
            yield return null;
            RagdollEnemy.Peaceful = true;
            var cutBase = rig.transform.position + Vector3.right * 3f;
            var cwv = VoxelWorld.Instance;
            var czf = cwv.FeetAt(cutBase + Vector3.forward * 3f, rig.transform.position.y, 3);
            Sandbox.Instance.SpawnCharacterAt(CharacterSpec.All.Count, czf, 180f);
            var cvf = cwv.FeetAt(cutBase + Vector3.forward * 3f + Vector3.right * 1.6f, rig.transform.position.y, 3);
            Sandbox.Instance.SpawnCharacterAt(0, cvf, 180f);
            var csheep = Animal.Spawn(Species.All.FindIndex(s => s.Name == "Mouton"), cwv.FeetAt(cutBase + Vector3.forward * 2.2f - Vector3.right * 1.5f, rig.transform.position.y));
            var cmelon = ItemFactory.Spawn(ItemKind.Watermelon, cutBase + Vector3.forward * 1.6f + Vector3.up * 0.4f, Quaternion.identity);
            var capple = ItemFactory.Spawn(ItemKind.Apple, cutBase + Vector3.forward * 1.5f + Vector3.right * 0.5f + Vector3.up * 0.3f, Quaternion.identity);
            yield return new WaitForSeconds(2.5f);
            foreach (var e in RagdollEnemy.All)
            {
                if (e == null) continue;
                foreach (var p in e.GetComponentsInChildren<RagdollPart>())
                {
                    if (p.name == "Chest") { var cpl = new Plane(new Vector3(0.5f, 1f, 0.2f).normalized, p.transform.position + Vector3.up * 0.05f); e.SlicePart(p, cpl, p.transform.position, Vector3.right * 1.5f); break; }
                }
            }
            if (csheep != null) csheep.SliceBy(new Plane(Vector3.right, csheep.transform.position), csheep.transform.position + Vector3.up * 0.5f, Vector3.right);
            var cms = cmelon.GetComponent<Sliceable>();
            cms.Cut(new Plane(new Vector3(1f, 0.3f, 0f).normalized, cmelon.transform.position), cmelon.transform.position, Vector3.right * 0.8f);
            capple.GetComponent<Food>().TakeBite(capple.transform.position + Vector3.back * 0.2f, false);
            yield return new WaitForSeconds(1.2f);
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(22f, 90f + 0f, 0f); yield return null; }
            head.localRotation = Quaternion.LookRotation((cutBase + Vector3.forward * 2.5f) - head.position) ;
            yield return null;
            yield return Shot("20_decoupe.png", null);
            head.localPosition = headLocal + new Vector3(0f, 0.6f, -0.6f); head.localRotation = Quaternion.Euler(38f, 0f, 0f);
            yield return null;
            yield return Shot("21_armurerie.png", null);

            // 22) Visages : yeux, nez, bouche, expressions ; coup sur le nez (hématome précis, saignement de nez)
            Sandbox.Instance.ClearSpawned();
            rig.Respawn();
            yield return null;
            var fwd22 = rig.transform.forward; fwd22.y = 0f; fwd22.Normalize();
            var fBase = rig.transform.position + fwd22 * 1.25f;
            Sandbox.Instance.SpawnCharacterAt(0, cwv.FeetAt(fBase - Vector3.Cross(Vector3.up, fwd22) * 0.35f, rig.transform.position.y, 3), Quaternion.LookRotation(-fwd22).eulerAngles.y);
            Sandbox.Instance.SpawnCharacterAt(Mathf.Min(3, CharacterSpec.All.Count - 1), cwv.FeetAt(fBase + Vector3.Cross(Vector3.up, fwd22) * 0.35f, rig.transform.position.y, 3), Quaternion.LookRotation(-fwd22).eulerAngles.y);
            yield return new WaitForSeconds(1.5f);
            RagdollEnemy left = null, right = null;
            foreach (var e in RagdollEnemy.All) { if (e == null) continue; if (left == null) left = e; else if (right == null) right = e; }
            left?.Face?.Show(Expression.Happy, 10f); left?.Face?.Talk(10f);
            right?.Face?.Show(Expression.Angry, 10f);
            yield return new WaitForSeconds(0.4f);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.localPosition = headLocal; head.rotation = Quaternion.LookRotation(fBase + Vector3.up * 1.68f - head.position); yield return null; }
            yield return Shot("22_visages.png", null);
            Settings.Blood = true;
            if (right != null && right.Face != null)
            {
                foreach (var p in right.GetComponentsInChildren<RagdollPart>())
                    if (p.IsHead) { right.TakeHit(p, 18f, false, -fwd22 * 2f, right.Face.NosePoint); right.TakeHit(p, 14f, false, -fwd22 * 2f, p.transform.TransformPoint(new Vector3(0.08f, 0.04f, 0.17f))); }
            }
            yield return new WaitForSeconds(0.6f);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.localPosition = headLocal; head.rotation = Quaternion.LookRotation(fBase + Vector3.up * 1.6f - head.position); yield return null; }
            yield return Shot("22b_coup_au_visage.png", null);

            // 23) Mode ultra gore : membres tranchés (os, chair), décapitation, éviscération, cochon ouvert
            Settings.Gore = true;
            Sandbox.Instance.ClearSpawned();
            rig.Respawn();
            yield return null;
            var gBase = rig.transform.position + fwd22 * 3.4f;
            var side23 = Vector3.Cross(Vector3.up, fwd22);
            Sandbox.Instance.SpawnCharacterAt(0, cwv.FeetAt(gBase - side23 * 1.1f, rig.transform.position.y, 3), Quaternion.LookRotation(-fwd22).eulerAngles.y);
            Sandbox.Instance.SpawnCharacterAt(CharacterSpec.All.Count, cwv.FeetAt(gBase + side23 * 0.2f, rig.transform.position.y, 3), Quaternion.LookRotation(-fwd22).eulerAngles.y);
            var pig = Animal.Spawn(Sp("Cochon"), cwv.FeetAt(gBase + side23 * 1.4f - fwd22 * 0.8f, rig.transform.position.y));
            yield return new WaitForSeconds(2f);
            int gi = 0;
            foreach (var e in new List<RagdollEnemy>(RagdollEnemy.All))
            {
                if (e == null) continue;
                var parts = e.GetComponentsInChildren<RagdollPart>();
                foreach (var p in parts)
                {
                    if (gi == 0 && p.name == "UpperArmL") e.SlicePart(p, new Plane(new Vector3(0.2f, 1f, 0.1f).normalized, p.transform.position), p.transform.position, -side23 * 1.5f);
                    if (gi == 0 && p.name == "Pelvis") e.GoreHit(p, p.transform.position + p.transform.forward * 0.1f, -fwd22 * 4f + side23 * 3f, 24f, true, false);
                    if (gi == 1 && p.IsHead) e.SlicePart(p, new Plane(new Vector3(0.15f, 1f, 0f).normalized, p.transform.position - Vector3.up * 0.1f), p.transform.position, Vector3.up * 1.5f + side23);
                    if (gi == 1 && p.name == "LowerLegR") e.SlicePart(p, new Plane(Vector3.up, p.transform.position + Vector3.up * 0.05f), p.transform.position, side23);
                }
                gi++;
            }
            if (pig != null) pig.SliceBy(new Plane((fwd22 + side23 * 0.3f).normalized, pig.transform.position + Vector3.up * 0.3f), pig.transform.position + Vector3.up * 0.3f, side23 * 1.2f);
            for (float t = 0; t < 0.9f; t += Time.deltaTime) { head.localPosition = headLocal + new Vector3(0f, 0.7f, -0.4f); head.rotation = Quaternion.LookRotation(gBase + Vector3.up * 0.5f - head.position); yield return null; }
            yield return Shot("23_gore.png", null);
            yield return new WaitForSeconds(3f);
            for (float t = 0; t < 0.2f; t += Time.deltaTime) { head.localPosition = headLocal + new Vector3(0f, 0.7f, -0.4f); head.rotation = Quaternion.LookRotation(gBase - head.position); yield return null; }
            yield return Shot("23b_gore_sang.png", null);
            // Gros plan sur les morceaux (tranches : peau, graisse, muscle, os)
            GameObject piece = null;
            foreach (var go in FindObjectsByType<Bleeder>(FindObjectsSortMode.None)) { if (go != null && go.transform.parent != null && go.transform.parent.GetComponent<Rigidbody>() != null && go.GetComponentInChildren<MeshRenderer>() != null) { piece = go.transform.parent.gameObject; break; } }
            if (piece != null)
            {
                for (float t = 0; t < 0.2f; t += Time.deltaTime) { head.position = piece.transform.position + new Vector3(0.35f, 0.45f, -0.35f); head.rotation = Quaternion.LookRotation(piece.transform.position - head.position); yield return null; }
                yield return Shot("23c_gore_tranche.png", null);
            }
            // Gros plans : on cache le corps et les mains du joueur
            var hiddenR = new List<Renderer>();
            foreach (var r in rig.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hiddenR.Add(r); }
            foreach (var ph in FindObjectsByType<PhysicsHand>(FindObjectsSortMode.None)) foreach (var r in ph.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hiddenR.Add(r); }
            foreach (var pa in FindObjectsByType<PlayerAvatar>(FindObjectsSortMode.None)) foreach (var r in pa.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hiddenR.Add(r); }
            // 23d) Anatomie en vraie géométrie : coupes nettes (cuisse, avant-bras, torse, tête), vues de face
            Sandbox.Instance.ClearSpawned(); rig.Respawn(); yield return null;
            {
                var aBase = rig.transform.position + fwd22 * 1.6f;
                Sandbox.Instance.SpawnCharacterAt(0, cwv.FeetAt(aBase, rig.transform.position.y, 3), Quaternion.LookRotation(side23).eulerAngles.y);
                yield return new WaitForSeconds(1.5f);
                RagdollEnemy av = null; foreach (var e in RagdollEnemy.All) if (e != null) av = e;
                if (av != null)
                {
                    av.Kill(); yield return new WaitForSeconds(3f); av.Freeze(120f);
                    foreach (var nm in new[] { "UpperLegL", "LowerArmR", "UpperArmL", "Head", "Chest", "Pelvis" })
                    {
                        RagdollPart pp = null; foreach (var p in av.GetComponentsInChildren<RagdollPart>()) if (p.name == nm && !p.Detached) pp = p;
                        if (pp == null) continue;
                        var axis = pp.transform.up; var c = pp.transform.position + (nm == "Head" ? pp.transform.up * 0.02f : Vector3.zero);
                        var anchor = pp.Joint != null ? pp.transform.TransformPoint(pp.Joint.anchor) : c - axis;
                        var toAnchor = (anchor - c).normalized;
                        if (nm == "Pelvis") toAnchor = axis; // le bassin garde le côté du torse
                        pp.NextCut = 0f;
                        bool ok = av.SlicePart(pp, new Plane(axis, c), c, Vector3.zero);
                        foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (rb != null && rb.name.EndsWith("(morceau)")) Destroy(rb.gameObject);
                        foreach (var d in av.GetComponentsInChildren<RagdollPart>()) if (d != null && d.Detached && d != pp) { d.Body.isKinematic = true; d.transform.position += Vector3.down * 60f; }
                        yield return null;
                        var cam23 = c - toAnchor * 0.3f + Vector3.up * 0.04f;
                        for (float t = 0; t < 0.15f; t += Time.deltaTime) { head.position = cam23; head.rotation = Quaternion.LookRotation(c - cam23); yield return null; }
                        Debug.Log("[Capture] coupe " + nm + " : " + ok);
                        yield return Shot("23d_coupe_" + nm + ".png", null);
                    }
                }
            }

            // 23e) Survie : jambes coupées, il rampe ; coups au visage (coquard, œil injecté de sang), hématomes
            Sandbox.Instance.ClearSpawned(); rig.Respawn(); yield return null;
            {
                RagdollEnemy.Peaceful = false;
                var zf = cwv.FeetAt(rig.transform.position + fwd22 * 4f, rig.transform.position.y, 3);
                Sandbox.Instance.SpawnCharacterAt(CharacterSpec.All.Count, zf, Quaternion.LookRotation(-fwd22).eulerAngles.y);
                Sandbox.Instance.SpawnCharacterAt(0, cwv.FeetAt(rig.transform.position + fwd22 * 2.6f + side23 * 1.6f, rig.transform.position.y, 3), Quaternion.LookRotation(-fwd22).eulerAngles.y);
                yield return new WaitForSeconds(1.5f);
                foreach (var e in new List<RagdollEnemy>(RagdollEnemy.All))
                {
                    if (e == null) continue;
                    foreach (var p in e.GetComponentsInChildren<RagdollPart>())
                        if (p.name == "LowerLegL" || p.name == "UpperLegR") { p.NextCut = 0f; e.SlicePart(p, new Plane(p.transform.up, p.transform.position), p.transform.position, -fwd22); }
                    Debug.Log("[Capture] après jambes coupées : vivant " + e.Alive + " rampe " + e.Crawling + " sang " + e.Blood.ToString("0"));
                }
                for (int k23 = 0; k23 < 3; k23++)
                {
                    yield return new WaitForSeconds(k23 == 0 ? 3f : 1.6f);
                    RagdollEnemy z = null; foreach (var e in RagdollEnemy.All) if (e != null) { z = e; break; }
                    var zc23 = z != null ? z.Center : zf;
                    for (float t = 0; t < 0.1f; t += Time.deltaTime) { head.position = zc23 + side23 * 1.6f + Vector3.up * 0.6f; head.rotation = Quaternion.LookRotation(zc23 - head.position); yield return null; }
                    foreach (var e in RagdollEnemy.All) if (e != null) Debug.Log("[Capture] rampe " + e.name + " vivant " + e.Alive + " rampe " + e.Crawling + " sang " + e.Blood.ToString("0"));
                    yield return Shot("23e_rampe_" + k23 + ".png", null);
                }
                Sandbox.Instance.ClearSpawned(); yield return null;
                var vf = cwv.FeetAt(rig.transform.position + fwd22 * 1.2f, rig.transform.position.y, 3);
                Sandbox.Instance.SpawnCharacterAt(0, vf, Quaternion.LookRotation(-fwd22).eulerAngles.y);
                yield return new WaitForSeconds(1.5f);
                RagdollEnemy fv = null; foreach (var e in RagdollEnemy.All) if (e != null) fv = e;
                if (fv != null)
                {
                    foreach (var p in fv.GetComponentsInChildren<RagdollPart>())
                    {
                        if (p.IsHead)
                        {
                            var eye = p.transform.TransformPoint(new Vector3(-0.072f, 0.035f, 0.18f));
                            fv.TakeHit(p, 9f, false, fwd22 * 0.5f, eye); fv.GoreHit(p, eye, fwd22 * 3f, 18f, false, false); fv.Face?.Injure(eye, 22f);
                            var cheek = p.transform.TransformPoint(new Vector3(0.1f, -0.04f, 0.16f));
                            fv.GoreHit(p, cheek, fwd22 * 3f, 24f, false, false);
                            var brow = p.transform.TransformPoint(new Vector3(0.07f, 0.09f, 0.17f));
                            fv.GoreHit(p, brow, fwd22 * 3f, 30f, false, false);
                        }
                        if (p.name == "UpperArmR") fv.GoreHit(p, p.transform.position + p.transform.forward * 0.07f, fwd22 * 4f, 28f, false, false);
                        if (p.name == "Chest") fv.GoreHit(p, p.transform.position + p.transform.forward * 0.13f, fwd22 * 4f, 22f, true, false);
                        if (p.name == "Pelvis") fv.GoreHit(p, p.transform.position + p.transform.forward * 0.11f, fwd22 * 4f, 12f, true, false, true);
                    }
                    fv.Freeze(30f);
                    yield return new WaitForSeconds(7f);
                    Debug.Log("[Capture] hématomes : " + FindObjectsByType<HematomaFx>(FindObjectsSortMode.None).Length + " ; vivant " + fv.Alive);
                    var hp = fv.Face != null ? fv.Face.NosePoint : fv.Center + Vector3.up * 0.4f;
                    for (float t = 0; t < 0.2f; t += Time.deltaTime) { head.position = hp + fv.Face.Forward * 0.5f + Vector3.up * 0.03f; head.rotation = Quaternion.LookRotation(hp - head.position); yield return null; }
                    yield return Shot("23f_visage_blesse.png", null);
                    for (float t = 0; t < 0.2f; t += Time.deltaTime) { head.position = fv.Center + fv.Face.Forward * 1.1f + Vector3.up * 0.1f; head.rotation = Quaternion.LookRotation(fv.Center - head.position); yield return null; }
                    yield return Shot("23g_blessures_corps.png", null);
                }
            }
            foreach (var r in hiddenR) if (r != null) r.enabled = true;
            Settings.Gore = false; Settings.Blood = false;

            // 23h) Personnages jouables : chacun vu de face (corps du joueur), puis tous en PNJ ; montre et sélecteurs
            Sandbox.Instance.ClearSpawned(); rig.Respawn(); yield return null;
            {
                var fw = rig.transform.forward; fw.y = 0f; fw.Normalize();
                var sd = Vector3.Cross(Vector3.up, fw);
                head.localPosition = headLocal; head.localRotation = Quaternion.identity;
                yield return null;
                var hp0 = head.position;
                for (int lk = 1; lk < Settings.LookNames.Length; lk++)
                {
                    Settings.PlayerLook = lk;
                    PlayerAvatar.SetHeadOverride(hp0, Quaternion.LookRotation(fw));
                    for (float t = 0; t < 0.5f; t += Time.deltaTime) { head.position = hp0 + fw * 1.9f - Vector3.up * 0.55f; head.rotation = Quaternion.LookRotation(hp0 - Vector3.up * 0.75f - head.position); yield return null; }
                    yield return Shot("23h_joueur_" + lk + ".png", null);
                    if (lk == 1)
                    {
                        for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp0 + sd * 1.9f - Vector3.up * 0.55f; head.rotation = Quaternion.LookRotation(hp0 - Vector3.up * 0.75f - head.position); yield return null; }
                        yield return Shot("23h_joueur_1_cote.png", null);
                    }
                }
                PlayerAvatar.ClearHeadOverride();
                for (float t = 0; t < 0.4f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(62f, 0f, 0f); yield return null; }
                yield return Shot("23h_vue_joueur.png", null);
                Settings.PlayerLook = 0;
                // Tous les personnages jouables en PNJ
                int n = 0;
                for (int xi = 0; xi < CharacterSpec.Extras.Count; xi++)
                {
                    if (CharacterSpec.Extras[xi].Model == null || !CharacterSpec.Extras[xi].Model.StartsWith("@")) continue;
                    var gp = hp0 + fw * 3.2f + sd * ((n - 2f) * 0.85f); n++;
                    Sandbox.Instance.SpawnCharacterAt(CharacterSpec.ExtraBase + xi, cwv.FeetAt(gp, rig.transform.position.y, 3), Quaternion.LookRotation(-fw).eulerAngles.y);
                }
                yield return new WaitForSeconds(2f);
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.localPosition = headLocal; head.rotation = Quaternion.LookRotation(hp0 + fw * 3.2f - Vector3.up * 0.6f - head.position); yield return null; }
                yield return Shot("23i_pnj_jouables.png", null);
                Sandbox.Instance.ClearSpawned(); yield return null;
                // Montre au poignet et sélecteurs « à la main »
                head.localPosition = headLocal; head.localRotation = Quaternion.identity; yield return null;
                var wrist = rig.LeftHand.transform.position;
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = wrist + (rig.Head.position - wrist).normalized * 0.001f + Vector3.up * 0.12f - fw * 0.22f; head.rotation = Quaternion.LookRotation(wrist - head.position); yield return null; }
                yield return Shot("23j_montre.png", null);

                head.localPosition = headLocal; head.localRotation = Quaternion.identity;
                yield return null;
            }

            // 24) Map « Salon » (modèle 3D importé) et PNJ extra « Girl »
            Settings.MapType = 3;
            VoxelWorld.Instance.Regenerate(); Sandbox.Instance.ClearSpawned(); rig.Respawn(); Sandbox.Instance.RebuildStart();
            yield return null; yield return null;
            { float tl = 0f; while (!WorldModel.Ready && tl < 300f) { tl += Time.unscaledDeltaTime; yield return null; } Debug.Log("[Capture] monde 3D prêt en " + tl.ToString("0.0") + " s (carte " + Settings.MapType + ")"); }
            for (float t = 0; t < 1f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(8f, 0f, 0f); yield return null; }
            yield return Shot("24_salon.png", null);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(8f, 180f, 0f); yield return null; }
            yield return Shot("24b_salon_arriere.png", null);
            var f24 = rig.transform.forward; f24.y = 0f; f24.Normalize();
            var s24 = Vector3.Cross(Vector3.up, f24);
            var g1 = rig.transform.position + f24 * 1.6f - s24 * 0.5f;
            var g2 = rig.transform.position + f24 * 1.6f + s24 * 0.5f;
            // Chaque PNJ extra, seul, en pied
            for (int xi = 0; xi < CharacterSpec.Extras.Count; xi++)
            {
                Sandbox.Instance.ClearSpawned();
                yield return null;
                var gp = rig.transform.position + f24 * 1.9f;
                Sandbox.Instance.SpawnCharacterAt(CharacterSpec.ExtraBase + xi, new Vector3(gp.x, rig.transform.position.y, gp.z), Quaternion.LookRotation(-f24).eulerAngles.y);
                yield return new WaitForSeconds(1.5f);
                foreach (var e in RagdollEnemy.All) if (e != null) { e.Face?.Show(Expression.Happy, 4f); e.Face?.Talk(4f); }
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.localPosition = headLocal + new Vector3(0f, 0.15f, 0f); head.rotation = Quaternion.LookRotation(gp + Vector3.up * 0.95f - head.position); yield return null; }
                yield return Shot("25_extra_" + xi + ".png", null);
            }
            Sandbox.Instance.ClearSpawned();
            yield return null;
            for (int xi = 0; xi < CharacterSpec.Extras.Count; xi++)
            {
                var gp = rig.transform.position + f24 * 1.6f + s24 * ((xi % 2 == 0 ? -1f : 1f) * 0.5f);
                if (CharacterSpec.Extras[xi].Underwear) Sandbox.Instance.SpawnCharacterAt(CharacterSpec.ExtraBase + xi, new Vector3(gp.x, rig.transform.position.y, gp.z), Quaternion.LookRotation(-f24).eulerAngles.y);
            }
            yield return new WaitForSeconds(2f);
            foreach (var e in RagdollEnemy.All) if (e != null) { e.Face?.Show(Expression.Happy, 6f); e.Face?.Talk(6f); }
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { head.localPosition = headLocal; head.localPosition = headLocal + new Vector3(0f, 0.2f, -0.6f); head.rotation = Quaternion.LookRotation(rig.transform.position + f24 * 2.2f + Vector3.up * 0.9f - head.position); yield return null; }
            yield return Shot("25_pnj_extra.png", null);
            RagdollEnemy gw = null;
            foreach (var e in RagdollEnemy.All) if (e != null && e.Spec != null && e.Spec.Underwear) gw = e;
            if (gw != null)
            {
                var hp = gw.Face != null ? gw.Face.NosePoint : gw.transform.position;
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp + f24 * -0.55f + Vector3.up * 0.05f; head.rotation = Quaternion.LookRotation(hp - head.position); yield return null; }
                yield return Shot("25b_visage_modele.png", null);
                Settings.Gore = true;
                foreach (var p in gw.GetComponentsInChildren<RagdollPart>())
                    if (p.name == "LowerArmR") gw.SlicePart(p, new Plane(new Vector3(0.1f, 1f, 0.2f).normalized, p.transform.position), p.transform.position, s24 * 1.2f);
                yield return new WaitForSeconds(1.2f);
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.localPosition = headLocal; head.rotation = Quaternion.LookRotation(rig.transform.position + f24 * 1.6f + Vector3.up * 0.8f - head.position); yield return null; }
                yield return Shot("25c_modele_gore.png", null);
                Settings.Gore = false;
            }
            // 28) Démarche des personnages importés : chacun marche sur un terrain plat, filmé de côté puis de face
            Settings.MapType = 0; int wtype = Settings.WorldType; Settings.WorldType = 1;
            VoxelWorld.Instance.Regenerate(); Sandbox.Instance.ClearSpawned(); rig.Respawn(); Sandbox.Instance.RebuildStart();
            yield return null; yield return null;
            var wv28 = VoxelWorld.Instance;
            var c28 = rig.transform.position + rig.transform.forward * 6f;
            for (int xi = 0; xi < CharacterSpec.Extras.Count; xi++)
            {
                Sandbox.Instance.ClearSpawned();
                yield return null;
                var a28 = new Vector3(c28.x - 6f, 0f, c28.z); a28 = wv28.FeetAt(a28, rig.transform.position.y, 3);
                var b28 = a28 + Vector3.right * 14f;
                RagdollEnemy.DebugGoal = b28;
                Sandbox.Instance.SpawnCharacterAt(CharacterSpec.ExtraBase + xi, a28, 90f);
                yield return new WaitForSeconds(1.2f);
                RagdollEnemy who = null; foreach (var e in RagdollEnemy.All) if (e != null) who = e;
                for (int k8 = 0; k8 < 8; k8++)
                {
                    for (float t = 0; t < 0.12f; t += Time.deltaTime)
                    {
                        var pc = who != null ? who.Center : a28;
                        head.position = new Vector3(pc.x, pc.y - 0.1f, pc.z - 3.4f);
                        head.rotation = Quaternion.LookRotation(new Vector3(pc.x, pc.y - 0.35f, pc.z) - head.position);
                        yield return null;
                    }
                    yield return Shot("28_marche_" + xi + "_" + k8 + ".png", null);
                }
                // De face : il vient vers la caméra
                if (who != null)
                {
                    var pc = who.Center;
                    for (float t = 0; t < 0.4f; t += Time.deltaTime)
                    {
                        pc = who.Center;
                        head.position = new Vector3(pc.x + 3.2f, pc.y + 0.05f, pc.z + 0.6f);
                        head.rotation = Quaternion.LookRotation(new Vector3(pc.x, pc.y - 0.3f, pc.z) - head.position);
                        yield return null;
                    }
                    yield return Shot("28_face_" + xi + ".png", null);
                }
            }
            // Gros plans à l'arrêt : de côté (corps entier), de trois quarts face, et les pieds
            for (int xi = 0; xi < CharacterSpec.Extras.Count; xi++)
            {
                Sandbox.Instance.ClearSpawned();
                yield return null;
                var a28 = wv28.FeetAt(new Vector3(c28.x, 0f, c28.z), rig.transform.position.y, 3);
                RagdollEnemy.DebugGoal = a28 + Vector3.right * 0.05f;
                Sandbox.Instance.SpawnCharacterAt(CharacterSpec.ExtraBase + xi, a28, 90f);
                yield return new WaitForSeconds(2f);
                RagdollEnemy who = null; foreach (var e in RagdollEnemy.All) if (e != null) who = e;
                if (who == null) continue;
                ModelRig.FootReport(who, "debout");
                var fwd = Quaternion.Euler(0f, who.RootYaw, 0f) * Vector3.forward;
                var side = Vector3.Cross(Vector3.up, fwd);
                var fp = a28;
                for (float t = 0; t < 0.2f; t += Time.deltaTime) { head.position = fp + Vector3.up * 0.95f - side * 2.3f; head.rotation = Quaternion.LookRotation(fp + Vector3.up * 0.85f - head.position); yield return null; }
                yield return Shot("28b_cote_" + xi + ".png", null);
                for (float t = 0; t < 0.2f; t += Time.deltaTime) { head.position = fp + Vector3.up * 1.1f + fwd * 1.9f - side * 1.1f; head.rotation = Quaternion.LookRotation(fp + Vector3.up * 0.9f - head.position); yield return null; }
                yield return Shot("28b_face_" + xi + ".png", null);
                for (float t = 0; t < 0.2f; t += Time.deltaTime) { head.position = fp + Vector3.up * 0.25f - side * 0.85f + fwd * 0.2f; head.rotation = Quaternion.LookRotation(fp + Vector3.up * 0.06f - head.position); yield return null; }
                yield return Shot("28b_pieds_" + xi + ".png", null);
            }
            RagdollEnemy.DebugGoal = null;
            Settings.WorldType = wtype;

            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        IEnumerator News(VRRig rig, Transform head, Vector3 headLocal, Action pose)
        {
            if (_only == "npc") { yield return NpcScenes(rig, head, headLocal, pose); yield break; }
            if (_only == "real") { yield return RealScenes(rig, head); yield break; }
            if (_only == "v26") { yield return V26Scenes(rig, head); yield break; }
            if (_only == "live") { yield return LiveScenes(rig, head, headLocal, pose); yield break; }
            if (_only == "v28") { yield return V28Scenes(rig, head, headLocal, pose); yield break; }
            if (_only.StartsWith("v29b")) { yield return V29bScenes(rig, head, headLocal, pose, _only.Substring(4)); yield break; }
            if (_only == "v29") { yield return V29Scenes(rig, head, headLocal, pose); yield break; }
            var w = VoxelWorld.Instance;
            var fw = rig.transform.forward; fw.y = 0f; fw.Normalize();
            var sd = Vector3.Cross(Vector3.up, fw);
            var hp = rig.transform.position + Vector3.up * 1.62f;
            foreach (var e in RagdollEnemy.All.ToArray()) if (e != null) Destroy(e.gameObject);

            Settings.TimeOfDay = 12f; Settings.Notify();
            // Terrain plat et dégagé autour du joueur (pour bien voir)
            {
                var c0 = VoxelWorld.ToBlock(rig.transform.position);
                int fy = w.SurfaceY(c0.x, c0.z);
                for (int x = -26; x <= 26; x++)
                    for (int z = -8; z <= 26; z++)
                    {
                        var q = c0 + new Vector3Int(x, 0, 0) + new Vector3Int(0, 0, 0);
                        int bx = c0.x + Mathf.RoundToInt(fw.x * z + sd.x * x), bz = c0.z + Mathf.RoundToInt(fw.z * z + sd.z * x);
                        if (!VoxelWorld.InBounds(bx, 1, bz)) continue;
                        for (int yy = fy - 3; yy < fy; yy++) w.Set(new Vector3Int(bx, yy, bz), Block.Grass);
                        for (int yy = fy; yy < fy + 30 && yy < VoxelWorld.Height; yy++) w.Set(new Vector3Int(bx, yy, bz), Block.Air);
                    }
                rig.TeleportTo(new Vector3(rig.transform.position.x, fy, rig.transform.position.z), Quaternion.LookRotation(fw));
                hp = rig.transform.position + Vector3.up * 1.62f;
            }
            yield return null;

            // Armes réalistes : armes blanches suspendues à la verticale, armes à feu de profil en dessous
            var made = new List<GameObject>();
            var bases = RealArms.Bases;
            int melee = 0, guns = 0;
            for (int i = 0; i < bases.Length; i++) { if (bases[i] >= ItemKind.Pistol && bases[i] <= ItemKind.Sniper) guns++; else melee++; }
            int mi = 0, gi = 0;
            for (int i = 0; i < bases.Length; i++)
            {
                bool gun = bases[i] >= ItemKind.Pistol && bases[i] <= ItemKind.Sniper;
                Vector3 pos; Quaternion rot;
                if (gun) { pos = hp + fw * 1.1f + sd * ((gi - (guns - 1) / 2f) * 0.75f) - Vector3.up * 0.55f; rot = Quaternion.LookRotation(sd, Vector3.up); gi++; }
                else { pos = hp + fw * 1.6f + sd * ((mi - (melee - 1) / 2f) * 0.3f) + Vector3.up * -0.25f; rot = Quaternion.LookRotation(Vector3.up, -fw); mi++; }
                var go = ItemFactory.Spawn(ItemFactory.FirstReal + i, pos, rot);
                go.GetComponent<Rigidbody>().isKinematic = true; made.Add(go);
            }
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { head.position = hp - fw * 1.1f + Vector3.up * 0.05f; head.rotation = Quaternion.LookRotation(fw * 2f - Vector3.up * 0.25f); yield return null; }
            yield return Shot("0a_armes_reelles.png", null);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp + fw * 0.55f - sd * 1.35f + Vector3.up * 0.0f; head.rotation = Quaternion.LookRotation(fw * 1.05f - Vector3.up * 0.12f); yield return null; }
            yield return Shot("0b_lames_gauche.png", null);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp + fw * 0.55f + sd * 1.35f + Vector3.up * 0.0f; head.rotation = Quaternion.LookRotation(fw * 1.05f - Vector3.up * 0.12f); yield return null; }
            yield return Shot("0c_lames_droite.png", null);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp + fw * 0.35f - sd * 1.0f - Vector3.up * 0.4f; head.rotation = Quaternion.LookRotation(fw * 0.75f - Vector3.up * 0.1f + sd * 0.4f); yield return null; }
            yield return Shot("0d_armes_a_feu.png", null);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp + fw * 0.35f + sd * 1.0f - Vector3.up * 0.4f; head.rotation = Quaternion.LookRotation(fw * 0.75f - Vector3.up * 0.1f - sd * 0.4f); yield return null; }
            yield return Shot("0d_armes_a_feu_2.png", null);
            foreach (var g in made) if (g != null) Destroy(g);
            yield return null;

            // Animaux terrestres alignés sur le terrain plat (laisser le temps de se poser)
            string[] land = { "Vache", "Cochon", "Mouton", "Poule", "Cheval", "Chèvre", "Chien", "Chat", "Lama", "Cerf", "Loup", "Ours brun", "Lion", "Tigre", "Girafe", "Kangourou", "Autruche", "Pingouin", "Crocodile", "Tortue" };
            var anims = new List<Animal>();
            for (int i = 0; i < land.Length; i++)
            {
                var spc = Sp(land[i]); if (spc == null) continue;
                var p = rig.transform.position + fw * (8f + (i % 2) * 4f) + sd * ((i / 2 - 4.5f) * 3.2f);
                var a = Animal.Spawn(spc, new Vector3(p.x, rig.transform.position.y + 0.05f, p.z));
                a.transform.rotation = Quaternion.LookRotation(sd);
                anims.Add(a);
            }
            for (float t = 0; t < 5f; t += Time.deltaTime) { head.position = hp - fw * 4f + Vector3.up * 2.2f; head.rotation = Quaternion.LookRotation(fw * 10f - Vector3.up * 3.2f); yield return null; }
            int tipped = 0;
            foreach (var a in anims)
            {
                if (a == null) continue;
                float tilt = Vector3.Angle(a.transform.up, Vector3.up);
                var rbA = a.GetComponent<Rigidbody>();
                Debug.Log("[Capture] animal " + a.Sp.Name + " incl " + tilt.ToString("0") + "° hauteur " + (a.transform.position.y - rig.transform.position.y).ToString("0.00") + " v " + (rbA != null ? rbA.linearVelocity.magnitude.ToString("0.0") : "-") + " contraintes " + (rbA != null ? rbA.constraints.ToString() : "-"));
                if (tilt > 30f) tipped++;
            }
            Debug.Log("[Capture] animaux couchés : " + tipped + " / " + anims.Count);
            yield return Shot("0e_animaux.png", null);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = rig.transform.position + fw * 10f - sd * 20f + Vector3.up * 1.2f; head.rotation = Quaternion.LookRotation(sd); yield return null; }
            yield return Shot("0f_animaux_profil.png", null);
            foreach (var a in anims) if (a != null) Destroy(a.gameObject);

            // Foule : dix zombies convergent vers le joueur (invincible) ; ils doivent s'éviter et ne pas tomber
            var crowd = new List<RagdollEnemy>();
            for (int i = 0; i < 10; i++)
            {
                var d = Quaternion.Euler(0, i * 36f, 0) * fw;
                var feet = w.FeetAt(rig.transform.position + d * (6f + (i % 3)), rig.transform.position.y, 3);
                crowd.Add(RagdollEnemy.Spawn(EnemyKind.Zombie, feet, Quaternion.LookRotation(-d).eulerAngles.y));
            }
            for (float t = 0; t < 9f; t += Time.deltaTime) { head.position = hp + Vector3.up * 3.5f - fw * 4.5f; head.rotation = Quaternion.LookRotation(fw * 4.5f - Vector3.up * 4.2f); yield return null; }
            int alive = 0; foreach (var e in crowd) if (e != null && e.Alive) alive++;
            Debug.Log("[Capture] foule : " + alive + " / " + crowd.Count + " vivants après 9 s");
            yield return Shot("0g_foule.png", null);
            foreach (var e in crowd) if (e != null) Destroy(e.gameObject);

            // Personnages importés en PNJ (nouveau rig) + hématomes collés à la peau
            {
                var npcs = new List<RagdollEnemy>();
                string[] who = { "Homme réaliste", "James", "Goku", "Spider-Man", "Homme anatomique" };
                for (int i = 0; i < who.Length; i++)
                {
                    int xi = CharacterSpec.Extras.FindIndex(c => c.Name == who[i]);
                    if (xi < 0) continue;
                    var feet = rig.transform.position + fw * 3f + sd * ((i - 2f) * 1.1f);
                    var e = RagdollEnemy.SpawnCharacter(CharacterSpec.Extras[xi], feet, Quaternion.LookRotation(-fw).eulerAngles.y);
                    if (e != null) npcs.Add(e);
                }
                yield return new WaitForSeconds(2.5f);
                bool gore0 = Settings.Gore, blood0 = Settings.Blood; Settings.Gore = true; Settings.Blood = true;
                foreach (var e in npcs)
                {
                    if (e == null) continue;
                    RagdollPart chest = null; float best = -1f;
                    foreach (var p in e.GetComponentsInChildren<RagdollPart>()) if (p.Body != null && !p.IsHead && p.Body.position.y > best && p.Body.position.y < e.transform.position.y + 1.45f * 1.1f) { best = p.Body.position.y; chest = p; }
                    RagdollPart headP = null; foreach (var p in e.GetComponentsInChildren<RagdollPart>()) if (p.IsHead) headP = p;
                    var bk = -fw;
                    if (chest != null) e.GoreHit(chest, chest.Body.position + fw * -0.12f, fw * 6f, 28f, false, false);
                    if (headP != null) e.GoreHit(headP, headP.Body.position - fw * 0.1f + sd * 0.04f, fw * 6f, 24f, false, false);
                }
                yield return new WaitForSeconds(5f);
                for (float t = 0; t < 0.4f; t += Time.deltaTime) { head.position = hp + fw * 0.6f; head.rotation = Quaternion.LookRotation(fw * 2.4f - Vector3.up * 0.55f); yield return null; }
                yield return Shot("0g2_pnj_importes.png", null);
                int ni = 0;
                foreach (var e in npcs)
                {
                    if (e == null || ni > 2) continue;
                    RagdollPart hd = null; foreach (var p in e.GetComponentsInChildren<RagdollPart>()) if (p.IsHead) hd = p;
                    if (hd == null) continue;
                    for (float t = 0; t < 0.25f; t += Time.deltaTime)
                    {
                        var c = hd.Body.position - Vector3.up * 0.35f;
                        var f = Quaternion.Euler(0, e.RootYaw, 0) * Vector3.forward;
                        head.position = c + f * 0.9f + Vector3.up * 0.15f; head.rotation = Quaternion.LookRotation(c - head.position); yield return null;
                    }
                    yield return Shot("0g3_hematomes_" + ni + ".png", null);
                    ni++;
                }
                foreach (var e in npcs) if (e != null) Destroy(e.gameObject);
                Settings.Gore = gore0; Settings.Blood = blood0;
                // Le joueur en « Homme réaliste »
                head.localPosition = headLocal; head.localRotation = Quaternion.identity; yield return null;
                var hp0 = head.position;
                Settings.PlayerLook = 6;
                PlayerAvatar.SetHeadOverride(hp0, Quaternion.LookRotation(fw));
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { head.position = hp0 + fw * 1.9f - Vector3.up * 0.5f; head.rotation = Quaternion.LookRotation(hp0 - Vector3.up * 0.75f - head.position); yield return null; }
                yield return Shot("0g4_joueur_realiste.png", null);
                PlayerAvatar.ClearHeadOverride();
                for (float t = 0; t < 0.4f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(50f, 0f, 0f); pose(); yield return null; }
                yield return Shot("0g5_mains_realistes.png", null);
                Settings.PlayerLook = 0;
            }

            // Montre : gros plan sur l'écran, puis le menu (chaque onglet)
            pose(); yield return null; yield return null;
            Transform scr = null;
            foreach (var t2 in rig.LeftHand.GetComponentsInChildren<Transform>(true)) if (t2.name == "Écran") scr = t2;
            if (scr == null && rig.LeftHand.Model != null) foreach (var t2 in rig.LeftHand.Model.GetComponentsInChildren<Transform>(true)) if (t2.name == "Écran") scr = t2;
            if (scr != null)
            {
                for (float t = 0; t < 0.4f; t += Time.deltaTime) { pose(); head.position = scr.position - scr.forward * 0.2f; head.rotation = Quaternion.LookRotation(scr.forward, scr.up); yield return null; }
                yield return Shot("0h_montre.png", null);
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { pose(); head.position = scr.position - scr.forward * 0.3f + scr.up * 0.15f + scr.right * 0.12f; head.rotation = Quaternion.LookRotation(scr.position - head.position, Vector3.up); yield return null; }
                yield return Shot("0h_montre_bras.png", null);
            }
            head.localPosition = headLocal; head.localRotation = Quaternion.Euler(20f, 0, 0); yield return null;
            int[,] tabs = { { 0, 0 }, { 1, 1 }, { 1, 3 }, { 2, 0 }, { 3, 1 }, { 4, 0 } };
            for (int k = 0; k < tabs.GetLength(0); k++)
            {
                head.localPosition = headLocal; head.localRotation = Quaternion.Euler(20f, 0, 0);
                if (k == 0) { UI.WatchMenu.ShowTab(0, 0); }
                else UI.WatchMenu.ShowTab(tabs[k, 0], tabs[k, 1]);
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { pose(); head.localPosition = headLocal; head.localRotation = Quaternion.Euler(24f, 0, 0); yield return null; }
                yield return Shot("0i_menu_montre_" + k + ".png", null);
            }
            UI.WatchMenu.Close();
            head.localPosition = headLocal; head.localRotation = Quaternion.identity;
            yield return null;

            // Nouvelle carte : Manhattan
            Settings.MapType = CityBuilder.Map;
            VoxelWorld.Instance.Regenerate(); Sandbox.Instance.ClearSpawned(); rig.Respawn();
            yield return null; yield return null; yield return new WaitForSeconds(1f);
            var cityP = rig.transform.position;
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { head.position = cityP + Vector3.up * 1.65f; head.rotation = Quaternion.Euler(-12f, 0f, 0f); yield return null; }
            yield return Shot("0j_manhattan_rue.png", null);
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { head.position = cityP + Vector3.up * 1.65f; head.rotation = Quaternion.Euler(-35f, 160f, 0f); yield return null; }
            yield return Shot("0j_manhattan_rue_arriere.png", null);
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { head.position = cityP + new Vector3(0, 70f, -10f); head.rotation = Quaternion.Euler(8f, 20f, 0f); yield return null; }
            yield return Shot("0k_manhattan_hauteur.png", null);
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { head.position = cityP + new Vector3(-120f, 260f, -260f); head.rotation = Quaternion.Euler(38f, 25f, 0f); yield return null; }
            yield return Shot("0l_manhattan_vue_aerienne.png", null);
            // Destruction : on fait sauter le pied du plus haut immeuble proche, il s'effondre
            if (CityBuilder.TallestNear(cityP + Vector3.forward * 60f, 90f, out var tb, out float th))
            {
                var camP = tb + new Vector3(-4f, 2.5f, -7f);
                for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = camP; head.rotation = Quaternion.LookRotation(tb + Vector3.up * Mathf.Min(th, 60f) * 0.6f + Vector3.forward * 6f - camP); yield return null; }
                yield return Shot("0m_avant_destruction.png", null);
                for (int k = 0; k < 7; k++) { Explosion.Detonate(tb + new Vector3((k - 3) * 4f, 4f, 1f), 7f, 2f); yield return null; }
                yield return new WaitForSeconds(0.15f);
                yield return Shot("0n_destruction_explosion.png", null);
                yield return new WaitForSeconds(2.5f);
                for (float t = 0; t < 0.2f; t += Time.deltaTime) { head.position = camP; head.rotation = Quaternion.LookRotation(tb + Vector3.up * Mathf.Min(th, 60f) * 0.5f + Vector3.forward * 6f - camP); yield return null; }
                yield return Shot("0o_effondrement.png", null);
                // Un coup de pouvoir dans une façade (trou net)
                for (int k = 0; k < 5; k++) Voxel.VoxelWorld.Instance.Blast(tb + new Vector3(10f, 30f + k * 3f, 0.5f), 3f);
                yield return new WaitForSeconds(1.5f);
                yield return Shot("0p_facade_trouee.png", null);
            }
            Settings.MapType = 0;
            VoxelWorld.Instance.Regenerate(); rig.Respawn(); Sandbox.Instance.RebuildStart();
            yield return null; yield return null;
            head.localPosition = headLocal; head.localRotation = Quaternion.identity;
        }

        /// <summary>PNJ réalistes (tenues, armes, camps) et armes blanches qui se plantent partout.</summary>
        IEnumerator NpcScenes(VRRig rig, Transform head, Vector3 headLocal, Action pose)
        {
            var w = VoxelWorld.Instance;
            var fw = rig.transform.forward; fw.y = 0f; fw.Normalize();
            var sd = Vector3.Cross(Vector3.up, fw);
            Settings.TimeOfDay = 12f; Settings.Notify();
            foreach (var e in RagdollEnemy.All.ToArray()) if (e != null) Destroy(e.gameObject);
            var c0 = VoxelWorld.ToBlock(rig.transform.position);
            int fy = w.SurfaceY(c0.x, c0.z);
            for (int x = -24; x <= 24; x++)
                for (int z = -10; z <= 30; z++)
                {
                    int bx = c0.x + Mathf.RoundToInt(fw.x * z + sd.x * x), bz = c0.z + Mathf.RoundToInt(fw.z * z + sd.z * x);
                    if (!VoxelWorld.InBounds(bx, 1, bz)) continue;
                    for (int yy = fy - 3; yy < fy; yy++) w.Set(new Vector3Int(bx, yy, bz), Block.Grass);
                    for (int yy = fy; yy < fy + 30 && yy < VoxelWorld.Height; yy++) w.Set(new Vector3Int(bx, yy, bz), Block.Air);
                }
            rig.TeleportTo(new Vector3(rig.transform.position.x, fy, rig.transform.position.z), Quaternion.LookRotation(fw));
            yield return null;
            var hp = rig.transform.position + Vector3.up * 1.62f;
            var real = new List<int>();
            for (int i = 0; i < CharacterSpec.Extras.Count; i++) if (CharacterSpec.Extras[i].Real) real.Add(i);

            // 1) Les huit personnes, chacune avec une tenue et une arme différentes (neutres : elles restent calmes)
            int[] weaponIdx = { 0, 3, 10, 13, 5, 4, 14, 2 };
            var crowd = new List<RagdollEnemy>();
            Player.NpcLoadout.Camp = 2;
            for (int i = 0; i < real.Count; i++)
            {
                Player.NpcLoadout.Outfit = i % Player.Outfits.All.Length;
                if (Player.Outfits.All[Player.NpcLoadout.Outfit].WomenOnly && !CharacterSpec.Extras[real[i]].Female) Player.NpcLoadout.Outfit = 3;
                Player.NpcLoadout.Weapon = weaponIdx[i % weaponIdx.Length];
                var feet = rig.transform.position + fw * 4.2f + sd * ((i - (real.Count - 1) / 2f) * 1.05f);
                var e = RagdollEnemy.SpawnCharacter(CharacterSpec.Extras[real[i]], feet, Quaternion.LookRotation(-fw).eulerAngles.y);
                if (e != null) crowd.Add(e);
                Debug.Log("[Capture] PNJ réaliste " + CharacterSpec.Extras[real[i]].Name + " : " + Player.NpcLoadout.OutfitName + ", " + Player.NpcLoadout.Weapons[Player.NpcLoadout.Weapon].name + (e != null ? "" : " — ÉCHEC"));
            }
            yield return new WaitForSeconds(2.5f);
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { head.position = hp - fw * 1.2f + Vector3.up * 0.1f; head.rotation = Quaternion.LookRotation(fw * 5.4f - Vector3.up * 0.7f); yield return null; }
            yield return Shot("1a_pnj_realistes.png", null);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp + fw * 2.2f - sd * 1.6f - Vector3.up * 0.1f; head.rotation = Quaternion.LookRotation(fw * 2f - Vector3.up * 0.25f + sd * 0.15f); yield return null; }
            yield return Shot("1b_pnj_gauche.png", null);
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp + fw * 2.2f + sd * 1.6f - Vector3.up * 0.1f; head.rotation = Quaternion.LookRotation(fw * 2f - Vector3.up * 0.25f - sd * 0.15f); yield return null; }
            yield return Shot("1c_pnj_droite.png", null);
            foreach (var e in crowd) if (e != null) Destroy(e.gameObject);
            yield return null;

            // 2) Fusillade : trois alliés armés de fusils contre des zombies
            Player.NpcLoadout.Camp = 1;
            var fighters = new List<RagdollEnemy>();
            int[] guns = { 13, 10, 14 };
            for (int i = 0; i < 3; i++)
            {
                Player.NpcLoadout.Outfit = i == 0 ? 3 : i == 1 ? 4 : 9;
                Player.NpcLoadout.Weapon = guns[i];
                var feet = rig.transform.position + fw * 3f + sd * ((i - 1) * 1.6f);
                var e = RagdollEnemy.SpawnCharacter(CharacterSpec.Extras[real[i * 2 % real.Count]], feet, Quaternion.LookRotation(fw).eulerAngles.y);
                if (e != null) fighters.Add(e);
            }
            var zombies = new List<RagdollEnemy>();
            for (int i = 0; i < 6; i++) zombies.Add(RagdollEnemy.Spawn(EnemyKind.Zombie, w.FeetAt(rig.transform.position + fw * (16f + (i % 2) * 2f) + sd * ((i - 2.5f) * 2f), rig.transform.position.y, 3), Quaternion.LookRotation(-fw).eulerAngles.y));
            for (int k = 0; k < 4; k++)
            {
                for (float t = 0; t < 1.2f; t += Time.deltaTime) { head.position = hp + fw * 1.2f - sd * 2.6f + Vector3.up * 0.3f; head.rotation = Quaternion.LookRotation(fw * 6f + sd * 2.2f - Vector3.up * 0.8f); yield return null; }
                yield return Shot("1d_fusillade_" + k + ".png", null);
            }
            int zdead = 0; foreach (var z in zombies) if (z == null || !z.Alive) zdead++;
            Debug.Log("[Capture] fusillade : " + zdead + " / " + zombies.Count + " zombies abattus");
            foreach (var e in fighters) if (e != null) Destroy(e.gameObject);
            foreach (var e in zombies) if (e != null) Destroy(e.gameObject);
            Player.NpcLoadout.Camp = 0; Player.NpcLoadout.Weapon = 0; Player.NpcLoadout.Outfit = -1;
            yield return null;

            // 3) Armes blanches qui se plantent : mur de planches, arbre (bûches), terre, et un mannequin
            var wallC = VoxelWorld.ToBlock(rig.transform.position + fw * 4f);
            for (int x = -3; x <= 3; x++) for (int y = 0; y < 3; y++) w.Set(new Vector3Int(wallC.x + Mathf.RoundToInt(sd.x * x), fy + y, wallC.z + Mathf.RoundToInt(sd.z * x)), Block.Planks);
            yield return null; yield return new WaitForFixedUpdate();
            var tests = new (ItemKind kind, Vector3 from, Vector3 dir, string what)[]
            {
                (ItemKind.RDagger, hp + fw * 2.4f - sd * 1.2f - Vector3.up * 0.4f, fw, "couteau → planches"),
                (ItemKind.RSword, hp + fw * 2.3f - sd * 0.2f - Vector3.up * 0.2f, fw, "épée → planches"),
                (ItemKind.RAxe, hp + fw * 2.6f + sd * 1.0f - Vector3.up * 0.5f, fw, "hache → planches (taille)"),
                (ItemKind.RThrowingKnife, hp + fw * 1.5f + sd * 2f - Vector3.up * 0.3f, (fw - Vector3.up * 0.6f).normalized, "couteau de lancer → sol"),
            };
            var items = new List<GameObject>();
            Impaler.Diag = true;
            foreach (var tst in tests)
            {
                bool chop = tst.kind == ItemKind.RAxe;
                // Pointe (axe +Z) ou tranchant (axe -Y) dans la direction du lancer
                var rot = chop ? Quaternion.LookRotation(Vector3.up, -tst.dir) : Quaternion.LookRotation(tst.dir, Vector3.up);
                var go = ItemFactory.Spawn(tst.kind, tst.from, rot);
                var rb = go.GetComponent<Rigidbody>();
                rb.linearVelocity = tst.dir * 9f; rb.angularVelocity = Vector3.zero;
                items.Add(go);
            }
            // Mannequin : un couteau dans la cuisse, une épée dans le ventre
            var dummy = RagdollEnemy.Spawn(EnemyKind.Dummy, rig.transform.position + fw * 2.5f - sd * 3.2f, Quaternion.LookRotation(-fw).eulerAngles.y);
            yield return new WaitForSeconds(0.4f);
            var dParts = dummy.GetComponentsInChildren<RagdollPart>();
            RagdollPart thigh = null, chest = null;
            foreach (var p in dParts) { float hy = p.Body.position.y - rig.transform.position.y; if (hy > 0.45f && hy < 0.85f && thigh == null) thigh = p; if (hy > 1.0f && hy < 1.35f) chest = p; }
            foreach (var (part, kind) in new[] { (thigh, ItemKind.RDagger), (chest, ItemKind.RKatana) })
            {
                if (part == null) continue;
                var tgt = part.Body.position;
                var from = tgt - sd * -1.2f + Vector3.up * 0.1f;
                var dir = (tgt - from).normalized;
                var go = ItemFactory.Spawn(kind, from - dir * (kind == ItemKind.RKatana ? 0.85f : 0.3f), Quaternion.LookRotation(dir, Vector3.up));
                go.GetComponent<Rigidbody>().linearVelocity = dir * 7f;
                items.Add(go);
            }
            yield return new WaitForSeconds(1.2f);
            foreach (var go in items)
            {
                var imp = go != null ? go.GetComponent<Impaler>() : null;
                Debug.Log("[Capture] " + (go != null ? go.name : "?") + " planté : " + (imp != null && imp.Stuck));
            }
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = hp + fw * 0.8f - sd * 0.6f + Vector3.up * 0.1f; head.rotation = Quaternion.LookRotation(fw * 3f - Vector3.up * 1.2f + sd * 0.2f); yield return null; }
            yield return Shot("1e_lames_plantees.png", null);
            var dc = chest != null ? chest.Body.position : rig.transform.position + fw * 2.5f - sd * 3.2f + Vector3.up * 1f;
            for (float t = 0; t < 0.3f; t += Time.deltaTime) { head.position = dc - sd * 1.6f - fw * 0.6f + Vector3.up * 0.2f; head.rotation = Quaternion.LookRotation(dc - Vector3.up * 0.3f - head.position); yield return null; }
            yield return Shot("1f_mannequin_transperce.png", null);
            head.localPosition = headLocal; head.localRotation = Quaternion.identity;
        }

        static Species Sp(string name) => Species.All.Find(s => s.Name == name);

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

        // ───────── v0.25 : graphismes réalistes, effondrements, eau ─────────
        IEnumerator RealScenes(VRRig rig, Transform head)
        {
            var w = VoxelWorld.Instance;
            VoxelWorld.CollapseDiag = true;
            foreach (var e in RagdollEnemy.All.ToArray()) if (e != null) Destroy(e.gameObject);
            Settings.TimeOfDay = 10f; Settings.Shadows = 1; Settings.Cinematic = true; Settings.Notify();
            var fw = rig.transform.forward; fw.y = 0f; fw.Normalize();
            var sd = Vector3.Cross(Vector3.up, fw);
            var origin = rig.transform.position;
            Action<Vector3, Vector3> look = (pos, target) => { head.position = pos; head.rotation = Quaternion.LookRotation(target - pos); };
            IEnumerator Hold(Vector3 pos, Vector3 target, float t)
            {
                for (float k = 0; k < t; k += Time.deltaTime) { look(pos, target); yield return null; }
            }

            // 1) Paysage (atlas HD, occlusion ambiante, rendu cinéma)
            yield return Hold(origin + Vector3.up * 9f - fw * 2f, origin + fw * 40f + Vector3.up * 2f, 1.2f);
            yield return Shot("r1_paysage.png", null);
            yield return Hold(origin + Vector3.up * 2.2f, origin + fw * 8f + sd * 2f, 0.4f);
            yield return Shot("r1b_sol_proche.png", null);
            Settings.Cinematic = false; Settings.Notify();
            yield return Hold(origin + Vector3.up * 9f - fw * 2f, origin + fw * 40f + Vector3.up * 2f, 0.4f);
            yield return Shot("r1c_sans_cinema.png", null);
            Settings.Cinematic = true; Settings.Notify();

            // Zone plate dégagée
            var c0 = VoxelWorld.ToBlock(origin);
            int fy = w.SurfaceY(c0.x, c0.z);
            Func<int, int, Vector3Int> at = (a, b) => new Vector3Int(c0.x + Mathf.RoundToInt(fw.x * b + sd.x * a), 0, c0.z + Mathf.RoundToInt(fw.z * b + sd.z * a));
            for (int a = -16; a <= 16; a++)
                for (int b = -4; b <= 26; b++)
                {
                    var q = at(a, b);
                    if (!VoxelWorld.InBounds(q.x, 1, q.z)) continue;
                    for (int yy = fy - 4; yy < fy; yy++) w.Set(new Vector3Int(q.x, yy, q.z), Block.Grass);
                    for (int yy = fy; yy < fy + 22 && yy < VoxelWorld.Height; yy++) w.Set(new Vector3Int(q.x, yy, q.z), Block.Air);
                }

            // 2) Coins de blocs (occlusion ambiante) : petit bâtiment en escalier
            for (int a = -3; a <= 3; a++)
                for (int b = 6; b <= 10; b++)
                    for (int h = 0; h < 4; h++)
                        if (h <= (3 - Mathf.Abs(a)) && (b - 6) <= 4 - h) w.Set(at(a, b) + Vector3Int.up * (fy + h), h == 0 ? Block.Cobble : h == 1 ? Block.Brick : Block.Planks);
            for (int i = 0; i < 6; i++) yield return null;
            var bc = new Vector3(at(0, 8).x + 0.5f, fy + 1f, at(0, 8).z + 0.5f);
            yield return Hold(bc - fw * 6f + sd * 4f + Vector3.up * 3f, bc, 0.6f);
            yield return Shot("r2_coins_ombres.png", null);
            for (int a = -3; a <= 3; a++) for (int b = 6; b <= 10; b++) for (int h = 0; h < 5; h++) w.Set(at(a, b) + Vector3Int.up * (fy + h), Block.Air);

            // 3) Effondrement : tour en T (pilier + plateau) et arbre coupé à la base
            var tb = at(-4, 12);
            for (int h = 0; h < 6; h++) w.Set(tb + Vector3Int.up * (fy + h), Block.Cobble);
            for (int dx = -1; dx <= 4; dx++) for (int dz = -1; dz <= 1; dz++) w.Set(tb + new Vector3Int(dx, fy + 6, dz), Block.Planks);   // plateau en porte-à-faux
            var tr = at(4, 12);
            for (int h = 0; h < 6; h++) w.Set(tr + Vector3Int.up * (fy + h), Block.Log);
            for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++) for (int dy = 4; dy <= 7; dy++)
                        if (Mathf.Abs(dx) + Mathf.Abs(dz) + Mathf.Max(0, dy - 6) * 2 <= 3 && !(dx == 0 && dz == 0 && dy < 6)) w.Set(tr + new Vector3Int(dx, fy + dy, dz), Block.Leaves);
            for (int i = 0; i < 8; i++) yield return null;
            var mid = (VoxelWorld.Center(tb) + VoxelWorld.Center(tr)) * 0.5f; mid.y = fy + 3f;
            var camP = mid - fw * 13f + Vector3.up * 2f;
            yield return Hold(camP, mid, 0.5f);
            yield return Shot("r3a_avant.png", null);
            w.Break(tb + Vector3Int.up * fy);
            w.Break(tr + Vector3Int.up * fy);
            for (float k = 0; k < 0.35f; k += Time.deltaTime) { look(camP, mid); yield return null; }
            yield return Shot("r3b_chute.png", null);
            for (float k = 0; k < 0.9f; k += Time.deltaTime) { look(camP, mid); yield return null; }
            yield return Shot("r3c_chute.png", null);
            for (float k = 0; k < 2.5f; k += Time.deltaTime) { look(camP, mid); yield return null; }
            yield return Shot("r3d_au_sol.png", null);
            Debug.Log("[Capture] Corps effondrés : " + FallingStructure.LiveBlocks + " blocs");

            // 4) Eau : bassin, objets et corps qui tombent dedans
            var pc = at(0, 20);
            for (int a = -4; a <= 4; a++)
                for (int b = -4; b <= 4; b++)
                {
                    var q = new Vector3Int(pc.x + a, 0, pc.z + b);
                    bool rim = Mathf.Abs(a) == 4 || Mathf.Abs(b) == 4;
                    for (int yy = fy - 3; yy < fy; yy++) w.Set(new Vector3Int(q.x, yy, q.z), rim ? Block.Cobble : Block.Water);
                }
            for (int i = 0; i < 8; i++) yield return null;
            var pool = new Vector3(pc.x + 0.5f, fy, pc.z + 0.5f);
            var dropped = new List<Rigidbody>();
            var pl = FallingStructure.Spawn(new List<Vector3Int> { Vector3Int.zero }, new List<Block> { Block.Planks }, Vector3.down * 2f, Random.insideUnitSphere, pool + new Vector3(-1.5f, 3f, -1f), Random.rotation)?.GetComponent<Rigidbody>(); if (pl != null) dropped.Add(pl);
            var st = FallingStructure.Spawn(new List<Vector3Int> { Vector3Int.zero }, new List<Block> { Block.Stone }, Vector3.down * 2f, Random.insideUnitSphere, pool + new Vector3(1.2f, 3.5f, 0.5f), Random.rotation)?.GetComponent<Rigidbody>(); if (st != null) dropped.Add(st);
            var crate = ItemFactory.Spawn(ItemKind.Barrel, pool + new Vector3(0.2f, 3f, -2f), Random.rotation);
            var cr = ItemFactory.Spawn(ItemKind.Crate, pool + new Vector3(-0.5f, 4f, 1.6f), Random.rotation);
            var npc = RagdollEnemy.Spawn(EnemyKind.Zombie, pool + new Vector3(1.8f, 2.5f, -1.5f), 0f);
            yield return new WaitForSeconds(0.2f);
            if (npc != null) npc.Kill();
            var poolCam = pool - fw * 7f + sd * 2f + Vector3.up * 3.2f;
            for (float k = 0; k < 0.5f; k += Time.deltaTime) { look(poolCam, pool); yield return null; }
            yield return Shot("r4a_plouf.png", null);
            for (float k = 0; k < 4f; k += Time.deltaTime) { look(poolCam, pool); yield return null; }
            yield return Shot("r4b_flotte.png", null);
            foreach (var go in new[] { crate, cr }) if (go != null) Debug.Log("[Capture] Eau : " + go.name + " y=" + go.transform.position.y.ToString("F2") + " (surface " + (fy - 0.12f) + ")");
            foreach (var rb in dropped) if (rb != null) Debug.Log("[Capture] Eau : " + rb.name + " y=" + rb.position.y.ToString("F2"));

            // 5) Explosion d'un mur : débris
            var wallC = at(0, 14);
            for (int a = -4; a <= 4; a++) for (int h = 0; h < 7; h++) w.Set(at(a, 14) + Vector3Int.up * (fy + h), h < 2 ? Block.Cobble : Block.Brick);
            for (int a = -1; a <= 1; a++) for (int h = 7; h < 9; h++) w.Set(at(a, 14) + Vector3Int.up * (fy + h), Block.Planks);
            for (int i = 0; i < 8; i++) yield return null;
            var wc = new Vector3(wallC.x + 0.5f, fy + 3f, wallC.z + 0.5f);
            var wcam = wc - fw * 9f + sd * 3f + Vector3.up * 1.5f;
            yield return Hold(wcam, wc, 0.3f);
            Explosion.Detonate(wc + Vector3.up * -1.5f - fw * 0.6f, 3.2f, 1f);
            for (float k = 0; k < 0.6f; k += Time.deltaTime) { look(wcam, wc); yield return null; }
            yield return Shot("r5a_explosion_mur.png", null);
            for (float k = 0; k < 2.5f; k += Time.deltaTime) { look(wcam, wc); yield return null; }
            yield return Shot("r5b_apres.png", null);

            // 6) Coucher de soleil
            Settings.TimeOfDay = 17.6f; Settings.Notify();
            yield return Hold(origin + Vector3.up * 6f, origin + fw * 30f + Vector3.up * 3f, 0.6f);
            yield return Shot("r6_coucher.png", null);
        }

        // ───────── v0.26 : eau réaliste, nage, réactions physiques ─────────
        IEnumerator V26Scenes(VRRig rig, Transform head)
        {
            var w = VoxelWorld.Instance;
            foreach (var e in RagdollEnemy.All.ToArray()) if (e != null) Destroy(e.gameObject);
            Settings.TimeOfDay = 11f; Settings.Notify();
            var fw = rig.transform.forward; fw.y = 0f; fw.Normalize();
            var sd = Vector3.Cross(Vector3.up, fw);
            var origin = rig.transform.position;
            Action<Vector3, Vector3> look = (pos, target) => { head.position = pos; head.rotation = Quaternion.LookRotation(target - pos); };
            IEnumerator Hold(Vector3 pos, Vector3 target, float t)
            {
                for (float k = 0; k < t; k += Time.deltaTime) { look(pos, target); yield return null; }
            }
            var c0 = VoxelWorld.ToBlock(origin);
            int fy = w.SurfaceY(c0.x, c0.z);
            origin.y = fy;
            Func<int, int, Vector3Int> at = (a, b) => new Vector3Int(c0.x + Mathf.RoundToInt(fw.x * b + sd.x * a), 0, c0.z + Mathf.RoundToInt(fw.z * b + sd.z * a));
            for (int a = -18; a <= 18; a++)
                for (int b = -4; b <= 30; b++)
                {
                    var q = at(a, b);
                    if (!VoxelWorld.InBounds(q.x, 1, q.z)) continue;
                    for (int yy = fy - 6; yy < fy; yy++) w.Set(new Vector3Int(q.x, yy, q.z), yy == fy - 1 ? Block.Grass : Block.Dirt);
                    for (int yy = fy; yy < fy + 20 && yy < VoxelWorld.Height; yy++) w.Set(new Vector3Int(q.x, yy, q.z), Block.Air);
                }
            // Grand bassin naturel : 14×10, 4 de profondeur, fond de sable, bords de pierre et d'herbe
            for (int a = -7; a <= 7; a++)
                for (int b = 8; b <= 18; b++)
                {
                    var q = at(a, b);
                    bool rim = Mathf.Abs(a) == 7 || b == 8 || b == 18;
                    for (int yy = fy - 5; yy < fy; yy++)
                        w.Set(new Vector3Int(q.x, yy, q.z), rim ? (yy == fy - 1 ? Block.Grass : Block.Stone) : yy == fy - 5 ? Block.Sand : Block.Water);
                }
            for (int i = 0; i < 12; i++) yield return null;
            var pool = new Vector3(at(0, 13).x + 0.5f, fy - 0.12f, at(0, 13).z + 0.5f);
            Debug.Log("[Capture] Eau : matériau " + Mats.Water().shader.name);

            yield return Hold(pool - fw * 9f + Vector3.up * 1.6f, pool + fw * 3f, 0.8f);
            yield return Shot("w1_eau_rasante.png", null);
            yield return Hold(pool - fw * 4f + sd * 3f + Vector3.up * 5f, pool, 0.4f);
            yield return Shot("w2_eau_dessus.png", null);
            yield return Hold(pool + Vector3.down * 2f - fw * 3f, pool + fw * 3f + Vector3.down * 1.5f, 0.5f);
            yield return Shot("w3_sous_l_eau.png", null);

            // PNJ poussé dans l'eau : il nage
            var swimmer = RagdollEnemy.SpawnCharacter(CharacterSpec.Extras[0], pool - fw * 2f + Vector3.down * 1.2f, Quaternion.LookRotation(fw).eulerAngles.y);
            var cow = Animal.Spawn(Sp("Vache"), Ground(pool - fw * 6f + sd * 3f + Vector3.up * 3f));
            yield return new WaitForSeconds(1.5f);
            if (cow != null) cow.GetComponent<Rigidbody>().AddForce(fw * 7f + Vector3.up * 3f, ForceMode.VelocityChange);
            var sc = pool - fw * 8f + sd * 5f + Vector3.up * 3.5f;
            for (float k = 0; k < 2f; k += Time.deltaTime) { look(sc, pool - fw * 2f); yield return null; }
            yield return Shot("w4_pnj_nage.png", null);
            for (float k = 0; k < 3f; k += Time.deltaTime) { look(sc, pool - fw * 1f); yield return null; }
            yield return Shot("w5_pnj_nage_2.png", null);
            if (swimmer != null) Debug.Log("[Capture] Nage PNJ : Swimming=" + swimmer.Swimming + " tête y=" + swimmer.HeadPosition.y.ToString("F2") + " surface " + pool.y.ToString("F2"));
            if (cow != null) Debug.Log("[Capture] Vache dans l'eau : y=" + cow.transform.position.y.ToString("F2"));

            // Le joueur nage avec les bras
            var L = XRInput.Left; var R = XRInput.Right;
            rig.TeleportTo(pool + Vector3.down * 3.2f - fw * 3f, Quaternion.LookRotation(fw));
            for (float k = 0; k < 0.3f; k += Time.deltaTime) { head.localPosition = new Vector3(0f, 1.62f, 0f); head.localRotation = Quaternion.identity; yield return null; }
            var p0 = rig.transform.position;
            Debug.Log("[Capture] Nage joueur : départ y=" + p0.y.ToString("F2") + " dans l'eau=" + rig.InWater);
            for (float k = 0; k < 1.6f; k += Time.deltaTime)
            {
                float ph = Mathf.Repeat(k, 0.8f) < 0.5f ? 1f : -0.3f;   // poussée puis retour lent
                head.localPosition = new Vector3(0f, 1.62f, 0f); head.localRotation = Quaternion.identity;
                L.Tracked = R.Tracked = true;
                L.Position = new Vector3(-0.3f, 1.0f, 0.3f); R.Position = new Vector3(0.3f, 1.0f, 0.3f);
                L.Velocity = R.Velocity = new Vector3(0f, -0.4f, -2.6f) * ph;
                yield return null;
            }
            L.Velocity = R.Velocity = Vector3.zero;
            var p1 = rig.transform.position;
            Debug.Log("[Capture] Nage joueur : déplacement " + Vector3.Dot(p1 - p0, fw).ToString("F2") + " m vers l'avant, " + (p1.y - p0.y).ToString("F2") + " m en hauteur");
            rig.TeleportTo(origin, Quaternion.LookRotation(fw));
            yield return new WaitForSeconds(0.3f);

            // Bousculade : il recule en moulinant des bras
            var bump = RagdollEnemy.SpawnCharacter(CharacterSpec.Extras[1], Ground(origin + fw * 4f - sd * 9f), Quaternion.LookRotation(-fw).eulerAngles.y);
            yield return new WaitForSeconds(1.8f);
            var bc = origin + fw * 4f - sd * 9f + Vector3.up * 1.2f;
            if (bump != null) bump.Push(fw * 140f);
            for (float k = 0; k < 0.35f; k += Time.deltaTime) { look(bc - fw * 3.5f - sd * 3f, bc); yield return null; }
            yield return Shot("n1_bouscule.png", null);
            for (float k = 0; k < 0.4f; k += Time.deltaTime) { look(bc - fw * 3.5f - sd * 3f, bc + fw); yield return null; }
            yield return Shot("n1b_bouscule.png", null);

            // Panique : explosion près de civils
            var civ = new List<RagdollEnemy>();
            for (int i = 0; i < 3; i++) civ.Add(RagdollEnemy.SpawnCharacter(CharacterSpec.Extras[4 + i], Ground(origin + fw * 6f + sd * (2f + i * 1.3f)), Quaternion.LookRotation(-fw).eulerAngles.y));
            yield return new WaitForSeconds(1.8f);
            Explosion.Detonate(origin + fw * 9f + sd * 3f + Vector3.up * 0.5f, 2f, 0.5f);
            var pc = origin + fw * 6f + sd * 3f + Vector3.up * 1f;
            for (float k = 0; k < 1.2f; k += Time.deltaTime) { look(pc - fw * 6f + sd * 2f + Vector3.up * 1.5f, pc); yield return null; }
            yield return Shot("n2_panique.png", null);
            int pan = 0; foreach (var e in civ) if (e != null && e.Panicking) pan++;
            Debug.Log("[Capture] Panique : " + pan + "/3 civils fuient");
            // Gros plan sur la peau (shader de peau)
            var model = RagdollEnemy.SpawnCharacter(CharacterSpec.Extras[1], Ground(origin - fw * 3f + sd * 2f), Quaternion.LookRotation(-fw).eulerAngles.y);
            yield return new WaitForSeconds(1.5f);
            if (model != null)
            {
                for (float k = 0; k < 0.6f; k += Time.deltaTime) { var hp2 = model.HeadPosition; look(hp2 - fw * 0.75f + sd * 0.25f + Vector3.up * 0.05f, hp2 - Vector3.up * 0.1f); yield return null; }
                yield return Shot("s1_peau.png", null);
            }

            // Mort d'un animal : il s'effondre et ses pattes s'agitent
            var pig = Animal.Spawn(Sp("Cochon"), Ground(origin + fw * 3f + sd * 1.5f));
            yield return new WaitForSeconds(1.5f);
            if (pig != null) pig.Hurt(999f, pig.transform.position + sd);
            var ac = origin + fw * 3f + sd * 1.5f + Vector3.up * 0.4f;
            for (float k = 0; k < 0.8f; k += Time.deltaTime) { look(ac - fw * 2.5f + Vector3.up * 1f, ac); yield return null; }
            yield return Shot("a1_mort_animal.png", null);

            // Pluie : ronds sur l'eau, sol mouillé et brillant
            Settings.Weather = 2; Settings.Notify();
            yield return Hold(pool - fw * 9f + Vector3.up * 2.2f, pool + fw * 2f, 4f);
            yield return Shot("w6_pluie_eau.png", null);
            yield return Hold(origin + Vector3.up * 1.7f - fw * 2f, origin + fw * 5f, 0.5f);
            yield return Shot("w7_pluie_sol.png", null);
            Settings.Weather = 0; Settings.Notify();
        }

        // ───────── v0.27 : mode Live TikTok ─────────
        IEnumerator LiveScenes(VRRig rig, Transform head, Vector3 headLocal, Action pose)
        {
            foreach (var e in RagdollEnemy.All.ToArray()) if (e != null) Destroy(e.gameObject);
            Settings.TimeOfDay = 11f; Settings.Weather = 0; Settings.Notify();
            Live.LiveRules.Cfg = Live.LiveRules.Defaults(); Live.LiveRules.ApplyDisplay();
            var names = new[] { "Lucie_88", "MaxLeGamer", "Inès", "tom.vr", "SarahB", "Nico_Fr", "Jade", "Kevin59" };
            var comments = new[] { "salut Seb !", "!zombie", "trop stylé le jeu", "!vache", "c'est quoi ce jeu ?", "!boom", "GG", "!saut" };
            for (int i = 0; i < 8; i++) Live.LiveLink.Inject(new Live.LiveMsg { t = "chat", n = names[i], u = names[i], m = comments[i] });
            Live.LiveLink.Inject(new Live.LiveMsg { t = "gift", n = "SarahB", u = "sarahb", g = "Rose", c = 5, d = 1 });
            Live.LiveLink.Inject(new Live.LiveMsg { t = "follow", n = "Jade", u = "jade" });
            Live.LiveLink.Inject(new Live.LiveMsg { t = "like", n = "Kevin59", u = "k", c = 250, total = 250 });
            yield return new WaitForSeconds(2.5f);
            // Fil au-dessus de la montre
            pose(); yield return null; yield return null;
            var wd = WristDisplay.Instance;
            if (wd != null && wd.Screen != null)
            {
                for (float t = 0; t < 0.6f; t += Time.deltaTime)
                {
                    pose();
                    var sc = wd.Screen;
                    var c = sc.position + sc.up * 0.08f;
                    head.position = c - sc.forward * 0.32f + Vector3.up * 0.05f;
                    head.rotation = Quaternion.LookRotation(c - head.position, Vector3.up);
                    yield return null;
                }
                yield return Shot("l1_fil_montre.png", null);
            }
            // Pseudos au-dessus des zombies, alerte « merci »
            head.localPosition = headLocal; head.localRotation = Quaternion.Euler(8f, 0, 0);
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(6f, 0, 0); yield return null; }
            yield return Shot("l2_zombies_pseudos.png", null);
            // Fil devant les yeux
            Live.LiveRules.Cfg.feedMode = 1; Live.LiveRules.ApplyDisplay();
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(4f, 0, 0); yield return null; }
            yield return Shot("l3_fil_devant_yeux.png", null);
            Live.LiveRules.Cfg.feedMode = 0; Live.LiveRules.ApplyDisplay();
            // Onglet Live : Fil, Règles, éditeur, Affichage, Tests
            int[] subs = { 0, 1, -1, 2, 3 };
            for (int k = 0; k < subs.Length; k++)
            {
                if (subs[k] >= 0) UI.WatchMenu.ShowTab(5, subs[k]); else UI.WatchMenu.ShowRuleEditor(0);
                for (float t = 0; t < 0.4f; t += Time.deltaTime) { pose(); head.localPosition = headLocal; head.localRotation = Quaternion.Euler(24f, 0, 0); yield return null; }
                yield return Shot("l4_live_" + k + ".png", null);
            }
            UI.WatchMenu.Close();
            // Actions spectaculaires
            var acts = new[] { Live.LiveAct.Meteores, Live.LiveAct.Foudre, Live.LiveAct.FeuArtifice, Live.LiveAct.Boss, Live.LiveAct.PluieArmes, Live.LiveAct.Tour };
            for (int k = 0; k < acts.Length; k++)
            {
                Live.LiveActions.Test(acts[k], "", acts[k] == Live.LiveAct.Boss || acts[k] == Live.LiveAct.Tour ? 1 : 6, 1.5f);
                float wait = acts[k] == Live.LiveAct.Meteores ? 2.6f : acts[k] == Live.LiveAct.PluieArmes ? 1.6f : 1.1f;
                for (float t = 0; t < wait; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(k == 2 ? -25f : 2f, 0, 0); yield return null; }
                yield return Shot("l5_action_" + k + "_" + acts[k] + ".png", null);
            }
            Debug.Log("[Capture] Live : actions exécutées " + Live.LiveActions.Done + ", lignes du fil " + Live.LiveFeed.Lines.Count + ", statut lien : " + Live.LiveLink.Status);
            head.localPosition = headLocal; head.localRotation = Quaternion.identity;
        }

        // ───────── v0.28 : bac à sable Live, Panthéon, familiers, panneau, 50 interactions ─────────
        IEnumerator V28Scenes(VRRig rig, Transform head, Vector3 headLocal, Action pose)
        {
            Settings.TimeOfDay = 15.5f; Settings.Weather = 0; Settings.Notify();
            Settings.MapType = VoxelWorld.SandboxMap;
            VoxelWorld.Instance.Regenerate(); Sandbox.Instance.ClearSpawned(); rig.Respawn(); Sandbox.Instance.RebuildStart();
            Live.LiveRules.Cfg = Live.LiveRules.Defaults(); Live.LiveRules.ApplyDisplay();
            yield return new WaitForSeconds(1f);
            // donateurs fictifs (photos générées) pour remplir le Panthéon
            var names = new[] { "Lucie_88", "MaxLeGamer", "Inès", "tom.vr", "SarahB", "Nico_Fr", "Jade", "Kevin59", "Mila", "Yanis", "Chloé", "Ethan", "Zoé", "Rayan", "Léa" };
            for (int i = 0; i < names.Length; i++)
            {
                var v = new Live.Viewer(names[i], "id_" + i, "");
                Live.LivePantheon.Credit(v, (15 - i) * (15 - i) * 40, 15 - i);
                Live.LiveLink.Inject(new Live.LiveMsg { t = "chat", n = names[i], u = "id_" + i, m = "salut !" });
                Live.LiveLink.Inject(new Live.LiveMsg { t = "like", n = names[i], u = "id_" + i, c = 30 * (i + 1) });
            }
            yield return new WaitForSeconds(1.5f);
            var w = VoxelWorld.Instance;
            int cx = VoxelWorld.SizeX / 2, cz = VoxelWorld.SizeZ / 2;
            // Vue d'ensemble de la map
            for (float t = 0; t < 1.6f; t += Time.deltaTime) { head.position = new Vector3(cx - 40f, 62f, -10f); head.rotation = Quaternion.LookRotation(new Vector3(cx, 20f, cz) - head.position); yield return null; }
            yield return Shot("m1_bac_a_sable_vue.png", null);
            for (float t = 0; t < 0.8f; t += Time.deltaTime) { head.position = new Vector3(cx + 50f, 48f, VoxelWorld.SizeZ + 20f); head.rotation = Quaternion.LookRotation(new Vector3(cx, 20f, cz) - head.position); yield return null; }
            yield return Shot("m2_bac_a_sable_vue2.png", null);
            // Panthéon
            var temple = GameObject.Find("Temple");
            if (temple != null)
            {
                var tt = temple.transform;
                // on se place devant l'entrée (le corps aussi, pour ne pas buter dans les colonnes)
                rig.TeleportTo(tt.position - tt.forward * 13f, Quaternion.LookRotation(tt.forward));
                yield return new WaitForSeconds(0.4f);
                var front = tt.position - tt.forward * 18f + Vector3.up * 3.4f;
                for (float t = 0; t < 2.5f; t += Time.deltaTime) { head.position = front; head.rotation = Quaternion.LookRotation(tt.position + Vector3.up * 3f - front); yield return null; }
                yield return Shot("p1_pantheon_facade.png", null);
                var door = tt.position - tt.forward * 9f + Vector3.up * 2.2f;
                for (float t = 0; t < 0.8f; t += Time.deltaTime) { head.position = door; head.rotation = Quaternion.LookRotation(tt.position + tt.forward * 1.3f + Vector3.up * 2.4f - door); yield return null; }
                yield return Shot("p2_pantheon_podium.png", null);
                var wallView = tt.position - tt.forward * 7.5f + Vector3.up * 3.4f;
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { head.position = wallView; head.rotation = Quaternion.LookRotation(tt.position + tt.forward * 6f + Vector3.up * 3.8f - wallView); yield return null; }
                yield return Shot("p3_mur_des_legendes.png", null);
                var side = tt.position - tt.forward * 15f - tt.right * 14f + Vector3.up * 2.5f;
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { head.position = side; head.rotation = Quaternion.LookRotation(tt.position - tt.right * 11f - tt.forward * 2f + Vector3.up * 1.6f - side); yield return null; }
                yield return Shot("p4_allee_honneur.png", null);
                var top = tt.position - tt.forward * 30f + Vector3.up * 14f;
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { head.position = top; head.rotation = Quaternion.LookRotation(tt.position + Vector3.up * 2f - top); yield return null; }
                yield return Shot("p5_pantheon_ensemble.png", null);
                Debug.Log("[Capture] Panthéon à " + tt.position + " ; légendes : " + Live.LivePantheon.Legends.Count + " ; statut n°1 : " + Live.LivePantheon.TitleOf("id_0"));
            }
            else Debug.Log("[Capture] Panthéon introuvable !");
            // retour au point d'apparition
            rig.Respawn();
            yield return new WaitForSeconds(0.5f);
            // Panneau des cadeaux (sur le côté, pour garder la vue dégagée ensuite)
            Live.LiveBoard.PlaceInFront();
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.identity; yield return null; }
            yield return Shot("b1_panneau_cadeaux.png", null);
            // Familiers : 6 abonnés
            for (int i = 0; i < 6; i++) Live.LiveLink.Inject(new Live.LiveMsg { t = "follow", n = names[i], u = "id_" + i });
            Live.LiveRules.Cfg.rules.ForEach(r => { if (r.trig == Live.LiveTrigger.Abonnement) r.cooldown = 0f; });
            yield return new WaitForSeconds(3f);
            for (float t = 0; t < 0.6f; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(30f, 0f, 0f); yield return null; }
            yield return Shot("f1_familiers.png", null);
            Debug.Log("[Capture] Familiers : " + Live.LivePets.All.Count + " adoptés, " + Live.LivePets.ActiveCount + " présents");
            // Onglets de la montre
            int[] subs = { 2, 3, 4, 1 };
            for (int k = 0; k < subs.Length; k++)
            {
                UI.WatchMenu.ShowTab(5, subs[k]);
                for (float t = 0; t < 0.4f; t += Time.deltaTime) { pose(); head.localPosition = headLocal; head.localRotation = Quaternion.Euler(24f, 0, 0); yield return null; }
                yield return Shot("w_live_" + subs[k] + ".png", null);
            }
            UI.WatchMenu.ShowRuleEditor(0);
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { pose(); head.localPosition = headLocal; head.localRotation = Quaternion.Euler(24f, 0, 0); yield return null; }
            yield return Shot("w_live_editeur.png", null);
            UI.WatchMenu.Close();
            Live.LiveRules.Cfg.boardShow = false;
            // Quelques nouvelles interactions
            var acts = new[] { Live.LiveAct.Tornade, Live.LiveAct.TrouNoir, Live.LiveAct.BombeNucleaire, Live.LiveAct.Fete, Live.LiveAct.PhotoGeante, Live.LiveAct.Invasion, Live.LiveAct.PluieOr, Live.LiveAct.Maison };
            for (int k = 0; k < acts.Length; k++)
            {
                Live.LiveActions.Test(acts[k], "", acts[k] == Live.LiveAct.Invasion ? 12 : 6, 1f);
                float wait = acts[k] == Live.LiveAct.BombeNucleaire ? 3.5f : acts[k] == Live.LiveAct.TrouNoir ? 4f : 2f;
                for (float t = 0; t < wait; t += Time.deltaTime) { head.localPosition = headLocal; head.localRotation = Quaternion.Euler(acts[k] == Live.LiveAct.BombeNucleaire ? -8f : 4f, 0, 0); yield return null; }
                yield return Shot("a_" + k + "_" + acts[k] + ".png", null);
                Live.LiveActions.Test(Live.LiveAct.ToutNormal);
            }
            Debug.Log("[Capture] v28 : actions " + Live.LiveActions.Done);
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
