using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// Ver géant : il jaillit du sol, passe en arche au-dessus du joueur dans un nuage de poussière et replonge plus loin,
    /// plusieurs fois de suite. Il vit sur les planètes désertiques ; le live peut aussi l'appeler n'importe où.
    /// </summary>
    public sealed class SandWorm : MonoBehaviour
    {
        const int Segs = 34; const float Gap = 1.55f; static SandWorm _i; static Mesh _ring, _mouth, _tooth;
        readonly List<Transform> _s = new List<Transform>(); readonly List<(Vector3 a, Vector3 b, float h, float len)> _arcs = new List<(Vector3, Vector3, float, float)>(); float _d, _total, _speed = 17f, _size = 1f; readonly HashSet<int> _holes = new HashSet<int>(); float _hapt, _hurt; Material _m; TextMesh _tag; AudioSource _snd; Transform _jaw;
        public static bool Active => _i != null;

        public static void Call(float size = 1f, string who = null)
        {
            var rig = VRRig.Instance; var w = VoxelWorld.Instance; if (_i != null || rig == null || w == null) return;
            _i = new GameObject("Ver géant").AddComponent<SandWorm>(); _i._size = Mathf.Clamp(size, 0.5f, 2.2f); _i.Make(who);
            Toast.Show(who != null ? "INVOQUÉ PAR " + who.ToUpper() : "LE SOL TREMBLE…", "Ver géant !", "Reste immobile… ou envole-toi.", new Color(1f, 0.65f, 0.3f), 3.5f, "⚠", "power/earthquake");
        }

        static float Ground(Vector3 p) { if (Physics.Raycast(new Vector3(p.x, p.y + 60f, p.z), Vector3.down, out var h, 140f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return h.point.y; return PlanetView.Base; }

        void Make(string who)
        {
            var rig = VRRig.Instance; var c = rig.transform.position; var p = StarSystem.Here;
            // trois arches autour puis au-dessus du joueur
            float a0 = Random.value * 360f; Vector3 P(float ang, float r) { var q = c + Quaternion.Euler(0, ang, 0) * Vector3.forward * r; q.y = Ground(q); return q; }
            var pts = new[] { P(a0, 34f), P(a0 + 62f, 24f), P(a0 + 150f, 15f), P(a0 + 318f, 17f), P(a0 + 395f, 36f) }; float[] hs = { 8f, 10f, 15f, 9f };
            for (int i = 0; i < 4; i++) { float len = (pts[i + 1] - pts[i]).magnitude + hs[i] * 1.6f * _size; _arcs.Add((pts[i], pts[i + 1], hs[i] * _size, len)); _total += len; }
            if (_ring == null)
            {
                _ring = Lathe(new[] { (0.50f, -0.95f), (0.86f, -0.80f), (1.0f, -0.45f), (1.0f, -0.1f), (0.93f, 0.15f), (0.98f, 0.35f), (0.94f, 0.7f), (0.55f, 0.95f) }, 26, true); _mouth = Lathe(new[] { (1.02f, -0.8f), (1.12f, 0.1f), (1.0f, 0.9f), (0.86f, 1.25f), (0.70f, 1.05f), (0.48f, 0.3f), (0.2f, -0.3f), (0.01f, -0.5f) }, 30, true);
                _tooth = new Mesh { name = "Dent" }; _tooth.vertices = new[] { new Vector3(-0.1f, 0, 0), new Vector3(0.1f, 0, 0), new Vector3(0, 0.1f, 0.02f), new Vector3(0, -0.05f, 0.62f) }; _tooth.triangles = new[] { 0, 2, 3, 2, 1, 3, 1, 0, 3, 0, 1, 2 }; _tooth.RecalculateNormals();
            }
            const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear }; var px = new Color[N * N]; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float v = 0.62f + (Mathf.PerlinNoise(x * 0.09f, y * 0.22f) - 0.5f) * 0.5f + (Mathf.PerlinNoise(x * 0.4f, y * 0.5f + 7f) - 0.5f) * 0.3f; if (y % 32 < 4) v *= 0.55f; px[y * N + x] = new Color(v, v, v, 1f); } t.SetPixels(px); t.Apply(true, true);
            var baseC = p.Home ? new Color(0.72f, 0.56f, 0.42f) : Color.Lerp(p.FarGround, new Color(0.55f, 0.42f, 0.38f), 0.5f); _m = new Material(Mats.Lit(baseC, 0.45f)); _m.mainTexture = t; _m.SetTexture("_BaseMap", t); _m.SetTextureScale("_BaseMap", new Vector2(3f, 1f)); var gum = Mats.Lit(new Color(0.48f, 0.10f, 0.10f), 0.8f); var bone = Mats.Lit(new Color(0.93f, 0.88f, 0.76f), 0.6f);
            for (int i = 0; i < Segs; i++)
            {
                var g = new GameObject(i == 0 ? "Gueule" : "Anneau"); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = i == 0 ? _mouth : _ring; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _m; float k = i == 0 ? 1.05f : Mathf.Lerp(1.05f, 0.22f, Mathf.Pow(i / (float)Segs, 1.8f)); g.transform.localScale = Vector3.one * 1.55f * k * _size; _s.Add(g.transform);
                if (i == 0)
                {
                    _jaw = g.transform; var th = new GameObject("Gorge"); th.transform.SetParent(g.transform, false); th.transform.localPosition = new Vector3(0, 0, 0.1f); th.transform.localScale = Vector3.one * 0.84f; th.AddComponent<MeshFilter>().sharedMesh = _mouth; th.AddComponent<MeshRenderer>().sharedMaterial = gum;
                    for (int ro = 0; ro < 3; ro++) for (int q = 0; q < 14 - ro * 2; q++) { float an = (q + ro * 0.5f) * 360f / (14 - ro * 2); var d = new GameObject("Dent"); d.transform.SetParent(g.transform, false); d.transform.localRotation = Quaternion.Euler(0, 0, an); d.transform.localPosition = d.transform.localRotation * new Vector3(0, 0.84f - ro * 0.17f, 1.12f - ro * 0.36f); d.transform.localRotation *= Quaternion.Euler(48f, 0, 0); d.transform.localScale = Vector3.one * (1f - ro * 0.18f); d.AddComponent<MeshFilter>().sharedMesh = _tooth; d.AddComponent<MeshRenderer>().sharedMaterial = bone; }
                }
                else if (i % 2 == 0) foreach (float s in new[] { -1f, 1f }) { var sp = new GameObject("Épine"); sp.transform.SetParent(g.transform, false); sp.transform.localPosition = new Vector3(s * 0.62f, 0.72f, 0f); sp.transform.localRotation = Quaternion.LookRotation(new Vector3(s * 0.55f, 0.75f, -0.6f)); sp.transform.localScale = new Vector3(1.6f, 1.6f, 1.2f); sp.AddComponent<MeshFilter>().sharedMesh = _tooth; sp.AddComponent<MeshRenderer>().sharedMaterial = bone; }
            }
            if (!string.IsNullOrEmpty(who)) { _tag = WristDisplay.MakeText(null, "Pseudo", 0.06f, new Color(1f, 0.85f, 0.5f), TextAnchor.MiddleCenter); _tag.text = who; }
            _snd = gameObject.AddComponent<AudioSource>(); _snd.clip = Sfx.First("space/worm_loop") ?? Sfx.First("power/earthquake"); Sfx.Play("space/worm_roar", transform.position, 1f, 1f); _snd.loop = true; _snd.spatialBlend = 0.4f; _snd.volume = 0.9f * Settings.SfxVolume; _snd.pitch = 1f; if (_snd.clip != null) _snd.Play(); _d = -6f; LateUpdate();
        }

        static Mesh Lathe((float r, float z)[] s, int seg, bool uv)
        {
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); for (int i = 0; i < s.Length; i++) for (int k = 0; k <= seg; k++) { float a = k * Mathf.PI * 2f / seg; v.Add(new Vector3(Mathf.Cos(a) * s[i].r, Mathf.Sin(a) * s[i].r, s[i].z)); u.Add(new Vector2(k / (float)seg, i / (float)(s.Length - 1))); }
            for (int i = 0; i < s.Length - 1; i++) for (int k = 0; k < seg; k++) { int a = i * (seg + 1) + k, b = a + seg + 1; t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); } var m = new Mesh { name = "Ver" }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        /// <summary>Position du tube à la distance d ; sous terre entre deux arches.</summary>
        Vector3 At(float d)
        {
            if (d <= 0f) { var a = _arcs[0]; return a.a + Vector3.down * (3f - d * 0.9f) * _size; }
            for (int i = 0; i < _arcs.Count; i++) { var a = _arcs[i]; if (d < a.len) { float t = d / a.len; var p = Vector3.Lerp(a.a, a.b, t); p.y += Mathf.Sin(t * Mathf.PI) * (a.h + 3f * _size) - 3f * _size; return p; } d -= a.len; }
            var z = _arcs[_arcs.Count - 1]; return z.b + Vector3.down * (3f * _size + d);
        }

        void LateUpdate()
        {
            var rig = VRRig.Instance; if (rig == null || _arcs.Count == 0) return; float dt = Time.deltaTime; _d += _speed * dt * Mathf.Lerp(0.8f, 1.1f, Mathf.PerlinNoise(Time.time * 0.7f, 3f)); float near = 1e9f; var hp = rig.Head.position + Vector3.down * 0.6f;
            for (int i = 0; i < _s.Count; i++)
            {
                float sd = _d - i * Gap * _size; var p = At(sd); var q = At(sd + 0.7f); var f = q - p; if (f.sqrMagnitude < 1e-5f) f = Vector3.down; _s[i].SetPositionAndRotation(p, Quaternion.LookRotation(f, Mathf.Abs(f.normalized.y) > 0.97f ? Vector3.forward : Vector3.up)); float d = (p - hp).magnitude; if (d < near) near = d;
                float pulse = 1f + 0.035f * Mathf.Sin(Time.time * 9f - i * 0.8f); if (i > 0) { float k = Mathf.Lerp(1.05f, 0.22f, Mathf.Pow(i / (float)Segs, 1.8f)) * 1.55f * _size; _s[i].localScale = new Vector3(k * pulse, k * pulse, Mathf.Max(k, 0.92f * _size)); }
                // heurté : projeté en l'air
                if (d < 1.9f * _size && Time.time > _hurt && !Ship.Aboard) { _hurt = Time.time + 1.2f; rig.Knockback((hp - p).normalized * 7f + Vector3.up * 7f); rig.Damage(14f); }
            }
            // poussière et secousses là où il entre et sort du sol
            float acc = 0f; for (int i = 0; i <= _arcs.Count; i++) { float tail = acc + Segs * Gap * _size * 0.9f; bool pass = _d > acc - 2.5f && _d < tail; if (pass) { var h = i < _arcs.Count ? _arcs[i].a : _arcs[i - 1].b; if (_holes.Add(i)) { FX.Explosion(h + Vector3.up * 0.5f, 3f * _size); Sfx.Play("combat/explosion_far", h, 1f, 0.6f); if ((i & 1) == 0) Sfx.Play("space/worm_roar", h, 1f, Random.Range(0.85f, 1.05f)); for (int k = 0; k < 3; k++) FX.Dust(h, Blocks.Get(VoxelWorld.Instance.Get(VoxelWorld.ToBlock(h + Vector3.down * 0.4f))).Debris, 20); } if (Random.value < 0.6f) FX.Poof(h + Random.insideUnitSphere * 2f * _size, new Color(0.72f, 0.62f, 0.5f), 3); } if (i < _arcs.Count) acc += _arcs[i].len; }
            if (Time.time > _hapt) { _hapt = Time.time + 0.07f; float k = Mathf.Clamp01(1.2f - near / 30f); XRInput.Left.Haptic(k * 0.5f, 0.06f); XRInput.Right.Haptic(k * 0.5f, 0.06f); }
            transform.position = Vector3.zero; if (_snd != null) _snd.volume = Mathf.Clamp01(1.3f - near / 45f) * 0.9f * Settings.SfxVolume;
            if (_tag != null) { _tag.transform.position = _s[0].position + Vector3.up * 3f * _size; _tag.transform.rotation = Quaternion.LookRotation(_tag.transform.position - rig.Head.position); }
            if (_d > _total + Segs * Gap * _size + 4f) Destroy(gameObject);
        }
        void OnDestroy() { if (_i == this) _i = null; if (_tag != null) Destroy(_tag.gameObject); }
    }
}
