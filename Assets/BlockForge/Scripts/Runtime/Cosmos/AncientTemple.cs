using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// Temple ancien d'une planète : rayon violet visible de loin, pénombre et lumières dans la salle souterraine,
    /// gardien de pierre qui s'éveille quand on approche, coffre scellé jusqu'à sa défaite (crédits + cœur ancien : vie maximale en plus).
    /// </summary>
    public sealed class AncientTemple : MonoBehaviour
    {
        enum St { Sleep, Fight, Won, Looted }
        static AncientTemple _i; static Mesh _beamMesh;
        VoxelWorld.TempleSite _s; Transform _root, _lid; Renderer _beam, _seal; readonly List<Light> _lights = new List<Light>(); Material _sealM; St _st; Guardian _boss; bool _seen, _in; float _far, _open, _dark, _nextMote; Color _col; string _key; TextMesh _prompt; Vector3 _hall, _chest;

        public static bool Exists => _i != null && _i._root != null;
        public static bool Inside => Exists && _i._in;
        public static Vector3 Entrance => Exists ? _i._s.Pos(0, _i._s.C.y + 1f, -12f) : Vector3.zero;
        public static Vector3 Hall => Exists ? _i._hall : Vector3.zero;
        public static Vector3 Chest => Exists ? _i._chest : Vector3.zero;
        public static Quaternion Facing => Exists ? _i._s.Rot : Quaternion.identity;
        public static Guardian Boss => Exists ? _i._boss : null;
        public static bool Opened => Exists && _i._st == St.Looted;
        /// <summary>Cœurs anciens récupérés : +10 points de vie chacun (10 au plus).</summary>
        public static int Hearts => Mathf.Clamp(PlayerPrefs.GetInt("bf_hearts", 0), 0, 10);

        public static void Create() { if (_i != null) return; _i = new GameObject("Temple ancien").AddComponent<AncientTemple>(); VoxelWorld.WorldReady += () => { if (_i != null) _i.Setup(); }; _i.Setup(); }

        void Setup()
        {
            if (_root != null) Destroy(_root.gameObject); _root = null; _lights.Clear(); _boss = null; _seen = _in = false; _open = 0f; _far = 0f; SkySystem.Indoor = 0f; _dark = 0f;
            var w = VoxelWorld.Instance; if (w == null || !w.IsPlanet || !VoxelWorld.Temple.Ok) return;
            _s = VoxelWorld.Temple; var p = StarSystem.Here; _key = "bft_" + StarSystem.Current.Id + "_" + p.Index + "_" + Settings.SiteX + "_" + Settings.SiteZ; _st = PlayerPrefs.GetInt(_key, 0) == 1 ? St.Looted : St.Sleep;
            _root = new GameObject("Temple").transform; _root.SetParent(transform, false); _hall = _s.Pos(0, _s.F + 1f, 19f); _chest = _s.Pos(0, _s.F + 2f, 26.2f);
            _col = p.Type == PlanetType.Volcan ? new Color(1f, 0.45f, 0.15f) : p.Type == PlanetType.Glace || p.Type == PlanetType.Lune ? new Color(0.45f, 0.8f, 1f) : p.Type == PlanetType.Desert || p.Type == PlanetType.Mars ? new Color(1f, 0.72f, 0.35f) : p.Type == PlanetType.Toxique || p.Type == PlanetType.Luxuriante ? new Color(0.4f, 1f, 0.55f) : new Color(0.72f, 0.45f, 1f);
            // rayon visible à l'horizon
            var bm = Mats.Fx(true, null, false, false, false, 1f); bm.SetColor("_BaseColor", new Color(0.72f, 0.4f, 1f)); var bg = new GameObject("Rayon"); bg.transform.SetParent(_root, false); bg.transform.position = _s.Pos(0, _s.C.y + 9.5f, 0); bg.AddComponent<MeshFilter>().sharedMesh = BeamMesh(); _beam = bg.AddComponent<MeshRenderer>(); _beam.sharedMaterial = bm; _beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _beam.enabled = _st != St.Looted;
            void L(float a, float y, float b, float range, float k, Color c) { var l = new GameObject("Lueur").AddComponent<Light>(); l.transform.SetParent(_root, false); l.transform.position = _s.Pos(a, y, b); l.type = LightType.Point; l.range = range; l.intensity = k; l.color = c; l.shadows = LightShadows.None; l.enabled = false; _lights.Add(l); }
            L(0, _s.F + 5.2f, 15f, 13f, 2.6f, _col); L(0, _s.F + 5.2f, 23.5f, 13f, 2.8f, Color.Lerp(_col, new Color(1f, 0.85f, 0.6f), 0.5f)); L(0, _s.C.y - 3.5f, 5f, 9f, 1.8f, _col); L(0, _s.C.y + 3.4f, -0.5f, 8f, 1.6f, new Color(1f, 0.8f, 0.55f));
            BuildChest();
        }

        internal static Mesh BeamMesh()
        {
            if (_beamMesh != null) return _beamMesh; var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                var d = Quaternion.Euler(0, i * 60f, 0) * Vector3.right * 0.45f; int k = v.Count;
                for (int y = 0; y <= 5; y++) { float h = y * 18f, al = Mathf.Pow(1f - y / 5f, 1.3f) * 0.6f; v.Add(-d + Vector3.up * h); c.Add(new Color(1, 1, 1, 0)); v.Add(Vector3.up * h); c.Add(new Color(1, 1, 1, al)); v.Add(d + Vector3.up * h); c.Add(new Color(1, 1, 1, 0)); }
                for (int y = 0; y < 5; y++) for (int s = 0; s < 2; s++) { int a = k + y * 3 + s; t.AddRange(new[] { a, a + 3, a + 1, a + 1, a + 3, a + 4, a, a + 1, a + 3, a + 1, a + 4, a + 3 }); }
            }
            _beamMesh = new Mesh { name = "Rayon du temple" }; _beamMesh.SetVertices(v); _beamMesh.SetColors(c); _beamMesh.SetTriangles(t, 0); _beamMesh.RecalculateBounds(); return _beamMesh;
        }

        static GameObject Cube(Transform p, string n, Vector3 pos, Vector3 size, Material m, bool solid = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; if (!solid) Destroy(g.GetComponent<Collider>()); else g.layer = Layers.World; g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }

        void BuildChest()
        {
            var c = new GameObject("Coffre ancien").transform; c.SetParent(_root, false); c.SetPositionAndRotation(_chest, _s.Rot);
            var wood = Mats.Lit(new Color(0.20f, 0.12f, 0.09f), 0.45f); var gold = Mats.Lit(new Color(0.86f, 0.62f, 0.22f), 0.82f, 0.9f); var dark = Mats.Unlit(new Color(0.02f, 0.015f, 0.01f));
            Cube(c, "Caisse", new Vector3(0, 0.27f, 0), new Vector3(1.16f, 0.5f, 0.72f), wood, true); Cube(c, "Fond", new Vector3(0, 0.521f, 0), new Vector3(1.0f, 0.004f, 0.58f), dark);
            foreach (float x in new[] { -0.56f, -0.2f, 0.2f, 0.56f }) Cube(c, "Ferrure", new Vector3(x, 0.27f, 0), new Vector3(0.07f, 0.53f, 0.76f), gold); Cube(c, "Socle", new Vector3(0, 0.03f, 0), new Vector3(1.24f, 0.07f, 0.80f), gold); Cube(c, "Bord", new Vector3(0, 0.50f, -0.36f), new Vector3(1.2f, 0.05f, 0.03f), gold);
            _lid = new GameObject("Couvercle").transform; _lid.SetParent(c, false); _lid.localPosition = new Vector3(0, 0.53f, 0.36f);
            for (int i = 0; i < 5; i++) { float a = Mathf.Lerp(-64f, 64f, i / 4f); Cube(_lid, "Douve", new Vector3(0, 0.02f + Mathf.Cos(a * Mathf.Deg2Rad) * 0.20f - 0.06f, -0.36f + Mathf.Sin(a * Mathf.Deg2Rad) * 0.335f), new Vector3(1.16f, 0.07f, 0.24f), wood).transform.localRotation = Quaternion.Euler(a * 0.75f, 0, 0); foreach (float x in new[] { -0.56f, -0.2f, 0.2f, 0.56f }) Cube(_lid, "Ferrure", new Vector3(x, 0.03f + Mathf.Cos(a * Mathf.Deg2Rad) * 0.20f - 0.06f, -0.36f + Mathf.Sin(a * Mathf.Deg2Rad) * 0.34f), new Vector3(0.07f, 0.08f, 0.25f), gold).transform.localRotation = Quaternion.Euler(a * 0.75f, 0, 0); }
            Cube(_lid, "Serrure", new Vector3(0, -0.02f, -0.735f), new Vector3(0.16f, 0.2f, 0.05f), gold);
            _sealM = Mats.Fx(true, Mats.GlowTex, false, false, false, 2.2f); _sealM.SetColor("_BaseColor", new Color(1f, 0.25f, 0.2f)); var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "Sceau"; Destroy(q.GetComponent<Collider>()); q.transform.SetParent(c, false); q.transform.localPosition = new Vector3(0, 0.5f, -0.44f); q.transform.localScale = Vector3.one * 0.6f; _seal = q.GetComponent<Renderer>(); _seal.sharedMaterial = _sealM; _seal.enabled = _st != St.Looted; if (_st == St.Looted) _open = 1f;
        }

        void Update()
        {
            var rig = VRRig.Instance; if (_root == null || rig == null) return; float dt = Time.deltaTime, t = Time.time; var hp = rig.Head.position; var C = _s.Pos(0, _s.C.y, 0);
            // repère local : b = profondeur, a = côté
            var rel = Quaternion.Inverse(_s.Rot) * (hp - C); bool below = rel.y < 0.6f && rel.z > -1f && rel.z < 28.5f && Mathf.Abs(rel.x) < 9.5f && rel.y > -12.5f; bool hall = below && rel.z > 10.2f; _in = below; bool around = (hp - C).sqrMagnitude < 46f * 46f;
            _dark = Mathf.MoveTowards(_dark, below ? 1f : Mathf.Abs(rel.x) < 3.5f && Mathf.Abs(rel.z) < 7f && rel.y > 0f && rel.y < 5f ? 0.45f : 0f, dt * 1.1f); SkySystem.Indoor = _dark;
            foreach (var l in _lights) { l.enabled = around; if (around) l.intensity = Mathf.Max(0.2f, l.intensity + (1.1f + 1.3f * Mathf.Clamp01(_dark) + Mathf.PerlinNoise(t * 3.1f, l.transform.position.x) * 0.5f - l.intensity) * Mathf.Min(1f, dt * 4f)); }
            _beam.enabled = _st != St.Looted && (hp - C).magnitude > 16f;
            if (!_seen && around && (hp - C).magnitude < 24f) { _seen = true; if (_st != St.Looted) { Toast.Show("TEMPLE ANCIEN", "Quelque chose dort en dessous…", "Entre par le portail et descends l'escalier. Prépare une arme.", new Color(0.78f, 0.55f, 1f), 6f, "▲", "power/summon"); Credits.Add(20); } }
            if (below && t > _nextMote) { _nextMote = t + 0.16f; FX.Glow(hp + Random.insideUnitSphere * 5f, _col * 0.55f, Random.Range(0.03f, 0.08f), Random.Range(0.8f, 1.8f)); }

            if (_st == St.Sleep && hall && !SpaceTravel.Busy) { _st = St.Fight; _far = 0f; _boss = Guardian.Wake(_hall + _s.Rot * new Vector3(0, 0, 3.2f), _s.Rot * Vector3.back, _col, _hall); }
            if (_st == St.Fight)
            {
                if (_boss == null || _boss.Dead) Win();
                else { _far = hall ? 0f : _far + dt; if (_far > 9f) { _boss.Sleep(); _boss = null; _st = St.Sleep; } }
            }
            // coffre
            if (_st != St.Looted) { float k = 0.75f + 0.25f * Mathf.Sin(t * 3f); _sealM.SetColor("_BaseColor", (_st == St.Won ? new Color(1f, 0.8f, 0.3f) : new Color(1f, 0.22f, 0.18f)) * k); }
            if (_st == St.Won)
            {
                var ce = _chest + Vector3.up * 0.55f; bool near = (hp - ce).magnitude < 2.6f; if (near && _prompt == null) { _prompt = WristDisplay.MakeText(_root, "Invite", 0.013f, new Color(1f, 0.88f, 0.55f), TextAnchor.MiddleCenter); _prompt.text = "A ou touche le coffre : ouvrir"; }
                if (near) VRRig.OfferAction(); if (_prompt != null) { _prompt.gameObject.SetActive(near); _prompt.transform.position = ce + Vector3.up * 0.75f; _prompt.transform.rotation = Quaternion.LookRotation(_prompt.transform.position - hp); }
                float hd = Mathf.Min((rig.LeftHand.transform.position - ce).magnitude, (rig.RightHand.transform.position - ce).magnitude); if (near && (hd < 0.55f || XRInput.Right.PrimaryDown && !GameMenu.AnyOpen)) Loot(ce);
            }
            if (_st == St.Looted && _open < 1f) _open = Mathf.MoveTowards(_open, 1f, dt * 0.9f);
            if (_lid != null) _lid.localRotation = Quaternion.Euler(Mathf.SmoothStep(0f, 1f, _open) * 108f, 0, 0);
        }

        void Win()
        {
            _st = St.Won; Achievements.Add("guardian"); Credits.Add(100, _hall + Vector3.up * 2f); Toast.Show("GARDIEN VAINCU", "Le sceau du coffre est brisé   +100 ◆", "Va ouvrir le coffre au fond de la salle.", new Color(1f, 0.82f, 0.4f), 6f, "✦", "ui/discover"); Sfx.Cheer();
        }

        void Loot(Vector3 ce)
        {
            _st = St.Looted; PlayerPrefs.SetInt(_key, 1); _seal.enabled = false; if (_prompt != null) Destroy(_prompt.gameObject); int h = Hearts; bool up = h < 10; if (up) PlayerPrefs.SetInt("bf_hearts", h + 1); PlayerPrefs.Save(); Credits.Add(150, ce); VRRig.Instance.Heal();
            Sfx.Play("power/heal", ce, 1f, 0.8f); Sfx.Play2D("ui/discover", 0.8f, 0.9f); for (int i = 0; i < 4; i++) FX.Glow(ce + Vector3.up * (0.2f + i * 0.35f), Color.Lerp(new Color(1f, 0.8f, 0.35f), _col, i / 4f), 2.4f - i * 0.35f, 1.1f); FX.Sparks(ce, 60); FX.Firework(ce + Vector3.up * 2.6f, new Color(1f, 0.8f, 0.35f), 0.35f); XRInput.Left.Haptic(0.7f, 0.4f); XRInput.Right.Haptic(0.7f, 0.4f);
            Toast.Show("TRÉSOR DU TEMPLE   +150 ◆", up ? "Cœur ancien : vie maximale " + Mathf.RoundToInt(VRRig.MaxHealth) : "Vie maximale déjà au plus haut", up ? "Chaque temple en cache un : 10 à trouver dans la galaxie (" + (h + 1) + " / 10)." : "Tu as trouvé les 10 cœurs anciens !", new Color(1f, 0.55f, 0.6f), 7f, "♥", "ui/heart");
        }
    }

    /// <summary>
    /// Gardien de pierre : colosse de trois mètres, runes lumineuses. Il frappe le sol (saute ou éloigne-toi du cercle),
    /// tire des salves (renvoie-les d'un coup de main ou d'arme) et réveille des serviteurs à deux tiers puis un tiers de sa vie.
    /// </summary>
    public sealed class Guardian : MonoBehaviour
    {
        RagdollEnemy _e; float _max, _next, _slam = -1f, _volley, _nextBolt; int _bolts, _phase; Transform _ring, _bar, _fill; Material _ringM, _runeM; TextMesh _name; Color _c; Vector3 _home; bool _done; Renderer _core; static Mesh _ringMesh;
        public bool Dead => _done; public float Health01 => _e != null && _e.Alive ? Mathf.Clamp01(_e.Health / _max) : 0f; public RagdollEnemy Body => _e;

        public static Guardian Wake(Vector3 feet, Vector3 face, Color c, Vector3 home, float health = 950f, bool live = false)
        {
            var e = RagdollEnemy.SpawnGuardian(feet, Quaternion.LookRotation(face).eulerAngles.y); var g = new GameObject("Gardien ancien").AddComponent<Guardian>(); g._e = e; g._c = c; g._home = home; e.SetHealth(health * Settings.EnemyHealthMult); g._max = e.Health; g._next = Time.time + 3.2f; g.Dress(); if (!live) g.Bar();
            WeatherSystem.Flash(feet + Vector3.up * 60f); FX.Dust(feet, new Color(0.55f, 0.52f, 0.5f), 60); Sfx.Play("creatures/golem", feet + Vector3.up * 2f, 1f, 0.55f); Sfx.Play("power/earthquake", feet, 1f, 0.8f); XRInput.Left.Haptic(0.8f, 0.5f); XRInput.Right.Haptic(0.8f, 0.5f);
            if (!live) Toast.Show("LE GARDIEN S'ÉVEILLE", "Gardien ancien", "Cercle au sol : saute ou recule   ·   Tirs : renvoie-les d'un coup de main ou d'arme", new Color(1f, 0.45f, 0.35f), 3.6f, "⚔", "power/summon"); return g;
        }

        void Dress()
        {
            _runeM = Mats.Fx(true, null, false, false, false, 1.8f); _runeM.SetColor("_BaseColor", _c); var plate = Mats.Lit(new Color(0.16f, 0.15f, 0.19f), 0.6f, 0.35f); var gold = Mats.Lit(new Color(0.80f, 0.58f, 0.22f), 0.8f, 0.85f); float s = _e.BodyRadius / 0.34f;
            Transform Part(string n) { foreach (var p in _e.GetComponentsInChildren<RagdollPart>()) if (p.name == n) return p.transform; return null; }
            void Add(string part, Vector3 pos, Vector3 size, Material m, Vector3 rot = default) { var p = Part(part); if (p == null) return; var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>()); g.layer = Layers.Enemy; g.transform.SetParent(p, false); g.transform.localPosition = pos * s; g.transform.localScale = size * s; g.transform.localRotation = Quaternion.Euler(rot); var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; if (m == _runeM) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (pos == new Vector3(0, 0.06f, 0.155f)) _core = r; }
            Add("Chest", new Vector3(0, 0.06f, 0.135f), new Vector3(0.24f, 0.24f, 0.05f), gold, new Vector3(0, 0, 45)); Add("Chest", new Vector3(0, 0.06f, 0.155f), new Vector3(0.15f, 0.15f, 0.05f), _runeM, new Vector3(0, 0, 45));
            Add("Chest", new Vector3(0, -0.16f, 0.125f), new Vector3(0.30f, 0.12f, 0.04f), plate); Add("Chest", new Vector3(0, 0.22f, 0.02f), new Vector3(0.46f, 0.10f, 0.30f), plate); Add("Chest", new Vector3(0, 0.02f, -0.14f), new Vector3(0.34f, 0.42f, 0.06f), plate); Add("Chest", new Vector3(0, 0.05f, -0.175f), new Vector3(0.03f, 0.34f, 0.02f), _runeM);
            foreach (float k in new[] { -1f, 1f })
            {
                string sd = k < 0 ? "L" : "R"; Add("UpperArm" + sd, new Vector3(k * 0.03f, 0.13f, 0), new Vector3(0.24f, 0.18f, 0.26f), plate, new Vector3(0, 0, k * -14f)); Add("UpperArm" + sd, new Vector3(k * 0.06f, 0.24f, 0), new Vector3(0.05f, 0.14f, 0.05f), gold, new Vector3(0, 0, k * -24f)); Add("UpperArm" + sd, new Vector3(k * 0.07f, -0.05f, 0), new Vector3(0.012f, 0.16f, 0.05f), _runeM);
                Add("LowerArm" + sd, new Vector3(0, -0.02f, 0), new Vector3(0.17f, 0.20f, 0.17f), plate); Add("LowerArm" + sd, new Vector3(k * 0.088f, -0.02f, 0), new Vector3(0.012f, 0.16f, 0.04f), _runeM); Add("LowerArm" + sd, new Vector3(0, -0.17f, 0), new Vector3(0.19f, 0.13f, 0.19f), gold);
                Add("UpperLeg" + sd, new Vector3(0, 0.02f, 0.06f), new Vector3(0.17f, 0.30f, 0.07f), plate); Add("LowerLeg" + sd, new Vector3(0, 0.03f, 0.05f), new Vector3(0.17f, 0.28f, 0.08f), plate); Add("LowerLeg" + sd, new Vector3(0, 0.05f, 0.095f), new Vector3(0.03f, 0.18f, 0.012f), _runeM);
                Add("Head", new Vector3(k * 0.19f, 0.16f, 0), new Vector3(0.06f, 0.26f, 0.08f), gold, new Vector3(0, 0, k * -22f)); Add("Head", new Vector3(k * 0.075f, 0.03f, 0.172f), new Vector3(0.085f, 0.045f, 0.02f), _runeM);
            }
            Add("Head", new Vector3(0, 0.15f, 0.02f), new Vector3(0.37f, 0.09f, 0.37f), plate); Add("Head", new Vector3(0, -0.11f, 0.165f), new Vector3(0.24f, 0.10f, 0.03f), plate); Add("Head", new Vector3(0, 0.24f, 0), new Vector3(0.05f, 0.16f, 0.2f), gold);
        }

        void Bar()
        {
            _bar = new GameObject("Vie du gardien").transform; _bar.SetParent(transform, false); VRUI.Quad(_bar, "Fond", Vector2.zero, new Vector2(1.5f, 0.11f), new Color(0.03f, 0.02f, 0.03f), 0f); _fill = VRUI.Quad(_bar, "Vie", Vector2.zero, new Vector2(1.46f, 0.075f), new Color(0.92f, 0.20f, 0.16f), 3f).transform; _name = VRUI.Label(_bar, "GARDIEN ANCIEN", new Vector2(0, 0.14f), 0.018f, new Color(1f, 0.86f, 0.6f), TextAnchor.MiddleCenter);
        }

        static Mesh RingMesh()
        {
            if (_ringMesh != null) return _ringMesh; const int N = 64; var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); float[] r = { 0f, 0.86f, 0.97f, 1f }; float[] a = { 0.10f, 0.16f, 0.95f, 0f };
            for (int i = 0; i <= N; i++) { float an = i * Mathf.PI * 2f / N; for (int k = 0; k < 4; k++) { v.Add(new Vector3(Mathf.Cos(an) * r[k], 0, Mathf.Sin(an) * r[k])); c.Add(new Color(1, 1, 1, a[k])); } }
            for (int i = 0; i < N; i++) for (int k = 0; k < 3; k++) { int q = i * 4 + k; t.AddRange(new[] { q, q + 1, q + 4, q + 1, q + 5, q + 4, q, q + 4, q + 1, q + 1, q + 4, q + 5 }); } _ringMesh = new Mesh { name = "Cercle" }; _ringMesh.SetVertices(v); _ringMesh.SetColors(c); _ringMesh.SetTriangles(t, 0); _ringMesh.RecalculateBounds(); return _ringMesh;
        }

        /// <summary>Le joueur est parti : le gardien se rendort (il sera intact à son retour).</summary>
        public void Sleep() { if (_e != null) { FX.Poof(_e.Center, new Color(0.6f, 0.58f, 0.6f), 30); Destroy(_e.gameObject); } Destroy(gameObject); }

        Vector3 Floor(Vector3 p) { if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var h, 12f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) p.y = h.point.y; else p.y = _home.y; return p; }

        const float SlamR = 6.4f;
        void Update()
        {
            var rig = VRRig.Instance; if (rig == null) return; float t = Time.time;
            if (_e == null && !_done) { Destroy(gameObject); return; }      // supprimé depuis un menu : aucune explosion
            if (_done || !_e.Alive)
            {
                if (!_done) { _done = true; var p = _e != null ? _e.Center : _home; for (int i = 0; i < 3; i++) FX.Explosion(p + Random.insideUnitSphere * 0.8f, 1.4f); FX.Dust(p, new Color(0.5f, 0.5f, 0.55f), 80); FX.Glow(p, _c, 9f, 0.7f); Sfx.Play("combat/explosion_far", p, 1f, 0.8f); Sfx.Play("creatures/golem", p, 1f, 0.45f); XRInput.Left.Haptic(1f, 0.5f); XRInput.Right.Haptic(1f, 0.5f); if (_bar != null) _bar.gameObject.SetActive(false); if (_ring != null) Destroy(_ring.gameObject); _runeM.SetColor("_BaseColor", Color.black); Destroy(gameObject, 4f); }
                return;
            }
            float h = Health01; var head = _e.HeadPosition; var to = rig.Head.position - head; to.y = 0f; float dist = to.magnitude;
            if (_bar != null) { _bar.position = head + Vector3.up * 1.45f; _bar.rotation = Quaternion.LookRotation(_bar.position - rig.Head.position); _bar.localScale = Vector3.one * Mathf.Clamp(dist / 7f, 0.7f, 2.2f); var sc = _fill.localScale; sc.x = Mathf.Max(0.001f, 1.46f * h); _fill.localScale = sc; var lp = _fill.localPosition; lp.x = -0.73f + sc.x * 0.5f; _fill.localPosition = lp; }
            float pulse = (_slam >= 0f || _bolts > 0 ? 1.5f : 0.8f) + 0.3f * Mathf.Sin(t * (4f + (1f - h) * 8f)); _runeM.SetColor("_BaseColor", Color.Lerp(_c, new Color(1f, 0.25f, 0.15f), (1f - h) * 0.8f) * pulse);
            // serviteurs
            if (_phase < 2 && h < (_phase == 0 ? 0.66f : 0.33f)) { _phase++; for (int i = 0; i < 1 + _phase; i++) { var q = Floor((_bar == null ? _e.Center : _home + Vector3.up) + Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.forward * 4f); var z = RagdollEnemy.Spawn(EnemyKind.Zombie, q, Random.value * 360f); if (z != null) z.SetHealth(45f); FX.Poof(q + Vector3.up, _c, 24); FX.Glow(q + Vector3.up, _c, 3f, 0.4f); } Sfx.Play("power/summon", _home, 1f, 0.7f); _next = Mathf.Max(_next, t + 1.5f); }
            // frappe au sol
            if (_slam >= 0f)
            {
                _slam += Time.deltaTime; float k = Mathf.Clamp01(_slam / 1.25f); _ring.localScale = new Vector3(SlamR * Mathf.Lerp(0.3f, 1f, k), 1f, SlamR * Mathf.Lerp(0.3f, 1f, k)); _ringM.SetColor("_BaseColor", new Color(1f, 0.28f, 0.14f) * (0.35f + k * 1.1f) * (0.75f + 0.25f * Mathf.Sin(t * 26f)));
                if (_slam >= 1.25f)
                {
                    var c = _ring.position; Destroy(_ring.gameObject); _ring = null; _slam = -1f; for (int i = 0; i < 18; i++) { var d = Quaternion.Euler(0, i * 20f, 0) * Vector3.forward; FX.Dust(c + d * SlamR * 0.55f + Vector3.up * 0.2f, new Color(0.5f, 0.47f, 0.45f), 5); FX.Glow(c + d * SlamR * 0.8f + Vector3.up * 0.3f, _c, 1.2f, 0.3f); }
                    FX.Glow(c + Vector3.up, new Color(1f, 0.6f, 0.3f), 9f, 0.25f); Sfx.Play("power/slam", c, 1f, 0.8f); Sfx.Play("combat/explosion_far", c, 0.8f, 0.9f); var f = rig.transform.position - c; float fy = f.y; f.y = 0f; float near = 1f - Mathf.Clamp01(f.magnitude / 14f); XRInput.Left.Haptic(near, 0.3f); XRInput.Right.Haptic(near, 0.3f);
                    if (f.magnitude < SlamR && fy < 0.55f && rig.Grounded) { rig.Damage(20f); rig.Knockback(f.normalized * 6f + Vector3.up * 5.5f); }
                }
                return;
            }
            // salve de tirs
            if (_bolts > 0)
            {
                if (t > _nextBolt) { _bolts--; _nextBolt = t + 0.34f; var m = _core != null ? _core.transform.position + _core.transform.forward * 0.2f : head; var aim = rig.Head.position + Vector3.down * 0.25f + Random.insideUnitSphere * 0.25f; Bolt.Fire(m, (aim - m).normalized * 11f, _c, _e); FX.Glow(m, _c, 1.6f, 0.15f); Sfx.Play("power/kiblast", m, 0.8f, 0.75f); }
                return;
            }
            if (t < _next || _e.Thrown) return; _next = t + Mathf.Lerp(2.6f, 4.6f, h) + Random.value;
            if (dist < SlamR + 0.8f && Random.value < 0.65f)
            {
                _slam = 0f; var g = new GameObject("Cercle d'impact"); g.transform.position = Floor(_e.Center) + Vector3.up * 0.05f; g.AddComponent<MeshFilter>().sharedMesh = RingMesh(); var r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _ringM = Mats.Fx(true, null, false, false, false, 1.4f); r.sharedMaterial = _ringM; _ring = g.transform; Sfx.Play("power/charge", g.transform.position, 1f, 0.7f);
            }
            else { _bolts = h < 0.5f ? 5 : 3; _nextBolt = t + 0.5f; Sfx.Play("power/charge", head, 0.8f, 1.2f); FX.Glow(head, _c, 2.5f, 0.5f); }
        }
        void OnDestroy() { if (_ring != null) Destroy(_ring.gameObject); }
    }
}
