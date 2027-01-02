using System;
using System.Collections;
using BlockForge.Cosmos;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Captures et vérifications automatiques de la v0.29 : ciel, île, espace, planètes, interface, gadgets.</summary>
    public sealed partial class CaptureDirector
    {
        VRRig _rig; Transform _head; Vector3 _hl;

        /// <summary>Place la caméra (et le joueur) quelque part dans le monde pendant quelques instants.</summary>
        IEnumerator At(Vector3 eye, Vector3 look, float secs)
        {
            for (float t = 0; t < secs; t += Time.deltaTime)
            {
                _rig.TeleportTo(eye - Vector3.up * _hl.y, Quaternion.identity);
                _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(look - eye);
                yield return null;
            }
        }

        IEnumerator Snap(string name, Vector3 eye, Vector3 look, float secs = 0.5f)
        {
            yield return At(eye, look, secs);
            yield return new WaitForEndOfFrame();
            _rig.TeleportTo(eye - Vector3.up * _hl.y, Quaternion.identity); _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(look - eye);
            yield return null;
            _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(look - eye);
            yield return Shot(name, null);
        }

        static void Check(string what, bool ok, string more = "") => Debug.Log("[Test] " + (ok ? "OK   " : "ÉCHEC ") + what + (more != "" ? " — " + more : ""));

        IEnumerator LoadMapNow(int map)
        {
            Settings.MapType = map;
            VoxelWorld.Instance.Regenerate(); Sandbox.Instance.ClearSpawned(); _rig.Respawn(); Sandbox.Instance.RebuildStart();
            yield return new WaitForSeconds(0.6f);
        }

        IEnumerator V29bScenes(VRRig rig, Transform head, Vector3 headLocal, Action pose, string part)
        {
            _rig = rig; _head = head; _hl = headLocal;
            Settings.Wildlife = true; Settings.Weather = 0; Settings.Invincible = true; Live.LiveRules.Cfg = Live.LiveRules.Defaults(); Live.LiveRules.Cfg.boardShow = false; Live.LiveRules.ApplyDisplay(); Settings.Notify();
            foreach (var h in new[] { rig.LeftHand, rig.RightHand }) h.ReleaseAll();
            var w = VoxelWorld.Instance;
            if (part == "a") yield return PartA(w, pose);
            if (part == "b") yield return PartB(w, pose);
            if (part == "c") yield return PartC(w);
            if (part == "d") yield return PartD(w);
            if (part == "e") yield return PartE(w);
            if (part == "f") yield return PartF(w);
            if (part == "g") yield return PartG(w);
            Debug.Log("[Capture] v29b-" + part + " terminé");
        }

        IEnumerator PartA(VoxelWorld w, Action pose)
        {
            // ── Ciel sur le bac à sable
            yield return LoadMapNow(VoxelWorld.SandboxMap);
            var sp = w.SpawnPoint() + Vector3.up * 1.62f;
            Settings.TimeOfDay = 14f; yield return Snap("k1_jour.png", sp, sp + new Vector3(0.3f, 0.12f, 1f), 1.5f);
            Settings.TimeOfDay = 17.7f; yield return Snap("k2_couchant.png", sp, sp + new Vector3(0.84f, 0.1f, 0.54f), 1f);
            Settings.TimeOfDay = 23f; yield return Snap("k3_nuit_lune.png", sp, sp + new Vector3(-0.62f, 0.55f, 0.5f), 1f);
            yield return Snap("k4_nuit_sol.png", sp, sp + new Vector3(0.3f, -0.1f, 1f), 4f);
            Settings.TimeOfDay = 13f; Settings.Weather = 2; yield return Snap("k5_pluie.png", sp, sp + new Vector3(0.3f, 0.1f, 1f), 9f);
            Settings.Weather = 0;

            // ── Panthéon : on y entre vraiment à pied (marches) et on regarde les murs
            var temple = GameObject.Find("Temple");
            Check("Panthéon présent", temple != null);
            if (temple != null)
            {
                for (int i = 0; i < 15; i++) Live.LivePantheon.Credit(new Live.Viewer("Fan_" + (i + 1), "id_" + i, ""), (15 - i) * (15 - i) * 40, 15 - i);
                var tt = temple.transform;
                _rig.TeleportTo(tt.position - tt.forward * 15f + Vector3.up * 0.3f, Quaternion.LookRotation(tt.forward));
                yield return new WaitForSeconds(0.5f);
                float y0 = _rig.transform.position.y;
XRInput.Left.Sim = true; XRInput.Left.SimStick = Vector2.up; for (float t = 0; t < 9f && Vector3.Dot(_rig.transform.position - tt.position, tt.forward) < -4f; t += Time.deltaTime) { _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(tt.forward); yield return null; } XRInput.Left.SimStick = Vector2.zero; yield return new WaitForSeconds(0.3f);
                float z = Vector3.Dot(_rig.transform.position - tt.position, tt.forward);
                Check("Entrée à pied dans le Panthéon", z > -5f && _rig.transform.position.y > y0 + 0.2f, "position " + z.ToString("0.0") + " m, hauteur " + (_rig.transform.position.y - tt.position.y).ToString("0.00"));
                var toSpawn = w.SpawnPoint() - tt.position; toSpawn.y = 0;
                Check("Façade tournée vers le joueur", Vector3.Dot(-tt.forward, toSpawn.normalized) > 0.9f);
                yield return new WaitForSeconds(3.2f);
                var c = tt.position; var F = tt.forward; var Rr = tt.right;
                yield return Snap("p1_pantheon.png", c - F * 17f + Vector3.up * 3f, c + Vector3.up * 3.4f, 0.6f);
                yield return Snap("p2_podium.png", c - F * 4.5f + Vector3.up * 2.9f, c + F * 1.2f + Vector3.up * 3f, 0.6f);
                yield return Snap("p3_mur.png", c + F * 2.2f + Vector3.up * 3.2f - Rr * 2.5f, c + F * 7f + Vector3.up * 3.7f, 0.6f);
            }

            // ── Montée vers l'espace depuis le bac à sable
            Settings.TimeOfDay = 15f;
            var m = new Vector3(64f, 0f, 64f);
            yield return Snap("e1_80m.png", m + new Vector3(0, 100f, -60f), m + new Vector3(0, 30f, 120f), 0.8f);
            yield return Snap("e2_nuages_dessous.png", m + Vector3.up * 190f, m + new Vector3(200f, 120f, 500f), 0.8f);
            yield return Snap("e3_600m.png", m + Vector3.up * 620f, m + new Vector3(300f, 300f, 900f), 0.8f);
            yield return Snap("e4_1500m.png", m + Vector3.up * 1500f, m + new Vector3(900f, 600f, 2600f), 0.8f);
            yield return Snap("e5_terre_dessous.png", m + Vector3.up * 4200f, m + new Vector3(1500f, -500f, 2500f), 0.8f);
            yield return Snap("e6_planetes_au_dessus.png", m + Vector3.up * 2600f, m + new Vector3(300f, 9000f, 2500f), 0.8f);
            var eb = PlanetView.Bodies;
            Check("Planètes visibles", eb.Count >= 8, eb.Count + " planètes");
            for (int i = 0; i < Mathf.Min(4, eb.Count); i++)
            {
                var b = eb[i]; var dir = (b.Pos - (m + Vector3.up * 2600f)).normalized; var side = Vector3.Cross(dir, Vector3.up).normalized;
                yield return Snap("q" + i + "_" + b.Def.Type + ".png", b.Pos - dir * b.R * 2.9f + side * b.R * 0.8f, b.Pos, 0.6f);
            }

            // ── Île tropicale
            Settings.TimeOfDay = 10f;
            yield return LoadMapNow(VoxelWorld.IslandMap);
            sp = w.SpawnPoint() + Vector3.up * 1.62f;
            yield return Snap("i1_ile_depart.png", sp, sp + new Vector3(0.1f, 0.05f, 1f), 1.2f);
            yield return Snap("i2_ile_mer.png", sp, sp + new Vector3(0.1f, -0.05f, -1f), 0.8f);
            yield return Snap("i3_ile_haut.png", new Vector3(20f, 62f, -34f), new Vector3(64f, 18f, 64f), 0.8f);
            yield return Snap("i4_bateau.png", new Vector3(38f, 27f, 48f), new Vector3(12f, 24f, 70f), 0.8f);
            temple = GameObject.Find("Temple");
            Check("Panthéon au sec sur l'île", temple != null && temple.transform.position.y > VoxelWorld.SeaLevel, temple != null ? "y=" + temple.transform.position.y.ToString("0.0") : "");

            // ── Gadgets : vrais essais dans la main
            yield return LoadMapNow(VoxelWorld.SandboxMap);
            yield return GadgetTests(w);
            // ── Interface
            yield return Interface(pose);
        }

        IEnumerator GadgetTests(VoxelWorld w)
        {
            var R = XRInput.Right; var rig = _rig;
            // Canne à pêche : au bord du lac
            var lake = new Vector3(VoxelWorld.SizeX / 2f, 0f, VoxelWorld.SizeZ - 20f);
            var bank = new Vector3(lake.x, 0f, lake.z - 17f); bank.y = w.SurfaceY((int)bank.x, (int)bank.z) + 0.1f;
            rig.TeleportTo(bank, Quaternion.identity);
            _head.localPosition = _hl; _head.localRotation = Quaternion.identity;
            R.Position = _hl + new Vector3(0.2f, -0.35f, 0.4f); R.Rotation = Quaternion.identity;
            yield return new WaitForSeconds(0.4f); rig.RightHand.Teleport();
            var go = ItemFactory.Spawn(ItemKind.FishingRod, rig.RightHand.transform.position, Quaternion.identity);
            yield return new WaitForFixedUpdate(); rig.RightHand.ForceGrab(go.GetComponent<Rigidbody>());
            yield return new WaitForSeconds(0.6f);
            go.GetComponent<FishingRod>().Use(rig.RightHand);
            yield return new WaitForSeconds(2.2f);
            var rod = go.GetComponent<FishingRod>();
            Check("Canne : bouchon à l'eau", rod.InWater, rod.Debug());
            yield return Shot("g2_peche.png", null);
            rod.ForceBite(); yield return new WaitForSeconds(0.3f);
            int before = CountFish(); rod.Use(rig.RightHand); yield return new WaitForSeconds(0.4f);
            Check("Canne : poisson pêché", CountFish() == before + 1);
            rig.RightHand.ReleaseAll(); Destroy(go);

            // Grappin : vers une tour
            rig.TeleportTo(w.SpawnPoint(), Quaternion.identity); yield return new WaitForSeconds(0.3f);
            var wall = new Vector3Int((int)rig.transform.position.x, 0, (int)rig.transform.position.z + 14); int gy = w.SurfaceY(wall.x, wall.z);
            for (int y = 0; y < 14; y++) for (int x = -2; x <= 2; x++) w.Set(new Vector3Int(wall.x + x, gy + y, wall.z), Block.Stone);
            yield return new WaitForSeconds(0.5f);
            R.Rotation = Quaternion.Euler(-120f, 0f, 0f); yield return new WaitForSeconds(0.2f); rig.RightHand.Teleport();
            go = ItemFactory.Spawn(ItemKind.Grapple, rig.RightHand.transform.position, Quaternion.identity);
            yield return new WaitForFixedUpdate(); rig.RightHand.ForceGrab(go.GetComponent<Rigidbody>()); yield return new WaitForSeconds(0.5f);
            var gh = go.GetComponent<GrapplingHook>();
            Debug.Log("[Test] grappin : direction du canon " + go.transform.forward.ToString("0.00"));
            float d0 = Vector3.Distance(rig.transform.position, VoxelWorld.Center(wall));
            gh.DebugPull = true; gh.FireAt(rig.RightHand, (new Vector3(wall.x + 0.5f, gy + 9f, wall.z) - go.transform.position).normalized);
            UnityEngine.Debug.Log("[Test] grappin juste après le tir : " + gh.Debug()); yield return new WaitForSeconds(0.25f); UnityEngine.Debug.Log("[Test] grappin +0,25 s : " + gh.Debug()); yield return Shot("g3_grappin.png", null);
            for (int i = 0; i < 4; i++) { yield return new WaitForSeconds(0.3f); UnityEngine.Debug.Log("[Test] grappin : " + gh.Debug() + " | " + SpaceTravel.Diag()); }
            Check("Grappin : tire le joueur", rig.transform.position.y > gy + 3f, "hauteur " + (rig.transform.position.y - gy).ToString("0.0") + " m");
            gh.DebugPull = false; yield return new WaitForSeconds(0.3f); rig.RightHand.ReleaseAll(); Destroy(go);
            yield return new WaitForSeconds(1.2f);
            for (int y = 0; y < 16; y++) for (int x = -2; x <= 2; x++) w.Set(new Vector3Int(wall.x + x, gy + y, wall.z), Block.Air);

            // Boomerang : lancé devant, il doit revenir
            rig.TeleportTo(w.SpawnPoint(), Quaternion.Euler(0, 100f, 0)); yield return new WaitForSeconds(0.3f);
            go = ItemFactory.Spawn(ItemKind.Boomerang, rig.Head.position + rig.Head.forward * 0.5f, Quaternion.identity);
            var bm = go.GetComponent<Boomerang>(); var brb = go.GetComponent<Rigidbody>(); bm.DebugThrow(rig.transform.forward * 14f + Vector3.up * 0.6f);
            float far = 0f, back = 99f;
            for (float t = 0; t < 6f; t += Time.deltaTime) { if (go == null) break; float d = (go.transform.position - rig.Head.position).magnitude; far = Mathf.Max(far, d); if (far > 5f) back = Mathf.Min(back, d); yield return null; }
            Check("Boomerang : part et revient", far > 5f && back < 1.5f, "loin " + far.ToString("0.0") + " m, retour à " + back.ToString("0.0") + " m");
            if (go != null) Destroy(go);

            // Feux d'artifice, explosion (de nuit)
            Settings.TimeOfDay = 22f; yield return new WaitForSeconds(0.5f);
            var sp = w.SpawnPoint() + Vector3.up * 1.62f;
            yield return At(sp, sp + new Vector3(0.2f, 0.5f, 1f), 0.3f);
            Time.timeScale = 0.12f; for (int i = 0; i < 5; i++) FX.Firework(sp + new Vector3(-14f + i * 8f, 20f + (i % 2) * 7f, 34f), Color.HSVToRGB(i * 0.19f, 0.8f, 1f));
            yield return Snap("f1_feu_artifice.png", sp, sp + new Vector3(0.05f, 0.55f, 1f), 0.45f);
            yield return Snap("f1b_feu_artifice.png", sp, sp + new Vector3(0.05f, 0.55f, 1f), 0.6f); Time.timeScale = 1f;
            Settings.TimeOfDay = 15f; yield return new WaitForSeconds(0.3f); Time.timeScale = 0.1f;
            Explosion.Detonate(sp + new Vector3(0.5f, -1f, 9f), 4f, 1f);
            yield return Snap("f2_explosion.png", sp, sp + new Vector3(0.05f, -0.02f, 1f), 0.14f);
            yield return Snap("f3_fumee.png", sp, sp + new Vector3(0.05f, 0.05f, 1f), 0.35f); Time.timeScale = 1f; yield return Snap("f3b_fumee.png", sp, sp + new Vector3(0.05f, 0.05f, 1f), 0.9f);
            Settings.TimeOfDay = 23.5f; Live.LiveActions.Test(Live.LiveAct.Aurore);
            yield return Snap("f4_aurore.png", sp, sp + new Vector3(0.1f, 0.55f, 1f), 6f);
            Settings.TimeOfDay = 14f;
        }

        static int CountFish() { int n = 0; foreach (var f in FindObjectsByType<FishFlop>(FindObjectsSortMode.None)) if (f != null) n++; return n; }

        IEnumerator Interface(Action pose)
        {
            _rig.TeleportTo(VoxelWorld.Instance.SpawnPoint(), Quaternion.identity);
            for (float t = 0; t < 0.5f; t += Time.deltaTime) { pose(); yield return null; }
            UI.Toast.Clear(); UI.Toast.Show("NOUVELLE PLANÈTE DÉCOUVERTE", "Viridia ♛ Lucie_88", "Monde luxuriant  ·  Gravité 0.92 g\nClimat : Doux et humide, 24 °C\nFlore : Luxuriante   Faune : Abondante\nRessource : Émeraude", new Color(0.5f, 0.95f, 0.75f), 6f, "●");
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { _head.localPosition = _hl; _head.localRotation = Quaternion.Euler(-12f, 0, 0); yield return null; }
            yield return Shot("u0_banniere.png", null);
            UI.Toast.Clear();
            var pages = new (int tab, int sub, string n)[] { (0, 0, "main"), (1, 0, "objets"), (3, 1, "persos"), (3, 3, "ennemis"), (3, 4, "animaux"), (4, 0, "joueur"), (5, 1, "regles"), (5, 8, "votes"), (5, 4, "pantheon"), (6, 0, "missions"), (6, 4, "succes"), (7, 0, "espace") };
            foreach (var p in pages)
            {
                UI.WatchMenu.ShowTab(p.tab, p.sub);
                for (float t = 0; t < 0.35f; t += Time.deltaTime) { pose(); _head.localPosition = _hl; _head.localRotation = Quaternion.Euler(24f, 0, 0); yield return null; }
                yield return Shot("u_" + p.n + ".png", null);
            }
            UI.WatchMenu.Close();
            UI.GameMenu.Instance.Toggle();
            for (float t = 0; t < 0.4f; t += Time.deltaTime) { pose(); _head.localPosition = _hl; _head.localRotation = Quaternion.Euler(6f, 0, 0); yield return null; }
            yield return Shot("u_menu.png", null);
            for (int gp = 0; gp < 6; gp++)
            {
                UI.GameMenu.Instance.Show(12, gp); for (float t = 0; t < 0.25f; t += Time.deltaTime) { pose(); _head.localPosition = _hl; _head.localRotation = Quaternion.Euler(6f, 0, 0); yield return null; }
                yield return Shot("u_guide" + gp + ".png", null);
            }
            UI.GameMenu.Instance.Toggle();
        }

        IEnumerator PartB(VoxelWorld w, Action pose)
        {
            yield return LoadMapNow(VoxelWorld.SandboxMap);
            Settings.TimeOfDay = 11f;
            var mark = new Vector3Int(64, 50, 64); w.Set(mark, Block.Gold);
            // Décollage automatique vers la planète n° 3, de bout en bout
            SpaceTravel.GoTo(3);
            float t0 = Time.time; bool landed = false; float maxAlt = 0f;
            while (Time.time - t0 < 150f)
            {
                _head.localPosition = _hl; _head.localRotation = Quaternion.Euler(-20f, 0f, 0f);
                maxAlt = Mathf.Max(maxAlt, _rig.transform.position.y);
                if (w.IsPlanet && !SpaceTravel.Busy && _rig.Grounded && _rig.transform.position.y < 62f) { landed = true; break; }
                yield return null;
            }
            Check("Voyage complet Terre → planète", landed, "durée " + (Time.time - t0).ToString("0") + " s, altitude max " + maxAlt.ToString("0") + " m, sol y=" + _rig.transform.position.y.ToString("0.0"));
            int[] list = { 3, 1, 2, 4, 5, 6, 7, 8 };
            foreach (int i in list)
            {
                var p = StarSystem.Current.Planets[i];
                if (!(w.IsPlanet && Settings.PlanetIndex == i)) { Settings.PlanetIndex = i; yield return w.TravelTo(p, 640 * i, 320 * i); Sandbox.Instance.ClearSpawned(); foreach (var a in FindObjectsByType<Enemies.Animal>(FindObjectsSortMode.None)) Destroy(a.gameObject); int n = PlanetFauna.Populate(p); EnvironmentController.Instance.Apply(); Debug.Log("[Test] " + p.Name + " : " + n + " créatures, " + p.TypeName); }
                Settings.TimeOfDay = 10.5f;
                var s = w.SpawnPoint(); var eye = s + Vector3.up * 1.62f;
                yield return Snap("z" + i + "a_" + p.Type + ".png", eye, eye + new Vector3(0.35f, 0.08f, 1f), 1.4f);
                yield return Snap("z" + i + "b_" + p.Type + ".png", s + new Vector3(-34f, 30f, -38f), s + new Vector3(18f, -2f, 30f), 0.6f);
                Enemies.Animal best = null; foreach (var a in FindObjectsByType<Enemies.Animal>(FindObjectsSortMode.None)) if (a != null && !a.IsDead && (best == null || (a.transform.position - s).sqrMagnitude < (best.transform.position - s).sqrMagnitude)) best = a;
                if (best != null) { var bp = best.transform.position; var side = Quaternion.Euler(0, 40f, 0) * best.transform.forward; float r = 2.2f + best.Sp.Body.magnitude * 1.5f; yield return Snap("z" + i + "c_creature.png", bp + side * r + Vector3.up * (0.8f + best.Sp.Body.y), bp + Vector3.up * (best.Sp.LegHeight + best.Sp.Body.y * 0.5f), 0.4f); }
            }
            yield return Snap("z9_haut.png", new Vector3(64f, 420f, 64f), new Vector3(500f, 60f, 900f), 0.8f);
            // Retour sur Terre : les constructions sont là
            yield return w.TravelHome();
            Check("Retour sur Terre, constructions conservées", !w.IsPlanet && w.Get(mark) == Block.Gold, "map " + w.CurrentMap);
            // Hyperespace
            SpaceTravel.Warp(12);
            yield return new WaitForSeconds(1.6f); yield return Shot("h1_hyperespace.png", null);
            t0 = Time.time; while (Time.time - t0 < 60f && (SpaceTravel.Busy || Settings.SystemId != 12)) { _head.localPosition = _hl; yield return null; }
            yield return new WaitForSeconds(1.5f);
            Check("Hyperespace", Settings.SystemId == 12 && w.IsPlanet, StarSystem.Current.Name + ", " + StarSystem.Current.Planets.Count + " planètes");
            var hp = new Vector3(64f, 1900f, 64f);
            yield return Snap("h2_systeme.png", hp, hp + new Vector3(0.15f, 0.8f, 0.6f), 1f);
            foreach (var p in StarSystem.Current.Planets) Debug.Log("[Test] système 12 : " + p.Name + " — " + p.TypeName + " — " + p.Climate);
        }
    }
}
