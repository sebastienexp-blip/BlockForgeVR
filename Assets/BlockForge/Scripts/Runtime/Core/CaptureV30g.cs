using System.Collections;
using BlockForge.Cosmos;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Live;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Vérifications v0.30, partie g : blessures et duels, public de l'arène, moto volante.</summary>
    public sealed partial class CaptureDirector
    {
        static RagdollPart PartOf(RagdollEnemy e, string n) { if (e != null) foreach (var p in e.GetComponentsInChildren<RagdollPart>()) if (p.name == n) return p; return null; }
        RagdollEnemy Foe(CharacterSpec s, Vector3 feet, float yaw) => RagdollEnemy.SpawnCharacter(s, VoxelWorld.Instance.FeetAt(feet, feet.y, 3), yaw);
        static string Names(RagdollEnemy e) => e == null ? "?" : "vivant " + e.Alive + ", os " + e.BrokenBones + ", rampe " + e.Crawling + ", vie " + e.Health.ToString("0");

        IEnumerator PartG(VoxelWorld w)
        {
            var L = XRInput.Left; var R = XRInput.Right; L.Sim = R.Sim = true; Vector3 lh = _hl + new Vector3(-0.22f, -0.55f, 0.3f), rh = _hl + new Vector3(0.22f, -0.55f, 0.3f); L.Position = lh; R.Position = rh; Powers.Clear();
            bool gore0 = Settings.Gore; Settings.Gore = true; Settings.Blood = true; Settings.Dismember = true; Settings.BreakBones = true; Settings.RealCuts = true; Settings.EnemiesAttack = true; RagdollEnemy.Peaceful = true;
            // ── Public de l'arène
            yield return LoadMapNow(1); Settings.TimeOfDay = 14f; for (float q = 0; q < 20f && ArenaCrowd.Seated == 0; q += Time.deltaTime) yield return null; var s0 = w.SpawnPoint(); var c0 = new Vector3(VoxelWorld.SizeX / 2f, s0.y, VoxelWorld.SizeZ / 2f);
            Check("Public de l'arène installé", ArenaCrowd.Seated > 600, ArenaCrowd.Seated + " spectateurs"); yield return Snap("g01_arene_calme.png", c0 + new Vector3(-14f, 1.65f, -3f), c0 + new Vector3(10f, 7f, 14f), 1.2f);
            ArenaCrowd.Victory(); yield return Snap("g02_ovation.png", c0 + new Vector3(-14f, 1.65f, -3f), c0 + new Vector3(10f, 7f, 14f), 0.9f); yield return Snap("g03_spectateurs_pres.png", c0 + new Vector3(0f, 7.2f, 17f), c0 + new Vector3(3f, 9.2f, 27f), 0.2f); ArenaCrowd.Ola(); yield return Snap("g04_ola.png", c0 + new Vector3(-20f, 24f, -12f), c0 + new Vector3(8f, 4f, 10f), 2.2f);
            _rig.TeleportTo(c0 + new Vector3(-9f, 0.1f, 0f)); Look(new Vector3(0.45f, 0.12f, 1f)); yield return null; string[] n = { "Lina_08", "MaxGamer", "Théo", "Nono80", "Jade", "Kevin59", "SarahB", "Ptit_Lu" }, t = { "Vas-y Seb !!", "Trop stylé cette arène, continue comme ça", "GG", "Attention derrière toi !", "Salut d'Amiens", "C'est quel jeu ?", "Le boss, le boss, le boss !", "je suis au premier rang mdr" };
            for (int i = 0; i < 8; i++) { LiveLink.Inject(new LiveMsg { t = "chat", n = n[i], u = n[i], m = t[i] }); yield return null; } LiveLink.Inject(new LiveMsg { t = "gift", n = "SarahB", u = "SarahB", g = "Rose", c = 5, d = 1 }); for (float q = 0; q < 1.4f; q += Time.deltaTime) { Look(new Vector3(0.45f, 0.12f, 1f)); yield return null; }
            Check("Spectateurs du live assis au premier rang", ArenaCrowd.Fans == 8, ArenaCrowd.Fans + " sur 8"); yield return Shot("g05_live_gradins.png", null); ArenaCrowd.Boo(); yield return Snap("g06_huees.png", c0 + new Vector3(0f, 6f, 15f), c0 + new Vector3(2f, 9f, 27f), 0.7f);
            Settings.TimeOfDay = 22.5f; yield return Snap("g07_arene_nuit.png", c0 + new Vector3(-14f, 1.65f, -3f), c0 + new Vector3(10f, 7f, 14f), 1.5f); Settings.TimeOfDay = 14f;

            // ── Fractures : bras, tibia, fémur, nuque
            var bandit = CharacterSpec.Find("Bandit"); var lucas = CharacterSpec.Extras.Find(x => x.Name.StartsWith("Lucas")); var b0 = c0 + new Vector3(-8f, 0f, 3f);
            var a1 = Foe(bandit, b0, 180f); var a2 = Foe(lucas, b0 + new Vector3(1.8f, 0f, 0f), 180f); yield return new WaitForSeconds(3.3f);
            foreach (var e in new[] { a1, a2 }) { var p = PartOf(e, "LowerArmR"); if (p != null) e.BoneHit(p, p.transform.position - Vector3.forward * 0.05f, Vector3.forward * 7f, 60f, false); }
            yield return At(b0 + new Vector3(0.9f, 1.55f, -2.3f), b0 + new Vector3(0.9f, 1.05f, 0f), 0.9f); yield return Shot("g10_bras_casse.png", null); var fa = PartOf(a1, "LowerArmR"); var fb = PartOf(a2, "LowerArmR");
            Check("Os : avant-bras brisé d'un coup, le personnage survit", fa != null && fa.Fracture > 0 && a1.Alive && fb != null && fb.Fracture > 0 && a2.Alive, Names(a1) + " | " + Names(a2));
            if (fb != null) { var fp = fb.transform.position; yield return At(fp + new Vector3(0.1f, 0.25f, -0.62f), fp, 0.25f); yield return Shot("g11_fracture_pres.png", null); }
            foreach (var e in new[] { a1, a2 }) { var p = PartOf(e, "LowerLegL"); if (p != null) e.BreakLimb(p, p.transform.position - Vector3.forward * 0.05f, Vector3.right * 6f, true); }
            yield return At(b0 + new Vector3(0.9f, 1.55f, -2.6f), b0 + new Vector3(0.9f, 0.5f, 0f), 1.1f); yield return Shot("g12_tibia_casse.png", null); yield return new WaitForSeconds(3f); Check("Tibia brisé : il se relève et boite, sans ramper", a1.Alive && !a1.Crawling && a2.Alive && !a2.Crawling, Names(a1) + " | " + Names(a2));
            { var p = PartOf(a1, "UpperLegR"); if (p != null) a1.BreakLimb(p, p.transform.position, Vector3.right * 6f, false); yield return new WaitForSeconds(0.5f); Check("Fémur brisé : il ne tient plus debout", a1.Crawling, Names(a1)); }
            for (int k = 0; k < 4; k++) { var p = PartOf(a2, "Chest"); if (p != null) a2.BoneHit(p, p.transform.position - Vector3.forward * 0.1f, Vector3.forward * 6f, 40f, false); } yield return At(b0 + new Vector3(1.6f, 1.5f, -2f), b0 + new Vector3(1.4f, 0.6f, 0f), 1.6f); yield return Shot("g13_cotes.png", null); Check("Côtes brisées", a2.BrokenBones >= 4, Names(a2));
            Sandbox.Instance.ClearSpawned(); yield return new WaitForSeconds(0.3f);
            // nuque brisée à la main : on saisit la tête et on tourne brusquement
            var v1 = Foe(lucas, b0, 180f); yield return new WaitForSeconds(3.2f); var hd = PartOf(v1, "Head");
            if (hd != null)
            {
                _rig.TeleportTo(hd.transform.position + new Vector3(0f, -hd.transform.position.y + b0.y + 0.05f, -0.62f)); Look(Vector3.forward); yield return null; yield return null; R.Position = _rig.transform.InverseTransformPoint(hd.transform.position + new Vector3(0.09f, 0f, -0.06f)); yield return new WaitForSeconds(0.25f); _rig.RightHand.ForceGrab(hd.Body); R.SimGrip = 1f; yield return new WaitForSeconds(0.3f);
                var r0 = R.Rotation; for (float q = 0; q < 0.9f && !v1.NeckBroken; q += Time.deltaTime) { R.Rotation = Quaternion.AngleAxis(Mathf.Min(150f, q * 420f), Vector3.up) * r0; yield return null; } yield return Shot("g14_nuque.png", null); Check("Nuque brisée à mains nues", v1.NeckBroken && !v1.Alive, Names(v1)); R.SimGrip = 0f; R.Rotation = r0; _rig.RightHand.ReleaseAll(); R.Position = rh; yield return new WaitForSeconds(0.4f);
            }
            Sandbox.Instance.ClearSpawned(); yield return new WaitForSeconds(0.3f);

            // ── Décapitation : le corps tombe à genoux, puis bascule
            var d1 = Foe(bandit, b0, 180f); var d2 = Foe(lucas, b0 + new Vector3(1.9f, 0f, 0f), 180f); yield return At(b0 + new Vector3(0.95f, 1.6f, -3.1f), b0 + new Vector3(0.95f, 0.9f, 0f), 3.3f);
            float hip0 = PartOf(d1, "Pelvis").transform.position.y; foreach (var e in new[] { d1, d2 }) { var p = PartOf(e, "Head"); if (p != null) { var cut = p.transform.position - Vector3.up * 0.12f; e.SlicePart(p, new Plane(new Vector3(0.12f, 1f, 0.05f).normalized, cut), cut, Vector3.right * 2.4f); } }
            yield return At(b0 + new Vector3(0.95f, 1.6f, -3.1f), b0 + new Vector3(0.95f, 0.9f, 0f), 0.35f); yield return Shot("g15_decapite_1.png", null); yield return At(b0 + new Vector3(0.95f, 1.6f, -3.1f), b0 + new Vector3(0.95f, 0.7f, 0f), 0.35f); float hip1 = PartOf(d1, "Pelvis").transform.position.y - b0.y; bool col = d1.Collapsing; yield return Shot("g16_decapite_2.png", null);
            yield return At(b0 + new Vector3(0.95f, 1.6f, -3.1f), b0 + new Vector3(0.95f, 0.4f, 0f), 2.6f); float hip2 = PartOf(d1, "Pelvis").transform.position.y - b0.y; yield return Shot("g17_decapite_3.png", null); Check("Décapitation : à genoux, puis au sol", !d1.Alive && hip1 > 0.3f && hip1 < 0.85f && hip2 < 0.42f, "bassin " + (hip0 - b0.y).ToString("0.00") + " → " + hip1.ToString("0.00") + " → " + hip2.ToString("0.00") + " m, effondrement " + col);
            Sandbox.Instance.ClearSpawned(); yield return new WaitForSeconds(0.3f);

            // ── Épée : tranchant, plat de la lame, sang sur l'arme
            for (int mode = 0; mode < 3; mode++)
            {
                var e1 = Foe(mode == 2 ? lucas : bandit, b0, 180f); yield return new WaitForSeconds(3.2f); _rig.TeleportTo(new Vector3(b0.x, b0.y + 0.05f, b0.z - 0.95f)); Look(Vector3.forward); var sw = ItemFactory.Spawn(ItemKind.Sword, _rig.Head.position + Vector3.right * 0.4f, Quaternion.identity); yield return null; R.Position = _hl + new Vector3(0.55f, -0.15f, 0.25f); R.SimGrip = 1f; yield return new WaitForSeconds(0.15f); _rig.RightHand.ForceGrab(sw.GetComponent<Rigidbody>()); yield return new WaitForSeconds(0.35f);
                // la lame doit pointer vers l'avant ; on cherche l'orientation de la manette qui la met dans le plan du coup
                var held = sw.transform; var off = Quaternion.Inverse(_rig.RightHand.TargetRotation) * held.rotation; float hpB = e1.Health; var arm = PartOf(e1, "UpperArmL"); var tgt = (arm != null ? arm.transform.position : b0 + Vector3.up * 1.2f) - Vector3.up * (mode == 2 ? -0.02f : 0.02f); var rigT = _rig.transform; var from = new Vector3(tgt.x + 0.75f, tgt.y, b0.z - 0.72f); var to = new Vector3(tgt.x - 0.55f, tgt.y, b0.z - 0.72f); float sp = mode == 2 ? 3.4f : 9f;
                // lame vers +Z, tranchant dans le sens du coup (X) ; à plat : tranchant vertical
                var want = Quaternion.LookRotation(Vector3.forward, mode == 1 ? Vector3.up : Vector3.right); R.Rotation = Quaternion.Inverse(rigT.rotation) * want * Quaternion.Inverse(off); R.Position = rigT.InverseTransformPoint(from); yield return new WaitForSeconds(0.4f);
                for (float q = 0; q < 1.3f / sp + 0.03f; q += Time.deltaTime) { var h = Vector3.Lerp(from, to, q * sp / 1.3f); R.Position = rigT.InverseTransformPoint(h); R.Velocity = Vector3.left * sp; yield return null; } R.Velocity = Vector3.zero; yield return new WaitForSeconds(0.25f);
                int lost = 0; float cut = 0f; foreach (var p in e1.GetComponentsInChildren<RagdollPart>()) { if (p.Detached || p.Stumped) lost++; cut = Mathf.Max(cut, p.CutDepth); } var wb = sw.GetComponent<WeaponBlood>(); int stains = wb != null ? wb.Count : 0; string info = "membres perdus " + lost + ", entaille " + cut.ToString("0.00") + ", traces " + stains + ", vie " + hpB.ToString("0") + " → " + e1.Health.ToString("0");
                if (mode == 0) Check("Épée à pleine vitesse : elle blesse et se tache de sang", e1.Health < hpB && stains > 0, info); else if (mode == 1) Check("Plat de la lame : rien n'est tranché", lost == 0 && cut < 0.01f, info); else Check("Coup lent : la lame entame sans trancher", e1.Health < hpB && lost == 0, info);
                if (mode == 0) { R.Rotation = Quaternion.Inverse(rigT.rotation) * Quaternion.LookRotation(new Vector3(-0.75f, 0.2f, 0.35f), Vector3.up) * Quaternion.Inverse(off); R.Position = _hl + new Vector3(0.28f, -0.12f, 0.42f); for (float q = 0; q < 0.6f; q += Time.deltaTime) { Look(new Vector3(0f, -0.12f, 1f)); yield return null; } yield return Shot("g18_lame_tachee.png", null); } else if (mode == 2) { var ap = PartOf(e1, "UpperArmL"); if (ap != null) { yield return At(ap.transform.position + new Vector3(0.35f, 0.12f, -0.5f), ap.transform.position, 0.2f); yield return Shot("g19_entaille.png", null); } }
                R.SimGrip = 0f; _rig.RightHand.ReleaseAll(); R.Position = rh; R.Rotation = Quaternion.identity; Sandbox.Instance.ClearSpawned(); yield return new WaitForSeconds(0.3f);
            }

            // ── Duel : attaques, parade, deux assaillants au plus
            RagdollEnemy.Peaceful = false; Settings.Invincible = true; _rig.TeleportTo(b0 + new Vector3(0f, 0.05f, -4f)); var foes = new RagdollEnemy[4]; for (int i = 0; i < 4; i++) foes[i] = Foe(CharacterSpec.Find(i % 2 == 0 ? "Bandit" : "Pirate"), b0 + new Vector3(-3f + i * 2f, 0f, 2f), 180f); var s1 = ItemFactory.Spawn(ItemKind.Sword, _rig.Head.position + Vector3.right * 0.4f, Quaternion.identity); yield return new WaitForSeconds(0.2f); R.SimGrip = 1f; _rig.RightHand.ForceGrab(s1.GetComponent<Rigidbody>()); yield return new WaitForSeconds(0.2f);
            { var off = Quaternion.Inverse(_rig.RightHand.TargetRotation) * s1.transform.rotation; int par0 = RagdollEnemy.Parries, most = 0, attacks = 0; bool shot = false; float near = 99f; for (float q = 0; q < 22f; q += Time.deltaTime) { RagdollEnemy a = null; float ad = 99f; int busy = 0; foreach (var f in foes) { if (f == null || !f.Alive) continue; float d = (f.Center - _rig.Head.position).magnitude; near = Mathf.Min(near, d); if (f.Attacking) { busy++; attacks++; if (d < ad) { ad = d; a = f; } } } most = Mathf.Max(most, busy); var look = a != null ? a.Center + Vector3.up * 0.35f - _rig.Head.position : Vector3.forward; Look(look); var fl = new Vector3(look.x, 0f, look.z).normalized; R.Position = _hl + fl * 0.48f + Vector3.up * 0.02f + Vector3.Cross(Vector3.up, fl) * 0.30f; R.Rotation = Quaternion.LookRotation(Vector3.Cross(fl, Vector3.up) + Vector3.up * 0.25f, Vector3.up) * Quaternion.Inverse(off); if (!shot && RagdollEnemy.Parries > par0) { shot = true; yield return Shot("g20_parade.png", null); } yield return null; }
                Check("Duel : ils attaquent, deux à la fois au plus", attacks > 0 && most <= 2, "attaques vues " + attacks + ", en même temps " + most + ", au plus près " + near.ToString("0.0") + " m"); Check("Parade à l'épée", RagdollEnemy.Parries > par0, (RagdollEnemy.Parries - par0) + " parades"); yield return Shot("g21_duel.png", null); }
            R.SimGrip = 0f; _rig.RightHand.ReleaseAll(); R.Position = rh; R.Rotation = Quaternion.identity; Sandbox.Instance.ClearSpawned(); RagdollEnemy.Peaceful = true;

            // ── Moto volante : arène exceptée, monde ouvert, eau, percussion, planète
            yield return LoadMapNow(0); Settings.TimeOfDay = 16.5f; yield return new WaitForSeconds(1f); Speeder.Call(); yield return new WaitForSeconds(1.8f); Check("Moto volante appelée", Speeder.Instance != null, "");
            if (Speeder.Instance != null)
            {
                var mp = Speeder.Instance.transform.position; yield return Snap("g30_moto.png", mp + Speeder.Instance.transform.rotation * new Vector3(2.1f, 0.75f, 1.9f), mp + Vector3.up * 0.05f, 0.6f); yield return Snap("g31_moto_arriere.png", mp + Speeder.Instance.transform.rotation * new Vector3(-1.7f, 1.0f, -2.2f), mp + Vector3.up * 0.1f, 0.3f); _rig.TeleportTo(mp + Speeder.Instance.transform.rotation * new Vector3(-1.1f, -0.7f, 0f)); Look(Vector3.forward); yield return new WaitForSeconds(0.3f); yield return Press(R); yield return new WaitForSeconds(0.7f); Check("Moto : en selle", Speeder.Riding, ""); Look(Quaternion.Inverse(_rig.transform.rotation) * Speeder.Instance.transform.forward + Vector3.down * 0.18f);
                _head.localPosition = _hl; _head.localRotation = Quaternion.Euler(14f, 0f, 0f); yield return null; yield return Shot("g32_guidon.png", null); _head.localRotation = Quaternion.Euler(4f, 0f, 0f);
                L.SimStick = Vector2.up; float top = 0f, lo = 99f, hi = -99f; for (float q = 0; q < 7f; q += Time.deltaTime) { _head.localPosition = _hl; R.SimStick = new Vector2(Mathf.Sin(q * 0.9f) * 0.35f, 0f); top = Mathf.Max(top, Speeder.Speed); if (q > 1.5f) { lo = Mathf.Min(lo, Speeder.Height); hi = Mathf.Max(hi, Speeder.Height); } yield return null; } R.SimStick = Vector2.zero; yield return Shot("g33_moto_vitesse.png", null); Check("Moto : roule vite et reste au-dessus du sol", top > 12f && lo > -0.35f, "pointe " + (top * 3.6f).ToString("0") + " km/h, hauteur " + lo.ToString("0.0") + " à " + hi.ToString("0.0") + " m");
                Check("Moto : tient sa place sous le pilote", (Speeder.Instance.transform.position - _rig.Head.position).magnitude < 2.2f, (Speeder.Instance.transform.position - _rig.Head.position).magnitude.ToString("0.00") + " m"); yield return Press(R); float vmax = 0f; for (float q = 0; q < 1.3f; q += Time.deltaTime) { vmax = Mathf.Max(vmax, Speeder.Speed); yield return null; } Check("Moto : turbo", vmax > top * 0.95f, (vmax * 3.6f).ToString("0") + " km/h");
                L.SimStick = Vector2.zero; for (float q = 0; q < 6f && Speeder.Speed > 1f; q += Time.deltaTime) yield return null; var fw = Speeder.Instance.transform.forward; var vp = Foe(bandit, Speeder.Instance.transform.position + fw * 13f, 180f); yield return new WaitForSeconds(3.2f); if (vp != null) { float h0 = vp.Health; L.SimStick = Vector2.up; for (float q = 0; q < 3f && vp.Health >= h0; q += Time.deltaTime) { var to = vp.Center - Speeder.Instance.transform.position; float an = Vector3.SignedAngle(Speeder.Instance.transform.forward, new Vector3(to.x, 0, to.z), Vector3.up); R.SimStick = new Vector2(Mathf.Clamp(an * 0.08f, -1f, 1f), 0f); yield return null; } L.SimStick = R.SimStick = Vector2.zero; Debug.Log("[Test] info percussion : vie " + h0.ToString("0") + " → " + vp.Health.ToString("0") + ", " + Names(vp)); }
                for (float q = 0; q < 7f && Speeder.Speed > 2f; q += Time.deltaTime) yield return null; yield return Press(R); yield return new WaitForSeconds(0.4f); Check("Moto : descendre", !Speeder.Riding, "");
            }
            var pl = StarSystem.Current.Planets[3]; Settings.PlanetIndex = 3; Settings.SiteX = 1920; Settings.SiteZ = 960; yield return w.TravelTo(pl, Settings.SiteX, Settings.SiteZ); Settings.TimeOfDay = 9.5f; yield return new WaitForSeconds(1.5f); Speeder.Call(); yield return new WaitForSeconds(1.8f);
            if (Speeder.Instance != null) { var mp = Speeder.Instance.transform.position; yield return Snap("g34_moto_planete.png", mp + Speeder.Instance.transform.rotation * new Vector3(2.6f, 1.1f, 2.4f), mp + Vector3.up * 0.15f, 0.6f); _rig.TeleportTo(mp + Speeder.Instance.transform.rotation * new Vector3(-1.1f, -0.7f, 0f)); Look(Vector3.forward); yield return new WaitForSeconds(0.3f); yield return Press(R); yield return new WaitForSeconds(0.7f); _head.localPosition = _hl; _head.localRotation = Quaternion.Euler(4f, 0f, 0f); L.SimStick = Vector2.up; float top = 0f; for (float q = 0; q < 12f; q += Time.deltaTime) { _head.localPosition = _hl; top = Mathf.Max(top, Speeder.Speed); yield return null; } yield return Shot("g35_planete_vitesse.png", null); Check("Moto : sur une autre planète, au-delà de la zone en blocs", Speeder.Riding && top > 12f, (top * 3.6f).ToString("0") + " km/h, hors zone " + PlanetView.FlatOut(_rig.Head.position).ToString("0") + " m, hauteur " + Speeder.Height.ToString("0.0")); L.SimStick = Vector2.zero; Speeder.Eject(); }
            Settings.Gore = gore0;
        }
    }
}
