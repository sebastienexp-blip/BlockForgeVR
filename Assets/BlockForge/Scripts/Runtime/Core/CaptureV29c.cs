using System.Collections;
using BlockForge.Cosmos;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>Vérifications v0.29, partie c : vol à la main dans tous les mondes et jusqu'à une planète, maison, vaisseau.</summary>
    public sealed partial class CaptureDirector
    {
        IEnumerator Press(XRController c, float hold = 0.06f) { c.SimPrimary = true; yield return new WaitForSeconds(hold); c.SimPrimary = false; yield return new WaitForSeconds(0.06f); }
        IEnumerator DoubleA() { yield return Press(XRInput.Right); yield return Press(XRInput.Right); }
        void Look(Vector3 dir) { _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.normalized.y) > 0.98f ? Vector3.forward : Vector3.up); }

        IEnumerator PartC(VoxelWorld w)
        {
            var L = XRInput.Left; var R = XRInput.Right; L.Sim = R.Sim = true; L.Position = _hl + new Vector3(-0.22f, -0.55f, 0.3f); R.Position = _hl + new Vector3(0.22f, -0.55f, 0.3f); Powers.Clear(); Settings.FreeFly = true;
            // ── Vol libre, sans aucun pouvoir, du sol à l'espace, dans chacun des mondes
            for (int map = 0; map <= VoxelWorld.IslandMap; map++)
            {
                yield return LoadMapNow(map);
                for (float q = 0; q < 90f && !WorldModel.Ready; q += Time.deltaTime) yield return null;
                yield return new WaitForSeconds(1f); Look(Vector3.forward);
                if (map == 2) { var q2 = w.SpawnPoint(); q2.z -= 30f; _rig.TeleportTo(w.FeetAt(q2, q2.y, 3)); yield return new WaitForSeconds(0.5f); }   // à l'écart des plateformes de la tour
                yield return DoubleA(); bool took = PowerSystem.Flying;
                float y0 = _rig.transform.position.y, t0 = Time.time; SkySystem.SpaceBand(map, out _, out float top); R.SimPrimary = true; L.SimPrimary = true;
                while (Time.time - t0 < 60f && _rig.transform.position.y < top + 120f) { Look(new Vector3(0.1f, 0.3f, 1f)); yield return null; }
                float secs = Time.time - t0; R.SimPrimary = L.SimPrimary = false;
                Check("Vol libre du sol à l'espace, map " + map + " (" + Settings.MapNames[map] + ")", took && _rig.transform.position.y > top && PlanetView.Bodies.Count >= 7, "décollage " + took + ", " + y0.ToString("0") + " → " + _rig.transform.position.y.ToString("0") + " m en " + secs.ToString("0") + " s, " + PlanetView.Bodies.Count + " planètes | " + SpaceTravel.Diag());
                var eye = _rig.Head.position; yield return new WaitForSeconds(1.2f);
                yield return Snap("v" + map + "_espace.png", eye, eye + new Vector3(0.5f, -0.28f, 1f), 0.4f);
            }
            // ── Vol à la main jusqu'à une autre planète, atterrissage compris
            yield return LoadMapNow(0); yield return new WaitForSeconds(0.6f); yield return DoubleA();
            R.SimPrimary = L.SimPrimary = true; float t1 = Time.time; while (Time.time - t1 < 60f && _rig.transform.position.y < 1700f) { Look(new Vector3(0.1f, 0.3f, 1f)); yield return null; }
            R.SimPrimary = false; L.SimStick = Vector2.up; PlanetView.Body goal = null; float best = 1e9f; foreach (var b in PlanetView.Bodies) { float d = (b.Pos - _rig.Head.position).magnitude - b.R; if (d < best && b.Def.Type != PlanetType.Gazeuse) { best = d; goal = b; } }
            string name = goal != null ? goal.Def.Name : "?"; float d0 = best; bool mid = false; t1 = Time.time;
            while (Time.time - t1 < 120f && !w.IsPlanet)
            {
                if (goal != null && goal.T != null && !SpaceTravel.Busy) Look(goal.Pos - _rig.Head.position);
                if (!mid && goal != null && goal.T != null && (goal.Pos - _rig.Head.position).magnitude - goal.R < goal.R * 1.2f) { mid = true; yield return Shot("w1_approche_volante.png", null); }
                yield return null;
            }
            float trip = Time.time - t1; L.SimStick = Vector2.zero; L.SimPrimary = false;
            for (float q = 0; q < 20f && SpaceTravel.Busy; q += Time.deltaTime) { Look(new Vector3(0.1f, -0.5f, 1f)); yield return null; }
            yield return new WaitForSeconds(0.8f); yield return Shot("w2_arrivee.png", null); bool still = PowerSystem.Flying;
            // on descend soi-même : regard vers le bas, joystick en avant
            L.SimStick = Vector2.up; t1 = Time.time; while (Time.time - t1 < 60f && !_rig.Grounded) { var s = w.SpawnPoint(); Look((s - _rig.Head.position).normalized + Vector3.down * 0.15f); yield return null; }
            L.SimStick = Vector2.zero; yield return new WaitForSeconds(1.6f);
            Check("Vol à la main Terre → " + name, w.IsPlanet && _rig.transform.position.y < 120f, "distance " + (d0 / 1000f).ToString("0.0") + " km, trajet " + trip.ToString("0") + " s, toujours en vol à l'arrivée " + still + ", sol y=" + _rig.transform.position.y.ToString("0.0"));
            for (float q = 0; q < 0.4f; q += Time.deltaTime) { Look(new Vector3(0.2f, 0.05f, 1f)); yield return null; } yield return Shot("w3_au_sol.png", null);

            // ── La maison du salon
            yield return w.TravelHome(); yield return LoadMapNow(VoxelWorld.HouseMap); for (float q = 0; q < 90f && !WorldModel.Ready; q += Time.deltaTime) yield return null; yield return new WaitForSeconds(0.5f);
            Settings.TimeOfDay = 10f; Check("Dans le salon au départ", House.Exists && !House.Outside); var si = _rig.transform.position + Vector3.up * 1.62f; yield return Snap("s0_salon.png", si, si + new Vector3(0.2f, -0.05f, 1f), 0.6f);
            _rig.TeleportTo(WorldModel.SpawnPoint(w)); House.Exit(false); yield return new WaitForSeconds(0.4f); Check("Sortie au jardin", House.Outside); var hp = _rig.transform.position;
            yield return Snap("s1_maison.png", hp + new Vector3(7f, 2.6f, 11f), hp + new Vector3(-0.5f, 1.8f, -4f), 1f); yield return Snap("s2_jardin.png", hp + Vector3.up * 1.62f, hp + new Vector3(0.1f, 1.7f, 2f), 0.6f); yield return Snap("s3_haut.png", hp + new Vector3(-30f, 30f, 40f), hp + new Vector3(0, 0, 4f), 0.6f);
            Settings.TimeOfDay = 21.5f; yield return Snap("s4_maison_nuit.png", hp + new Vector3(-6f, 2.2f, 9f), hp + new Vector3(0.5f, 1.8f, -4f), 1f); Settings.TimeOfDay = 15f; _rig.TeleportTo(hp); yield return new WaitForSeconds(0.3f); House.Enter(); yield return new WaitForSeconds(0.3f); Check("Retour au salon", !House.Outside);

            // ── Vaisseau
            yield return LoadMapNow(VoxelWorld.SandboxMap); Settings.TimeOfDay = 16f; Look(Vector3.forward); yield return null; Ship.Call(); yield return new WaitForSeconds(7f); var ship = Ship.Instance;
            Check("Vaisseau posé", ship != null && Mathf.Abs(ship.transform.position.y - w.SpawnPoint().y - 1.18f) < 0.8f, ship != null ? "y=" + ship.transform.position.y.ToString("0.00") + " sol " + w.SpawnPoint().y.ToString("0.00") : "");
            if (ship != null)
            {
                var c = ship.transform.position; var f = ship.transform.forward; var r = ship.transform.right;
                yield return Snap("x1_vaisseau_avant.png", c + f * 7f + r * 5f + Vector3.up * 1.6f, c + Vector3.up * 0.3f, 0.5f); yield return Snap("x2_vaisseau_arriere.png", c - f * 7.5f - r * 4.5f + Vector3.up * 2.4f, c + Vector3.up * 0.3f, 0.4f); yield return Snap("x3_vaisseau_cote.png", c - r * 7f + Vector3.up * 1.2f, c + Vector3.up * 0.4f, 0.4f);
                _rig.TeleportTo(c - r * 2.6f + f * 0.5f - Vector3.up * 1.0f); yield return new WaitForSeconds(0.4f); yield return Press(R); yield return new WaitForSeconds(0.8f); Check("À bord", Ship.Aboard);
                float yy = _rig.transform.position.y; R.SimStick = Vector2.up; for (float q = 0; q < 3f; q += Time.deltaTime) { _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(ship.transform.forward); yield return null; } R.SimStick = Vector2.zero; Check("Vaisseau : décollage", _rig.transform.position.y > yy + 15f, "+" + (_rig.transform.position.y - yy).ToString("0") + " m");
                L.SimStick = Vector2.up; var p0 = _rig.transform.position; for (float q = 0; q < 2.5f; q += Time.deltaTime) { _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(ship.transform.forward + Vector3.down * 0.22f); yield return null; } Check("Vaisseau : avance", (_rig.transform.position - p0).magnitude > 40f, (_rig.transform.position - p0).magnitude.ToString("0") + " m");
                yield return Shot("x4_cockpit.png", null); R.SimTrigger = 1f; for (float q = 0; q < 0.5f; q += Time.deltaTime) { _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(ship.transform.forward + Vector3.down * 0.1f); yield return null; } yield return Shot("x5_lasers.png", null); R.SimTrigger = 0f;
                R.SimStick = Vector2.up; L.SimGrip = 1f; for (float q = 0; q < 35f && _rig.transform.position.y < 2500f; q += Time.deltaTime) { _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(ship.transform.forward); yield return null; } R.SimStick = Vector2.zero; L.SimGrip = 0f; L.SimStick = Vector2.zero; Check("Vaisseau : atteint l'espace", _rig.transform.position.y > 1500f, _rig.transform.position.y.ToString("0") + " m"); for (float q = 0; q < 1.5f; q += Time.deltaTime) { _head.localPosition = _hl; _head.rotation = Quaternion.LookRotation(ship.transform.forward); yield return null; } yield return Shot("x6_cockpit_espace.png", null);
                float e = 0f; for (float q = 0; q < 1f; q += Time.deltaTime) { _head.localPosition = _hl; yield return null; e = Mathf.Max(e, Ship.EyeError); } Check("Vaisseau : tête à la place du pilote", e < 0.35f, "écart " + e.ToString("0.00") + " m"); Ship.Eject();
            }
            // ── Station orbitale, astéroïdes, pirates
            for (int i = 0; i < 6; i++) Live.LivePantheon.Credit(new Live.Viewer(new[] { "Lucie_88", "MaxGaming", "Zoé.tv", "Karim93", "Léa", "TomTom" }[i], "id_" + i, ""), 9000 - i * 1300, 12 - i);
            yield return LoadMapNow(VoxelWorld.SandboxMap); Settings.TimeOfDay = 13f; _rig.TeleportTo(new Vector3(64f, 1750f, 64f)); Look(Vector3.forward); yield return new WaitForSeconds(1.5f); Check("Station présente", Station.Exists, Station.StationName);
            if (Station.Exists)
            {
                var en = Station.Entrance; var q = Station.Facing; yield return Snap("y1_station.png", en + q * new Vector3(-75f, 38f, -95f), en + q * new Vector3(0, 6f, 60f), 1f); yield return Snap("y2_station_entree.png", en + q * new Vector3(0, 1.5f, -4f), en + q * new Vector3(0, 1f, 40f), 0.8f);
                _rig.TeleportTo(Station.Floor + Vector3.up * 0.6f, q); yield return new WaitForSeconds(1.6f); Check("Station : on tient debout", _rig.Grounded && Station.Inside(_rig.transform.position + Vector3.up * 0.5f), "y relatif " + (_rig.transform.position.y - Station.Floor.y).ToString("0.00"));
                var ep = Station.Floor + Vector3.up * 1.6f; yield return Snap("y3_hangar.png", ep, ep + q * new Vector3(0.02f, 0.02f, 1f), 0.8f); yield return Snap("y4_boutique.png", ep + q * new Vector3(-6.5f, 0.1f, 15.5f), ep + q * new Vector3(-9.5f, -0.2f, 21f), 0.6f); yield return Snap("y4b_honneur.png", ep + q * new Vector3(6f, 0.1f, 8f), ep + q * new Vector3(12.6f, 0.3f, 7f), 4.5f); yield return Snap("y4c_ecran.png", ep + q * new Vector3(-2f, 0.4f, 9f), ep + q * new Vector3(0f, 2.6f, 27f), 0.6f); yield return Snap("y5_sol_vitre.png", ep + q * new Vector3(0f, 0.3f, 6f), ep + q * new Vector3(0.1f, -2.2f, 10f), 0.6f); yield return Snap("y6_vue_dehors.png", ep + q * new Vector3(5f, 0f, 14f), ep + q * new Vector3(0f, 0f, -20f), 0.6f);
            }
            _rig.TeleportTo(new Vector3(64f, 1750f, 64f)); yield return new WaitForSeconds(0.3f); var ast = SpaceLife.NearestRock(new Vector3(900f, 1900f, 700f));
            if (ast != null)
            {
                var ap = ast.position; float ar = ast.localScale.x; var ad = (ap - new Vector3(64f, 1750f, 64f)).normalized; yield return Snap("y7_asteroides.png", ap - ad * ar * 3.4f + Vector3.up * ar * 0.5f, ap, 0.6f); int cr = Credits.Value; var st = ast.GetComponent<SpaceTarget>(); for (int i = 0; i < 60 && ast != null; i++) { st.Hit(40f, ap); yield return null; } yield return Shot("y8_asteroide_explose.png", null); Check("Astéroïde détruit, crédits gagnés", ast == null && Credits.Value > cr, "+" + (Credits.Value - cr));
            }
            yield return At(new Vector3(64f, 1750f, 64f), new Vector3(64f, 1760f, 200f), 0.2f); Pirate.Raid(3); for (float q = 0; q < 4.2f; q += Time.deltaTime) { Look(new Vector3(0, 0.08f, 1f)); yield return null; } Check("Pirates en vol", Pirate.Count == 3, Pirate.Count + " | " + SpaceTravel.Diag()); yield return Shot("y9_pirates.png", null); int pc = Pirate.Count; foreach (var t in FindObjectsByType<Pirate>(FindObjectsSortMode.None)) t.GetComponent<SpaceTarget>().Hit(500f, t.transform.position); yield return new WaitForSeconds(0.15f); yield return Shot("y10_pirates_explosion.png", null); Check("Pirates abattus", Pirate.Count == 0);
            // ── OVNI et étoiles filantes
            yield return LoadMapNow(VoxelWorld.SandboxMap); Settings.TimeOfDay = 20.5f; var s0 = w.SpawnPoint(); _rig.TeleportTo(s0); Look(new Vector3(0, 0.15f, 1f)); yield return null; Enemies.Animal.Spawn(Mathf.Max(0, Enemies.Species.All.FindIndex(s => s.Name == "Vache")), s0 + new Vector3(0.5f, 0.3f, 10f)); yield return new WaitForSeconds(0.4f); Live.LiveActions.Test(Live.LiveAct.Ovni);
            for (float q = 0; q < 5.2f; q += Time.deltaTime) { Look(new Vector3(0.05f, 0.42f, 1f)); yield return null; } yield return Shot("y11_ovni.png", null); for (float q = 0; q < 7f; q += Time.deltaTime) { Look(new Vector3(0.05f, 0.42f, 1f)); yield return null; }
            Settings.TimeOfDay = 23f; Live.LiveActions.Test(Live.LiveAct.EtoilesFilantes); for (float q = 0; q < 3.5f; q += Time.deltaTime) { Look(new Vector3(0.05f, 0.5f, 1f)); yield return null; } yield return Shot("y12_etoiles_filantes.png", null);
            // ── Ver géant
            Settings.TimeOfDay = 15f; yield return LoadMapNow(VoxelWorld.SandboxMap); var wp = w.SpawnPoint(); _rig.TeleportTo(wp); Look(Vector3.forward); yield return new WaitForSeconds(0.5f); SandWorm.Call(1f); var wv = wp + new Vector3(3f, 9f, 27f); PowerSystem.SetFlying(true); _rig.TeleportTo(wv); for (int i = 0; i < 6; i++) { for (float q = 0; q < 1.5f; q += Time.deltaTime) { _rig.TeleportTo(wv); var wg = GameObject.Find("Gueule"); if (wg != null) Look((wg.transform.position + wp) * 0.5f + Vector3.up * 2f - _rig.Head.position); yield return null; } yield return Shot("y13_ver_" + i + ".png", null); }
            L.Sim = R.Sim = false; L.SimStick = R.SimStick = Vector2.zero;
        }
    }
}
