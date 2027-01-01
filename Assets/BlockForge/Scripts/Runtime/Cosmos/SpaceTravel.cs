using System.Collections;
using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// Voyage spatial, sur toutes les maps : on monte (en volant, ou avec « Décoller »), on traverse les nuages puis
    /// l'atmosphère, on vole librement dans l'espace et on entre dans l'atmosphère d'une autre planète, qui est
    /// générée pendant la rentrée. Pilote automatique et hyperespace vers d'autres systèmes depuis la montre.
    /// </summary>
    public sealed class SpaceTravel : MonoBehaviour
    {
        public static SpaceTravel Instance { get; private set; }

        enum Mode { Libre, Decollage, Croisiere, Transition, Descente }
        Mode _mode;
        PlanetView.Body _target; int _targetIndex = -1; bool _goHome;
        float _speed, _modeT, _heat, _heatShown, _ov, _ovTarget, _hyper;
        Vector3 _steer;
        Transform _shell; Material _base, _fire; MeshRenderer _baseR, _fireR;
        float _nextHaptic, _nextHazard, _nextLabel; bool _inSpace, _deckAbove; int _landedFor = -1;
        ParticleSystem _air; AirFx _airKind;
        readonly List<(TextMesh t, PlanetView.Body b)> _labels = new List<(TextMesh, PlanetView.Body)>();
        Transform _labelRoot;
        AudioSource _rumble;

        public static bool Busy => Instance != null && Instance._mode == Mode.Transition;
        public static bool Auto => Instance != null && (Instance._mode == Mode.Decollage || Instance._mode == Mode.Croisiere);
        public static string Status { get; private set; } = "";
        public static string Diag() => "mode=" + (Instance != null ? Instance._mode.ToString() : "absent") + " alt=" + Mathf.RoundToInt(Altitude) + " libre=" + FreeFlight + " vol=" + PowerSystem.Flying + " déplacement=" + VRRig.Branch + " vitesse=" + (VRRig.Instance != null ? VRRig.Instance.Velocity.ToString("0.0") : "") + " menu=" + GameMenu.AnyOpen + " image=" + (Time.smoothDeltaTime * 1000f).ToString("0") + " ms";

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Voyage spatial").AddComponent<SpaceTravel>();
            VRRig.ExternalMove += Instance.Move;
            VoxelWorld.WorldReady += () => { if (Instance != null) Instance.OnWorld(); };
            Instance.OnWorld();
        }

        static float Altitude => VRRig.Instance != null ? PlanetView.TrueY(VRRig.Instance.Head.position) - PlanetView.Base : 0f;

        /// <summary>Hors de l'atmosphère, tout le monde peut voler librement (plus de gravité).</summary>
        public static bool FreeFlight
        {
            get
            {
                var w = VoxelWorld.Instance; if (w == null || Instance == null) return false;
                if (Instance._mode == Mode.Transition || Ship.Aboard) return false;
                float alt = Altitude; if (Station.Inside(VRRig.Instance.transform.position + Vector3.up * 0.3f)) return false;
                if (w.CurrentMap == 2) return alt > 330f;
                return (alt > 300f || PlanetView.FlatOut(VRRig.Instance.Head.position) > 2300f) && Instance._mode == Mode.Libre;
            }
        }

        /// <summary>Plus on est loin de tout, plus on va vite (et on ralentit tout seul en approchant d'une planète).</summary>
        public static float SpeedFactor(Vector3 pos)
        {
            float clear = Mathf.Max(0f, PlanetView.TrueY(pos) - PlanetView.Base - 60f);
            if (PlanetView.Nearest(pos, out float d) != null) clear = Mathf.Min(clear, Mathf.Max(0f, d - 200f));
            clear = Mathf.Min(clear, Mathf.Max(0f, SpaceLife.Clear(pos) - 12f) * 1.7f);
            return Mathf.Clamp(1f + clear / 110f, 1f, 55f);
        }

        /// <summary>Gravité ressentie : celle de la planète, presque nulle dans l'espace.</summary>
        public static float GravityFactor
        {
            get
            {
                var w = VoxelWorld.Instance; if (w == null) return 1f;
                float g = StarSystem.Here.Gravity, alt = Altitude; if (Station.Exists && Station.Inside(VRRig.Instance.transform.position + Vector3.up * 0.3f)) return 0.9f;
                if (w.CurrentMap == 2) return alt > 330f ? 0.1f : 1f;
                return g * Mathf.Lerp(1f, 0.08f, Mathf.InverseLerp(260f, 1200f, alt));
            }
        }

        // ───────────────────────── Ordres (montre, live) ─────────────────────────
        public static void Launch() { if (Instance != null && !Busy) Instance.StartLaunch(-1, false); }
        /// <summary>Pilote automatique vers une planète du système (index), ou la Terre.</summary>
        public static void GoTo(int planet) { if (Instance == null || Busy) return; var s = StarSystem.Current; Instance.StartLaunch(planet, planet >= 0 && planet < s.Planets.Count && s.Planets[planet].Home); }
        /// <summary>Pilote automatique jusqu'à l'entrée de la station orbitale.</summary>
        public static void GoStation() { if (Instance == null || Busy) return; if (!Station.Here) { Toast.Show("STATION", "Aucune station ici", "Il n'y a pas de station autour de cette planète. Essaie-en une autre !", new Color(1f, 0.7f, 0.3f), 3.5f, "✦"); return; } Instance.StartLaunch(-1, false); Instance._toStation = true; }
        bool _toStation; Vector3 _cruise;
        public static void GoHome() { if (Instance != null && !Busy) Instance.StartCoroutine(Instance.Transition(null, true, 0, 0, 520f)); }
        public static void Warp(int system) { if (Instance != null && !Busy) Instance.StartCoroutine(Instance.Hyper(system)); }
        public static void Cancel() { if (Instance != null && !Busy) { Instance._mode = Mode.Libre; Status = ""; } }

        void StartLaunch(int target, bool home)
        {
            var rig = VRRig.Instance; if (rig == null) return;
            House.Exit(true);
            _targetIndex = target; _goHome = home; _target = null; _toStation = false; _cruise = Vector3.zero;
            _mode = Mode.Decollage; _modeT = 0f; _speed = Mathf.Max(0f, rig.VerticalSpeed);
            Status = "Décollage";
            Toast.Show("DÉCOLLAGE", target >= 0 ? "Cap sur " + StarSystem.Current.Planets[target].Name : "Direction l'espace", "Joystick : orienter  ·  Montre : annuler", new Color(0.4f, 0.75f, 1f), 3.5f, "▲", "power/charge");
            Sfx.Play("power/sonic", rig.transform.position, 0.8f, 0.7f);
            FX.Dust(rig.transform.position, new Color(0.7f, 0.68f, 0.62f), 40); FX.Dust(rig.transform.position, new Color(0.7f, 0.68f, 0.62f), 40);
            WatchMenu.Close();
        }

        // ───────────────────────── Déplacement imposé (décollage, croisière, descente) ─────────────────────────
        bool Move(VRRig rig, float dt, out Vector3 vel)
        {
            vel = Vector3.zero;
            if (_mode == Mode.Libre) return false;
            var head = rig.Head; var st = XRInput.Left.Stick;
            _modeT += dt;
            var side = head.forward * st.y + head.right * st.x;
            switch (_mode)
            {
                case Mode.Decollage:
                {
                    float top = VoxelWorld.Instance.CurrentMap == CityBuilder.Map ? 2100f : 1550f; if (_toStation && VoxelWorld.Instance.CurrentMap == 2) top = 420f;
                    _speed = Mathf.Min(_speed + (6f + _modeT * 16f) * dt, 260f);
                    vel = Vector3.up * _speed + new Vector3(side.x, 0f, side.z) * (6f + _speed * 0.15f);
                    if (Altitude > top)
                    {
                        if (_toStation && Station.Exists) { _mode = Mode.Croisiere; _modeT = 0f; Status = "Cap sur " + Station.StationName; }
                        else if (_targetIndex >= 0 && (_target = FindTarget()) != null) { _mode = Mode.Croisiere; _modeT = 0f; Status = "Cap sur " + _target.Def.Name; }
                        else { _mode = Mode.Libre; Status = ""; }
                    }
                    return true;
                }
                case Mode.Croisiere:
                {
                    if (_toStation)
                    {
                        var ts = Station.Entrance - head.position; float ds = ts.magnitude; if (!Station.Exists || ds < 3f) { _mode = Mode.Libre; Status = ""; _toStation = false; if (Station.Exists) Toast.Show("ARRIVÉE", Station.StationName, "Entre dans le hangar et pose-toi sur la piste.", new Color(0.5f, 0.85f, 1f), 4f, "✦"); return false; }
                        _speed = Mathf.MoveTowards(_speed, Mathf.Clamp(ds * 0.8f, 2f, 420f), (ds * 0.8f > _speed ? 160f : 700f) * dt); vel = ts / ds * _speed; return true;
                    }
                    if (_target == null || _target.T == null) { _mode = Mode.Libre; return false; }
                    var to = _target.Pos - head.position; float d = to.magnitude - _target.R;
                    float want = Mathf.Clamp(d * 0.55f, 120f, 1500f);
                    _speed = Mathf.MoveTowards(_speed, want, (want > _speed ? 260f : 900f) * dt);
                    // la planète de départ est sur le chemin : on la contourne
                    var dir = to.normalized; var oc = head.position - PlanetView.Center; float tc = -Vector3.Dot(oc, dir), safe = PlanetView.Radius + 1100f;
                    if (tc > 0f && tc < to.magnitude) { var cp = oc + dir * tc; float cl = cp.magnitude; if (cl < safe) { var outw = cl > 50f ? cp / cl : oc.normalized; outw = (outw + oc.normalized * 0.6f).normalized; dir = (dir + outw * Mathf.Lerp(0.2f, 2.4f, (safe - cl) / 1400f)).normalized; } }
                    _cruise = _cruise.sqrMagnitude < 0.1f ? dir : Vector3.Slerp(_cruise, dir, 1f - Mathf.Exp(-dt * 1.8f)).normalized;
                    vel = _cruise * _speed;
                    return true;
                }
                case Mode.Descente:
                {
                    // Descente assistée : on ralentit en approchant du sol, le joystick choisit où se poser
                    var w = VoxelWorld.Instance; var p = rig.transform.position;
                    float ground = GroundUnder(p);
                    float h = p.y - ground;
                    if (rig.Grounded && h < 2f && _modeT > 0.5f) { Land(rig); return false; }
                    float v = Mathf.Clamp(h * 0.42f, 2.2f, 130f);
                    _speed = Mathf.MoveTowards(_speed, v, (v > _speed ? 40f : 220f) * dt);
                    var f = head.forward; f.y = 0f; var r = Vector3.Cross(Vector3.up, f.normalized);
                    var lateral = (f.normalized * st.y + r * st.x) * Mathf.Clamp(h * 0.3f, 4f, 45f);
                    // ramène vers la zone d'atterrissage
                    var c = w != null ? w.SpawnPoint() : p; var back = new Vector3(c.x - p.x, 0f, c.z - p.z);
                    if (st.sqrMagnitude < 0.02f && h > 6f) lateral += Vector3.ClampMagnitude(back * 0.35f, 24f);
                    vel = Vector3.down * _speed + lateral;
                    if (w != null && w.IsWater(p + Vector3.up * 0.6f)) { _mode = Mode.Libre; Status = ""; return false; }
                    return true;
                }
                default: return true;    // transition : immobile
            }
        }

        static float GroundUnder(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 900f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return PlanetView.Base - 2f;
        }

        void Land(VRRig rig)
        {
            _mode = Mode.Libre; Status = "";
            FX.Dust(rig.transform.position, new Color(0.7f, 0.66f, 0.6f), 30);
            Sfx.Play("world/land", rig.transform.position, 0.8f, 0.8f);
            XRInput.Left.Haptic(0.6f, 0.15f); XRInput.Right.Haptic(0.6f, 0.15f);
        }

        PlanetView.Body FindTarget()
        {
            var s = StarSystem.Current; if (_targetIndex < 0 || _targetIndex >= s.Planets.Count) return null;
            var d = s.Planets[_targetIndex];
            foreach (var b in PlanetView.Bodies) if (b.Def == d) return b;
            return null;
        }

        // ───────────────────────── Boucle ─────────────────────────
        void Update()
        {
            var rig = VRRig.Instance; var w = VoxelWorld.Instance;
            if (rig == null || w == null) return;
            float dt = Time.deltaTime, alt = Altitude, space = EnvironmentController.Space;
            var vel = rig.Velocity; float speed = vel.magnitude;
            var here = StarSystem.Here;

            // Frottement de l'atmosphère : flammes autour du joueur quand il va très vite
            float heat = 0f;
            if (!here.Airless && alt > 60f && w.CurrentMap != 2) heat = Mathf.Clamp01((speed - 75f) / 160f) * Mathf.Clamp01(1f - Mathf.InverseLerp(700f, 1500f, alt)) * Mathf.Clamp01((alt - 60f) / 120f);
            float near = float.MaxValue; PlanetView.Body nb = null;
            if (_mode != Mode.Transition && (alt > 250f || PlanetView.FlatOut(rig.Head.position) > 2500f))
            {
                nb = PlanetView.Nearest(rig.Head.position, out near);
                if (nb != null && nb.Def.AtmoK > 0.1f) heat = Mathf.Max(heat, Mathf.Clamp01(Mathf.InverseLerp(1000f, 330f, near)) * 0.95f);
                if (nb != null && near < 330f) { StartEntry(nb, rig); }
                else if (PlanetView.Ours != null && PlanetView.FlatOut(rig.Head.position) > 2500f) { float a2 = alt; if (!here.Airless) heat = Mathf.Max(heat, Mathf.InverseLerp(900f, 320f, a2) * 0.9f); if (a2 < 320f) StartEntry(PlanetView.Ours, rig); }   // un autre endroit de la même planète
            }
            _heat = Mathf.MoveTowards(_heat, heat, dt * 1.2f);
            if (_heat > 0.05f && Time.time > _nextHaptic) { _nextHaptic = Time.time + 0.06f; XRInput.Left.Haptic(_heat * 0.35f, 0.05f); XRInput.Right.Haptic(_heat * 0.35f, 0.05f); }
            UpdateShell(rig, vel);

            // Zones traversées
            bool sp = space > 0.85f && !here.Airless || here.Airless && alt > 700f;
            if (sp && !_inSpace) { _inSpace = true; Achievements.Set("space", 1); if (_mode == Mode.Libre || _mode == Mode.Decollage) Toast.Show("ALTITUDE " + Mathf.RoundToInt(alt) + " M", "Espace", "Regarde une planète et pousse le joystick gauche : tu y vas en volant.\nBras tendus devant : vitesse maximale.", new Color(0.55f, 0.75f, 1f), 6f, "✦"); }
            if (!sp && _inSpace && alt < 500f) _inSpace = false;

            // Chute libre depuis très haut : la descente se fait toute seule, en douceur
            if (_mode == Mode.Libre && alt > 90f && alt < 300f && rig.VerticalSpeed < -38f && w.CurrentMap != 2 && !PowerSystem.Flying && !Ship.Aboard) { _mode = Mode.Descente; _modeT = 0f; _speed = -rig.VerticalSpeed; Status = "Descente assistée"; }
            if (_mode == Mode.Descente && PowerSystem.Flying) { _mode = Mode.Libre; Status = ""; }

            // Premier pas au sol
            int id = w.IsPlanet ? StarSystem.Current.Id * 100 + Settings.PlanetIndex : -1;
            if (id != _landedFor && id >= 0 && rig.Grounded && alt < 60f && _mode == Mode.Libre)
            {
                _landedFor = id;
                if (here.Type == PlanetType.Lune) Achievements.Set("moon", 1);
            }
            Hazards(rig, w, here);
            UpdateAir(rig, here, space);
            UpdateLabels(rig, space, alt);
        }

        void StartEntry(PlanetView.Body b, VRRig rig)
        {
            var n = Quaternion.Inverse(b.T.rotation) * (rig.Head.position - b.Pos).normalized;
            float lon = Mathf.Atan2(n.z, n.x), lat = Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f));
            int sx = Mathf.RoundToInt(lon / (2f * Mathf.PI) * 42000f / 64f) * 64, sz = Mathf.RoundToInt(lat / Mathf.PI * 21000f / 64f) * 64;
            StartCoroutine(Transition(b.Def, b.Def.Home, sx, sz, 560f));
        }

        // ───────────────────────── Entrée dans une planète ─────────────────────────
        IEnumerator Transition(PlanetDef p, bool home, int sx, int sz, float arriveAlt)
        {
            if (_mode == Mode.Transition) yield break;
            _mode = Mode.Transition; Status = "Entrée dans l'atmosphère";
            var rig = VRRig.Instance; var w = VoxelWorld.Instance;
            bool air = home || p.AtmoK > 0.1f;
            SetShellColors(home ? StarSystem.HomeEarth : p);
            _ovTarget = 1f; _heat = air ? 1f : 0f;
            if (air) Sfx.Play2D("ship/entry", 0.9f, 1f);
            for (float t = 0; t < 0.9f; t += Time.unscaledDeltaTime) yield return null;
            // les objets du monde quitté disparaissent
            var inHand = new List<GameObject>();
            foreach (var h in new[] { rig.LeftHand, rig.RightHand }) if (h != null && h.Held != null) inHand.Add(h.Held.transform.root.gameObject);
            Sandbox.Instance?.ClearSpawned(true);
            foreach (var a in FindObjectsByType<Enemies.Animal>(FindObjectsSortMode.None)) if (a != null && !a.Immortal) Destroy(a.gameObject);
            foreach (var e in Enemies.RagdollEnemy.All.ToArray()) if (e != null) Destroy(e.gameObject);
            SurvivalMode.Abort();
            if (home) yield return w.TravelHome();
            else { Settings.PlanetIndex = p.Index; yield return w.TravelTo(p, sx, sz); }
            var here = StarSystem.Here;
            var c = w.SpawnPoint();
            rig.TeleportTo(new Vector3(c.x, PlanetView.Base + arriveAlt, c.z), null);
            yield return null;
            Sandbox.Instance?.RebuildStart();
            EnvironmentController.Instance?.Apply();
            if (home) Toast.Show("RETOUR À LA MAISON", "Terre", "Tes constructions t'attendent là où tu les as laissées.", new Color(0.4f, 0.75f, 1f), 5f, "●");
            else Discover(here);
            for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime) yield return null;
            _ovTarget = 0f; _heat = air ? 0.9f : 0f;
            _speed = 90f; _modeT = 0f;
            _mode = arriveAlt > 1000f || Ship.Aboard ? Mode.Libre : Mode.Descente;
            Status = _mode == Mode.Descente ? "Descente assistée" : "";
            _target = null; _targetIndex = -1;
        }

        void Discover(PlanetDef p)
        {
            string key = "bf_disc_" + StarSystem.Current.Id + "_" + p.Index;
            bool first = PlayerPrefs.GetInt(key, 0) == 0;
            if (first) { Credits.Add(60); PlayerPrefs.SetInt(key, 1); PlayerPrefs.SetInt("bf_disc_n", DiscoveredCount + 1); Achievements.Add("planet"); }
            Toast.Show(first ? "NOUVELLE PLANÈTE DÉCOUVERTE" : p.TypeName.ToUpper(), DisplayName(p), p.TypeName + "  ·  Gravité " + p.Gravity.ToString("0.00") + " g\nClimat : " + p.Climate + "\nFlore : " + p.FloraText + "   Faune : " + p.FaunaText + "\nRessource : " + p.Resource,
                Color.Lerp(p.Atmo, Color.white, 0.25f), 9f, "●", "ui/discover");
        }

        public static int DiscoveredCount => PlayerPrefs.GetInt("bf_disc_n", 0);
        public static bool Discovered(int system, int planet) => PlayerPrefs.GetInt("bf_disc_" + system + "_" + planet, 0) == 1;

        /// <summary>Nom affiché : les planètes peuvent porter le nom des meilleurs donateurs du live.</summary>
        public static string DisplayName(PlanetDef p)
        {
            if (p.Home || !Settings.DonorPlanets) return p.Name;
            var top = Live.LivePantheon.Top(12); int k = (p.Index - 1 + StarSystem.Current.Id * 3);
            if (top == null || top.Count == 0 || k < 0 || k >= top.Count) return p.Name;
            return p.Name + " ♛ " + top[k].name;
        }

        // ───────────────────────── Hyperespace ─────────────────────────
        IEnumerator Hyper(int system)
        {
            _mode = Mode.Transition; Status = "Hyperespace";
            system = Mathf.Max(0, system);
            var rig = VRRig.Instance;
            Toast.Show("HYPERESPACE", system == 0 ? "Système solaire" : StarSystem.Generate(system).Name, "Accroche-toi…", new Color(0.65f, 0.6f, 1f), 3.5f, "✦", "power/charge");
            Sfx.Play2D("ship/warp", 0.9f, 1f);
            _hyper = 0.01f;
            for (float t = 0; t < 2.6f; t += Time.unscaledDeltaTime) { _hyper = Mathf.Clamp01(t / 1.2f); XRInput.Left.Haptic(_hyper * 0.4f, 0.03f); XRInput.Right.Haptic(_hyper * 0.4f, 0.03f); yield return null; }
            bool leaving = Settings.SystemId != system;
            if (!VoxelWorld.Instance.IsPlanet) VoxelWorld.Instance.StoreHome();
            _mode = Mode.Libre;     // la transition reprend la main
            if (system == 0) { yield return Transition(null, true, 0, 0, 1900f); }
            else
            {
                Settings.SystemId = system; StarSystem.Invalidate();
                var s = StarSystem.Current; var first = s.Planets[new System.Random(system).Next(s.Planets.Count)];
                yield return Transition(first, false, 0, 0, 1900f);
                if (leaving) { Achievements.Add("warp"); Achievements.Set("warp10", PlayerPrefs.GetInt("bf_sys_n", 0) + 1); if (PlayerPrefs.GetInt("bf_sys_" + system, 0) == 0) { PlayerPrefs.SetInt("bf_sys_" + system, 1); PlayerPrefs.SetInt("bf_sys_n", PlayerPrefs.GetInt("bf_sys_n", 0) + 1); } }
                Toast.Show("SYSTÈME " + system, s.Name, s.Planets.Count + " planètes à explorer autour de toi", new Color(0.65f, 0.6f, 1f), 6f, "✦");
            }
            for (float t = 0; t < 0.8f; t += Time.unscaledDeltaTime) { _hyper = 1f - t / 0.8f; yield return null; }
            _hyper = 0f;
        }

        void OnWorld()
        {
            _target = null;
            foreach (var l in _labels) if (l.t != null) Destroy(l.t.gameObject);
            _labels.Clear();
            Physics.gravity = new Vector3(0f, -9.81f * Settings.Gravity * StarSystem.Here.Gravity, 0f);
            var wm = Mats.Water();
            var p = StarSystem.Here;
            if (wm != null && wm.HasProperty("_ScatterColor"))
            {
                wm.SetColor("_ScatterColor", p.Home ? new Color(0.03f, 0.30f, 0.36f) : p.LiquidCol);
                wm.SetColor("_DeepColor", p.Home ? new Color(0.015f, 0.13f, 0.22f) : Color.Lerp(p.LiquidCol, Color.black, 0.55f));
                var c = p.LiquidCol.linear; float m = Mathf.Max(0.02f, c.maxColorComponent);
                wm.SetVector("_Absorb", p.Home ? new Vector4(0.55f, 0.16f, 0.11f, 0f) : new Vector4(Mathf.Lerp(0.6f, 0.1f, c.r / m), Mathf.Lerp(0.6f, 0.1f, c.g / m), Mathf.Lerp(0.6f, 0.1f, c.b / m), 0f) * (p.Liquid == Liquid.Acide ? 1.8f : 1f));
            }
            _airKind = (AirFx)(-1);
        }

        // ───────────────────────── Dangers des planètes ─────────────────────────
        void Hazards(VRRig rig, VoxelWorld w, PlanetDef p)
        {
            if (!w.IsPlanet || Time.time < _nextHazard || _mode != Mode.Libre) return;
            _nextHazard = Time.time + 0.5f;
            var feet = rig.transform.position;
            if (p.Liquid == Liquid.Lave && rig.Grounded && w.Get(VoxelWorld.ToBlock(feet + Vector3.down * 0.3f)) == Blocks.Find("Magma"))
            { rig.Damage(7f); FX.Sparks(feet + Vector3.up * 0.1f, 14); FX.Poof(feet, new Color(0.3f, 0.28f, 0.27f), 4); Sfx.Play("power/flame", feet, 0.4f, 1.4f); }
            if (p.Liquid == Liquid.Acide && rig.InWater) { rig.Damage(4f); FX.Poof(feet + Vector3.up, p.LiquidCol, 4); }
        }

        // ───────────────────────── Effets : flammes de rentrée, tunnel, voile ─────────────────────────
        void BuildShell()
        {
            _shell = new GameObject("Bouclier thermique").transform;
            _shell.SetParent(transform, false);
            const int seg = 40, rings = 24;
            var v = new Vector3[(seg + 1) * (rings + 1)]; var uv = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[seg * rings * 6];
            for (int r = 0; r <= rings; r++) for (int s = 0; s <= seg; s++)
            {
                float la = Mathf.PI * r / rings, lo = 2f * Mathf.PI * s / seg; int k = r * (seg + 1) + s;
                v[k] = new Vector3(Mathf.Sin(la) * Mathf.Cos(lo), Mathf.Sin(la) * Mathf.Sin(lo), Mathf.Cos(la));
                uv[k] = new Vector2(s / (float)seg, r / (float)rings);
                float a = Mathf.Clamp01(Mathf.Sin(la) * 1.4f); c[k] = new Color(1f, 1f, 1f, a);
            }
            int q = 0;
            for (int r = 0; r < rings; r++) for (int s = 0; s < seg; s++) { int a = r * (seg + 1) + s, b = a + seg + 1; t[q++] = a; t[q++] = b; t[q++] = a + 1; t[q++] = a + 1; t[q++] = b; t[q++] = b + 1; }
            var m = new Mesh { name = "Coque" }; m.vertices = v; m.uv = uv; m.colors = c; m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 3f);
            MeshRenderer Make(string n, Material mat, float sc, int queue)
            {
                var g = new GameObject(n); g.transform.SetParent(_shell, false); g.transform.localScale = Vector3.one * sc;
                g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); mat.renderQueue = queue; r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false; return r;
            }
            _base = Mats.Fx(false, null, false); _fire = Mats.Fx(true, Mats.Tex("CloudNoise"), false, false, false, 2.2f);
            _baseR = Make("Voile", _base, 0.62f, 3800); _fireR = Make("Flammes", _fire, 0.58f, 3810);
            // le voile couvre aussi les pôles
            var full = Instantiate(m); var cc = new Color[v.Length]; for (int i = 0; i < cc.Length; i++) cc[i] = Color.white; full.colors = cc;
            _baseR.GetComponent<MeshFilter>().sharedMesh = full;
        }

        Color _flame = new Color(1f, 0.42f, 0.10f), _veil = new Color(1f, 0.72f, 0.45f);
        void SetShellColors(PlanetDef p)
        {
            bool air = p.Home || p.AtmoK > 0.1f;
            _flame = air ? Color.Lerp(new Color(1f, 0.42f, 0.10f), p.Atmo, p.Home ? 0f : 0.35f) : new Color(0.5f, 0.55f, 0.7f);
            _veil = air ? Color.Lerp(new Color(1f, 0.78f, 0.55f), p.Hor, 0.45f) : new Color(0.01f, 0.01f, 0.015f);
        }

        void UpdateShell(VRRig rig, Vector3 vel)
        {
            _ov = Mathf.MoveTowards(_ov, _ovTarget, Time.unscaledDeltaTime * (_ovTarget > _ov ? 1.5f : 0.9f));
            _heatShown = Mathf.Lerp(_heatShown, Mathf.Max(_heat, _mode == Mode.Transition && _hyper <= 0f ? _heat : 0f), Time.unscaledDeltaTime * 5f);
            bool on = _ov > 0.004f || _heatShown > 0.02f || _hyper > 0.004f;
            if (!on) { if (_shell != null && (_baseR.enabled || _fireR.enabled)) { _baseR.enabled = _fireR.enabled = false; } Rumble(0f); return; }
            if (_shell == null) BuildShell();
            _shell.position = rig.Head.position;
            var dir = vel.sqrMagnitude > 4f ? vel.normalized : _mode == Mode.Transition ? Vector3.down : rig.Head.forward;
            if (_hyper > 0f) dir = rig.Head.forward.y > -0.5f ? new Vector3(rig.Head.forward.x, 0f, rig.Head.forward.z).normalized : Vector3.forward;
            _shell.rotation = Quaternion.Slerp(_shell.rotation, Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.forward : Vector3.up), Time.unscaledDeltaTime * 4f);
            _baseR.enabled = _ov > 0.004f || _hyper > 0.01f;
            float flick = 0.94f + Mathf.PerlinNoise(Time.unscaledTime * 9f, 0f) * 0.1f;
            var veil = _hyper > 0.01f ? Color.Lerp(new Color(0.02f, 0.02f, 0.07f), new Color(0.75f, 0.8f, 1f), Mathf.Clamp01(_ov)) : _veil * flick;
            veil.a = Mathf.Max(_ov, _hyper * 0.9f); _base.SetColor("_BaseColor", veil);
            _fireR.enabled = true;
            float tt = Time.unscaledTime;
            if (_hyper > 0.01f)
            {   // tunnel : longues traînées d'étoiles
                _fire.SetTextureScale("_BaseMap", new Vector2(7f, 0.05f)); _fire.SetTextureOffset("_BaseMap", new Vector2(0.1f, -tt * 0.9f));
                _fire.SetColor("_BaseColor", new Color(0.55f, 0.7f, 1f, _hyper * (1f - _ov * 0.6f)));
            }
            else
            {
                _fire.SetTextureScale("_BaseMap", new Vector2(2f, 0.22f)); _fire.SetTextureOffset("_BaseMap", new Vector2(tt * 0.05f, -tt * 0.85f));
                var f = _flame * (0.85f + 0.3f * Mathf.PerlinNoise(tt * 7f, 4f)); f.a = Mathf.Clamp01(_heatShown) * 0.85f; _fire.SetColor("_BaseColor", f);
            }
            Rumble(Mathf.Max(_heatShown, _hyper));
        }

        void Rumble(float k)
        {
            if (_rumble == null)
            {
                if (k < 0.05f) return;
                _rumble = gameObject.AddComponent<AudioSource>();
                _rumble.clip = Sfx.First("ambience/high_wind_loop"); _rumble.loop = true; _rumble.spatialBlend = 0f; _rumble.volume = 0f; _rumble.pitch = 0.7f;
                if (_rumble.clip != null) _rumble.Play();
            }
            _rumble.volume = Mathf.Lerp(_rumble.volume, k * 0.8f * Settings.SfxVolume, 0.15f);
            _rumble.pitch = 0.6f + k * 0.5f;
        }

        // ───────────────────────── Particules dans l'air (spores, cendres, neige…) ─────────────────────────
        // ───────── Traits de vitesse : poussières qui filent autour du joueur quand il va vite (vol, vaisseau, espace) ─────────
        ParticleSystem _streaks; float _streakAcc;
        void Streaks(VRRig rig, float space)
        {
            var v = rig.Velocity; float sp = v.magnitude, k = Mathf.Clamp01((sp - 26f) / 120f); if (_mode == Mode.Transition) k = 0f;
            if (_streaks == null)
            {
                if (k <= 0f) return; var g = new GameObject("Traits de vitesse"); g.transform.SetParent(transform, false); _streaks = g.AddComponent<ParticleSystem>(); _streaks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = _streaks.main; m.loop = false; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.Local; m.maxParticles = 260; m.startSpeed = 0f; var em = _streaks.emission; em.enabled = false; var sh = _streaks.shape; sh.enabled = false;
                var col = _streaks.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }); col.color = gr;
                var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Mats.Fx(true, Mats.GlowTex, false, false, false, 1.3f); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.045f; r.lengthScale = 1f; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _streaks.Play();
            }
            _streaks.transform.position = rig.Head.position; if (k <= 0f) return;
            var d = v / sp; var a = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var b = Vector3.Cross(d, a); float rel = Mathf.Lerp(28f, 150f, k); _streakAcc += Time.deltaTime * Mathf.Lerp(20f, 110f, k) * Settings.Particles; var tint = Color.Lerp(new Color(1f, 1f, 1f, 0.30f), new Color(0.72f, 0.86f, 1f, 0.75f), space);
            for (; _streakAcc >= 1f; _streakAcc -= 1f)
            {
                float an = Random.value * 6.283f, rad = Random.Range(3.2f, 17f), life = Random.Range(0.45f, 0.75f); var pos = d * (rel * life * Random.Range(0.35f, 0.65f)) + (a * Mathf.Cos(an) + b * Mathf.Sin(an)) * rad;
                _streaks.Emit(new ParticleSystem.EmitParams { position = pos, velocity = -d * rel, startColor = tint, startSize = Random.Range(0.03f, 0.075f) * (1f + rad * 0.06f), startLifetime = life, applyShapeToPosition = false }, 1);
            }
        }

        void UpdateAir(VRRig rig, PlanetDef p, float space)
        {
            Streaks(rig, space);
            var kind = VoxelWorld.Instance.IsPlanet ? p.Air : AirFx.Aucun;
            if (_airKind != kind)
            {
                _airKind = kind;
                if (_air != null) { Destroy(_air.gameObject); _air = null; }
                if (kind != AirFx.Aucun) _air = BuildAir(kind, p);
            }
            if (_air == null) return;
            _air.transform.position = rig.Head.position + Vector3.up * (kind == AirFx.Neige || kind == AirFx.Gouttes || kind == AirFx.Cendres ? 6f : 0.5f);
            var em = _air.emission; float rate = kind == AirFx.Gouttes ? 500f : kind == AirFx.Neige ? 170f : 55f;
            em.rateOverTime = Altitude > 120f ? 0f : rate * Settings.Particles;
        }

        ParticleSystem BuildAir(AirFx k, PlanetDef p)
        {
            var g = new GameObject("Air de la planète"); g.transform.SetParent(transform, false);
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            bool fall = k == AirFx.Neige || k == AirFx.Gouttes || k == AirFx.Cendres, rain = k == AirFx.Gouttes, glow = k == AirFx.Spores || k == AirFx.Braises;
            var m = ps.main; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 1200; m.startSpeed = 0f;
            m.startLifetime = rain ? 0.9f : fall ? 6f : 7f;
            m.startSize = rain ? new ParticleSystem.MinMaxCurve(0.02f, 0.03f) : k == AirFx.Poussiere ? new ParticleSystem.MinMaxCurve(0.05f, 0.3f) : new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            var c = p.AirCol; c.a = k == AirFx.Poussiere ? 0.16f : rain ? 0.6f : 0.85f; m.startColor = c;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(24f, fall ? 1f : 7f, 24f);
            var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            float wx = k == AirFx.Poussiere ? 3.5f : 0.35f;
            v.x = new ParticleSystem.MinMaxCurve(-0.3f + (k == AirFx.Poussiere ? 2f : 0f), wx); v.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            v.y = rain ? new ParticleSystem.MinMaxCurve(-13f, -11f) : fall ? new ParticleSystem.MinMaxCurve(-1.6f, -0.8f) : k == AirFx.Braises ? new ParticleSystem.MinMaxCurve(0.2f, 0.9f) : new ParticleSystem.MinMaxCurve(-0.12f, 0.18f);
            if (!rain) { var n = ps.noise; n.enabled = true; n.strength = 0.5f; n.frequency = 0.35f; n.scrollSpeed = 0.2f; }
            var col = ps.colorOverLifetime; col.enabled = true; var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(k == AirFx.Braises ? new Color(1f, 0.3f, 0.2f) : Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = glow ? Mats.Fx(true, Mats.GlowTex, true, false, false, k == AirFx.Braises ? 2f : 1.1f) : Mats.Fx(false, rain ? null : Mats.GlowTex, true, false, true);
            if (rain) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1f; }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // ───────────────────────── Noms des planètes dans le ciel ─────────────────────────
        void UpdateLabels(VRRig rig, float space, float alt)
        {
            bool show = alt > 420f && _mode != Mode.Transition && _hyper <= 0f;
            if (_labelRoot == null) { if (!show) return; _labelRoot = new GameObject("Noms des planètes").transform; _labelRoot.SetParent(transform, false); }
            if (_labelRoot.gameObject.activeSelf != show) _labelRoot.gameObject.SetActive(show);
            if (!show) return;
            if (_labels.Count == 0)
                foreach (var b in PlanetView.Bodies)
                {
                    var t = WristDisplay.MakeText(_labelRoot, b.Def.Name, 0.05f, Color.white, TextAnchor.LowerCenter);
                    t.alignment = TextAlignment.Center;
                    _labels.Add((t, b));
                }
            bool txt = Time.unscaledTime > _nextLabel; if (txt) _nextLabel = Time.unscaledTime + 0.3f;
            var h = rig.Head.position;
            foreach (var (t, b) in _labels)
            {
                if (t == null || b.T == null) continue;
                var to = b.Pos - h; float dist = to.magnitude;
                var up = Vector3.Cross(Vector3.Cross(to, rig.Head.up), to).normalized;
                var dir = (to + up * b.R * 1.18f).normalized;
                t.transform.position = h + dir * 12f;
                t.transform.rotation = Quaternion.LookRotation(dir, rig.Head.up);
                if (txt)
                {
                    float d = dist - b.R; bool known = b.Def.Home || Discovered(StarSystem.Current.Id, b.Def.Index);
                    t.text = DisplayName(b.Def) + "\n<size=40>" + (known ? b.Def.TypeName : "Inexplorée") + "  ·  " + (d / 1000f).ToString("0.0") + " km</size>";
                    t.color = _target == b ? new Color(1f, 0.85f, 0.35f) : Color.Lerp(b.Def.Atmo, Color.white, 0.6f);
                }
            }
        }
    }
}
