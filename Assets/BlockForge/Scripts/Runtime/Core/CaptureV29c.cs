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
            var L = XRInput.Left; var R = XRInput.Right; L.Sim = R.Sim = true; Powers.Clear(); Settings.FreeFly = true;
            // ── Vol libre, sans aucun pouvoir, du sol à l'espace, dans chacun des mondes
            for (int map = 0; map <= VoxelWorld.IslandMap; map++)
            {
                yield return LoadMapNow(map);
                for (float q = 0; q < 90f && !WorldModel.Ready; q += Time.deltaTime) yield return null;
                yield return new WaitForSeconds(1f); Look(Vector3.forward);
                yield return DoubleA(); bool took = PowerSystem.Flying;
                float y0 = _rig.transform.position.y, t0 = Time.time; SkySystem.SpaceBand(map, out _, out float top); R.SimPrimary = true; L.SimPrimary = true;
                while (Time.time - t0 < 60f && _rig.transform.position.y < top + 120f) { Look(new Vector3(0.1f, 0.3f, 1f)); yield return null; }
                float secs = Time.time - t0; R.SimPrimary = L.SimPrimary = false;
                Check("Vol libre du sol à l'espace, map " + map + " (" + Settings.MapNames[map] + ")", took && _rig.transform.position.y > top && PlanetView.Bodies.Count >= 7, "décollage " + took + ", " + y0.ToString("0") + " → " + _rig.transform.position.y.ToString("0") + " m en " + secs.ToString("0") + " s, " + PlanetView.Bodies.Count + " planètes");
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
                float e = 0f; for (float q = 0; q < 1f; q += Time.deltaTime) { _head.localPosition = _hl; yield return null; e = Mathf.Max(e, (ship.transform.position + ship.transform.rotation * new Vector3(0, 1.42f, 0.35f) - _rig.Head.position).magnitude); } Check("Vaisseau : tête à la place du pilote", e < 0.35f, "écart " + e.ToString("0.00") + " m"); Ship.Eject();
            }
            L.Sim = R.Sim = false; L.SimStick = R.SimStick = Vector2.zero;
        }
    }
}
