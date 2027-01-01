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
        sealed class Bug { public Transform T, WL, WR; public Vector3 Home, Vel; public float Phase; public Light L; }
        sealed class Fish { public Transform T, Tail; public Vector3 Vel; public float Phase, Scared; }

        readonly List<Bird> _birds = new List<Bird>();
        readonly List<Bug> _butterflies = new List<Bug>();
        readonly List<Bug> _fireflies = new List<Bug>();
        readonly List<Fish> _fish = new List<Fish>();
        Vector3 _flockPos, _flockDir = Vector3.forward;
        float _flockAlt, _nextFlock, _nextChirp, _nextFishScan;
        Mesh _cube;
        Material _birdMat, _fireMat;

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
            _fireMat = Mats.Unlit(new Color(1f, 0.95f, 0.45f));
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
            bool on = Enabled && rig != null && w != null && EnvironmentController.Space < 0.5f;
            SetActive(_birds.ConvertAll(b => b.T), on);
            if (!on) { SetActive(_butterflies.ConvertAll(b => b.T), false); SetActive(_fireflies.ConvertAll(b => b.T), false); SetActive(_fish.ConvertAll(f => f.T), false); return; }
            float night = EnvironmentController.Night;
            bool rain = Settings.Weather == 1 || Settings.Weather == 2 || Settings.Weather == 3;
            UpdateBirds(rig, w, night, rain);
            UpdateBugs(_butterflies, rig, w, night < 0.35f && !rain, 7, false);
            UpdateBugs(_fireflies, rig, w, night > 0.6f && !rain, 26, true);
            UpdateFish(rig, w);
        }

        static void SetActive(List<Transform> l, bool on) { foreach (var t in l) if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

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
                    Box(t, Vector3.zero, new Vector3(0.09f, 0.07f, 0.28f), _birdMat);
                    Box(t, new Vector3(0, 0.02f, 0.16f), new Vector3(0.06f, 0.06f, 0.07f), _birdMat);
                    var wl = new GameObject("AileG").transform; wl.SetParent(t, false); Box(wl, new Vector3(-0.2f, 0, 0), new Vector3(0.4f, 0.015f, 0.13f), _birdMat);
                    var wr = new GameObject("AileD").transform; wr.SetParent(t, false); Box(wr, new Vector3(0.2f, 0, 0), new Vector3(0.4f, 0.015f, 0.13f), _birdMat);
                    int row = (i + 1) / 2; float side = i % 2 == 0 ? 1f : -1f;
                    _birds.Add(new Bird { T = t, WL = wl, WR = wr, Phase = Random.value * 10f, Offset = new Vector3(side * row * 1.6f, Random.Range(-0.4f, 0.4f), -row * 1.4f) });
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

        // ───────── Papillons / lucioles ─────────
        void UpdateBugs(List<Bug> list, VRRig rig, VoxelWorld w, bool want, int count, bool fire)
        {
            var head = rig.Head.position;
            if (!want) { SetActive(list.ConvertAll(b => b.T), false); return; }
            while (list.Count < count)
            {
                var t = new GameObject(fire ? "Luciole" : "Papillon").transform;
                t.SetParent(transform, false);
                var bug = new Bug { T = t, Phase = Random.value * 10f };
                if (fire)
                {
                    Box(t, Vector3.zero, Vector3.one * 0.035f, _fireMat);
                    if (list.Count % 6 == 0) { bug.L = t.gameObject.AddComponent<Light>(); bug.L.color = new Color(1f, 0.9f, 0.4f); bug.L.range = 2.5f; bug.L.intensity = 0.8f; bug.L.shadows = LightShadows.None; }
                }
                else
                {
                    var c = Color.HSVToRGB(new[] { 0.08f, 0.15f, 0.6f, 0.85f, 0.0f }[Random.Range(0, 5)], Random.Range(0.5f, 0.9f), 1f);
                    var m = Mats.Lit(c, 0.3f);
                    Box(t, Vector3.zero, new Vector3(0.012f, 0.012f, 0.06f), _birdMat);
                    bug.WL = new GameObject("g").transform; bug.WL.SetParent(t, false); Box(bug.WL, new Vector3(-0.035f, 0, 0), new Vector3(0.07f, 0.003f, 0.06f), m);
                    bug.WR = new GameObject("d").transform; bug.WR.SetParent(t, false); Box(bug.WR, new Vector3(0.035f, 0, 0), new Vector3(0.07f, 0.003f, 0.06f), m);
                }
                bug.Home = new Vector3(99999f, 0, 0);
                list.Add(bug);
            }
            foreach (var b in list)
            {
                if (!b.T.gameObject.activeSelf) b.T.gameObject.SetActive(true);
                if ((b.Home - head).sqrMagnitude > 20f * 20f)
                {
                    // nouveau point au sol près du joueur (sur de l'herbe, pas dans l'eau)
                    var off = Random.insideUnitCircle * 14f;
                    int x = Mathf.Clamp((int)(head.x + off.x), 0, VoxelWorld.SizeX - 1), z = Mathf.Clamp((int)(head.z + off.y), 0, VoxelWorld.SizeZ - 1);
                    float gy = w.GroundNear(x, z, head.y - 1.5f);
                    b.Home = new Vector3(x + 0.5f, gy + (fire ? Random.Range(0.4f, 2.2f) : Random.Range(0.3f, 1.2f)), z + 0.5f);
                    b.T.position = b.Home;
                    b.Vel = Vector3.zero;
                }
                b.Phase += Time.deltaTime;
                var target = b.Home + new Vector3(Mathf.Sin(b.Phase * 0.9f) * 1.2f, Mathf.Sin(b.Phase * 1.7f) * 0.35f, Mathf.Cos(b.Phase * 0.7f) * 1.2f);
                // fuient la main du joueur
                foreach (var h in new[] { rig.LeftHand, rig.RightHand })
                {
                    if (h == null) continue;
                    var d = b.T.position - h.transform.position;
                    if (d.sqrMagnitude < 0.25f) target += d.normalized * 2f;
                }
                b.Vel = Vector3.Lerp(b.Vel, (target - b.T.position) * (fire ? 0.8f : 1.6f), Time.deltaTime * 2f);
                b.Vel += Random.insideUnitSphere * (fire ? 0.3f : 1.5f) * Time.deltaTime;
                b.T.position += b.Vel * Time.deltaTime;
                if (fire)
                {
                    float glow = Mathf.Clamp01(Mathf.Sin(b.Phase * 2.3f) * 1.5f + 0.5f);
                    b.T.localScale = Vector3.one * (0.3f + glow * 0.7f);
                    if (b.L != null) b.L.intensity = glow * 0.9f;
                }
                else
                {
                    if (b.Vel.sqrMagnitude > 0.01f) b.T.rotation = Quaternion.Slerp(b.T.rotation, Quaternion.LookRotation(new Vector3(b.Vel.x, 0, b.Vel.z) + Vector3.forward * 0.001f), Time.deltaTime * 5f);
                    float f = Mathf.Sin(b.Phase * 22f) * 60f;
                    b.WL.localRotation = Quaternion.Euler(0, 0, f); b.WR.localRotation = Quaternion.Euler(0, 0, -f);
                }
            }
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
