using System.Collections.Generic;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>
    /// Sang sur les armes : une fine couche épouse la vraie forme de la lame (ou de la tête du marteau) là où elle a frappé,
    /// avec des coulures irrégulières. Elle goutte quelques secondes, brunit en séchant, et se rince dans l'eau.
    /// </summary>
    public sealed class WeaponBlood : MonoBehaviour
    {
        const int Max = 5; const float Dry = 14f, Gone = 150f;
        sealed class Coat { public GameObject Go; public MeshRenderer R; public float Born; public bool Dried; public Vector3 Low; }
        readonly List<Coat> _coats = new List<Coat>();
        float _nextDrip, _dripUntil, _nextCheck, _nextSmear;
        /// <summary>Nombre de traces de sang posées (vérifications automatiques).</summary>
        public int Count => _coats.Count;

        static readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); static readonly List<int> T = new List<int>();
        static readonly List<Vector3> PolyA = new List<Vector3>(12), PolyB = new List<Vector3>(12);

        public static void Smear(Rigidbody weapon, Vector3 point, Vector3 axis, float amount)
        {
            if (weapon == null || amount < 0.05f) return;
            var w = weapon.GetComponent<WeaponBlood>(); if (w == null) w = weapon.gameObject.AddComponent<WeaponBlood>();
            if (Time.time < w._nextSmear) return; w._nextSmear = Time.time + 0.2f;
            w.Add(point, axis, amount);
        }

        void Add(Vector3 point, Vector3 axis, float amount)
        {
            // Pièce visible la plus proche du point d'impact
            MeshFilter best = null; float bd = 0.4f * 0.4f;
            foreach (var mf in GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mf.name == "Sang") continue;
                float d = r.bounds.SqrDistance(point) + r.bounds.size.sqrMagnitude * 0.0004f; if (d < bd) { bd = d; best = mf; }
            }
            if (best == null) return; point = best.GetComponent<Renderer>().bounds.ClosestPoint(point);
            var m = best.sharedMesh; var t = best.transform; var vs = m.vertices; var tr = m.triangles; if (tr.Length > 12000) return;
            var along = axis.sqrMagnitude > 0.01f ? axis.normalized : t.forward;
            var across = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var third = Vector3.Cross(along, across);
            // Bandes dans la largeur de la lame, chacune de longueur différente : des coulures irrégulières plutôt qu'un anneau net
            float half = Mathf.Lerp(0.04f, 0.19f, amount); const int Cols = 9; const float Reach = 0.13f; var cen = point;
            Vector2 ea = new Vector2(9f, -9f), eb = ea; foreach (var v in vs) { var q = t.TransformPoint(v) - cen; if (Mathf.Abs(Vector3.Dot(q, along)) > half + 0.25f) continue; float da = Vector3.Dot(q, across), db = Vector3.Dot(q, third); ea.x = Mathf.Min(ea.x, da); ea.y = Mathf.Max(ea.y, da); eb.x = Mathf.Min(eb.x, db); eb.y = Mathf.Max(eb.y, db); }
            if (ea.y < ea.x) ea = eb = new Vector2(-0.05f, 0.05f); bool wideA = ea.y - ea.x >= eb.y - eb.x; var wide = wideA ? across : third; var ext = wideA ? ea : eb; ext.x = Mathf.Max(ext.x, -0.16f); ext.y = Mathf.Min(ext.y, 0.16f);
            V.Clear(); N.Clear(); T.Clear(); float ph = Random.value * 6f;
            for (int c = 0; c < Cols; c++)
            {
                float a = Mathf.Lerp(ext.x - 0.002f, ext.y + 0.002f, c / (float)Cols), a2 = Mathf.Lerp(ext.x - 0.002f, ext.y + 0.002f, (c + 1f) / Cols), wv = 0.62f + 0.25f * Mathf.Sin(c * 1.3f + ph);
                float lo = -half * wv * Random.Range(0.55f, 1.25f), hi = half * wv * Random.Range(0.55f, 1.25f); var n0 = wide; var n1 = -wide; var o0 = cen + wide * a; var o1 = cen + wide * a2;
                for (int k = 0; k + 2 < tr.Length; k += 3)
                {
                    var p0 = t.TransformPoint(vs[tr[k]]); var p1 = t.TransformPoint(vs[tr[k + 1]]); var p2 = t.TransformPoint(vs[tr[k + 2]]);
                    float s0 = Vector3.Dot(p0 - cen, along), s1 = Vector3.Dot(p1 - cen, along), s2 = Vector3.Dot(p2 - cen, along);
                    if (Mathf.Max(s0, Mathf.Max(s1, s2)) < lo || Mathf.Min(s0, Mathf.Min(s1, s2)) > hi) continue;
                    PolyA.Clear(); PolyA.Add(p0); PolyA.Add(p1); PolyA.Add(p2);
                    if (!Clip(along, cen + along * lo) || !Clip(-along, cen + along * hi) || !Clip(n0, o0) || !Clip(n1, o1)) continue;
                    var nn = Vector3.Cross(p1 - p0, p2 - p0).normalized; if (nn.sqrMagnitude < 0.5f) continue;
                    if ((PolyA[0] - cen).sqrMagnitude > (half + Reach) * (half + Reach)) continue;
                    int b = V.Count; foreach (var q in PolyA) { V.Add(transform.InverseTransformPoint(q + nn * 0.0007f)); N.Add(transform.InverseTransformDirection(nn)); }
                    for (int i = 1; i + 1 < PolyA.Count; i++) { T.Add(b); T.Add(b + i); T.Add(b + i + 1); }
                }
                if (V.Count > 6000) break;
            }
            if (T.Count < 3) return;
            if (_coats.Count >= Max) { Drop(_coats[0]); _coats.RemoveAt(0); }
            var mesh = new Mesh { name = "Sang" }; mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetTriangles(T, 0); mesh.RecalculateBounds();
            var g = new GameObject("Sang"); g.layer = gameObject.layer; g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = Gore.FreshBlood; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _coats.Add(new Coat { Go = g, R = mr, Born = Time.time, Low = transform.InverseTransformPoint(point) });
            _dripUntil = Time.time + Mathf.Lerp(1.5f, 7f, amount); enabled = true;
        }

        /// <summary>Garde la partie du polygone du côté de n (coupe de Sutherland-Hodgman).</summary>
        static bool Clip(Vector3 n, Vector3 o)
        {
            PolyB.Clear(); int c = PolyA.Count;
            for (int i = 0; i < c; i++)
            {
                var a = PolyA[i]; var b = PolyA[(i + 1) % c]; float da = Vector3.Dot(a - o, n), db = Vector3.Dot(b - o, n);
                if (da >= 0f) PolyB.Add(a);
                if (da >= 0f != db >= 0f) PolyB.Add(Vector3.Lerp(a, b, da / (da - db)));
            }
            PolyA.Clear(); PolyA.AddRange(PolyB); return PolyA.Count >= 3;
        }

        static void Drop(Coat c) { if (c.Go == null) return; var mf = c.Go.GetComponent<MeshFilter>(); if (mf != null) Destroy(mf.sharedMesh); Destroy(c.Go); }
        void OnDestroy() { foreach (var c in _coats) Drop(c); _coats.Clear(); }

        void Update()
        {
            float now = Time.time;
            if (_coats.Count == 0) { enabled = false; return; }
            if (now < _dripUntil && now > _nextDrip)
            {
                _nextDrip = now + Random.Range(0.12f, 0.4f) * (1f + 2f * Mathf.Clamp01(1f - (_dripUntil - now) / 5f));
                Gore.Drip(transform.TransformPoint(_coats[_coats.Count - 1].Low) + Vector3.down * 0.02f, 0.6f, true);
            }
            if (now < _nextCheck) return; _nextCheck = now + 0.4f;
            var w = VoxelWorld.Instance; bool wet = w != null && w.IsWater(transform.TransformPoint(_coats[_coats.Count - 1].Low));
            if (wet) FX.Splash(transform.TransformPoint(_coats[_coats.Count - 1].Low));
            for (int i = _coats.Count - 1; i >= 0; i--)
            {
                var c = _coats[i]; if (c.Go == null) { _coats.RemoveAt(i); continue; }
                if (!c.Dried && now - c.Born > Dry) { c.Dried = true; c.R.sharedMaterial = Gore.DryBlood; }
                if (wet || now - c.Born > Gone) { Drop(c); _coats.RemoveAt(i); }
            }
        }
    }
}
