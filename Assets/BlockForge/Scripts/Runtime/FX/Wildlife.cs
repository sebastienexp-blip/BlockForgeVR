using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Vie sauvage d'ambiance autour du joueur (léger pour le Quest) :
    /// nuées d'oiseaux qui battent des ailes dans le ciel, papillons le jour dans l'herbe, lucioles la nuit,
    /// poissons qui nagent dans l'eau et s'enfuient quand on approche.
    /// Réglage : menu du jeu → Graphismes → Vie sauvage.
    /// </summary>
    public sealed class Wildlife : MonoBehaviour
    {
        public static Wildlife Instance { get; private set; }

        sealed class Bird { public Transform T, WL, WR; public Vector3 Offset; public float Phase; }
        sealed class Bug { public Transform T, WL, WR; public Vector3 Home, Vel; public float Phase, Until; }
        sealed class Fish { public Transform T, Tail; public Vector3 Vel; public float Phase, Scared; }

        readonly List<Bird> _birds = new List<Bird>();
        readonly List<Bug> _butterflies = new List<Bug>();
        readonly List<Fish> _fish = new List<Fish>();
        Vector3 _flockPos, _flockDir = Vector3.forward;
        float _flockAlt, _nextFlock, _nextChirp, _nextFishScan;
        Mesh _cube;
        Material _birdMat;

        public static void Create()
        {
            if (Instance != null) return;
            Instance = new GameObject("Vie sauvage").AddComponent<Wildlife>();
        }

        void Awake()
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            _birdMat = Mats.Lit(new Color(0.12f, 0.12f, 0.14f), 0.2f);
        }

        Transform Box(Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            var go = new GameObject("p");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = _cube;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        static bool Enabled => Settings.Wildlife;

        /// <summary>Fait passer une nuée d'oiseaux à un endroit précis (captures d'écran).</summary>
        public static void ForceFlock(Vector3 pos, Vector3 dir)
        {
            if (Instance == null) return;
            Instance._flockPos = pos; Instance._flockAlt = pos.y; Instance._flockDir = dir.normalized; Instance._nextFlock = Time.time + 60f;
        }

        void Update()
        {
            var rig = VRRig.Instance;
            var w = VoxelWorld.Instance;
            bool on = Enabled && rig != null && w != null && EnvironmentController.Space < 0.5f && Cosmos.StarSystem.Here.Home;
            if (on != _wasOn || !on)
            {
                _wasOn = on;
                if (!on) { Hide(_birds); HideBugs(_butterflies); HideFish(); if (_glowR != null) _glowR.enabled = false; }
            }
            if (!on) return;
            float night = EnvironmentController.Night;
            bool rain = Settings.Weather == 1 || Settings.Weather == 2 || Settings.Weather == 3;
            UpdateBirds(rig, w, night, rain);
            UpdateButterflies(rig, w, night < 0.35f && !rain);
            UpdateFireflies(rig, w, night > 0.6f && !rain);
            UpdateFish(rig, w);
        }

        bool _wasOn;
        static void Hide(List<Bird> l) { for (int i = 0; i < l.Count; i++) if (l[i].T.gameObject.activeSelf) l[i].T.gameObject.SetActive(false); }
        static void HideBugs(List<Bug> l) { for (int i = 0; i < l.Count; i++) if (l[i].T.gameObject.activeSelf) l[i].T.gameObject.SetActive(false); }
        void HideFish() { for (int i = 0; i < _fish.Count; i++) if (_fish[i].T.gameObject.activeSelf) _fish[i].T.gameObject.SetActive(false); }

        // ───────── Oiseaux ─────────
        void UpdateBirds(VRRig rig, VoxelWorld w, float night, bool rain)
        {
            if (_birds.Count == 0)
            {
                int n = Random.Range(7, 11);
                for (int i = 0; i < n; i++)
                {
                    var t = new GameObject("Oiseau").transform;
                    t.SetParent(transform, false);
                    t.localScale = Vector3.one * Random.Range(1.5f, 2f);
                    Box(t, Vector3.zero, new Vector3(0.09f, 0.07f, 0.28f), _birdMat);
                    Box(t, new Vector3(0, 0.02f, 0.16f), new Vector3(0.06f, 0.06f, 0.07f), _birdMat);
                    var wl = new GameObject("AileG").transform; wl.SetParent(t, false); Box(wl, new Vector3(-0.2f, 0, 0), new Vector3(0.4f, 0.015f, 0.13f), _birdMat);
                    var wr = new GameObject("AileD").transform; wr.SetParent(t, false); Box(wr, new Vector3(0.2f, 0, 0), new Vector3(0.4f, 0.015f, 0.13f), _birdMat);
                    int row = (i + 1) / 2; float side = i % 2 == 0 ? 1f : -1f;
                    _birds.Add(new Bird { T = t, WL = wl, WR = wr, Phase = Random.value * 10f, Offset = new Vector3(side * row * 2.2f, Random.Range(-0.5f, 0.5f), -row * 1.9f) });
                }
                _nextFlock = 0f;
            }
            var head = rig.Head.position;
            bool visible = night < 0.5f && !rain;
            if (Time.time > _nextFlock || (_flockPos - head).sqrMagnitude > 130f * 130f)
            {
                // nouvelle nuée qui traverse le ciel
                _nextFlock = Time.time + Random.Range(35f, 60f);
                _flockDir = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward;
                _flockPos = head - _flockDir * 90f + Vector3.Cross(Vector3.up, _flockDir) * Random.Range(-30f, 30f);
                _flockAlt = Mathf.Max(head.y + Random.Range(18f, 32f), w.SurfaceY(Mathf.Clamp((int)head.x, 0, VoxelWorld.SizeX - 1), Mathf.Clamp((int)head.z, 0, VoxelWorld.SizeZ - 1)) + 20f);
            }
            _flockDir = Quaternion.Euler(0, Mathf.Sin(Time.time * 0.13f) * 6f * Time.deltaTime, 0) * _flockDir;
            _flockPos += _flockDir * 6.5f * Time.deltaTime;
            _flockPos.y = _flockAlt + Mathf.Sin(Time.time * 0.4f) * 2f;
            var rot = Quaternion.LookRotation(_flockDir);
            foreach (var b in _birds)
            {
                if (b.T.gameObject.activeSelf != visible) b.T.gameObject.SetActive(visible);
                if (!visible) continue;
                b.Phase += Time.deltaTime;
                var p = _flockPos + rot * b.Offset + new Vector3(Mathf.Sin(b.Phase * 0.7f), Mathf.Sin(b.Phase * 1.1f) * 0.6f, 0);
                b.T.SetPositionAndRotation(p, rot * Quaternion.Euler(0, 0, Mathf.Sin(b.Phase * 0.5f) * 8f));
                // battements puis planés
                float glide = Mathf.Sin(b.Phase * 0.35f) > 0.3f ? 0.15f : 1f;
                float flap = Mathf.Sin(b.Phase * 14f) * 40f * glide + 5f;
                b.WL.localRotation = Quaternion.Euler(0, 0, flap);
                b.WR.localRotation = Quaternion.Euler(0, 0, -flap);
            }
            if (visible && Time.time > _nextChirp && (_flockPos - head).sqrMagnitude < 50f * 50f)
            {
                _nextChirp = Time.time + Random.Range(2f, 6f);
                Sfx.Play("ambience/bird", _flockPos, 0.5f * Settings.AmbienceVolume, Random.Range(0.9f, 1.2f));
            }
        }

        // ───────── Papillons ─────────
        Vector3 GroundSpot(VRRig rig, VoxelWorld w, float radius, float y0, float y1)
        {
            var head = rig.Head.position;
            var f = rig.Head.forward; float a = Mathf.Atan2(f.z, f.x) + Random.Range(-1.6f, 1.6f), d = Mathf.Lerp(1.6f, radius, Mathf.Sqrt(Random.value));   // surtout devant le joueur
            int x = Mathf.Clamp((int)(head.x + Mathf.Cos(a) * d), 0, VoxelWorld.SizeX - 1), z = Mathf.Clamp((int)(head.z + Mathf.Sin(a) * d), 0, VoxelWorld.SizeZ - 1);
            return new Vector3(x + Random.value, w.GroundNear(x, z, head.y - 1.5f) + Random.Range(y0, y1), z + Random.value);
        }

        static Material _wingMat;
        static void WingObj(Transform p, Mesh m, float side) { var g = new GameObject("aile"); g.transform.SetParent(p, false); g.transform.localScale = new Vector3(side, 1f, 1f); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _wingMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

        /// <summary>Aile de papillon : aile avant et aile arrière dessinées, cœur coloré, bord sombre et petits points clairs.</summary>
        static Mesh Wing(Color c)
        {
            var V = new List<Vector3>(); var C = new List<Color>(); var T = new List<int>(); var dark = new Color(0.06f, 0.045f, 0.05f, 1f); c.a = 1f; var deep = c * 0.62f; deep.a = 1f;
            void Part(Vector2[] o, Vector2 mid, float h)
            {
                int n = o.Length, k = V.Count; V.Add(new Vector3(mid.x, h, mid.y)); C.Add(c); for (int i = 0; i < n; i++) { var q = Vector2.Lerp(mid, o[i], 0.66f); V.Add(new Vector3(q.x, h, q.y)); C.Add(Color.Lerp(c, deep, 0.6f)); } for (int i = 0; i < n; i++) { var q = Vector2.Lerp(mid, o[i], 0.76f); V.Add(new Vector3(q.x, h, q.y)); C.Add(dark); } for (int i = 0; i < n; i++) { V.Add(new Vector3(o[i].x, h, o[i].y)); C.Add(dark); }
                for (int i = 0; i < n; i++) { int j = (i + 1) % n; T.AddRange(new[] { k, k + 1 + i, k + 1 + j }); for (int r = 0; r < 2; r++) { int a = k + 1 + r * n + i, b = k + 1 + r * n + j; T.AddRange(new[] { a, a + n, b, b, a + n, b + n }); } }
                for (int i = 1; i < n - 1; i++) { var q = Vector2.Lerp(mid, o[i], 0.88f); int d = V.Count; const float s = 0.0016f; V.Add(new Vector3(q.x - s, h + 0.0004f, q.y)); V.Add(new Vector3(q.x, h + 0.0004f, q.y + s)); V.Add(new Vector3(q.x + s, h + 0.0004f, q.y)); V.Add(new Vector3(q.x, h + 0.0004f, q.y - s)); for (int z = 0; z < 4; z++) C.Add(new Color(1f, 0.97f, 0.9f, 1f)); T.AddRange(new[] { d, d + 1, d + 2, d, d + 2, d + 3 }); }
            }
            Part(new[] { new Vector2(0.001f, 0.006f), new Vector2(0.012f, 0.024f), new Vector2(0.030f, 0.039f), new Vector2(0.043f, 0.040f), new Vector2(0.046f, 0.030f), new Vector2(0.040f, 0.013f), new Vector2(0.024f, 0.002f) }, new Vector2(0.024f, 0.019f), 0.0006f);
            Part(new[] { new Vector2(0.001f, 0.003f), new Vector2(0.022f, 0.003f), new Vector2(0.035f, -0.006f), new Vector2(0.034f, -0.019f), new Vector2(0.024f, -0.031f), new Vector2(0.013f, -0.030f), new Vector2(0.005f, -0.016f) }, new Vector2(0.018f, -0.012f), 0f);
            var m = new Mesh { name = "Aile" }; m.SetVertices(V); m.SetColors(C); m.SetTriangles(T, 0); m.RecalculateBounds(); return m;
        }

        void UpdateButterflies(VRRig rig, VoxelWorld w, bool want)
        {
            if (!want) { HideBugs(_butterflies); return; }
            var head = rig.Head.position;
            while (_butterflies.Count < 12)
            {
                var t = new GameObject("Papillon").transform;
                t.SetParent(transform, false);
                t.localScale = Vector3.one * Random.Range(0.85f, 1.35f);
                var bug = new Bug { T = t, Phase = Random.value * 10f };
                var c = Color.HSVToRGB(new[] { 0.08f, 0.14f, 0.58f, 0.82f, 0.0f, 0.55f }[Random.Range(0, 6)], Random.Range(0.55f, 0.9f), 1f);
                if (_wingMat == null) { _wingMat = Mats.Fx(false, null, true, false, true, 1.15f); _wingMat.SetFloat("_ZW", 1f); _wingMat.renderQueue = 2450; }
                var wm = Wing(c);
                Box(t, new Vector3(0, 0, 0.002f), new Vector3(0.0055f, 0.0055f, 0.040f), _birdMat);
                bug.WL = new GameObject("g").transform; bug.WL.SetParent(t, false); WingObj(bug.WL, wm, -1f);
                bug.WR = new GameObject("d").transform; bug.WR.SetParent(t, false); WingObj(bug.WR, wm, 1f);
                bug.Home = new Vector3(99999f, 0, 0);
                _butterflies.Add(bug);
            }
            var hl = rig.LeftHand != null ? rig.LeftHand.transform.position : head; var hr = rig.RightHand != null ? rig.RightHand.transform.position : head;
            float dt = Time.deltaTime;
            for (int i = 0; i < _butterflies.Count; i++)
            {
                var b = _butterflies[i];
                if (!b.T.gameObject.activeSelf) b.T.gameObject.SetActive(true);
                if ((b.Home - head).sqrMagnitude > 15f * 15f || b.Phase > b.Until) { b.Home = GroundSpot(rig, w, 9f, 0.35f, 1.5f); b.Until = b.Phase + Random.Range(5f, 14f); if ((b.T.position - head).sqrMagnitude > 400f) { b.T.position = b.Home; b.Vel = Vector3.zero; } }
                b.Phase += dt;
                var target = b.Home + new Vector3(Mathf.Sin(b.Phase * 1.3f) * 0.7f, Mathf.Sin(b.Phase * 2.7f) * 0.3f, Mathf.Cos(b.Phase * 1.1f) * 0.7f);
                var d = b.T.position - hl; if (d.sqrMagnitude < 0.2f) target += d.normalized * 1.5f;
                d = b.T.position - hr; if (d.sqrMagnitude < 0.2f) target += d.normalized * 1.5f;
                b.Vel = Vector3.Lerp(b.Vel, Vector3.ClampMagnitude((target - b.T.position) * 1.4f, 1.6f), dt * 2.5f) + Random.insideUnitSphere * (2.2f * dt);
                b.T.position += b.Vel * dt;
                if (b.Vel.sqrMagnitude > 0.01f) b.T.rotation = Quaternion.Slerp(b.T.rotation, Quaternion.LookRotation(new Vector3(b.Vel.x, 0.25f, b.Vel.z)), dt * 5f);
                float f = Mathf.Sin(b.Phase * 21f) * 58f + 12f;
                b.WL.localRotation = Quaternion.Euler(0, 0, -f); b.WR.localRotation = Quaternion.Euler(0, 0, f);
            }
        }

        // ───────── Lucioles : un seul maillage de lueurs (très léger) ─────────
        const int Flies = 44;
        Mesh _glowMesh; MeshRenderer _glowR; readonly Vector3[] _fp = new Vector3[Flies], _fh = new Vector3[Flies]; readonly float[] _fphase = new float[Flies];
        readonly Vector3[] _gv = new Vector3[Flies * 4]; readonly Color[] _gc = new Color[Flies * 4];
        float _flyFade;

        void UpdateFireflies(VRRig rig, VoxelWorld w, bool want)
        {
            _flyFade = Mathf.MoveTowards(_flyFade, want ? 1f : 0f, Time.deltaTime * 0.5f);
            if (_flyFade <= 0f) { if (_glowR != null) _glowR.enabled = false; return; }
            if (_glowMesh == null)
            {
                _glowMesh = new Mesh { name = "Lucioles" }; _glowMesh.MarkDynamic();
                var uv = new Vector2[Flies * 4]; var tri = new int[Flies * 6];
                for (int i = 0; i < Flies; i++)
                {
                    uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                    tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 2; tri[i * 6 + 2] = i * 4 + 1; tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 3; tri[i * 6 + 5] = i * 4 + 2;
                    _fh[i] = new Vector3(99999f, 0, 0); _fphase[i] = Random.value * 30f;
                }
                _glowMesh.vertices = _gv; _glowMesh.uv = uv; _glowMesh.triangles = tri;
                var g = new GameObject("Lucioles"); g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = _glowMesh;
                _glowR = g.AddComponent<MeshRenderer>(); _glowR.sharedMaterial = Mats.Fx(true, Mats.GlowTex, true, false, false, 2.2f);
                _glowR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _glowR.enabled = true;
            var head = rig.Head.position; var right = rig.Head.right; var up = rig.Head.up; float dt = Time.deltaTime;
            for (int i = 0; i < Flies; i++)
            {
                if ((_fh[i] - head).sqrMagnitude > 17f * 17f) { _fh[i] = GroundSpot(rig, w, 13f, 0.3f, 2.4f); _fp[i] = _fh[i]; }
                float ph = _fphase[i] += dt;
                var t = _fh[i] + new Vector3(Mathf.Sin(ph * 0.5f) * 1.3f + Mathf.Sin(ph * 1.7f) * 0.3f, Mathf.Sin(ph * 0.8f) * 0.45f, Mathf.Cos(ph * 0.43f) * 1.3f);
                _fp[i] = Vector3.Lerp(_fp[i], t, dt * 1.5f);
                float glow = Mathf.Clamp01(Mathf.Sin(ph * 1.9f) * 1.6f + 0.35f) * _flyFade;
                float s = 0.05f + glow * 0.11f; var c = new Color(0.85f, 1f, 0.35f, glow);
                var p = _fp[i]; var r = right * s; var u = up * s;
                _gv[i * 4] = p - r - u; _gv[i * 4 + 1] = p + r - u; _gv[i * 4 + 2] = p + r + u; _gv[i * 4 + 3] = p - r + u;
                _gc[i * 4] = _gc[i * 4 + 1] = _gc[i * 4 + 2] = _gc[i * 4 + 3] = c;
            }
            _glowMesh.vertices = _gv; _glowMesh.colors = _gc; _glowMesh.bounds = new Bounds(head, Vector3.one * 60f);
        }

        // ───────── Poissons ─────────
        void UpdateFish(VRRig rig, VoxelWorld w)
        {
            var head = rig.Head.position;
            if (Time.time > _nextFishScan)
            {
                _nextFishScan = Time.time + 1.5f;
                // retire ceux qui sont loin ou hors de l'eau, en ajoute près du joueur
                for (int i = _fish.Count - 1; i >= 0; i--)
                {
                    var f = _fish[i];
                    if ((f.T.position - head).sqrMagnitude > 30f * 30f || !w.IsWater(f.T.position)) { Destroy(f.T.gameObject); _fish.RemoveAt(i); }
                }
                for (int tries = 0; tries < 6 && _fish.Count < 14; tries++)
                {
                    var off = Random.insideUnitCircle * 22f;
                    int x = Mathf.Clamp((int)(head.x + off.x), 0, VoxelWorld.SizeX - 1), z = Mathf.Clamp((int)(head.z + off.y), 0, VoxelWorld.SizeZ - 1);
                    int top = w.SurfaceY(x, z);   // premier bloc d'air au-dessus du sol (le sol peut être sous l'eau)
                    int y = -1;
                    for (int yy = Mathf.Min(VoxelWorld.Height - 1, top + 12); yy > 0; yy--)
                        if (w.Get(x, yy, z) == Block.Water && w.Get(x, yy - 1, z) == Block.Water) { y = yy - 1; break; }
                    if (y < 0) continue;
                    SpawnFish(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f));
                }
            }
            foreach (var f in _fish)
            {
                if (!f.T.gameObject.activeSelf) f.T.gameObject.SetActive(true);
                f.Phase += Time.deltaTime;
                var d = f.T.position - head;
                bool scared = d.sqrMagnitude < 9f || (rig.InWater && d.sqrMagnitude < 25f);
                if (scared) f.Scared = 1.5f;
                f.Scared -= Time.deltaTime;
                float speed = f.Scared > 0f ? 3.5f : 0.7f;
                if (f.Scared > 0f) f.Vel = Vector3.Lerp(f.Vel, new Vector3(d.x, 0, d.z).normalized * speed, Time.deltaTime * 4f);
                else if (Random.value < 0.01f) f.Vel = Quaternion.Euler(0, Random.Range(-90f, 90f), 0) * (f.Vel.sqrMagnitude > 0.01f ? f.Vel.normalized : Vector3.forward) * speed;
                var next = f.T.position + f.Vel * Time.deltaTime;
                next.y += Mathf.Sin(f.Phase * 0.8f) * 0.1f * Time.deltaTime;
                if (w.IsWater(next) && w.IsWater(next + Vector3.up * 0.25f)) f.T.position = next;
                else f.Vel = -f.Vel;
                if (f.Vel.sqrMagnitude > 0.001f) f.T.rotation = Quaternion.Slerp(f.T.rotation, Quaternion.LookRotation(f.Vel), Time.deltaTime * 6f);
                f.Tail.localRotation = Quaternion.Euler(0, Mathf.Sin(f.Phase * (f.Scared > 0f ? 25f : 8f)) * 30f, 0);
            }
        }

        void SpawnFish(Vector3 p)
        {
            var t = new GameObject("Poisson").transform;
            t.SetParent(transform, false);
            t.position = p;
            var c = Random.value < 0.25f ? new Color(0.95f, 0.55f, 0.15f) : new Color(0.35f, 0.42f, 0.45f);
            var m = Mats.Lit(c, 0.7f);
            float s = Random.Range(0.7f, 1.4f);
            Box(t, Vector3.zero, new Vector3(0.05f, 0.08f, 0.22f) * s, m);
            var tail = new GameObject("Queue").transform; tail.SetParent(t, false); tail.localPosition = new Vector3(0, 0, -0.11f * s);
            Box(tail, new Vector3(0, 0, -0.04f * s), new Vector3(0.01f, 0.08f, 0.08f) * s, m);
            _fish.Add(new Fish { T = t, Tail = tail, Phase = Random.value * 10f, Vel = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward * 0.7f });
        }
    }
}
