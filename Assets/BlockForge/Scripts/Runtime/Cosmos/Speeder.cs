using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// Moto volante « Frelon » : elle flotte à un mètre du sol, de l'eau ou des dunes, dans tous les mondes et sur toutes les planètes.
    /// On l'appelle depuis la montre (onglet Espace), on l'enfourche avec A.
    /// Aux joysticks : gauche pour avancer, freiner et glisser, droit pour tourner. Ou comme une vraie moto : on attrape les deux
    /// poignées, on pousse un bras pour tourner, gâchette droite pour accélérer, gauche pour freiner.
    /// Poignée gauche (sans tenir le guidon) ou A en roulant : turbo et saut. A à l'arrêt : descendre.
    /// </summary>
    public sealed class Speeder : MonoBehaviour
    {
        public static Speeder Instance { get; private set; }
        public static bool Riding => Instance != null && Instance._on;
        public static float Speed => Instance != null ? new Vector3(Instance._vel.x, 0f, Instance._vel.z).magnitude : 0f;
        public static float Height => Instance != null ? Instance.transform.position.y - Instance._under : 0f;

        static readonly Vector3 Eye = new Vector3(0f, 1.12f, -0.38f), GripL = new Vector3(-0.36f, 0.60f, 0.20f), GripR = new Vector3(0.36f, 0.60f, 0.20f);
        const float Hover = 0.82f;
        bool _on, _held, _wasHeld; float _under; Vector3 _vel, _anchor = new Vector3(0f, 1.6f, 0f); float _yaw, _pitch, _roll, _steer, _thr, _clear = 9f, _boot, _ground, _nextHit, _nextDust, _nextText, _boost, _nextBoost, _snd; Vector3 _n = Vector3.up; bool _water;
        Transform _tilt, _bar, _fanL, _fanR; Material _paint, _glowM, _flameM; MeshRenderer _flame; TextMesh _dash, _prompt; AudioSource _eng; Light _lamp; readonly List<Collider> _cols = new List<Collider>(); static readonly Collider[] Hits = new Collider[24]; static readonly HashSet<Object> Done = new HashSet<Object>();

        public static void Call()
        {
            var rig = VRRig.Instance; if (rig == null || SpaceTravel.Busy || Ship.Aboard || Riding) return;
            House.Exit(false);
            if (Instance == null) { Instance = new GameObject("Moto volante").AddComponent<Speeder>(); Instance.Build(); VRRig.ExternalMove += Instance.Move; VoxelWorld.WorldReady += Instance.OnWorld; }
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward; var p = Spot(rig, ref f);
            Instance.transform.position = p + Vector3.up * (Hover + 5f); Instance._vel = Vector3.zero; Instance._yaw = Quaternion.LookRotation(Vector3.Cross(Vector3.up, f)).eulerAngles.y; Instance._snd = 0f;
            Sfx.Play("vehicle/hover_start", p, 0.8f); FX.Glow(p + Vector3.up * 4f, new Color(0.4f, 0.85f, 1f), 3f, 0.3f);
            Toast.Show("MOTO VOLANTE", "Le « Frelon » est là", "Approche-toi et appuie sur A pour l'enfourcher.", new Color(0.45f, 0.9f, 1f), 4f, "➤"); WatchMenu.Close();
        }

        /// <summary>Endroit dégagé et à peu près plat autour du joueur (d'abord devant lui) : la moto n'arrive jamais dans un talus ou un arbre.</summary>
        static Vector3 Spot(VRRig rig, ref Vector3 f)
        {
            var head = rig.Head.position; var keep = f; Vector3 best = head + f * 2.6f; float bestBad = float.MaxValue;
            foreach (float dist in new[] { 2.8f, 4f, 5.5f }) foreach (float ang in new[] { 0f, 30f, -30f, 60f, -60f, 100f, -100f, 150f, -150f })
            {
                var d = Quaternion.Euler(0f, ang, 0f) * keep; var q = head + d * dist; var along = Vector3.Cross(Vector3.up, d); float lo = float.MaxValue, hi = float.MinValue; int hits = 0;
                for (int i = -2; i <= 2; i++) for (int j = -1; j <= 1; j++) if (Physics.Raycast(q + along * (i * 1f) + d * (j * 0.45f) + Vector3.up * 1.2f, Vector3.down, out var h, 60f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { hits++; lo = Mathf.Min(lo, h.point.y); hi = Mathf.Max(hi, h.point.y); }
                if (hits < 12) continue; hi = Mathf.Max(hi, WaterAt(q, hi)); bool blocked = Physics.CheckBox(new Vector3(q.x, hi + Hover + 0.35f, q.z), new Vector3(0.65f, 0.45f, 2.2f), Quaternion.LookRotation(along), Layers.WorldMask, QueryTriggerInteraction.Ignore);
                float bad = (hi - Mathf.Max(lo, hi - 3f)) * 2f + (blocked ? 10f : 0f) + Mathf.Abs(ang) * 0.004f + dist * 0.05f + Mathf.Abs(hi - (head.y - 1.6f)) * 0.3f; if (bad < bestBad) { bestBad = bad; best = new Vector3(q.x, hi, q.z); f = d; }
                if (bad < 0.45f) return best;
            }
            if (bestBad > 1e6f && Physics.Raycast(best + Vector3.up * 2f, Vector3.down, out var g, 60f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) best.y = Mathf.Max(g.point.y, WaterAt(best, g.point.y));
            return best;
        }

        // ───────────────────────── Construction ─────────────────────────
        GameObject Piece(string n, Mesh m, Material mat, Vector3 p, Quaternion r, Vector3 s, Transform parent = null)
        {
            var g = new GameObject(n); g.layer = Layers.World; g.transform.SetParent(parent != null ? parent : _tilt, false); g.transform.localPosition = p; g.transform.localRotation = r; g.transform.localScale = s;
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat; return g;
        }
        GameObject Prim(PrimitiveType k, string n, Vector3 p, Vector3 s, Quaternion r, Material mat, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(k); DestroyImmediate(g.GetComponent<Collider>()); g.name = n; g.layer = Layers.World; g.transform.SetParent(parent != null ? parent : _tilt, false); g.transform.localPosition = p; g.transform.localRotation = r; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = mat; return g;
        }

        void Build()
        {
            _tilt = new GameObject("Corps").transform; _tilt.SetParent(transform, false); var q0 = Quaternion.identity; var one = Vector3.one; var fw = Quaternion.Euler(90f, 0f, 0f);
            _paint = Ship.Metal(Ship.PaintColor, 0.58f, 0.05f); var dark = Ship.Metal(new Color(0.07f, 0.075f, 0.085f), 0.55f, 0.6f); var steel = Ship.Metal(new Color(0.55f, 0.57f, 0.60f), 0.82f, 0.95f); var seat = Ship.Metal(new Color(0.16f, 0.10f, 0.07f), 0.38f, 0f); var rubber = Ship.Metal(new Color(0.05f, 0.05f, 0.05f), 0.2f, 0f); var copper = Ship.Metal(new Color(0.62f, 0.34f, 0.18f), 0.7f, 0.9f);
            // Carénage : long nez effilé, réservoir, coque arrière
            Piece("Carénage", Ship.Loft(new (float, float, float, float, float)[] { (-1.25f, 0.10f, 0.08f, 0.08f, 0.10f), (-1.05f, 0.20f, 0.15f, 0.15f, 0.09f), (-0.55f, 0.20f, 0.13f, 0.17f, 0.08f), (0.0f, 0.19f, 0.20f, 0.19f, 0.10f), (0.35f, 0.21f, 0.30f, 0.20f, 0.11f), (0.85f, 0.17f, 0.20f, 0.17f, 0.10f), (1.45f, 0.11f, 0.11f, 0.11f, 0.05f), (1.95f, 0.05f, 0.05f, 0.05f, 0.0f), (2.08f, 0.012f, 0.012f, 0.012f, 0.0f) }, 0f, 360f, 28, true), _paint, Vector3.zero, q0, one);
            Piece("Ventre", Ship.Loft(new (float, float, float, float, float)[] { (-0.95f, 0.13f, 0.08f, 0.10f, -0.08f), (-0.4f, 0.17f, 0.10f, 0.15f, -0.11f), (0.5f, 0.17f, 0.10f, 0.15f, -0.10f), (1.15f, 0.09f, 0.07f, 0.08f, -0.05f) }, 0f, 360f, 20, true), dark, Vector3.zero, q0, one);
            Piece("Selle", Ship.Loft(new (float, float, float, float, float)[] { (-0.98f, 0.12f, 0.10f, 0.03f, 0.26f), (-0.80f, 0.17f, 0.10f, 0.05f, 0.25f), (-0.35f, 0.16f, 0.065f, 0.05f, 0.23f), (0.02f, 0.13f, 0.06f, 0.05f, 0.24f), (0.16f, 0.07f, 0.05f, 0.03f, 0.27f) }, 0f, 360f, 20, true), seat, Vector3.zero, q0, one);
            // Lames de direction à l'avant, reliées par deux bras
            foreach (float s in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cylinder, "Bras", new Vector3(s * 0.20f, -0.02f, 1.20f), new Vector3(0.045f, 0.56f, 0.045f), Quaternion.Euler(90f, s * 15f, 0f), steel);
                Piece("Lame", Ship.Wing(0.50f, 0.85f, 0.45f, 0.18f, 0.035f, -0.10f), _paint, new Vector3(s * 0.28f, -0.04f, 1.68f), Quaternion.Euler(0f, 0f, s * 6f), new Vector3(s, 1f, 1f));
                Piece("Aileron", Ship.Wing(0.42f, 0.46f, 0.20f, 0.24f, 0.03f, 0.16f), _paint, new Vector3(s * 0.15f, 0.10f, -0.92f), q0, new Vector3(s, 1f, 1f));
                // turbines de sustentation
                Prim(PrimitiveType.Cylinder, "Turbine", new Vector3(s * 0.34f, -0.06f, 0.28f), new Vector3(0.30f, 0.07f, 0.30f), q0, steel); var fan = Prim(PrimitiveType.Cylinder, "Hélice", new Vector3(s * 0.34f, 0.0f, 0.28f), new Vector3(0.25f, 0.018f, 0.25f), q0, dark).transform; for (int b = 0; b < 3; b++) Prim(PrimitiveType.Cube, "Pale", new Vector3(0f, 0.6f, 0f), new Vector3(0.95f, 0.5f, 0.10f), Quaternion.Euler(0f, b * 60f, 0f), steel, fan); if (s < 0) _fanL = fan; else _fanR = fan;
                Prim(PrimitiveType.Cylinder, "Échappement", new Vector3(s * 0.20f, -0.02f, -0.82f), new Vector3(0.10f, 0.34f, 0.10f), Quaternion.Euler(90f, 0f, 0f), copper); Prim(PrimitiveType.Cylinder, "Embout", new Vector3(s * 0.20f, -0.02f, -1.17f), new Vector3(0.12f, 0.03f, 0.12f), Quaternion.Euler(90f, 0f, 0f), dark);
                Prim(PrimitiveType.Cube, "Repose-pied", new Vector3(s * 0.30f, -0.16f, -0.28f), new Vector3(0.16f, 0.025f, 0.24f), q0, rubber); Prim(PrimitiveType.Cylinder, "Support", new Vector3(s * 0.24f, -0.12f, -0.28f), new Vector3(0.03f, 0.06f, 0.03f), Quaternion.Euler(0f, 0f, s * 50f), steel);
            }
            // Réacteur arrière
            Prim(PrimitiveType.Cylinder, "Réacteur", new Vector3(0f, 0.10f, -1.18f), new Vector3(0.30f, 0.20f, 0.30f), fw, steel); Prim(PrimitiveType.Cylinder, "Bague", new Vector3(0f, 0.10f, -1.06f), new Vector3(0.335f, 0.045f, 0.335f), fw, _paint); Prim(PrimitiveType.Cylinder, "Tuyère", new Vector3(0f, 0.10f, -1.385f), new Vector3(0.235f, 0.012f, 0.235f), fw, Mats.Unlit(new Color(0.35f, 0.75f, 1f) * 1.3f));
            _flameM = Mats.Fx(true, Mats.GlowTex, false, false, false, 2.4f); var fl = Piece("Flamme", Ship.FlameMesh(), _flameM, new Vector3(0f, 0.10f, -1.38f), q0, one * 0.4f); _flame = fl.GetComponent<MeshRenderer>(); _flame.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Guidon : colonne, barre, poignées gainées, leviers, tableau de bord, petit pare-brise
            _bar = new GameObject("Guidon").transform; _bar.SetParent(_tilt, false); _bar.localPosition = new Vector3(0f, 0.38f, 0.36f);
            Prim(PrimitiveType.Cylinder, "Colonne", new Vector3(0f, 0.05f, -0.04f), new Vector3(0.05f, 0.14f, 0.05f), Quaternion.Euler(-35f, 0f, 0f), steel, _bar); Prim(PrimitiveType.Cylinder, "Barre", new Vector3(0f, 0.17f, -0.10f), new Vector3(0.03f, 0.27f, 0.03f), Quaternion.Euler(0f, 0f, 90f), steel, _bar);
            foreach (float s in new[] { -1f, 1f }) { Prim(PrimitiveType.Cylinder, "Coude", new Vector3(s * 0.29f, 0.195f, -0.125f), new Vector3(0.028f, 0.05f, 0.028f), Quaternion.Euler(-40f, 0f, s * 60f), steel, _bar); Prim(PrimitiveType.Cylinder, "Poignée", new Vector3(s * 0.36f, 0.22f, -0.16f), new Vector3(0.042f, 0.065f, 0.042f), Quaternion.Euler(0f, s * -12f, 90f), rubber, _bar); Prim(PrimitiveType.Cube, "Levier", new Vector3(s * 0.34f, 0.215f, -0.095f), new Vector3(0.13f, 0.01f, 0.014f), Quaternion.Euler(0f, s * 12f, 0f), steel, _bar); }
            var dq = Quaternion.Euler(38f, 0f, 0f); Prim(PrimitiveType.Cube, "Compteur", new Vector3(0f, 0.235f, -0.01f), new Vector3(0.25f, 0.13f, 0.03f), dq, dark, _bar);
            var panel = new GameObject("Écran").transform; panel.SetParent(_bar, false); panel.localPosition = new Vector3(0f, 0.235f, -0.01f) + dq * new Vector3(0f, 0f, -0.018f); panel.localRotation = dq; VRUI.Quad(panel, "Fond", Vector2.zero, new Vector2(0.235f, 0.115f), new Color(0.015f, 0.04f, 0.06f), 0f); _dash = VRUI.Label(panel, "", Vector2.zero, 0.0040f, new Color(0.45f, 0.95f, 1f), TextAnchor.MiddleCenter); _dash.alignment = TextAlignment.Center;
            var ws = Piece("Pare-brise", Ship.Loft(new (float, float, float, float, float)[] { (0.46f, 0.19f, 0.34f, 0f, 0.36f), (0.62f, 0.17f, 0.20f, 0f, 0.33f), (0.80f, 0.12f, 0.07f, 0f, 0.27f) }, 15f, 165f, 18, false), Mats.Glass(), Vector3.zero, q0, one); ws.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Phare et lueur sous la machine
            Prim(PrimitiveType.Sphere, "Phare", new Vector3(0f, 0.08f, 1.30f), new Vector3(0.15f, 0.09f, 0.22f), q0, Mats.Unlit(new Color(1f, 0.97f, 0.86f) * 1.2f));
            var lg = new GameObject("Faisceau"); lg.transform.SetParent(_tilt, false); lg.transform.localPosition = new Vector3(0f, 0.15f, 1.5f); lg.transform.localRotation = Quaternion.Euler(9f, 0f, 0f); _lamp = lg.AddComponent<Light>(); _lamp.type = LightType.Spot; _lamp.spotAngle = 62f; _lamp.innerSpotAngle = 24f; _lamp.range = 34f; _lamp.intensity = 90f; _lamp.color = new Color(1f, 0.95f, 0.84f); _lamp.shadows = LightShadows.None; _lamp.enabled = false;
            _glowM = Mats.Fx(true, Mats.GlowTex, false, false, false, 1.5f); _glowM.SetColor("_BaseColor", new Color(0.25f, 0.65f, 1f)); var gq = GameObject.CreatePrimitive(PrimitiveType.Quad); DestroyImmediate(gq.GetComponent<Collider>()); gq.name = "Lueur"; gq.transform.SetParent(transform, false); gq.transform.localPosition = new Vector3(0f, -0.55f, 0.1f); gq.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); gq.transform.localScale = new Vector3(2.0f, 3.6f, 1f); var gr = gq.GetComponent<MeshRenderer>(); gr.sharedMaterial = _glowM; gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var (c, s) in new[] { (new Vector3(0f, 0.08f, -0.2f), new Vector3(0.45f, 0.42f, 2.1f)), (new Vector3(0f, 0.02f, 1.4f), new Vector3(0.9f, 0.14f, 1.1f)) }) { var b = gameObject.AddComponent<BoxCollider>(); b.center = c; b.size = s; _cols.Add(b); } gameObject.layer = Layers.Props;      // (pas « World » : elle se prendrait elle-même pour le sol)
            _prompt = WristDisplay.MakeText(transform, "Invite", 0.017f, new Color(0.6f, 0.95f, 1f), TextAnchor.MiddleCenter); _prompt.alignment = TextAlignment.Center; _prompt.text = "A : enfourcher la moto"; _prompt.gameObject.SetActive(false);
            _eng = gameObject.AddComponent<AudioSource>(); _eng.clip = Sfx.First("vehicle/hover_loop"); _eng.loop = true; _eng.spatialBlend = 0.75f; _eng.minDistance = 2.5f; _eng.maxDistance = 60f; _eng.volume = 0f; if (_eng.clip != null) _eng.Play();
        }

        public static void Repaint() { if (Instance != null && Instance._paint != null) Instance._paint.SetColor("_BaseColor", Ship.PaintColor); }
        void OnWorld() { if (_on) { _on = false; VRRig.NoSnap = false; } Destroy(gameObject); }
        void OnDestroy() { VRRig.ExternalMove -= Move; VoxelWorld.WorldReady -= OnWorld; if (Instance == this) Instance = null; }
        public static void Eject() { if (Riding) { Instance._on = false; VRRig.NoSnap = false; foreach (var c in Instance._cols) if (c != null) c.enabled = true; } }

        // ───────────────────────── Monter / descendre ─────────────────────────
        void Mount(VRRig rig)
        {
            _on = true; _boot = Time.time + 0.5f; _vel = Vector3.zero; foreach (var c in _cols) c.enabled = false;
            _off = Mathf.DeltaAngle(0f, rig.Head.localEulerAngles.y); rig.TeleportTo(rig.transform.position, Quaternion.Euler(0f, _yaw - _off, 0f)); _anchor = rig.Head.localPosition; rig.TeleportTo(transform.position + Quaternion.Euler(0f, _yaw, 0f) * Eye - rig.transform.rotation * _anchor); VRRig.NoSnap = true;
            Sfx.Play2D("vehicle/hover_start", 0.6f); Achievements.Set("speeder", 1);
            Toast.Show("« FRELON »", "Accroche-toi !", "Joystick gauche : avancer, freiner  ·  droit : tourner\nOu attrape le guidon à deux mains : gâchette droite pour accélérer\nA en roulant : turbo et saut  ·  A à l'arrêt : descendre", new Color(0.45f, 0.9f, 1f), 7f, "➤");
        }
        float _off;
        void Dismount(VRRig rig)
        {
            _on = false; _boot = Time.time + 0.5f; VRRig.NoSnap = false; _vel = Vector3.zero; var side = transform.position + Quaternion.Euler(0f, _yaw, 0f) * new Vector3(-1.3f, 0f, -0.2f);
            if (Physics.Raycast(side + Vector3.up * 1.5f, Vector3.down, out var h, 12f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) side.y = h.point.y + 0.05f;
            rig.TeleportTo(side); foreach (var c in _cols) c.enabled = true; Sfx.Play("vehicle/hover_stop", transform.position, 0.6f); _snd = 0f;
        }

        // ───────────────────────── Conduite ─────────────────────────
        static float WaterAt(Vector3 p, float ground)
        {
            var w = VoxelWorld.Instance; float s = VoxelWorld.SeaLevel + 0.88f; if (w == null) return ground;
            if (PlanetView.FlatOut(p) > 0.5f) { if (!DistantLands.HasSea) return ground; float under = s - PlanetView.TrueY(new Vector3(p.x, ground, p.z)); return under > 0f ? ground + under : ground; }      // (la mer suit la courbure de la planète)
            if (ground > s) return ground;
            for (float y = s - 0.1f; y > ground && y > s - 12f; y -= 1f) if (w.IsWater(new Vector3(p.x, y, p.z))) return y + 0.1f; return ground;
        }

        /// <summary>Hauteur du terrain sous et devant la moto : elle s'élève avant d'arriver sur la marche ou la colline.</summary>
        float Terrain(Vector3 pos, Vector3 dir, float speed, out Vector3 normal, out bool water)
        {
            float best = -9999f; normal = Vector3.zero; water = false; float look = 1.6f + speed * 0.42f; var right = new Vector3(dir.z, 0f, -dir.x);
            for (int i = 0; i < 7; i++)
            {
                var off = i == 0 ? Vector3.zero : i == 1 ? dir * 1.3f : i == 2 ? -dir * 1.0f : i == 3 ? dir * look : i == 4 ? dir * (look * 0.6f) : i == 5 ? dir * 0.8f + right * 0.55f : dir * 0.8f - right * 0.55f;
                var o = pos + off + Vector3.up * 2.6f; if (!Physics.Raycast(o, Vector3.down, out var h, 400f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                float y = WaterAt(h.point, h.point.y); if (i == 0) _under = y; if (i < 3) { if (y > h.point.y + 0.01f) { water = true; normal += Vector3.up; } else normal += h.normal; } if (i >= 3 && y > pos.y + 2.3f) continue; best = Mathf.Max(best, y);
            }
            normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up; return best;
        }

        bool Move(VRRig rig, float dt, out Vector3 vel)
        {
            vel = Vector3.zero; if (!_on) return false;
            if (dt < 1e-5f) return true;
            var L = XRInput.Left; var R = XRInput.Right; bool menu = GameMenu.AnyOpen; _yaw = rig.transform.eulerAngles.y + _off; var q = Quaternion.Euler(0f, _yaw, 0f); var f = q * Vector3.forward; var r = q * Vector3.right;
            // Guidon tenu à deux mains : l'écart avant / arrière entre les deux mains donne l'angle
            var lp = Quaternion.Inverse(q) * (rig.TrackingToWorld(L.Position) - transform.position); var rp = Quaternion.Inverse(q) * (rig.TrackingToWorld(R.Position) - transform.position);
            bool near = (lp - GripL).sqrMagnitude < (_held ? 0.20f : 0.05f) && (rp - GripR).sqrMagnitude < (_held ? 0.20f : 0.05f); _held = !menu && L.GripHeld && R.GripHeld && near && rig.LeftHand.Held == null && rig.RightHand.Held == null;
            if (_held != _wasHeld) { _wasHeld = _held; if (_held) { L.Haptic(0.5f, 0.06f); R.Haptic(0.5f, 0.06f); Sfx.Play2D("ui/equip", 0.3f, 1.3f); } }
            float gas = menu ? 0f : L.Stick.y, slide = menu ? 0f : L.Stick.x, turn = 0f;
            if (_held) { turn = Mathf.Clamp(Mathf.Atan2(lp.z - rp.z, Mathf.Max(0.2f, rp.x - lp.x)) / 0.55f, -1f, 1f); if (Mathf.Abs(turn) < 0.08f) turn = 0f; gas = Mathf.Abs(gas) > 0.2f ? gas : R.Trigger - L.Trigger; rig.TurnBy(turn * Mathf.Lerp(95f, 62f, Speed / 34f) * dt); }
            _steer = Mathf.Lerp(_steer, _held ? turn : menu ? 0f : R.Stick.x, 1f - Mathf.Exp(-dt * 7f));
            // Turbo et saut
            var flat = new Vector3(_vel.x, 0f, _vel.z); float sp = flat.magnitude;
            if (!menu && Time.time > _nextBoost && (R.PrimaryDown && sp > 6.5f || L.GripHeld && !_held && gas > 0.5f && _boost <= 0f)) { _boost = 1.6f; _nextBoost = Time.time + 2.4f; if (R.PrimaryDown && _clear < 2.2f) _vel.y = 7.5f; Sfx.Play2D("vehicle/hover_boost", 0.7f); L.Haptic(0.8f, 0.2f); R.Haptic(0.8f, 0.2f); }
            else if (!menu && R.PrimaryDown && Time.time > _boot && sp <= 6.5f) { Dismount(rig); return true; }
            _boost = Mathf.Max(0f, _boost - dt); float top = (_boost > 0f ? 46f : 30f) * (1f + 0.15f * PlayerPrefs.GetInt("bf_up_speed", 0));
            var want = f * (gas > 0f ? gas * top : gas * 10f) + r * slide * 9f; if (_boost > 0f && gas > -0.2f) want = f * top + r * slide * 9f;
            // la machine dérape un peu : l'élan tourne moins vite que le nez
            float acc = want.sqrMagnitude > flat.sqrMagnitude ? (_boost > 0f ? 3.2f : 1.15f) : gas < -0.2f && Vector3.Dot(flat, f) > 1f ? 2.8f : 1.15f; flat = Vector3.Lerp(flat, want, 1f - Mathf.Exp(-dt * acc)); var along = f * Vector3.Dot(flat, f); flat = Vector3.Lerp(flat, along + (flat - along) * Mathf.Exp(-dt * 3.4f), 1f);
            _thr = Mathf.Lerp(_thr, Mathf.Clamp01(Mathf.Abs(gas)) + (_boost > 0f ? 0.6f : 0f), dt * 5f);
            // Sustentation : ressort vers la bonne hauteur, gravité quand le sol se dérobe
            var pos = transform.position; var dir = flat.sqrMagnitude > 1f ? flat.normalized : f; float gy = Terrain(pos, dir, flat.magnitude, out var nrm, out _water); _ground = gy; _clear = pos.y - gy; _n = Vector3.Slerp(_n, nrm, dt * 6f); float g = 13f * Mathf.Max(0.25f, SpaceTravel.GravityFactor) * Settings.Gravity;
            float y = gy + Hover + Mathf.Sin(Time.time * 2.3f) * 0.03f - pos.y; if (gy < -9000f) _vel.y = Mathf.Lerp(_vel.y, 0f, dt); else if (y > -0.5f && _vel.y < 5f) _vel.y = Mathf.Lerp(_vel.y, Mathf.Clamp(y * (y > 0f ? 9f : 5f), -7f, 15f), 1f - Mathf.Exp(-dt * 11f)); else _vel.y = Mathf.Max(_vel.y - g * dt, -38f);
            if (y < -3f && _vel.y < -6f && _clear < 9f) _vel.y = Mathf.Max(_vel.y, -Mathf.Max(3f, (_clear - Hover) * 2.6f));       // coussin d'air à l'atterrissage
            if (Height < 0.15f && Height > -6f) _vel.y = Mathf.Max(_vel.y, Mathf.Min((0.35f - Height) / dt, 22f));      // jamais dans le sol
            // Obstacles devant : on rebondit, et on a mal si on arrive trop vite
            sp = flat.magnitude; if (sp > 1f && Physics.SphereCast(pos + Vector3.up * 0.35f - dir * 0.4f, 0.42f, dir, out var hit, 1.9f + sp * dt * 1.5f, Layers.WorldMask, QueryTriggerInteraction.Ignore) && hit.distance > 0f && hit.normal.y < 0.55f && !hit.collider.transform.IsChildOf(transform))
            {
                float into = Vector3.Dot(flat, -hit.normal); var hn = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized; if (into > 0f) flat += hn * into * (into > 9f ? 1.35f : 1.02f);
                if (into > 7f && Time.time > _nextHit) { _nextHit = Time.time + 0.5f; Sfx.Play(into > 17f ? "vehicle/car_crash" : "combat/clang", hit.point, Mathf.Clamp01(into / 24f), 0.85f); FX.Sparks(hit.point, 14); FX.Dust(hit.point, new Color(0.6f, 0.56f, 0.5f), 10); L.Haptic(0.9f, 0.18f); R.Haptic(0.9f, 0.18f); _boost = 0f; if (into > 20f) rig.Damage((into - 18f) * 1.6f); }
            }
            _vel = new Vector3(flat.x, _vel.y, flat.z); vel = _vel; RunOver(rig, pos, dir, sp); Trail(pos, dir, sp); return true;
        }

        /// <summary>Percute ce qui se trouve devant : personnages projetés (os brisés à grande vitesse), animaux, objets.</summary>
        void RunOver(VRRig rig, Vector3 pos, Vector3 dir, float sp)
        {
            if (sp < 6f) return; int n = Physics.OverlapSphereNonAlloc(pos + dir * 1.5f + Vector3.up * 0.3f, 0.95f, Hits, (1 << Layers.Enemy) | (1 << Layers.Props), QueryTriggerInteraction.Ignore); if (n == 0) return; Done.Clear();
            for (int i = 0; i < n; i++)
            {
                var part = Hits[i].GetComponentInParent<RagdollPart>(); if (part != null && part.Owner != null) { if (!Done.Add(part.Owner) || !part.Owner.RunOver(part, _vel, sp)) continue; XRInput.Left.Haptic(0.7f, 0.1f); XRInput.Right.Haptic(0.7f, 0.1f); continue; }
                var an = Hits[i].GetComponentInParent<Animal>(); if (an != null) { if (Done.Add(an)) { var ab = an.GetComponent<Rigidbody>(); if (ab != null) ab.AddForce((dir + Vector3.up * 0.4f) * sp * 0.25f, ForceMode.VelocityChange); } continue; }
                var rb = Hits[i].attachedRigidbody; if (rb != null && !rb.isKinematic && rb != rig.LeftHand.Held && rb != rig.RightHand.Held && Done.Add(rb)) rb.AddForce((dir + Vector3.up * 0.3f) * sp * Mathf.Clamp(30f / Mathf.Max(1f, rb.mass), 0.1f, 1f), ForceMode.VelocityChange);
            }
        }

        void Trail(Vector3 pos, Vector3 dir, float sp)
        {
            if (Time.time < _nextDust || _clear > 2.4f || sp < 3f) return; _nextDust = Time.time + Mathf.Lerp(0.16f, 0.05f, sp / 34f); var p = new Vector3(pos.x, _ground + 0.05f, pos.z) - dir * 0.9f;
            if (_water) { FX.Splash(p + new Vector3(dir.z, 0f, -dir.x) * Random.Range(-0.5f, 0.5f)); return; }
            var w = VoxelWorld.Instance; var c = new Color(0.55f, 0.50f, 0.42f); if (w != null && PlanetView.FlatOut(pos) < 0.5f) { var b = w.Get(VoxelWorld.ToBlock(new Vector3(pos.x, _ground - 0.3f, pos.z))); if (b != Block.Air) c = Color.Lerp(Blocks.Get(b).Debris, c, 0.4f); } FX.Dust(p, c, 3);
        }

        void LateUpdate()
        {
            var rig = VRRig.Instance; if (rig == null) return; float dt = Time.deltaTime;
            if (_on) { var q = Quaternion.Euler(0f, _yaw, 0f); if (Time.time < _boot) _anchor = rig.Head.localPosition; transform.position = rig.transform.position + rig.transform.rotation * _anchor - q * Eye; }
            else
            {
                float gy = Terrain(transform.position, Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward, 0f, out var nrm, out _water); _ground = gy; _clear = transform.position.y - gy; _n = Vector3.Slerp(_n, nrm, dt * 5f); float y = gy + Hover * 0.75f + Mathf.Sin(Time.time * 1.7f) * 0.035f; if (gy > -9000f) transform.position = new Vector3(transform.position.x, Mathf.Lerp(transform.position.y, y, 1f - Mathf.Exp(-dt * 3f)), transform.position.z); _thr = Mathf.Lerp(_thr, 0f, dt * 3f); _steer = Mathf.Lerp(_steer, 0f, dt * 4f);
                bool near = (rig.Head.position - (transform.position + Vector3.up * 0.9f)).sqrMagnitude < 2.3f * 2.3f && !GameMenu.AnyOpen && !Ship.Aboard; if (_prompt.gameObject.activeSelf != near) _prompt.gameObject.SetActive(near);
                if (near) { VRRig.OfferAction(); _prompt.transform.position = transform.position + Vector3.up * 1.15f; _prompt.transform.rotation = Quaternion.LookRotation(_prompt.transform.position - rig.Head.position); if (XRInput.Right.PrimaryDown && Time.time > _boot) { _prompt.gameObject.SetActive(false); Mount(rig); } }
            }
            // Penchée dans les virages, cabrée à l'accélération, parallèle à la pente (seule la machine bouge, pas l'horizon)
            var yr = Quaternion.Euler(0f, _yaw, 0f); transform.rotation = yr; var lv = Quaternion.Inverse(yr) * _vel; var ln = Quaternion.Inverse(yr) * _n; float sp = Speed;
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(Mathf.Atan2(ln.z, ln.y) * Mathf.Rad2Deg * 0.6f - _thr * 3f - Mathf.Clamp(lv.y, -8f, 8f) * 1.3f, -20f, 20f), dt * 5f); _roll = Mathf.Lerp(_roll, Mathf.Clamp(-_steer * Mathf.Lerp(6f, 24f, sp / 26f) - lv.x * 0.7f, -28f, 28f), dt * 5f); _tilt.localRotation = Quaternion.Euler(_pitch, 0f, _roll);
            _bar.localRotation = Quaternion.Euler(0f, _steer * 24f, 0f); float spin = (400f + 900f * _thr + sp * 25f) * dt; _fanL.Rotate(0f, spin, 0f, Space.Self); _fanR.Rotate(0f, -spin, 0f, Space.Self);
            float k = (_on ? 0.35f : 0.12f) + _thr * 0.8f + (_boost > 0f ? 0.9f : 0f); k *= 0.9f + 0.2f * Mathf.PerlinNoise(Time.time * 24f, 2f); _flame.transform.localScale = new Vector3(0.36f, 0.36f, 0.2f + k * 0.75f); _flameM.SetColor("_BaseColor", Color.Lerp(new Color(0.3f, 0.65f, 1f), new Color(1f, 0.7f, 0.4f), _boost > 0f ? 0.7f : 0f)); _glowM.SetColor("_BaseColor", new Color(0.20f, 0.55f, 0.95f) * Mathf.Clamp01(1.3f - _clear * 0.5f) * (0.5f + 0.5f * Mathf.Clamp01(_thr)));
            bool night = EnvironmentController.Night > 0.35f || SkySystem.Indoor > 0.6f; if (_lamp.enabled != (night && _on)) _lamp.enabled = night && _on;
            if (_eng != null) { _snd = Mathf.MoveTowards(_snd, 1f, dt * 0.7f); float far = (rig.Head.position - transform.position).sqrMagnitude; _eng.volume = Mathf.Lerp(_eng.volume, (_on ? 0.22f + 0.38f * Mathf.Clamp01(_thr) : far < 400f ? 0.10f : 0f) * _snd * Settings.SfxVolume, dt * 5f); _eng.pitch = Mathf.Lerp(_eng.pitch, 0.72f + 0.45f * Mathf.Clamp01(_thr) + sp * 0.014f, dt * 4f); }
            if (Time.time > _nextText) { _nextText = Time.time + 0.12f; _dash.text = "<size=92>" + Mathf.RoundToInt(sp * 3.6f) + "</size> km/h\n" + (_boost > 0f ? "TURBO" : Time.time < _nextBoost ? "Turbo : recharge" : "Turbo prêt"); }
        }
    }
}
