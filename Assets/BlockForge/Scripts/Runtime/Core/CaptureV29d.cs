using System.Collections;
using BlockForge.Cosmos;
using BlockForge.Enemies;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Vérifications v0.29, partie d : tour visuel de tout ce qui existait déjà (maps, personnages, animaux, mains, armes).</summary>
    public sealed partial class CaptureDirector
    {
        IEnumerator PartD(VoxelWorld w)
        {
            foreach (int map in new[] { 0, 1, 2, 4, 5 })
            {
                yield return LoadMapNow(map); for (float q = 0; q < 90f && !WorldModel.Ready; q += Time.deltaTime) yield return null;
                Settings.TimeOfDay = map == 1 ? 16.2f : 10.5f; Settings.Weather = 0; var s = w.SpawnPoint(); var e = s + Vector3.up * 1.62f; var f = w.SpawnForward;
                yield return Snap("m" + map + "a.png", e, e + f + Vector3.up * 0.06f, 1.6f);
                yield return Snap("m" + map + "b.png", e, e + Quaternion.Euler(0, 125f, 0) * f + Vector3.up * 0.06f, 0.8f);
                yield return Snap("m" + map + "c.png", s + new Vector3(-38f, map == 2 ? 60f : 34f, -42f), s + new Vector3(10f, map == 2 ? 30f : 0f, 14f), 0.8f);
                if (map == 0 || map == 4) { Settings.TimeOfDay = 20.8f; yield return Snap("m" + map + "d_nuit.png", e, e + Quaternion.Euler(0, 40f, 0) * f + Vector3.up * 0.1f, 1.2f); }
            }
            // ── Personnages et animaux de près
            yield return LoadMapNow(VoxelWorld.SandboxMap); Settings.TimeOfDay = 10f; var sp = w.SpawnPoint(); Sandbox.Instance.ClearSpawned(); yield return null;
            int n = Mathf.Min(10, CharacterSpec.All.Count); for (int i = 0; i < n; i++) { var p = sp + new Vector3((i - (n - 1) / 2f) * 1.25f, 0.05f, 5.2f); RagdollEnemy.SpawnCharacter(CharacterSpec.All[i], p, 180f); }
            yield return Snap("n1_personnages.png", sp + Vector3.up * 1.6f, sp + new Vector3(0, 1.1f, 5f), 1.5f); yield return Snap("n2_personnages_pres.png", sp + new Vector3(-3.2f, 1.6f, 2.9f), sp + new Vector3(-3.4f, 1.25f, 5.2f), 0.6f);
            foreach (var x in RagdollEnemy.All.ToArray()) if (x != null) Destroy(x.gameObject); yield return null;
            int k = 0; foreach (var nm in new[] { "Vache", "Cheval", "Loup", "Éléphant", "Girafe", "Lion", "Mouton", "Perroquet" }) { int ix = Species.All.FindIndex(q => q.Name == nm); if (ix < 0) { Debug.Log("[Test] espèce absente : " + nm); continue; } Animal.Spawn(ix, sp + new Vector3(-9f + k * 2.7f, 0.3f, 7.5f + (k % 2) * 3.5f)); k++; }
            yield return Snap("n3_animaux.png", sp + Vector3.up * 1.7f, sp + new Vector3(0, 0.9f, 8f), 1.2f); yield return Snap("n4_animal_pres.png", sp + new Vector3(-7.6f, 1.3f, 4.6f), sp + new Vector3(-9f, 0.8f, 7.5f), 0.5f);
            // ── Herbe de près, orage, neige
            yield return Snap("n5_herbe.png", sp + new Vector3(3f, 0.55f, -2f), sp + new Vector3(4.5f, 0.1f, 1.5f), 0.8f); Settings.TimeOfDay = 18.1f; yield return Snap("n6_contre_jour.png", sp + Vector3.up * 1.2f, sp + Vector3.up * 1.2f + new Vector3(0.88f, -0.05f, 0.4f), 1f);
            Settings.Weather = 3; yield return Snap("n7_orage.png", sp + Vector3.up * 1.6f, sp + new Vector3(0.3f, 1.8f, 3f), 8f); Settings.Weather = 0;
            Debug.Log("[Capture] parties d terminées, palier de fluidité " + PerfGuard.Level);
        }
    }
}
