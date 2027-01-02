using System;
using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BlockForge.Cosmos
{
    /// <summary>Cible spatiale : astéroïde, vaisseau pirate… Touchée par les lasers, les balles et les explosions.</summary>
    public sealed class SpaceTarget : MonoBehaviour
    {
        public float Hp = 50f; public Action<Vector3> OnHit, OnDie; bool _dead;
        public void Hit(float dmg, Vector3 p) { if (_dead) return; Hp -= dmg; OnHit?.Invoke(p); if (Hp <= 0f) { _dead = true; OnDie?.Invoke(p); } }
    }

    /// <summary>
    /// Ce qui vit dans l'espace autour du monde : un champ d'astéroïdes à miner (certains avec des cristaux), la station
    /// orbitale où l'on peut se poser et marcher, et des pirates. Tout est créé quand on prend de l'altitude.
    /// </summary>
    public sealed class SpaceLife : MonoBehaviour
    {
        public static SpaceLife Instance { get; private set; }
        sealed class Rock { public Transform T; public float R; public Vector3 Spin; public bool Crystal; public SpaceTarget Target; }
        readonly List<Rock> _rocks = new List<Rock>(); Transform _root; float _nextPirates, _inSpace; bool _built;
        static Mesh[] _meshes; static Material _rockM, _rockDark, _crystalM;

        public static void Create() { if (Instance != null) return; Instance = new GameObject("Vie spatiale").AddComponent<SpaceLife>(); VoxelWorld.WorldReady += () => { if (Instance != null) Instance.Clear(); }; }

        void Clear() { _built = false; _inSpace = 0f; if (_root != null) Destroy(_root.gameObject); _root = null; _rocks.Clear(); Station.Forget(); Pirate.ClearAll(); }

        static float Top { get { var w = VoxelWorld.Instance; SkySystem.SpaceBand(w != null ? w.CurrentMap : 0, out _, out float b); return b; } }

        /// <summary>Distance libre autour d'un point (pour régler la vitesse) : station et gros astéroïdes.</summary>
        public static float Clear(Vector3 p)
        {
            float d = Station.Distance(p); if (Instance != null) foreach (var r in Instance._rocks) if (r.T != null) { float q = (r.T.position - p).magnitude - r.R; if (q < d) d = q; }
            return d;
        }

        void Update()
        {
            var rig = VRRig.Instance; var w = VoxelWorld.Instance; if (rig == null || w == null) return;
            float space = EnvironmentController.Space, y = PlanetView.TrueY(rig.Head.position); bool want = y > Top * 0.45f;
            if (want && !_built) Build(w);
            if (_root != null && _root.gameObject.activeSelf != want) _root.gameObject.SetActive(want);
            if (_built && want) foreach (var r in _rocks) if (r.T != null && r.Spin != Vector3.zero) r.T.Rotate(r.Spin * Time.deltaTime, Space.Self);
            // pirates
            if (space > 0.85f && y > Top * 0.9f && !SpaceTravel.Busy && !SpaceTravel.Auto) _inSpace += Time.deltaTime; else if (space < 0.5f) _inSpace = 0f;
            if (Settings.Pirates && _inSpace > 45f && Time.time > _nextPirates && Station.Distance(rig.Head.position) > 350f && Pirate.Count == 0) { _nextPirates = Time.time + Random.Range(110f, 190f); Pirate.Raid(Random.Range(2, 4)); }
        }

        // ───────────────────────── Astéroïdes ─────────────────────────
        static void MakeMeshes()
        {
            if (_meshes != null) return; _meshes = new Mesh[5];
            for (int m = 0; m < _meshes.Length; m++)
            {
                const int seg = 40, rings = 24; var v = new Vector3[(seg + 1) * (rings + 1)]; var uv = new Vector2[v.Length]; var t = new int[seg * rings * 6]; var rng = new System.Random(m * 31 + 5);
                var cr = new List<(Vector3 d, float r, float h)>(); for (int i = 0; i < 9; i++) cr.Add((new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).normalized, 0.15f + (float)rng.NextDouble() * 0.33f, 0.04f + (float)rng.NextDouble() * 0.10f));
                var str = new Vector3(1f, 0.62f + (float)rng.NextDouble() * 0.3f, 0.7f + (float)rng.NextDouble() * 0.25f); float o = m * 13.7f;
                for (int r = 0; r <= rings; r++) for (int s = 0; s <= seg; s++)
                {
                    float la = Mathf.PI * (r / (float)rings - 0.5f), lo = 2f * Mathf.PI * (s % seg) / seg; var d = new Vector3(Mathf.Cos(la) * Mathf.Cos(lo), Mathf.Sin(la), Mathf.Cos(la) * Mathf.Sin(lo));
                    float n(float f) => (Mathf.PerlinNoise(d.x * f + o + 20f, d.y * f + 31f) + Mathf.PerlinNoise(d.y * f + o + 47f, d.z * f + 11f) + Mathf.PerlinNoise(d.z * f + o + 5f, d.x * f + 63f)) / 3f - 0.5f;
                    float h = 0.92f + n(1.6f) * 0.85f + n(4.1f) * 0.32f + n(9.7f) * 0.11f;
                    foreach (var c in cr) { float q = Mathf.Acos(Mathf.Clamp(Vector3.Dot(c.d, d), -1f, 1f)) / c.r; if (q < 1.35f) h += q < 1f ? -c.h * (1f - q * q) + c.h * 0.35f * q * q : c.h * 0.35f * (1f - (q - 1f) / 0.35f); }
                    int k = r * (seg + 1) + s; v[k] = Vector3.Scale(d * h, str); uv[k] = new Vector2(s / (float)seg * 2f, r / (float)rings);
                }
                int w = 0; for (int r = 0; r < rings; r++) for (int s = 0; s < seg; s++) { int a = r * (seg + 1) + s, b = a + seg + 1; t[w++] = a; t[w++] = b; t[w++] = a + 1; t[w++] = a + 1; t[w++] = b; t[w++] = b + 1; }
                var me = new Mesh { name = "Astéroïde" + m }; me.vertices = v; me.uv = uv; me.triangles = t; me.RecalculateNormals(); var nn = me.normals; for (int r = 0; r <= rings; r++) { int a = r * (seg + 1), b = a + seg; nn[a] = nn[b] = (nn[a] + nn[b]).normalized; } me.normals = nn; me.RecalculateBounds(); _meshes[m] = me;
            }
            Material R(Color c) { var x = new Material(Mats.Lit(c, 0.12f)); var tx = Mats.Tex("Moon"); if (tx != null) { x.SetTexture("_BaseMap", tx); x.mainTexture = tx; } x.enableInstancing = true; return x; }
            _rockM = R(new Color(0.86f, 0.78f, 0.68f)); _rockDark = R(new Color(0.55f, 0.52f, 0.54f)); _crystalM = new Material(Mats.Lit(new Color(0.15f, 0.55f, 0.75f), 0.9f, 0.1f)); _crystalM.EnableKeyword("_EMISSION"); _crystalM.SetColor("_EmissionColor", new Color(0.10f, 0.85f, 1.2f) * 1.1f);
        }

        void Build(VoxelWorld w)
        {
            _built = true; MakeMeshes(); _root = new GameObject("Orbite").transform; _root.SetParent(transform, false); var here = StarSystem.Here; var rng = new System.Random(here.Seed * 17 + StarSystem.Current.Id * 101 + 7);
            float top = Top; var c = new Vector3(VoxelWorld.SizeX / 2f, PlanetView.Base, VoxelWorld.SizeZ / 2f); float F() => (float)rng.NextDouble();
            // un arc d'astéroïdes : dense au milieu, avec quelques géants
            for (int i = 0; i < 46; i++)
            {
                float a = Mathf.Lerp(-1.25f, 1.25f, F()) + 0.9f, rad = 750f + F() * 1500f, size = i < 5 ? 45f + F() * 45f : i < 18 ? 14f + F() * 20f : 4f + F() * 8f;
                AddRock(c + new Vector3(Mathf.Sin(a) * rad, top + 420f + (F() - 0.5f) * 620f + Mathf.Abs(a - 0.9f) * 120f, Mathf.Cos(a) * rad), size, rng, F() < 0.22f);
            }
            if (Station.Here) Station.Build(_root, c + new Vector3(-420f, top + 380f, 560f));
        }

        void AddRock(Vector3 p, float size, System.Random rng, bool crystal)
        {
            int k = rng.Next(_meshes.Length); var g = new GameObject("Astéroïde"); g.layer = Layers.World; var t = g.transform; t.SetParent(_root, false); t.position = p; t.rotation = Quaternion.Euler(rng.Next(360), rng.Next(360), rng.Next(360)); t.localScale = Vector3.one * size;
            g.AddComponent<MeshFilter>().sharedMesh = _meshes[k]; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = rng.NextDouble() < 0.35 ? _rockDark : _rockM; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bool big = size > 13f; if (big) g.AddComponent<MeshCollider>().sharedMesh = _meshes[k]; else g.AddComponent<SphereCollider>().radius = 0.88f;
            var r = new Rock { T = t, R = size, Crystal = crystal, Spin = big ? Vector3.zero : new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 22f };
            if (crystal) { var vs = _meshes[k].vertices; var ns = _meshes[k].normals; for (int i = 0; i < 7; i++) { int q = rng.Next(vs.Length); var x = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(x.GetComponent<Collider>()); x.transform.SetParent(t, false); x.transform.localPosition = vs[q] + ns[q] * 0.07f; x.transform.localRotation = Quaternion.LookRotation(ns[q]) * Quaternion.Euler(rng.Next(-25, 25), rng.Next(-25, 25), 45f); float s = 0.05f + (float)rng.NextDouble() * 0.05f; x.transform.localScale = new Vector3(s, s, s * 5f); var xr = x.GetComponent<Renderer>(); xr.sharedMaterial = _crystalM; xr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } }
            r.Target = g.AddComponent<SpaceTarget>(); r.Target.Hp = 30f + size * 6f; r.Target.OnHit = q => { FX.Dust(q, new Color(0.6f, 0.56f, 0.5f), 8); };
            r.Target.OnDie = q =>
            {
                FX.Explosion(t.position, Mathf.Clamp(size * 0.7f, 3f, 16f)); Sfx.Play("combat/explosion_far", t.position, 1f, 0.8f); int gain = Mathf.RoundToInt((6f + size * 0.9f) * (crystal ? 3f : 1f)); Credits.Add(gain, t.position); Achievements.Add("asteroid"); Missions.Event("asteroid"); if (crystal) Missions.Event("crystal");
                // éclats qui dérivent
                for (int i = 0; i < 5; i++) { var s = new GameObject("Éclat"); s.transform.position = t.position + Random.insideUnitSphere * size * 0.5f; s.transform.rotation = Random.rotation; s.transform.localScale = Vector3.one * size * Random.Range(0.12f, 0.3f); s.AddComponent<MeshFilter>().sharedMesh = _meshes[i % _meshes.Length]; s.AddComponent<MeshRenderer>().sharedMaterial = mr.sharedMaterial; var d = s.AddComponent<Drift>(); d.V = Random.onUnitSphere * size * Random.Range(0.3f, 0.8f); d.Life = 5f; }
                _rocks.Remove(r); Destroy(g);
            };
            _rocks.Add(r);
        }

        sealed class Drift : MonoBehaviour { public Vector3 V; public float Life; float _t; Vector3 _s, _r; void Start() { _s = transform.localScale; _r = Random.insideUnitSphere * 90f; } void Update() { _t += Time.deltaTime; transform.position += V * Time.deltaTime; transform.Rotate(_r * Time.deltaTime); transform.localScale = _s * Mathf.Clamp01((Life - _t) * 0.6f); if (_t > Life) Destroy(gameObject); } }
        /// <summary>Astéroïde le plus proche (vérifications).</summary>
        public static Transform NearestRock(Vector3 p) { Transform b = null; float bd = 1e9f; if (Instance != null) foreach (var r in Instance._rocks) if (r.T != null) { float d = (r.T.position - p).sqrMagnitude; if (d < bd) { bd = d; b = r.T; } } return b; }
    }

    /// <summary>Pirate de l'espace : il fonce, tire, dégage, revient. Utilisable aussi dans le ciel d'un monde (attaque lancée par le live).</summary>
    public sealed class Pirate : MonoBehaviour
    {
        static readonly List<Pirate> All = new List<Pirate>(); public static int Count => All.Count;
        static Mesh _hull, _wing, _flame; static Material _dark, _red, _eye, _fireM;
        Vector3 _v, _goal; float _next, _phase, _born, _nextGoal; bool _ground; string _name; TextMesh _tag;

        public static void ClearAll() { foreach (var p in All.ToArray()) if (p != null) Destroy(p.gameObject); All.Clear(); Bolt.ClearAll(); }

        public static void Raid(int n, string who = null)
        {
            var rig = VRRig.Instance; if (rig == null) return; bool ground = EnvironmentController.Space < 0.5f;
            var f = rig.Head.forward; if (ground) { f.y = 0f; } f.Normalize();
            for (int i = 0; i < n && All.Count < 6; i++)
            {
                var g = new GameObject("Pirate"); var p = g.AddComponent<Pirate>(); p._ground = ground; p._name = who; p._phase = i * 2.1f;
                g.transform.position = rig.Head.position + f * (ground ? 120f : 260f) + Vector3.Cross(Vector3.up, f) * (i - (n - 1) / 2f) * 34f + Vector3.up * (ground ? 55f : 20f); g.transform.rotation = Quaternion.LookRotation(-f); p._v = -f * 40f; p.Make(); All.Add(p);
            }
            Toast.Show(who != null ? "ENVOYÉS PAR " + who.ToUpper() : "ALERTE", "Pirates en approche !", "Abats-les : lasers du vaisseau, pouvoirs ou armes à feu.", new Color(1f, 0.35f, 0.25f), 4f, "⚠", "power/sonic");
        }

        void Make()
        {
            if (_hull == null)
            {
                _hull = Ship.Loft(new (float, float, float, float, float)[] { (-1.9f, 0.25f, 0.2f, 0.2f, 0f), (-1.5f, 0.55f, 0.42f, 0.34f, 0f), (-0.3f, 0.62f, 0.5f, 0.36f, 0f), (0.9f, 0.42f, 0.34f, 0.26f, 0f), (2.1f, 0.14f, 0.12f, 0.1f, -0.03f), (2.6f, 0.02f, 0.02f, 0.02f, -0.05f) }, 0f, 360f, 22, true); _wing = Ship.Wing(2.5f, 1.9f, 0.35f, -1.3f, 0.12f, 0.75f); _flame = Ship.FlameMesh();
                _dark = Ship.Metal(new Color(0.13f, 0.12f, 0.15f), 0.6f, 0.6f); _red = Ship.Metal(new Color(0.62f, 0.07f, 0.06f), 0.6f, 0.3f); _eye = Mats.Unlit(new Color(1f, 0.35f, 0.1f)); _fireM = Mats.Fx(true, Mats.GlowTex, false, false, false, 2.6f); _fireM.SetColor("_BaseColor", new Color(1f, 0.35f, 0.12f));
            }
            void P(string n, Mesh m, Material mt, Vector3 p, Quaternion r, Vector3 s) { var g = new GameObject(n); g.transform.SetParent(transform, false); g.transform.localPosition = p; g.transform.localRotation = r; g.transform.localScale = s; g.AddComponent<MeshFilter>().sharedMesh = m; var q = g.AddComponent<MeshRenderer>(); q.sharedMaterial = mt; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            transform.localScale = Vector3.one * 1.5f; P("Coque", _hull, _dark, Vector3.zero, Quaternion.identity, Vector3.one);
            foreach (float s in new[] { -1f, 1f }) { P("Aile", _wing, _red, new Vector3(s * 0.45f, 0f, -0.6f), Quaternion.identity, new Vector3(s, 1f, 1f)); P("Aile basse", _wing, _dark, new Vector3(s * 0.4f, -0.1f, -0.7f), Quaternion.identity, new Vector3(s * 0.75f, -0.8f, 0.75f)); P("Feu", _flame, _fireM, new Vector3(s * 0.25f, 0.02f, -1.9f), Quaternion.identity, new Vector3(0.6f, 0.6f, 1.5f)); }
            var e = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(e.GetComponent<Collider>()); e.transform.SetParent(transform, false); e.transform.localPosition = new Vector3(0, 0.3f, 0.95f); e.transform.localScale = new Vector3(0.46f, 0.06f, 0.35f); e.transform.localRotation = Quaternion.Euler(14f, 0, 0); e.GetComponent<Renderer>().sharedMaterial = _eye;
            var c = gameObject.AddComponent<SphereCollider>(); c.radius = 1.7f; gameObject.layer = Layers.Enemy; var rb = gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true;
            var t = gameObject.AddComponent<SpaceTarget>(); t.Hp = 70f; t.OnHit = p => { FX.Sparks(p, 12); Sfx.Play("combat/clang", p, 0.5f, 1.2f); }; t.OnDie = p => { FX.Explosion(transform.position, 5f); Sfx.Play("combat/explosion", transform.position, 1f, 1.1f); Credits.Add(45, transform.position); Achievements.Add("pirate"); Missions.Event("pirate"); Destroy(gameObject); };
            _born = Time.time; _next = Time.time + 2.5f + _phase * 0.4f;
            if (!string.IsNullOrEmpty(_name)) { _tag = WristDisplay.MakeText(null, "Pseudo", 0.02f, Color.white, TextAnchor.MiddleCenter); _tag.text = _name; }
        }

        void OnDestroy() { All.Remove(this); if (_tag != null) Destroy(_tag.gameObject); }

        void Update()
        {
            var rig = VRRig.Instance; if (rig == null) return; float dt = Time.deltaTime, age = Time.time - _born; var me = transform.position; var aim = rig.Head.position; var to = aim - me; float d = to.magnitude;
            if (age > 75f || d > 1500f || SpaceTravel.Busy) { Destroy(gameObject); return; }
            // objectif : foncer vers le joueur, puis dégager sur le côté et revenir
            if (Time.time > _nextGoal) { _nextGoal = Time.time + Random.Range(1.6f, 3.2f); bool close = d < (_ground ? 32f : 55f); var side = Vector3.Cross(Vector3.up, to.normalized) * (Random.value < 0.5f ? -1f : 1f); _goal = close ? side * 60f + Vector3.up * Random.Range(8f, 30f) - to.normalized * 45f : to.normalized * -24f + side * Random.Range(6f, 26f) + Vector3.up * Random.Range(-6f, 12f); if (_ground) _goal.y = Random.Range(12f, 26f); }
            var g = aim + _goal + rig.Velocity * 0.6f; var want = Vector3.ClampMagnitude((g - me) * 0.9f, (_ground ? 30f : 55f) + rig.Velocity.magnitude); _v = Vector3.Lerp(_v, want, 1f - Mathf.Exp(-dt * 1.6f)); var n = me + _v * dt;
            if (_ground) { var w = VoxelWorld.Instance; float gy = VoxelWorld.InBounds(Mathf.FloorToInt(n.x), 1, Mathf.FloorToInt(n.z)) ? w.SurfaceY(Mathf.FloorToInt(n.x), Mathf.FloorToInt(n.z)) : 20f; n.y = Mathf.Max(n.y, gy + 5f); }
            transform.position = n; var face = d < 130f ? Vector3.Slerp(_v.normalized, to.normalized, 0.75f) : _v.normalized; float roll = Mathf.Clamp(-Vector3.Dot(_v, transform.right) * 1.1f, -55f, 55f); transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face) * Quaternion.Euler(0, 0, roll), dt * 4f);
            if (Time.time > _next && d < 170f && Vector3.Dot(transform.forward, to.normalized) > 0.9f && !GameMenu.AnyOpen) { _next = Time.time + Random.Range(0.9f, 2.0f); var dir = (aim + rig.Velocity * (d / 130f) * 0.8f + Random.insideUnitSphere * (1.2f + d * 0.018f) - me).normalized; Bolt.Fire(me + transform.forward * 4f, dir * (130f + rig.Velocity.magnitude * 0.5f)); Sfx.Play("ship/laser", me, 0.7f, 0.75f); }
            if (_tag != null) { _tag.transform.position = me + Vector3.up * 3.2f; _tag.transform.rotation = Quaternion.LookRotation(me - aim); _tag.transform.localScale = Vector3.one * Mathf.Clamp(d * 0.16f, 1.5f, 14f); }
        }
    }

    /// <summary>Tir d'énergie ennemi : lent, visible, qu'on peut esquiver ou parer avec une arme ou un bouclier.</summary>
    public sealed class Bolt : MonoBehaviour
    {
        static readonly List<Bolt> All = new List<Bolt>(); static Mesh _m; static Material _mat; Vector3 _v; float _t; Enemies.RagdollEnemy _from; bool _mine; MeshRenderer _r; Color _c;
        /// <summary>Tirs renvoyés par le joueur depuis le lancement (contrôle automatique).</summary>
        public static int Parried;
        public static void ClearAll() { foreach (var b in All.ToArray()) if (b != null) Destroy(b.gameObject); All.Clear(); }
        static Material Tint(Color c) { var m = Mats.Fx(true, Mats.GlowTex, false, false, false, 3f); m.SetColor("_BaseColor", c); return m; }
        public static void Fire(Vector3 p, Vector3 v, Color? c = null, Enemies.RagdollEnemy from = null)
        {
            if (_mat == null) { _mat = Tint(new Color(1f, 0.25f, 0.12f)); _m = Ship.FlameMesh(); }
            var g = new GameObject("Tir ennemi"); g.transform.SetPositionAndRotation(p, Quaternion.LookRotation(v)); g.transform.localScale = from != null ? new Vector3(1.0f, 1.0f, 1.5f) : new Vector3(0.9f, 0.9f, 5f); g.AddComponent<MeshFilter>().sharedMesh = _m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = c.HasValue ? Tint(c.Value) : _mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var b = g.AddComponent<Bolt>(); b._v = v; b._from = from; b._r = r; b._c = c ?? new Color(1f, 0.4f, 0.2f); All.Add(b);
        }
        void OnDestroy() => All.Remove(this);

        /// <summary>Renvoyer un tir : la main (ou ce qu'elle tient) le frappe d'un geste vif.</summary>
        bool Parry(VRRig rig, Vector3 p, Vector3 step, bool body = false)
        {
            if (Ship.Aboard) return false;
            foreach (var h in new[] { rig.LeftHand, rig.RightHand })
            {
                if (h == null || h.Swing < 1.1f) continue; var a = h.transform.position; var b = h.Held != null ? h.Held.worldCenterOfMass + (h.Held.worldCenterOfMass - a) * 0.8f : a; float d = 9f;
                for (int i = 0; i <= 3; i++) { var q = p + step * (i / 3f); var ab = b - a; float k = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(q - a, ab) / ab.sqrMagnitude) : 0f; d = Mathf.Min(d, (a + ab * k - q).magnitude); }
                if (d > 0.5f && !(body && d < 0.95f)) continue;
                var aim = _from != null && _from.Alive ? _from.Center - p : -_v; _v = aim.normalized * Mathf.Max(24f, _v.magnitude * 1.4f); _mine = true; _t = 0f; Parried++; transform.rotation = Quaternion.LookRotation(_v); _r.sharedMaterial = Tint(new Color(0.4f, 0.9f, 1f));
                FX.Sparks(p, 20); FX.Glow(p, new Color(0.5f, 0.9f, 1f), 1.8f, 0.2f); Sfx.Play("space/bolt_parry", p, 1f, 1f); Voxel.ArenaCrowd.Applaud(); (h.IsLeft ? XRInput.Left : XRInput.Right).Haptic(1f, 0.12f); return true;
            }
            return false;
        }

        void Update()
        {
            _t += Time.deltaTime; if (_t > 4f) { Destroy(gameObject); return; } var rig = VRRig.Instance; var p = transform.position; var step = _v * Time.deltaTime; if (!_mine && Parry(rig, p, step)) step = _v * Time.deltaTime;
            if (!_mine)
            {
                var body = rig.Head.position + Vector3.down * 0.45f; float rad = Ship.Aboard ? 2.6f : _from != null ? 0.42f : 0.6f; var q = p + step * Mathf.Clamp01(Vector3.Dot(body - p, step) / Mathf.Max(0.001f, step.sqrMagnitude));
                if ((q - body).sqrMagnitude < rad * rad && !Parry(rig, q, step, true)) { rig.Damage(Ship.Aboard ? 4f : 8f); FX.Sparks(q, 14); FX.Glow(q, _c, 1.5f, 0.15f); if (Ship.Aboard) { Sfx.Play("combat/clang", q, 0.7f, 0.7f); XRInput.Left.Haptic(0.6f, 0.1f); XRInput.Right.Haptic(0.6f, 0.1f); } Destroy(gameObject); return; }
            }
            int mask = _mine ? ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.Held) | (1 << Layers.UI) | (1 << Layers.Debris)) : Layers.WorldMask;
            if (Physics.SphereCast(p, _mine ? 0.25f : 0.02f, step.normalized, out var hit, step.magnitude, mask, QueryTriggerInteraction.Ignore))
            {
                FX.Sparks(hit.point, 10); FX.Glow(hit.point, _mine ? new Color(0.5f, 0.9f, 1f) : _c, 2.5f, 0.15f);
                if (_mine) { var part = hit.collider.GetComponentInParent<Enemies.RagdollPart>(); if (part != null && part.Owner != null) { part.Owner.TakeDamage(60f, part, true); part.Owner.Push(_v.normalized * 6f); Sfx.Play("power/blast", hit.point, 0.9f, 1f); } var tg = hit.collider.GetComponentInParent<SpaceTarget>(); if (tg != null) tg.Hit(60f, hit.point); }
                var w = VoxelWorld.Instance; if (w != null && _from == null && hit.collider.GetComponent<Chunk>() != null) w.Damage(VoxelWorld.ToBlock(hit.point - hit.normal * 0.05f), 0.6f); Destroy(gameObject); return;
            }
            transform.position = p + step;
        }
    }
}
