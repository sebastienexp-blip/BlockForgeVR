using System.Collections;
using BlockForge.Cosmos;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Vérifications v0.29, partie e : temples anciens (extérieur, descente à pied, gardien, tirs renvoyés, coffre).</summary>
    public sealed partial class CaptureDirector
    {
        IEnumerator PartE(VoxelWorld w)
        {
            var L = XRInput.Left; var R = XRInput.Right; L.Sim = R.Sim = true; L.Position = _hl + new Vector3(-0.22f, -0.55f, 0.3f); R.Position = _hl + new Vector3(0.22f, -0.55f, 0.3f); Powers.Clear(); Settings.Invincible = false; int hearts0 = PlayerPrefs.GetInt("bf_hearts", 0);
            yield return LoadMapNow(VoxelWorld.SandboxMap); var m0 = w.SpawnPoint(); for (int i = 0; i < 25; i++) { w.Set(new Vector3Int(Mathf.FloorToInt(m0.x), Mathf.FloorToInt(m0.y) + 3, Mathf.FloorToInt(m0.z) + 4), i % 2 == 0 ? Block.Glow : Block.Air); yield return null; yield return null; } Debug.Log("[Test] reconstruction d'un morceau de monde : " + VoxelWorld.RebuildMs.ToString("0.0") + " ms");
            // ── Lumière des blocs : lampadaires la nuit, pièce fermée éclairée par trois blocs, grotte
            yield return LoadMapNow(VoxelWorld.SandboxMap); Settings.TimeOfDay = 22.5f; var b0 = w.SpawnPoint(); yield return Snap("l1_lampadaires.png", b0 + new Vector3(0, 1.65f, 0), b0 + new Vector3(0.3f, 1.9f, 10f), 1.5f); yield return Snap("l2_lampadaires_haut.png", b0 + new Vector3(-16f, 9f, -6f), b0 + new Vector3(6f, 0.5f, 16f), 0.8f);
            int rx = Mathf.FloorToInt(b0.x) - 5, ry = Mathf.FloorToInt(b0.y), rz = Mathf.FloorToInt(b0.z) + 9; var wallB = Blocks.Find("Briques de pierre"); for (int a = 0; a <= 10; a++) for (int y = -1; y <= 5; y++) for (int c = 0; c <= 10; c++) { bool sh = a == 0 || a == 10 || y == -1 || y == 5 || c == 0 || c == 10; w.Set(rx + a, ry + y, rz + c, sh && !(c == 0 && (a == 5 || a == 4) && y >= 0 && y < 3) ? wallB : Block.Air); }
            w.Set(rx + 1, ry + 1, rz + 9, Block.Glow); w.Set(rx + 9, ry + 2, rz + 9, Blocks.Find("Bloc d'énergie")); w.Set(rx + 9, ry, rz + 4, Blocks.Find("Magma")); w.Set(rx + 1, ry + 3, rz + 3, Blocks.Find("Bloc d'améthyste")); w.Set(rx + 5, ry, rz + 7, wallB); w.Set(rx + 5, ry + 1, rz + 7, wallB);
            yield return new WaitForSeconds(1f); var room = new Vector3(rx + 5.2f, ry + 1.65f, rz + 1.6f); yield return Snap("l3_piece_nuit.png", room, room + new Vector3(0.1f, -0.1f, 5f), 1f); Settings.TimeOfDay = 13f; yield return Snap("l4_piece_jour.png", room, room + new Vector3(0.1f, -0.1f, 5f), 1f); yield return Snap("l5_entree_jour.png", room + new Vector3(-0.2f, 0.2f, -5.5f), room + new Vector3(0.1f, -0.2f, 5f), 0.8f);
            // ── Manhattan : rue de jour et de nuit, circulation
            yield return LoadMapNow(CityBuilder.Map); for (float q = 0; q < 60f && !WorldModel.Ready; q += Time.deltaTime) yield return null; yield return new WaitForSeconds(1.5f); var cs = w.SpawnPoint(); var cv = new Vector3(cs.x - 24.5f, cs.y + 1.65f, cs.z - 8f); Settings.TimeOfDay = 15f;
            yield return Snap("c1_rue_jour.png", cv, cv + new Vector3(-3.5f, 0.6f, 20f), 1.5f); yield return Snap("c2_vitrines_jour.png", cv + new Vector3(0, 0, -24f), cv + new Vector3(8f, 0.8f, -40f), 1f); yield return Snap("c3_place.png", cs + new Vector3(-14f, 1.65f, 2f), cs + new Vector3(20f, 3f, 14f), 0.8f);
            var car = CityCar.Nearest(cs); if (car != null) { var fw = car.transform.forward; _rig.TeleportTo(new Vector3(car.transform.position.x, cs.y, car.transform.position.z) + fw * 26f); for (float q = 0; q < 5f; q += Time.deltaTime) { Look(car.transform.position + Vector3.up * 0.6f - _rig.Head.position); yield return null; } float gap = (car.transform.position - _rig.transform.position).magnitude; Check("Voiture : s'arrête devant le joueur", car.Speed < 1f && gap > 2.4f && gap < 14f, "vitesse " + car.Speed.ToString("0.0") + ", distance " + gap.ToString("0.0") + " m"); yield return Shot("c4_voiture.png", null); }
            Settings.TimeOfDay = 22.5f; yield return Snap("c5_rue_nuit.png", cv, cv + new Vector3(-3.5f, 0.9f, 20f), 1.8f); yield return Snap("c6_vitrines_nuit.png", cv + new Vector3(0, 0, -24f), cv + new Vector3(8f, 1.6f, -40f), 1f); yield return Snap("c7_toits_nuit.png", cs + new Vector3(-60f, 70f, -90f), cs + new Vector3(20f, 35f, 60f), 1.2f); yield return Snap("c8_ville_haut_nuit.png", cs + new Vector3(-20f, 230f, -260f), cs + new Vector3(0f, 20f, 60f), 1f); Explosion.Detonate(cs + new Vector3(-31f, 1f, 30f), 0.1f, 0.1f);
            yield return LoadMapNow(0); int ok = 0, total = 0; bool fought = false; int wrecks = 0;
            for (int i = 1; i < StarSystem.Current.Planets.Count; i++)
            {
                var p = StarSystem.Current.Planets[i]; if (p.Type == PlanetType.Gazeuse) continue;
                for (int k = 0; k < 3; k++) { Settings.PlanetIndex = i; Settings.SiteX = 640 * i + k * 300; Settings.SiteZ = 320 * i; yield return w.TravelTo(p, Settings.SiteX, Settings.SiteZ); total++; if (VoxelWorld.Temple.Ok) { ok++; if (k > 0 && fought) break; if (AncientTemple.Exists) break; } }
                Debug.Log("[Test] temple sur " + p.Name + " (" + p.TypeName + ") : " + VoxelWorld.Temple.Ok + " existe=" + AncientTemple.Exists + " | " + VoxelWorld.Temple.C); 
                if (Wreck.Exists && wrecks < 3)
                {
                    wrecks++; Settings.TimeOfDay = 10.5f; var wp = Wreck.Position; var out_ = (Wreck.Hatch - wp); out_.y = 0; out_ = out_.normalized; yield return Snap("t" + i + "w_epave.png", wp + out_ * 8f + Vector3.up * 5f + Vector3.Cross(out_, Vector3.up) * 4f, wp + Vector3.up * 0.8f, 2.2f);
                    if (wrecks == 1) { int c0 = Credits.Value; _rig.TeleportTo(Wreck.Hatch + out_ * 1.2f + Vector3.up * 0.2f); Look(-out_ + Vector3.down * 0.3f); yield return new WaitForSeconds(1.2f); yield return Press(R); yield return new WaitForSeconds(0.9f); Check("Épave fouillée", Wreck.Looted && Credits.Value > c0, "+" + (Credits.Value - c0)); yield return Shot("t" + i + "w2_journal.png", null); }
                }
                if (!AncientTemple.Exists) continue;
                Settings.TimeOfDay = 10.5f; var s = VoxelWorld.Temple; Vector3 P(float a, float y, float b) => s.Pos(a, s.C.y + y, b);
                yield return Snap("t" + i + "a_" + p.Type + ".png", P(9f, 4.6f, -19f), P(0, 4.6f, 0), 1.2f); if (fought) { yield return Snap("t" + i + "b_salle.png", P(3.6f, 2.6f - VoxelWorldStairs, 11.6f), P(-1f, 1.5f - VoxelWorldStairs, 24f), 1.2f); continue; }
                yield return Snap("t" + i + "a2_entree.png", P(0, 2.75f, -15.5f), P(0, 3.6f, 0), 1f); yield return Snap("t" + i + "a3_escalier.png", P(0, 2.7f, -2.4f), P(0, -4f, 7f), 1.2f);
                // descente à pied, de l'entrée à la salle
                _rig.TeleportTo(P(0, 1.1f, -11.5f), s.Rot); yield return new WaitForSeconds(0.4f); L.SimStick = Vector2.up; float t0 = Time.time; while (Time.time - t0 < 25f) { var q = Quaternion.Inverse(s.Rot) * (_rig.Head.position - P(0, 0, 0)); if (q.z > 13.5f) break; Look(s.Rot * Vector3.forward); yield return null; } L.SimStick = Vector2.zero;
                var e = Quaternion.Inverse(s.Rot) * (_rig.transform.position - P(0, 0, 0)); Check("Temple : descente à pied jusqu'à la salle", e.z > 12f && e.y < -7f, "profondeur " + e.z.ToString("0.0") + ", hauteur " + e.y.ToString("0.0") + ", " + (Time.time - t0).ToString("0") + " s"); yield return new WaitForSeconds(0.4f);
                Check("Gardien éveillé", AncientTemple.Boss != null && AncientTemple.Boss.Body != null, "");
                if (AncientTemple.Boss != null)
                {
                    fought = true; var b = AncientTemple.Boss; for (float q = 0; q < 1.2f; q += Time.deltaTime) { Look(b.Body.Center + Vector3.up * 0.4f - _rig.Head.position); yield return null; } yield return Shot("t" + i + "c_gardien.png", null);
                    bool ring = false, shot = false; float hp0 = _rig.Health; for (float q = 0; q < 26f && !(ring && shot); q += Time.deltaTime) { _rig.Heal(); if (b == null || b.Body == null) break; Look(b.Body.Center + Vector3.up * 0.2f - _rig.Head.position); var rg = GameObject.Find("Cercle d'impact"); if (rg != null && !ring && rg.transform.localScale.x > 4.5f) { ring = true; yield return Shot("t" + i + "d_cercle.png", null); } var bo = GameObject.Find("Tir ennemi"); if (bo != null && !shot && (bo.transform.position - _rig.Head.position).magnitude < 5f) { shot = true; yield return Shot("t" + i + "e_tir.png", null); } yield return null; }
                    Check("Gardien : frappe au sol et salve vues", ring && shot, "cercle " + ring + ", tir " + shot);
                    // tir renvoyé d'un geste de la main
                    Bolt.ClearAll(); int pr = Bolt.Parried; float bh = b.Body.Health; R.Velocity = new Vector3(0, 0, 2.5f); var rh = _rig.RightHand.transform.position; Bolt.Fire(rh + (b.Body.Center - rh).normalized * 2.5f, (rh - b.Body.Center).normalized * 11f, Color.red, b.Body); for (int shot2 = 0; shot2 < 4; shot2++) { for (float q = 0; q < 1.2f; q += Time.deltaTime) { Look(b.Body != null ? b.Body.Center - _rig.Head.position : Vector3.forward); yield return null; } if (shot2 == 3 || b.Body == null) break; rh = _rig.RightHand.transform.position; Bolt.Fire(rh + (b.Body.Center - rh).normalized * 2.5f, (rh - b.Body.Center).normalized * 11f, Color.red, b.Body); } R.Velocity = Vector3.zero; Check("Tir renvoyé au gardien", Bolt.Parried > pr, "renvoyés " + (Bolt.Parried - pr) + " sur 4, vie " + bh.ToString("0") + " → " + b.Body.Health.ToString("0"));
                    b.Body.SetHealth(5f); yield return null; b.Body.Kill(); yield return new WaitForSeconds(0.25f); yield return Shot("t" + i + "f_victoire.png", null); yield return new WaitForSeconds(1f); int cr = Credits.Value; _rig.TeleportTo(AncientTemple.Chest - s.Rot * Vector3.forward * 2.05f - Vector3.up * 0.9f, s.Rot); Look(AncientTemple.Chest + Vector3.up * 0.3f - _rig.Head.position); yield return new WaitForSeconds(0.8f); yield return Shot("t" + i + "g_coffre.png", null); yield return Press(R); for (float q = 0; q < 1.4f; q += Time.deltaTime) { Look(AncientTemple.Chest + Vector3.up * 0.3f - _rig.Head.position); yield return null; } yield return Shot("t" + i + "h_tresor.png", null);
                    Check("Coffre ouvert, cœur ancien gagné", AncientTemple.Opened && Credits.Value > cr && VRRig.MaxHealth > 100f, "+" + (Credits.Value - cr) + " ◆, vie max " + VRRig.MaxHealth);
                }
                yield return Snap("t" + i + "b_salle.png", P(3.6f, 2.6f - VoxelWorldStairs, 11.6f), P(-1f, 1.5f - VoxelWorldStairs, 24f), 1.2f);
            }
            Check("Temples présents sur la plupart des sites", ok * 2 >= total, ok + " / " + total); PlayerPrefs.SetInt("bf_hearts", hearts0); Settings.Invincible = true;
        }
        const float VoxelWorldStairs = 11f;
    }
}
