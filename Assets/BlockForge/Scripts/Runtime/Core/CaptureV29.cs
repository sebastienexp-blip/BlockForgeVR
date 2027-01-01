using System;
using System.Collections;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    public sealed partial class CaptureDirector
    {
        IEnumerator Hold(Transform head, Vector3 headLocal, float pitch, float secs, Action pose = null)
        {
            for (float t = 0; t < secs; t += Time.deltaTime) { pose?.Invoke(); head.localPosition = headLocal; head.localRotation = Quaternion.Euler(pitch, 0f, 0f); yield return null; }
        }

        IEnumerator V29Scenes(VRRig rig, Transform head, Vector3 headLocal, Action pose)
        {
            Settings.TimeOfDay = 14f; Settings.Weather = 0; Settings.Wildlife = true; Settings.Notify();
            Settings.MapType = VoxelWorld.SandboxMap;
            VoxelWorld.Instance.Regenerate(); Sandbox.Instance.ClearSpawned(); rig.Respawn(); Sandbox.Instance.RebuildStart();
            Live.LiveRules.Cfg = Live.LiveRules.Defaults(); Live.LiveRules.Cfg.boardShow = false; Live.LiveRules.ApplyDisplay();
            yield return new WaitForSeconds(1.5f);
            var fw = rig.Head.forward; fw.y = 0f; fw.Normalize();
            var sd = Vector3.Cross(Vector3.up, fw);
            var basePos = rig.transform.position;

            // 1. Gadgets et poissons posés devant
            var kinds = new[] { ItemKind.Grapple, ItemKind.FishingRod, ItemKind.Boomerang, ItemKind.FireworkLauncher, ItemKind.Cod, ItemKind.Salmon, ItemKind.TropicalFish, ItemKind.Pufferfish };
            for (int i = 0; i < kinds.Length; i++)
            {
                var p = basePos + fw * (1.3f + (i / 4) * 0.6f) + sd * ((i % 4) - 1.5f) * 0.5f + Vector3.up * 0.4f;
                var go = ItemFactory.Spawn(kinds[i], p, Quaternion.LookRotation(sd));
                var rb = go.GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true;
                var ff = go.GetComponent<FishFlop>(); if (ff != null) Destroy(ff);
            }
            yield return Hold(head, headLocal, 42f, 1.2f);
            yield return Shot("g1_gadgets_poissons.png", null);

            // 2. Oiseaux dans le ciel
            Wildlife.ForceFlock(rig.Head.position + fw * 30f + Vector3.up * 14f - sd * 12f, sd);
            yield return Hold(head, headLocal, -22f, 2.5f);
            yield return Shot("w1_oiseaux.png", null);
            // 3. Papillons dans l'herbe
            yield return Hold(head, headLocal, 30f, 2.5f);
            yield return Shot("w2_papillons.png", null);

            // 4. Vote du chat + objectif de pièces
            Live.LiveRules.Cfg.goalCoins = 1000;
            Live.LiveEvents.StartVote();
            var names = new[] { "Lucie_88", "MaxLeGamer", "Inès", "tom.vr", "SarahB", "Nico_Fr", "Jade", "Kevin59", "Mila", "Yanis", "Chloé" };
            for (int i = 0; i < names.Length; i++)
            {
                Live.LiveLink.Inject(new Live.LiveMsg { t = "chat", n = names[i], u = "v" + i, m = (i % 3 == 0 ? "2" : i % 3 == 1 ? "!1" : "2") });
                if (i < 5) Live.LiveLink.Inject(new Live.LiveMsg { t = "gift", n = names[i], u = "v" + i, g = "Doughnut", c = 2, d = 30 });
            }
            yield return Hold(head, headLocal, -6f, 1.5f);
            yield return Shot("v1_vote_objectif.png", null);
            Live.LiveEvents.StopVote();

            // 5. Boss avec barre de vie
            Live.LiveActions.Test(Live.LiveAct.Boss, "", 1, 1f);
            yield return Hold(head, headLocal, -4f, 2.5f);
            foreach (var e in Enemies.RagdollEnemy.All) if (e != null && e.Alive) e.TakeDamage(e.Health * 0.4f, null, false);
            yield return Hold(head, headLocal, -4f, 0.8f);
            yield return Shot("v2_boss_barre.png", null);
            foreach (var e in Enemies.RagdollEnemy.All.ToArray()) if (e != null) Destroy(e.gameObject);
            Live.LiveRules.Cfg.goalCoins = 0;

            // 6. Succès débloqué + onglet de la montre
            Achievements.Add("peche");
            yield return Hold(head, headLocal, 0f, 1.2f);
            yield return Shot("s1_succes_banniere.png", null);
            UI.WatchMenu.ShowTab(6, 3);
            yield return Hold(head, headLocal, 24f, 0.5f, pose);
            yield return Shot("s2_montre_succes.png", null);
            UI.WatchMenu.ShowTab(5, 8);
            yield return Hold(head, headLocal, 24f, 0.5f, pose);
            yield return Shot("s3_montre_evenements.png", null);
            UI.WatchMenu.ShowTab(1, 5);
            yield return Hold(head, headLocal, 24f, 0.5f, pose);
            yield return Shot("s4_montre_gadgets.png", null);
            UI.WatchMenu.Close();

            // 7. Trampolines, bouquet final
            Live.LiveActions.Test(Live.LiveAct.Trampolines, "", 2, 1f);
            yield return Hold(head, headLocal, 25f, 1.5f);
            yield return Shot("t1_trampolines.png", null);
            Live.LiveActions.Test(Live.LiveAct.BouquetFinal, "", 3, 1f);
            yield return Hold(head, headLocal, -30f, 2.2f);
            yield return Shot("t2_bouquet_final.png", null);

            // 8. Nuit : lucioles et aurore boréale
            Settings.TimeOfDay = 23f; Settings.Notify();
            Live.LiveActions.Test(Live.LiveAct.Aurore, "", 1, 1f);
            yield return Hold(head, headLocal, 20f, 3f);
            yield return Shot("n1_lucioles.png", null);
            yield return Hold(head, headLocal, -35f, 4f);
            yield return Shot("n2_aurore.png", null);
            Debug.Log("[Capture] v29 : succès " + Achievements.DoneCount + " ; actions " + Live.LiveActions.Done);
        }
    }
}
