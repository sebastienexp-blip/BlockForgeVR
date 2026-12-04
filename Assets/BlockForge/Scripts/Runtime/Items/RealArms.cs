using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Items
{
    /// <summary>
    /// Habillage réaliste des armes : la physique (collisions, prise en main, dégâts) reste celle de la version en cubes,
    /// mais les cubes sont cachés et remplacés par des maillages procéduraux (lames biseautées, manches tournés,
    /// poignées gainées, carcasses d'armes à feu arrondies). Aucune texture : uniquement de la géométrie et des matériaux.
    /// </summary>
    public static class RealArms
    {
        // ───────────────────────── Matériaux ─────────────────────────
        static Material Steel => Mats.Lit(new Color(0.74f, 0.75f, 0.78f), 0.86f, 0.95f);
        static Material Edge => Mats.Lit(new Color(0.86f, 0.87f, 0.9f), 0.92f, 1f);
        static Material DarkSteel => Mats.Lit(new Color(0.27f, 0.27f, 0.29f), 0.62f, 0.9f);
        static Material Blued => Mats.Lit(new Color(0.11f, 0.115f, 0.13f), 0.55f, 0.75f);
        static Material Polymer => Mats.Lit(new Color(0.085f, 0.085f, 0.09f), 0.3f, 0f);
        static Material Leather => Mats.Lit(new Color(0.27f, 0.16f, 0.09f), 0.28f, 0f);
        static Material Wood => Mats.Lit(new Color(0.45f, 0.27f, 0.13f), 0.45f, 0f);
        static Material DarkWood => Mats.Lit(new Color(0.24f, 0.13f, 0.07f), 0.5f, 0f);
        static Material Brass => Mats.Lit(new Color(0.8f, 0.6f, 0.28f), 0.8f, 1f);
        static Material Cord => Mats.Lit(new Color(0.1f, 0.09f, 0.1f), 0.15f, 0f);
        static Material Ray => Mats.Lit(new Color(0.88f, 0.86f, 0.78f), 0.35f, 0f);
        static Material Paint => Mats.Lit(new Color(0.5f, 0.09f, 0.08f), 0.4f, 0f);
        static Material Rubber => Mats.Lit(new Color(0.55f, 0.18f, 0.08f), 0.3f, 0f);
        static Material Cloth => Mats.Lit(new Color(0.2f, 0.17f, 0.13f), 0.1f, 0f);
        static Material Glass => Mats.Lit(new Color(0.08f, 0.16f, 0.3f), 0.97f, 0.3f);
        static Material Hole => Mats.Unlit(new Color(0.02f, 0.02f, 0.02f));

        /// <summary>Armes qui ont une version réaliste.</summary>
        public static readonly ItemKind[] Bases =
        {
            ItemKind.Sword, ItemKind.Axe, ItemKind.Pickaxe, ItemKind.Shovel, ItemKind.Hammer, ItemKind.Spear, ItemKind.Blaster,
            ItemKind.Bow, ItemKind.Torch, ItemKind.Dagger, ItemKind.Katana, ItemKind.BattleAxe, ItemKind.Mace, ItemKind.Halberd,
            ItemKind.Scythe, ItemKind.Shield, ItemKind.ThrowingKnife,
            ItemKind.Pistol, ItemKind.Revolver, ItemKind.Smg, ItemKind.Rifle, ItemKind.Shotgun, ItemKind.Sniper
        };

        /// <summary>Remplace l'apparence en cubes par la version réaliste.</summary>
        public static void Dress(GameObject root, ItemKind kind)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                // On garde la flamme de la torche (non éclairée)
                var m = r.sharedMaterial;
                if (m != null && m.shader != null && m.shader.name.Contains("Unlit")) continue;
                r.enabled = false;
            }
            var vis = new GameObject("Apparence réaliste").transform;
            vis.SetParent(root.transform, false);
            vis.gameObject.layer = root.layer;
            switch (kind)
            {
                case ItemKind.Sword: Sword(vis); break;
                case ItemKind.Dagger: Dagger(vis); break;
                case ItemKind.Katana: Katana(vis); break;
                case ItemKind.ThrowingKnife: ThrowingKnife(vis); break;
                case ItemKind.Axe: Axe(vis); break;
                case ItemKind.BattleAxe: BattleAxe(vis); break;
                case ItemKind.Pickaxe: Pickaxe(vis); break;
                case ItemKind.Shovel: Shovel(vis); break;
                case ItemKind.Hammer: Sledge(vis); break;
                case ItemKind.Spear: Spear(vis); break;
                case ItemKind.Mace: Mace(vis); break;
                case ItemKind.Halberd: Halberd(vis); break;
                case ItemKind.Scythe: Scythe(vis); break;
                case ItemKind.Shield: Shield(vis); break;
                case ItemKind.Bow: Bow(vis); break;
                case ItemKind.Torch: Torch(vis); break;
                case ItemKind.Blaster: Slingshot(vis); break;
                case ItemKind.Pistol: Pistol(vis); break;
                case ItemKind.Revolver: Revolver(vis); break;
                case ItemKind.Smg: Smg(vis); break;
                case ItemKind.Rifle: Rifle(vis); break;
                case ItemKind.Shotgun: Shotgun(vis); break;
                case ItemKind.Sniper: Sniper(vis); break;
            }
        }

        // ───────────────────────── Maillages ─────────────────────────
        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        /// <summary>Balayage d'une suite de sections le long d'un chemin (lames, manches, tubes, poignées…).</summary>
        static Mesh Sweep(IList<Vector3> path, IList<Vector2[]> rings, Vector3 up, bool smooth, bool caps = true, bool closed = false)
        {
            int n = path.Count, m = rings[0].Length;
            var frames = new Vector3[n * 2];
            for (int i = 0; i < n; i++)
            {
                Vector3 t = closed ? path[(i + 1) % n] - path[(i - 1 + n) % n]
                          : i == 0 ? path[1] - path[0] : i == n - 1 ? path[n - 1] - path[n - 2] : path[i + 1] - path[i - 1];
                t = t.sqrMagnitude > 1e-12f ? t.normalized : Vector3.forward;
                var y = Vector3.ProjectOnPlane(up, t);
                if (y.sqrMagnitude < 1e-8f) y = Vector3.ProjectOnPlane(Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right, t);
                y.Normalize();
                frames[i * 2] = Vector3.Cross(y, t); frames[i * 2 + 1] = y;
            }
            var pts = new Vector3[n * m];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < m; j++)
                {
                    var r = rings[i][j];
                    pts[i * m + j] = path[i] + frames[i * 2] * r.x + frames[i * 2 + 1] * r.y;
                }
            var v = new List<Vector3>(); var tri = new List<int>();
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int i1 = (i + 1) % n;
                for (int j = 0; j < m; j++)
                {
                    int j1 = (j + 1) % m;
                    Vector3 a = pts[i * m + j], b = pts[i * m + j1], c = pts[i1 * m + j1], d = pts[i1 * m + j];
                    var mid = (path[i] + path[i1]) * 0.5f;
                    if (smooth)
                    {
                        // Sommets partagés : indices dans un tableau commun (ajoutés plus bas)
                        int A = i * m + j, B = i * m + j1, C = i1 * m + j1, D = i1 * m + j;
                        Quad(tri, pts, A, B, C, D, mid);
                    }
                    else
                    {
                        int k = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                        var nrm = Vector3.Cross(b - a, d - a) + Vector3.Cross(d - c, b - c);
                        var outv = (a + b + c + d) * 0.25f - mid;
                        if (Vector3.Dot(nrm, outv) >= 0f) { tri.Add(k); tri.Add(k + 2); tri.Add(k + 1); tri.Add(k); tri.Add(k + 3); tri.Add(k + 2); }
                        else { tri.Add(k); tri.Add(k + 1); tri.Add(k + 2); tri.Add(k); tri.Add(k + 2); tri.Add(k + 3); }
                    }
                }
            }
            if (smooth) v.AddRange(pts);
            if (caps && !closed)
            {
                AddCap(v, tri, pts, 0, m, path[0], -(path[Mathf.Min(1, n - 1)] - path[0]));
                AddCap(v, tri, pts, (n - 1) * m, m, path[n - 1], path[n - 1] - path[Mathf.Max(0, n - 2)]);
            }
            var mesh = new Mesh();
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static void Quad(List<int> tri, Vector3[] pts, int A, int B, int C, int D, Vector3 mid)
        {
            Vector3 a = pts[A], b = pts[B], c = pts[C], d = pts[D];
            var nrm = Vector3.Cross(b - a, d - a) + Vector3.Cross(d - c, b - c);
            var outv = (a + b + c + d) * 0.25f - mid;
            // Les sommets partagés sont ajoutés après les quads non lissés : décalage appliqué au moment de l'ajout (0 ici)
            if (Vector3.Dot(nrm, outv) >= 0f) { tri.Add(A); tri.Add(C); tri.Add(B); tri.Add(A); tri.Add(D); tri.Add(C); }
            else { tri.Add(A); tri.Add(B); tri.Add(C); tri.Add(A); tri.Add(C); tri.Add(D); }
        }

        static void AddCap(List<Vector3> v, List<int> tri, Vector3[] pts, int start, int m, Vector3 center, Vector3 outDir)
        {
            float size = 0f;
            for (int j = 0; j < m; j++) size = Mathf.Max(size, (pts[start + j] - center).sqrMagnitude);
            if (size < 1e-10f) return;
            int c0 = v.Count; v.Add(center);
            for (int j = 0; j < m; j++) v.Add(pts[start + j]);
            for (int j = 0; j < m; j++)
            {
                int a = c0 + 1 + j, b = c0 + 1 + (j + 1) % m;
                var nrm = Vector3.Cross(v[a] - center, v[b] - center);
                if (Vector3.Dot(nrm, outDir) >= 0f) { tri.Add(c0); tri.Add(b); tri.Add(a); }
                else { tri.Add(c0); tri.Add(a); tri.Add(b); }
            }
        }

        static GameObject Piece(Transform parent, Mesh mesh, Material mat, Vector3 pos = default, Quaternion? rot = null)
        {
            var g = new GameObject("Pièce");
            g.layer = parent.gameObject.layer;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot ?? Quaternion.identity;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return g;
        }

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = make(); m.name = key; Cache[key] = m;
            return m;
        }

        // ── Sections ──
        static Vector2[] Ellipse(float rx, float ry, int n = 14)
        {
            var r = new Vector2[n];
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; r[i] = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry); }
            return r;
        }
        static Vector2[] Circle(float r, int n = 14) => Ellipse(r, r, n);

        /// <summary>Lame à double tranchant (tranchants en ±Y, épaisseur en X), avec biseaux.</summary>
        static Vector2[] Lens(float halfT, float halfW, float bevel = 0.55f)
        {
            float b = halfW * bevel;
            return new[]
            {
                new Vector2(0, halfW), new Vector2(halfT * 0.55f, b), new Vector2(halfT, 0), new Vector2(halfT * 0.55f, -b),
                new Vector2(0, -halfW), new Vector2(-halfT * 0.55f, -b), new Vector2(-halfT, 0), new Vector2(-halfT * 0.55f, b)
            };
        }

        /// <summary>Lame à un seul tranchant (tranchant en -Y, dos en +Y).</summary>
        static Vector2[] SingleEdge(float halfT, float halfW)
        {
            return new[]
            {
                new Vector2(0, -halfW), new Vector2(halfT * 0.7f, -halfW * 0.25f), new Vector2(halfT, halfW * 0.75f), new Vector2(halfT * 0.6f, halfW),
                new Vector2(-halfT * 0.6f, halfW), new Vector2(-halfT, halfW * 0.75f), new Vector2(-halfT * 0.7f, -halfW * 0.25f)
            };
        }

        /// <summary>Rectangle arrondi (w en X, h en Y).</summary>
        static Vector2[] RRect(float w, float h, float r, int seg = 3)
        {
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f - 1e-5f);
            var l = new List<Vector2>();
            Vector2[] cs = { new Vector2(w / 2 - r, h / 2 - r), new Vector2(-w / 2 + r, h / 2 - r), new Vector2(-w / 2 + r, -h / 2 + r), new Vector2(w / 2 - r, -h / 2 + r) };
            for (int c = 0; c < 4; c++)
                for (int s = 0; s <= seg; s++)
                {
                    float a = (c * 90f + s * 90f / seg) * Mathf.Deg2Rad;
                    l.Add(cs[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            return l.ToArray();
        }

        static Vector2[] Scale(Vector2[] r, float sx, float sy, Vector2 off = default)
        {
            var o = new Vector2[r.Length];
            for (int i = 0; i < r.Length; i++) o[i] = new Vector2(r[i].x * sx, r[i].y * sy) + off;
            return o;
        }

        // ── Formes courantes ──
        /// <summary>Pièce tournée le long de Z : profil (z, rayon). rx/ry = facteurs d'ovalisation.</summary>
        static Mesh Lathe(float[] zr, float ox = 1f, float oy = 1f, int n = 16, float y = 0f)
        {
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            for (int i = 0; i < zr.Length; i += 2) { p.Add(new Vector3(0, y, zr[i])); rings.Add(Ellipse(zr[i + 1] * ox, zr[i + 1] * oy, n)); }
            return Sweep(p, rings, Vector3.up, true);
        }

        /// <summary>Manche gainé (cuir, cordelette) : petites bosses régulières.</summary>
        static Mesh Wrapped(float z0, float z1, float r, float pitch, float ox = 1f, float oy = 1f, float swell = 0.06f)
        {
            var l = new List<float>();
            int k = Mathf.Max(2, Mathf.RoundToInt((z1 - z0) / (pitch * 0.5f)));
            for (int i = 0; i <= k; i++)
            {
                float t = i / (float)k, z = Mathf.Lerp(z0, z1, t);
                float bulge = 1f + 0.06f * Mathf.Sin(t * Mathf.PI); // un peu plus épais au milieu
                float ridge = i % 2 == 0 ? 1f : 1f + swell;
                if (i == 0 || i == k) ridge = 0.96f;
                l.Add(z); l.Add(r * bulge * ridge);
            }
            return Lathe(l.ToArray(), ox, oy);
        }

        /// <summary>Bloc arrondi le long de Z (carcasses, glissières, crosses).</summary>
        static Mesh Block(float w, float h, float z0, float z1, float r = 0.003f, float chamfer = 0.002f, float hEnd = -1f, float dropEnd = 0f)
        {
            if (hEnd < 0f) hEnd = h;
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            float[] zs = { z0, z0 + chamfer, z1 - chamfer, z1 };
            for (int i = 0; i < 4; i++)
            {
                float t = (zs[i] - z0) / Mathf.Max(1e-5f, z1 - z0);
                float hh = Mathf.Lerp(h, hEnd, t);
                float sh = (i == 0 || i == 3) ? 1f - chamfer * 2f / Mathf.Min(w, hh) : 1f;
                p.Add(new Vector3(0, -dropEnd * t, zs[i]));
                rings.Add(Scale(RRect(w, hh, r), sh, sh));
            }
            return Sweep(p, rings, Vector3.up, false);
        }

        /// <summary>Lame droite : liste (z, demi-largeur, demi-épaisseur), dernière section en pointe.</summary>
        static Mesh Blade(float[] zwt, bool single = false, float curve = 0f, float bevel = 0.55f)
        {
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            float z0 = zwt[0], z1 = zwt[zwt.Length - 3];
            for (int i = 0; i < zwt.Length; i += 3)
            {
                float t = (zwt[i] - z0) / Mathf.Max(1e-5f, z1 - z0);
                p.Add(new Vector3(0, curve * t * t, zwt[i]));
                float w = Mathf.Max(0.0004f, zwt[i + 1]), th = Mathf.Max(0.0002f, zwt[i + 2]);
                rings.Add(single ? SingleEdge(th, w) : Lens(th, w, bevel));
            }
            return Sweep(p, rings, Vector3.up, false);
        }

        static Mesh Tube(Vector3[] path, float r0, float r1, int n = 10, float oy = 1f, Vector3? up = null)
        {
            var rings = new List<Vector2[]>();
            for (int i = 0; i < path.Length; i++) rings.Add(Ellipse(Mathf.Lerp(r0, r1, i / (float)(path.Length - 1)), Mathf.Lerp(r0, r1, i / (float)(path.Length - 1)) * oy, n));
            return Sweep(path, rings, up ?? Vector3.up, true);
        }

        static Vector3[] Arc(Vector3 a, Vector3 ctrl, Vector3 b, int k = 10)
        {
            var p = new Vector3[k + 1];
            for (int i = 0; i <= k; i++) { float t = i / (float)k; p[i] = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * ctrl + t * t * b; }
            return p;
        }

        static readonly Quaternion AlongNegY = Quaternion.Euler(90f, 0f, 0f); // Z local → -Y, Y local → +Z
        static readonly Quaternion AlongPosY = Quaternion.Euler(-90f, 0f, 0f); // Z local → +Y, Y local → -Z
        static readonly Quaternion AlongX = Quaternion.Euler(0f, 90f, 0f);

        // ───────────────────────── Armes blanches ─────────────────────────
        static void Pommel(Transform v, float z, float r, Material m)
        {
            Piece(v, Lathe(new[] { z - r * 1.4f, r * 0.25f, z - r * 1.2f, r * 0.75f, z - r * 0.7f, r, z - r * 0.2f, r * 0.95f, z + r * 0.3f, r * 0.6f, z + r * 0.6f, r * 0.45f }), m);
        }

        static Mesh Guard(float half, float zc, float thick, float height, float curl)
        {
            var path = new List<Vector3>(); var rings = new List<Vector2[]>();
            int k = 12;
            for (int i = 0; i <= k; i++)
            {
                float t = i / (float)k * 2f - 1f;
                path.Add(new Vector3(0, t * half, zc + curl * t * t));
                float end = Mathf.Abs(t) > 0.85f ? 1.25f : 1f - 0.2f * Mathf.Abs(t);
                rings.Add(RRect(thick * end, height * end, thick * 0.35f, 2));
            }
            return Sweep(path, rings, Vector3.forward, true);
        }

        static void Sword(Transform v)
        {
            Pommel(v, -0.1f, 0.026f, Steel);
            Piece(v, Wrapped(-0.085f, 0.088f, 0.0155f, 0.012f, 0.9f, 1.05f), Leather);
            Piece(v, Lathe(new[] { 0.085f, 0.017f, 0.092f, 0.019f }, 0.9f, 1.05f), Steel);
            Piece(v, Guard(0.11f, 0.1f, 0.02f, 0.022f, 0.012f), Steel);
            Piece(v, Blade(new[] { 0.108f, 0.024f, 0.0065f, 0.15f, 0.029f, 0.0055f, 0.55f, 0.026f, 0.0045f, 0.86f, 0.021f, 0.0036f,
                                   0.95f, 0.013f, 0.0028f, 0.995f, 0.003f, 0.0012f, 1.0f, 0.0004f, 0.0003f }), Edge);
            // Gouttière centrale (fuller) un peu plus sombre
            Piece(v, Blade(new[] { 0.13f, 0.006f, 0.0058f, 0.6f, 0.005f, 0.0048f, 0.7f, 0.0005f, 0.004f }, false, 0f, 0.8f), DarkSteel);
        }

        static void Dagger(Transform v)
        {
            Pommel(v, -0.068f, 0.02f, Brass);
            Piece(v, Wrapped(-0.058f, 0.062f, 0.0135f, 0.01f, 0.85f, 1.05f), Leather);
            Piece(v, Guard(0.05f, 0.07f, 0.016f, 0.018f, 0.006f), Brass);
            Piece(v, Blade(new[] { 0.078f, 0.017f, 0.005f, 0.12f, 0.021f, 0.0045f, 0.3f, 0.016f, 0.0034f, 0.36f, 0.008f, 0.0022f, 0.385f, 0.0004f, 0.0003f }), Edge);
        }

        static void Katana(Transform v)
        {
            // Tsuka : galuchat clair sous un tressage sombre en losanges
            Piece(v, Lathe(new[] { -0.168f, 0.0135f, 0.1f, 0.0145f }, 0.85f, 1.15f), Ray);
            Piece(v, Wrapped(-0.165f, 0.098f, 0.0143f, 0.024f, 0.88f, 1.18f, 0.12f), Cord);
            Piece(v, Lathe(new[] { -0.178f, 0.006f, -0.174f, 0.013f, -0.165f, 0.0148f }, 0.85f, 1.15f), DarkSteel);
            Piece(v, Lathe(new[] { 0.098f, 0.0148f, 0.112f, 0.0152f }, 0.85f, 1.15f), DarkSteel);
            // Tsuba
            Piece(v, Lathe(new[] { 0.113f, 0.03f, 0.114f, 0.042f, 0.122f, 0.042f, 0.123f, 0.03f }, 0.95f, 1.05f, 20), DarkSteel);
            Piece(v, Lathe(new[] { 0.123f, 0.012f, 0.15f, 0.0105f }, 0.75f, 1.35f), Brass);
            // Lame courbe à un tranchant, pointe (kissaki) qui remonte
            Piece(v, Blade(new[] { 0.148f, 0.0155f, 0.0045f, 0.4f, 0.0152f, 0.0042f, 0.75f, 0.0145f, 0.0036f, 0.9f, 0.0135f, 0.003f,
                                   0.94f, 0.0105f, 0.0026f, 0.965f, 0.0045f, 0.0018f, 0.975f, 0.0004f, 0.0004f }, true, 0.045f), Edge);
        }

        static void ThrowingKnife(Transform v)
        {
            Piece(v, Wrapped(-0.045f, 0.045f, 0.0095f, 0.008f, 0.8f, 1.35f, 0.1f), Cord);
            Piece(v, Lathe(new[] { -0.052f, 0.004f, -0.047f, 0.009f, -0.044f, 0.0095f }, 0.8f, 1.35f), DarkSteel);
            Piece(v, Blade(new[] { 0.044f, 0.012f, 0.0026f, 0.08f, 0.016f, 0.0024f, 0.15f, 0.011f, 0.002f, 0.18f, 0.0004f, 0.0003f }), Edge);
        }

        static void Haft(Transform v, float z0, float z1, float r, Material m, float knob = 1.18f)
        {
            Piece(v, Lathe(new[] { z0 - 0.012f, r * 0.6f, z0, r * knob, z0 + 0.03f, r * 1.05f, Mathf.Lerp(z0, z1, 0.4f), r * 0.92f, z1 - 0.06f, r, z1, r * 1.04f }, 0.78f, 1f, 14), m);
        }

        /// <summary>Fer de hache : du talon (z=-poll) jusqu'au tranchant, le long de -Y, hauteur selon Z.</summary>
        static Mesh AxeHead(float poll, float len, float eyeH, float bitH, float beard, float eyeW)
        {
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            float[] ts = { 0f, 0.12f, 0.3f, 0.45f, 0.62f, 0.8f, 0.93f, 1f };
            foreach (var t in ts)
            {
                float z = Mathf.Lerp(-poll, len, t);
                float h = t < 0.3f ? eyeH : Mathf.Lerp(eyeH, bitH, Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.7f));
                float w = t < 0.3f ? eyeW : Mathf.Lerp(eyeW * 0.55f, 0.0012f, Mathf.Pow((t - 0.3f) / 0.7f, 0.8f));
                if (t == 1f) w = 0.0006f;
                float drop = t < 0.3f ? 0f : -beard * Mathf.Pow((t - 0.3f) / 0.7f, 1.6f);
                p.Add(new Vector3(0, drop, z));
                rings.Add(RRect(w, h, Mathf.Min(w, h) * 0.4f, 2));
            }
            return Sweep(p, rings, Vector3.up, true);
        }

        static void Axe(Transform v)
        {
            Haft(v, -0.12f, 0.64f, 0.019f, Wood);
            Piece(v, AxeHead(0.035f, 0.17f, 0.075f, 0.19f, 0.035f, 0.036f), DarkSteel, new Vector3(0, -0.005f, 0.555f), AlongNegY);
        }

        static void BattleAxe(Transform v)
        {
            Haft(v, -0.16f, 0.76f, 0.02f, DarkWood);
            Piece(v, Wrapped(-0.14f, 0.05f, 0.021f, 0.014f, 0.8f, 1f), Leather);
            Piece(v, Lathe(new[] { 0.6f, 0.026f, 0.62f, 0.03f, 0.74f, 0.03f, 0.76f, 0.024f }, 0.85f, 1f), DarkSteel);
            foreach (var q in new[] { AlongNegY, AlongPosY })
                Piece(v, Crescent(0.2f, 0.11f, 0.3f, 0.028f), DarkSteel, new Vector3(0, 0, 0.68f), q);
            Piece(v, Lathe(new[] { 0.76f, 0.016f, 0.79f, 0.01f, 0.83f, 0.0006f }, 1f, 1f, 8), Steel);
        }

        /// <summary>Lame en croissant (hache de guerre, hallebarde).</summary>
        static Mesh Crescent(float len, float h0, float h1, float w0)
        {
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            int k = 9;
            for (int i = 0; i <= k; i++)
            {
                float t = i / (float)k;
                float h = Mathf.Lerp(h0, h1, Mathf.Pow(t, 1.4f));
                float w = i == k ? 0.0006f : Mathf.Lerp(w0, 0.0016f, Mathf.Pow(t, 0.7f));
                p.Add(new Vector3(0, 0, 0.02f + t * len));
                var ring = RRect(w, h, Mathf.Min(w, h) * 0.45f, 2);
                // Croissant : le centre du tranchant est en avant, les cornes reculent
                for (int j = 0; j < ring.Length; j++) { float yy = ring[j].y / (h * 0.5f); ring[j] = new Vector2(ring[j].x, ring[j].y); }
                rings.Add(ring);
            }
            return Sweep(p, rings, Vector3.up, true);
        }

        static void Pickaxe(Transform v)
        {
            Haft(v, -0.12f, 0.64f, 0.019f, Wood);
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            int k = 14;
            for (int i = 0; i <= k; i++)
            {
                float t = i / (float)k * 2f - 1f, a = Mathf.Abs(t);
                p.Add(new Vector3(0, -0.075f * t * t, t * 0.3f));
                float s = i == 0 || i == k ? 0.06f : Mathf.Lerp(1f, 0.22f, Mathf.Pow(a, 1.3f));
                rings.Add(RRect(0.03f * s, 0.042f * s, 0.006f * s, 2));
            }
            // Le fer est le long de Y, recourbé vers la poignée
            Piece(v, Sweep(p, rings, Vector3.up, true), DarkSteel, new Vector3(0, 0, 0.6f), Quaternion.Euler(90f, 0f, 0f) * Quaternion.identity);
            Piece(v, Block(0.05f, 0.05f, 0.565f, 0.64f, 0.008f, 0.004f), DarkSteel);
        }

        static void Shovel(Transform v)
        {
            Haft(v, -0.1f, 0.66f, 0.017f, Wood);
            Piece(v, Tube(new[] { new Vector3(-0.06f, 0, -0.115f), new Vector3(0.06f, 0, -0.115f) }, 0.015f, 0.015f), Wood);
            Piece(v, Lathe(new[] { 0.6f, 0.018f, 0.66f, 0.02f, 0.7f, 0.03f }, 1f, 0.8f), DarkSteel);
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            float[] zs = { 0.69f, 0.72f, 0.82f, 0.865f, 0.89f, 0.9f };
            float[] ws = { 0.07f, 0.1f, 0.105f, 0.09f, 0.04f, 0.004f };
            for (int i = 0; i < zs.Length; i++)
            {
                p.Add(new Vector3(0, 0, zs[i]));
                var r = new List<Vector2>();
                int m = 12;
                for (int j = 0; j <= m; j++) { float x = Mathf.Lerp(-ws[i], ws[i], j / (float)m); r.Add(new Vector2(x, -0.022f * (x / 0.1f) * (x / 0.1f) + 0.0016f)); }
                for (int j = m; j >= 0; j--) { float x = Mathf.Lerp(-ws[i], ws[i], j / (float)m); r.Add(new Vector2(x, -0.022f * (x / 0.1f) * (x / 0.1f) - 0.0016f)); }
                rings.Add(r.ToArray());
            }
            Piece(v, Sweep(p, rings, Vector3.up, true), DarkSteel);
        }

        static void Sledge(Transform v)
        {
            Haft(v, -0.14f, 0.62f, 0.02f, Wood, 1.25f);
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            float[] ys = { -0.13f, -0.125f, -0.11f, 0.11f, 0.125f, 0.13f }; float[] rs = { 0.04f, 0.05f, 0.056f, 0.056f, 0.05f, 0.04f };
            for (int i = 0; i < ys.Length; i++) { p.Add(new Vector3(0, 0, ys[i])); rings.Add(Circle(rs[i], 8)); }
            Piece(v, Sweep(p, rings, Vector3.up, false), DarkSteel, new Vector3(0, 0, 0.72f), AlongNegY);
            Piece(v, Lathe(new[] { 0.66f, 0.021f, 0.78f, 0.021f }, 0.8f, 1f), DarkWood);
        }

        static void Spear(Transform v)
        {
            Piece(v, Lathe(new[] { -0.47f, 0.012f, -0.455f, 0.017f, 0.4f, 0.0165f, 1.3f, 0.0155f, 1.34f, 0.016f }, 1f, 1f, 12), Wood);
            Piece(v, Lathe(new[] { -0.48f, 0.008f, -0.47f, 0.017f, -0.43f, 0.018f }, 1f, 1f, 12), DarkSteel);
            Piece(v, Wrapped(-0.15f, 0.05f, 0.0172f, 0.012f), Leather);
            Piece(v, Lathe(new[] { 1.3f, 0.019f, 1.36f, 0.016f, 1.385f, 0.009f }, 1f, 1f, 12), DarkSteel);
            Piece(v, Blade(new[] { 1.375f, 0.012f, 0.007f, 1.42f, 0.033f, 0.0055f, 1.47f, 0.03f, 0.0045f, 1.54f, 0.013f, 0.003f, 1.58f, 0.0004f, 0.0004f }, false, 0f, 0.35f), Edge);
        }

        static void Mace(Transform v)
        {
            Haft(v, -0.12f, 0.5f, 0.018f, DarkWood);
            Piece(v, Wrapped(-0.11f, 0.06f, 0.0195f, 0.012f), Leather);
            Pommel(v, -0.125f, 0.022f, DarkSteel);
            Piece(v, Lathe(new[] { 0.46f, 0.02f, 0.48f, 0.028f, 0.62f, 0.028f, 0.64f, 0.02f, 0.66f, 0.012f, 0.7f, 0.0008f }), DarkSteel);
            const int fl = 7;
            for (int f = 0; f < fl; f++)
            {
                float ang = f * Mathf.PI * 2f / fl;
                var dirR = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)); var dirT = new Vector2(-dirR.y, dirR.x);
                var p = new List<Vector3>(); var rings = new List<Vector2[]>();
                float[] zs = { 0.475f, 0.5f, 0.56f, 0.6f, 0.635f }; float[] r1 = { 0.03f, 0.068f, 0.078f, 0.07f, 0.032f };
                for (int i = 0; i < zs.Length; i++)
                {
                    p.Add(new Vector3(0, 0, zs[i]));
                    rings.Add(new[] { dirR * 0.024f - dirT * 0.005f, dirR * r1[i] - dirT * 0.0012f, dirR * r1[i] + dirT * 0.0012f, dirR * 0.024f + dirT * 0.005f });
                }
                Piece(v, Sweep(p, rings, Vector3.up, false), Steel);
            }
        }

        static void Halberd(Transform v)
        {
            Piece(v, Lathe(new[] { -0.46f, 0.012f, -0.445f, 0.0175f, 1.24f, 0.0165f, 1.27f, 0.017f }, 1f, 1f, 12), Wood);
            Piece(v, Lathe(new[] { -0.47f, 0.008f, -0.46f, 0.018f, -0.42f, 0.019f }, 1f, 1f, 12), DarkSteel);
            Piece(v, Lathe(new[] { 1.22f, 0.019f, 1.42f, 0.019f, 1.44f, 0.012f }, 1f, 1f, 12), DarkSteel);
            Piece(v, Crescent(0.19f, 0.13f, 0.3f, 0.024f), DarkSteel, new Vector3(0, 0, 1.31f), AlongNegY);
            // Pointe arrière (bec) recourbée vers le bas
            var p = Arc(new Vector3(0, 0.015f, 1.33f), new Vector3(0, 0.08f, 1.33f), new Vector3(0, 0.13f, 1.29f), 8);
            var rings = new List<Vector2[]>();
            for (int i = 0; i < p.Length; i++) { float s = Mathf.Lerp(1f, 0.05f, i / (float)(p.Length - 1)); rings.Add(RRect(0.02f * s + 0.001f, 0.04f * s + 0.001f, 0.004f * s, 1)); }
            Piece(v, Sweep(p, rings, Vector3.forward, true), DarkSteel);
            Piece(v, Blade(new[] { 1.44f, 0.012f, 0.007f, 1.5f, 0.024f, 0.006f, 1.62f, 0.016f, 0.004f, 1.71f, 0.0004f, 0.0004f }, false, 0f, 0.4f), Edge);
        }

        static void Scythe(Transform v)
        {
            var snath = Arc(new Vector3(0, 0, -0.3f), new Vector3(0, 0.035f, 0.45f), new Vector3(0, 0, 1.22f), 14);
            Piece(v, Tube(snath, 0.017f, 0.015f, 12), Wood);
            Piece(v, Tube(Arc(new Vector3(0, 0, 0.35f), new Vector3(0, -0.06f, 0.33f), new Vector3(0, -0.12f, 0.36f), 6), 0.013f, 0.014f, 10), Wood);
            Piece(v, Lathe(new[] { 1.16f, 0.019f, 1.23f, 0.019f }, 1f, 1f, 12), DarkSteel);
            // Lame : part sur le côté (-Y), se recourbe vers la poignée, tranchant tourné vers le faucheur (-Z)
            var path = Arc(new Vector3(0, -0.01f, 1.21f), new Vector3(0, -0.45f, 1.27f), new Vector3(0, -0.79f, 1.06f), 16);
            var rings = new List<Vector2[]>();
            for (int i = 0; i < path.Length; i++)
            {
                float t = i / (float)(path.Length - 1);
                float w = Mathf.Lerp(0.04f, 0.004f, Mathf.Pow(t, 1.3f));
                if (i == path.Length - 1) w = 0.0005f;
                var r = SingleEdge(Mathf.Lerp(0.0035f, 0.0008f, t), w);
                rings.Add(r);
            }
            Piece(v, Sweep(path, rings, Vector3.back, true), Edge);
        }

        static void Shield(Transform v)
        {
            // Écu (forme en « fer à repasser ») bombé vers l'avant (-Y), poignée au centre
            var outline = new List<Vector2>();
            int k = 40;
            for (int i = 0; i < k; i++)
            {
                float t = i / (float)k;
                Vector2 q;
                if (t < 0.25f) { float u = t / 0.25f; q = new Vector2(Mathf.Lerp(-0.25f, 0.25f, u), 0.35f + 0.015f * Mathf.Sin(u * Mathf.PI)); }
                else if (t < 0.625f) { float u = (t - 0.25f) / 0.375f; float a = u * Mathf.PI * 0.5f; q = new Vector2(0.25f * Mathf.Cos(a * 0.98f), 0.35f - 0.12f * u - 0.5f * Mathf.Pow(u, 1.7f)) ; q.x = 0.25f * (1f - Mathf.Pow(u, 2.2f)); }
                else { float u = (t - 0.625f) / 0.375f; q = new Vector2(-0.25f * Mathf.Pow(u, 2.2f), 0.35f - 0.12f * (1 - u) - 0.5f * Mathf.Pow(1 - u, 1.7f)); }
                outline.Add(q);
            }
            float Front(Vector2 q) => -0.105f + 0.05f * (q.x / 0.25f) * (q.x / 0.25f);
            var c = new Vector2(0, 0.08f);
            var fv = new List<Vector3>(); var ft = new List<int>(); var bv = new List<Vector3>(); var bt = new List<int>();
            const int rings = 5;
            for (int ri = 0; ri <= rings; ri++)
            {
                float s = 1f - ri / (float)rings;
                for (int i = 0; i < k; i++)
                {
                    var q = c + (outline[i] - c) * s;
                    fv.Add(new Vector3(q.x, Front(q), q.y));
                    bv.Add(new Vector3(q.x, Front(q) + 0.018f, q.y));
                }
            }
            for (int ri = 0; ri < rings; ri++)
                for (int i = 0; i < k; i++)
                {
                    int a = ri * k + i, b = ri * k + (i + 1) % k, cc = (ri + 1) * k + (i + 1) % k, d = (ri + 1) * k + i;
                    TriOut(ft, fv, a, b, cc, Vector3.down); TriOut(ft, fv, a, cc, d, Vector3.down);
                    TriOut(bt, bv, a, b, cc, Vector3.up); TriOut(bt, bv, a, cc, d, Vector3.up);
                }
            // Bord (chant) relié à la face arrière
            int off = bv.Count;
            for (int i = 0; i < k; i++) { bv.Add(fv[i]); }
            for (int i = 0; i < k; i++)
            {
                int a = i, b = (i + 1) % k;
                var outd = new Vector3(outline[i].x - c.x, 0, outline[i].y - c.y);
                TriOut(bt, bv, off + a, off + b, b, outd); TriOut(bt, bv, off + a, b, a, outd);
            }
            Piece(v, MakeMesh(fv, ft), Paint);
            Piece(v, MakeMesh(bv, bt), Wood);
            // Bande de renfort, cerclage et umbo
            var rim = new Vector3[k];
            for (int i = 0; i < k; i++) rim[i] = new Vector3(outline[i].x, Front(outline[i]) + 0.009f, outline[i].y);
            var rr = new List<Vector2[]>(); for (int i = 0; i < k; i++) rr.Add(Ellipse(0.011f, 0.009f, 8));
            Piece(v, Sweep(rim, rr, Vector3.up, true, false, true), DarkSteel);
            Piece(v, Lathe(new[] { 0f, 0.06f, -0.012f, 0.058f, -0.03f, 0.045f, -0.04f, 0.026f, -0.044f, 0.0005f }, 1f, 1f, 18), Steel, new Vector3(0, -0.1f, 0.08f), Quaternion.Euler(-90f, 0, 0));
            Piece(v, Lathe(new[] { -0.07f, 0.014f, 0.07f, 0.014f }, 1f, 1f, 10), Leather);
        }

        static void TriOut(List<int> t, List<Vector3> v, int a, int b, int c, Vector3 outDir)
        {
            var n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(n, outDir) >= 0f) { t.Add(a); t.Add(b); t.Add(c); } else { t.Add(a); t.Add(c); t.Add(b); }
        }

        static Mesh MakeMesh(List<Vector3> v, List<int> t)
        {
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        static void Bow(Transform v)
        {
            // Arc recourbé : branches lamellées qui reculent vers les poupées, puis se retournent
            foreach (float s in new[] { -1f, 1f })
            {
                var path = new List<Vector3>(); var rings = new List<Vector2[]>();
                int k = 16;
                for (int i = 0; i <= k; i++)
                {
                    float t = i / (float)k;
                    float y = s * Mathf.Lerp(0.07f, 0.535f, t);
                    float z = -0.12f * Mathf.Pow(t, 1.5f) + (t > 0.86f ? 0.06f * Mathf.Pow((t - 0.86f) / 0.14f, 2f) : 0f) - 0.012f;
                    path.Add(new Vector3(0, y, z));
                    float w = Mathf.Lerp(0.017f, 0.007f, t), th = Mathf.Lerp(0.009f, 0.0045f, t);
                    rings.Add(Ellipse(w, th, 10));
                }
                Piece(v, Sweep(path, rings, Vector3.forward, true), DarkWood);
            }
            // Poignée (fût) en bois clair avec cuir, repose-flèche
            Piece(v, Sweep(new[] { new Vector3(0, -0.09f, -0.012f), new Vector3(0, -0.04f, 0.004f), new Vector3(0, 0.04f, 0.004f), new Vector3(0, 0.09f, -0.012f) },
                new[] { Ellipse(0.016f, 0.01f, 12), Ellipse(0.017f, 0.02f, 12), Ellipse(0.017f, 0.02f, 12), Ellipse(0.016f, 0.01f, 12) }, Vector3.forward, true), Wood);
            Piece(v, Wrapped(-0.045f, 0.045f, 0.02f, 0.01f, 0.88f, 1.05f), Leather, Vector3.zero, Quaternion.Euler(-90f, 0, 0));
            foreach (float s in new[] { -1f, 1f })
                Piece(v, Lathe(new[] { -0.006f, 0.004f, 0f, 0.0075f, 0.008f, 0.0075f, 0.012f, 0.004f }, 1f, 1f, 10), Brass, new Vector3(0, s * 0.52f, -0.128f), Quaternion.Euler(-90f, 0, 0));
        }

        static void Torch(Transform v)
        {
            Piece(v, Lathe(new[] { -0.165f, 0.012f, -0.155f, 0.017f, 0.15f, 0.0165f, 0.24f, 0.019f }, 1f, 1f, 10), Wood);
            Piece(v, Wrapped(0.2f, 0.31f, 0.028f, 0.018f, 1f, 1f, 0.15f), Cloth);
            Piece(v, Lathe(new[] { 0.31f, 0.028f, 0.32f, 0.02f }, 1f, 1f, 12), Hole);
        }

        static void Slingshot(Transform v)
        {
            // Manche, fourche en Y, élastiques et pochette (tir vers +Z)
            Piece(v, Tube(new[] { new Vector3(0, -0.115f, -0.012f), new Vector3(0, -0.05f, -0.008f), new Vector3(0, -0.005f, 0f) }, 0.017f, 0.016f, 12), Wood);
            Piece(v, Wrapped(-0.11f, -0.03f, 0.018f, 0.01f), Leather, Vector3.zero, Quaternion.Euler(-90f, 0, 0) * Quaternion.Euler(0, 0, 0));
            foreach (float s in new[] { -1f, 1f })
            {
                Piece(v, Tube(Arc(new Vector3(0, -0.01f, 0f), new Vector3(s * 0.035f, 0.02f, 0.01f), new Vector3(s * 0.045f, 0.07f, 0.02f), 8), 0.013f, 0.009f, 10), Wood);
                Piece(v, Tube(new[] { new Vector3(s * 0.045f, 0.072f, 0.02f), new Vector3(s * 0.025f, 0.068f, -0.05f), new Vector3(s * 0.008f, 0.065f, -0.1f) }, 0.004f, 0.0035f, 6), Rubber);
            }
            Piece(v, Block(0.03f, 0.016f, -0.115f, -0.095f, 0.006f, 0.002f), Leather, new Vector3(0, 0.065f, 0));
        }

        // ───────────────────────── Armes à feu ─────────────────────────
        /// <summary>Poignée inclinée (le poing la traverse), finition striée.</summary>
        static void Grip(Transform v, Material m, float w = 0.03f, float d = 0.046f, float wood = 0f)
        {
            var path = new[] { new Vector3(0, -0.118f, -0.032f), new Vector3(0, -0.06f, -0.016f), new Vector3(0, -0.004f, -0.002f) };
            var rings = new[] { RRect(w, d * 1.04f, 0.012f), RRect(w * 1.04f, d, 0.012f), RRect(w, d * 0.96f, 0.01f) };
            Piece(v, Sweep(path, rings, Vector3.forward, true), m);
            Piece(v, Block(w * 1.06f, 0.008f, -0.06f, 0f, 0.003f, 0.002f), DarkSteel, new Vector3(0, -0.122f, -0.004f));
        }

        static void TriggerGuard(Transform v, float zf, float zb, float y, float depth)
        {
            var p = new[] { new Vector3(0, y, zf), new Vector3(0, y - depth, zf - 0.008f), new Vector3(0, y - depth - 0.004f, (zf + zb) * 0.5f), new Vector3(0, y - depth, zb + 0.004f), new Vector3(0, y - depth * 0.4f, zb) };
            Piece(v, Tube(p, 0.003f, 0.003f, 6, 1f, Vector3.right), Polymer);
            Piece(v, Tube(Arc(new Vector3(0, y, zb + (zf - zb) * 0.55f), new Vector3(0, y - depth * 0.6f, zb + (zf - zb) * 0.6f), new Vector3(0, y - depth * 0.85f, zb + (zf - zb) * 0.4f), 5), 0.0028f, 0.0025f, 6, 1.6f, Vector3.right), DarkSteel);
        }

        static void Muzzle(Transform v, float z, float y, float r)
        {
            Piece(v, Lathe(new[] { z - 0.001f, r * 0.55f, z + 0.0005f, r * 0.55f }, 1f, 1f, 12, y), Hole);
        }

        static void Rail(Transform v, float z0, float z1, float y)
        {
            Piece(v, Block(0.022f, 0.008f, z0, z1, 0.001f, 0.001f), Blued, new Vector3(0, y, 0));
            for (float z = z0 + 0.006f; z < z1 - 0.004f; z += 0.01f)
                Piece(v, Block(0.024f, 0.004f, z, z + 0.005f, 0.001f, 0.0008f), Blued, new Vector3(0, y + 0.005f, 0));
        }

        static void Pistol(Transform v)
        {
            Grip(v, Polymer);
            Piece(v, Block(0.028f, 0.03f, -0.04f, 0.168f, 0.004f, 0.003f), Blued, new Vector3(0, 0.03f, 0));
            for (int i = 0; i < 6; i++) Piece(v, Block(0.0292f, 0.022f, -0.032f + i * 0.0055f, -0.0295f + i * 0.0055f, 0.001f, 0.0005f), Polymer, new Vector3(0, 0.03f, 0));
            Piece(v, Block(0.0285f, 0.008f, 0.03f, 0.065f, 0.001f, 0.001f), DarkSteel, new Vector3(0.0005f, 0.041f, 0));
            Piece(v, Block(0.026f, 0.02f, -0.03f, 0.15f, 0.004f, 0.003f), Polymer, new Vector3(0, 0.006f, 0));
            Piece(v, Block(0.006f, 0.006f, 0.155f, 0.162f, 0.001f, 0.001f), Polymer, new Vector3(0, 0.048f, 0));
            Piece(v, Block(0.022f, 0.006f, -0.036f, -0.028f, 0.001f, 0.001f), Polymer, new Vector3(0, 0.048f, 0));
            Piece(v, Lathe(new[] { 0.15f, 0.0075f, 0.17f, 0.0075f }, 1f, 1f, 12, 0.024f), DarkSteel);
            Muzzle(v, 0.17f, 0.024f, 0.0075f);
            TriggerGuard(v, 0.062f, 0.003f, -0.003f, 0.028f);
        }

        static void Revolver(Transform v)
        {
            // Crosse en bois courbée
            var path = new[] { new Vector3(0, -0.12f, -0.045f), new Vector3(0, -0.065f, -0.028f), new Vector3(0, -0.015f, -0.012f), new Vector3(0, 0.008f, -0.01f) };
            var rings = new[] { Ellipse(0.016f, 0.024f, 12), Ellipse(0.0165f, 0.025f, 12), Ellipse(0.0155f, 0.022f, 12), Ellipse(0.014f, 0.02f, 12) };
            Piece(v, Sweep(path, rings, Vector3.forward, true), DarkWood);
            Piece(v, Block(0.024f, 0.05f, -0.022f, 0.085f, 0.006f, 0.003f, 0.036f), Steel, new Vector3(0, 0.027f, 0));
            // Barillet cannelé
            var cyl = new Vector2[48];
            for (int i = 0; i < 48; i++) { float a = i * Mathf.PI * 2f / 48f; float r = 0.024f - 0.0035f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a * 6f)), 6f); cyl[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }
            Piece(v, Sweep(new[] { new Vector3(0, 0.03f, 0.004f), new Vector3(0, 0.03f, 0.008f), new Vector3(0, 0.03f, 0.052f), new Vector3(0, 0.03f, 0.056f) },
                new[] { Scale(cyl, 0.9f, 0.9f), cyl, cyl, Scale(cyl, 0.9f, 0.9f) }, Vector3.up, true), Steel);
            Piece(v, Lathe(new[] { 0.055f, 0.0095f, 0.25f, 0.0085f }, 1f, 1f, 14, 0.036f), Steel);
            Muzzle(v, 0.25f, 0.036f, 0.0085f);
            Piece(v, Block(0.005f, 0.008f, 0.06f, 0.248f, 0.002f, 0.001f), Steel, new Vector3(0, 0.046f, 0));
            Piece(v, Lathe(new[] { 0.06f, 0.0055f, 0.2f, 0.0055f, 0.205f, 0.003f }, 1f, 1f, 10, 0.02f), Steel);
            // Chien
            Piece(v, Tube(Arc(new Vector3(0, 0.035f, -0.018f), new Vector3(0, 0.05f, -0.026f), new Vector3(0, 0.058f, -0.038f), 5), 0.004f, 0.0035f, 6, 1.6f, Vector3.right), DarkSteel);
            TriggerGuard(v, 0.02f, -0.022f, 0.004f, 0.028f);
        }

        static void Smg(Transform v)
        {
            Grip(v, Polymer, 0.03f, 0.044f);
            Piece(v, Lathe(new[] { -0.07f, 0.02f, -0.065f, 0.022f, 0.22f, 0.022f, 0.225f, 0.017f }, 0.95f, 1f, 18, 0.032f), Blued);
            Piece(v, Block(0.034f, 0.024f, 0.11f, 0.215f, 0.006f, 0.003f), Polymer, new Vector3(0, 0.012f, 0));
            for (int i = 0; i < 5; i++) Piece(v, Block(0.0345f, 0.003f, 0.125f + i * 0.018f, 0.135f + i * 0.018f, 0.001f, 0.0005f), Blued, new Vector3(0, 0.012f, 0));
            Piece(v, Lathe(new[] { 0.225f, 0.0075f, 0.29f, 0.0075f, 0.292f, 0.0105f, 0.31f, 0.0105f }, 1f, 1f, 12, 0.032f), Blued);
            Muzzle(v, 0.31f, 0.032f, 0.0075f);
            // Chargeur courbe
            var mag = Arc(new Vector3(0, 0.012f, 0.075f), new Vector3(0, -0.06f, 0.08f), new Vector3(0, -0.13f, 0.1f), 8);
            var mr = new List<Vector2[]>(); for (int i = 0; i < mag.Length; i++) mr.Add(RRect(0.02f, 0.032f, 0.003f));
            Piece(v, Sweep(mag, mr, Vector3.forward, true), Blued);
            // Crosse repliée (deux tiges et plaque)
            foreach (float s in new[] { -1f, 1f }) Piece(v, Lathe(new[] { -0.17f, 0.0035f, -0.065f, 0.0035f }, 1f, 1f, 8, 0.03f), DarkSteel, new Vector3(s * 0.022f, 0, 0));
            Piece(v, Block(0.05f, 0.06f, -0.178f, -0.168f, 0.008f, 0.002f), Polymer, new Vector3(0, 0.02f, 0));
            Piece(v, Lathe(new[] { 0.16f, 0.008f, 0.175f, 0.008f }, 1f, 1f, 8, 0.06f), Blued);
            Piece(v, Block(0.004f, 0.012f, 0.18f, 0.2f, 0.001f, 0.001f), Blued, new Vector3(0, 0.058f, 0));
            TriggerGuard(v, 0.06f, 0.004f, -0.002f, 0.026f);
        }

        static void Rifle(Transform v)
        {
            Grip(v, Polymer, 0.03f, 0.045f);
            Piece(v, Block(0.03f, 0.03f, -0.065f, 0.125f, 0.004f, 0.003f), Blued, new Vector3(0, 0.048f, 0));
            Piece(v, Block(0.028f, 0.036f, -0.045f, 0.12f, 0.004f, 0.003f), Blued, new Vector3(0, 0.014f, 0));
            Piece(v, Block(0.042f, 0.044f, 0.125f, 0.42f, 0.01f, 0.004f), Polymer, new Vector3(0, 0.042f, 0));
            for (int i = 0; i < 8; i++) Piece(v, Block(0.0425f, 0.012f, 0.15f + i * 0.033f, 0.168f + i * 0.033f, 0.004f, 0.002f), Blued, new Vector3(0, 0.038f, 0));
            Rail(v, -0.06f, 0.41f, 0.066f);
            Piece(v, Lathe(new[] { 0.42f, 0.0085f, 0.525f, 0.008f, 0.528f, 0.0115f, 0.56f, 0.0115f }, 1f, 1f, 12, 0.036f), Blued);
            for (int i = 0; i < 3; i++) Piece(v, Block(0.024f, 0.004f, 0.535f + i * 0.008f, 0.538f + i * 0.008f, 0.001f, 0.0005f), Hole, new Vector3(0, 0.036f, 0));
            Muzzle(v, 0.56f, 0.036f, 0.0085f);
            // Viseur point rouge
            Piece(v, Block(0.026f, 0.012f, 0.05f, 0.09f, 0.003f, 0.002f), Blued, new Vector3(0, 0.076f, 0));
            Piece(v, Lathe(new[] { 0.045f, 0.016f, 0.05f, 0.018f, 0.095f, 0.018f, 0.1f, 0.016f }, 1f, 1f, 16, 0.098f), Blued);
            Piece(v, Lathe(new[] { 0.099f, 0.013f, 0.1005f, 0.013f }, 1f, 1f, 16, 0.098f), Glass);
            // Chargeur courbe
            var mag = Arc(new Vector3(0, 0.0f, 0.1f), new Vector3(0, -0.07f, 0.105f), new Vector3(0, -0.145f, 0.13f), 8);
            var mr = new List<Vector2[]>(); for (int i = 0; i < mag.Length; i++) mr.Add(RRect(0.022f, 0.036f, 0.004f));
            Piece(v, Sweep(mag, mr, Vector3.forward, true), Polymer);
            // Tube de crosse et crosse
            Piece(v, Lathe(new[] { -0.3f, 0.014f, -0.065f, 0.014f }, 1f, 1f, 12, 0.042f), Blued);
            Piece(v, Block(0.038f, 0.05f, -0.31f, -0.17f, 0.008f, 0.004f, 0.08f, 0.0f), Polymer, new Vector3(0, 0.022f, 0));
            Piece(v, Block(0.04f, 0.085f, -0.318f, -0.308f, 0.008f, 0.002f), Rubber, new Vector3(0, 0.005f, 0));
            TriggerGuard(v, 0.065f, 0.004f, -0.004f, 0.026f);
        }

        static void Shotgun(Transform v)
        {
            Grip(v, DarkWood, 0.032f, 0.046f);
            Piece(v, Block(0.034f, 0.05f, -0.06f, 0.13f, 0.006f, 0.003f), Blued, new Vector3(0, 0.028f, 0));
            Piece(v, Lathe(new[] { 0.13f, 0.0115f, 0.62f, 0.0108f }, 1f, 1f, 14, 0.044f), Blued);
            Muzzle(v, 0.62f, 0.044f, 0.0108f);
            Piece(v, Lathe(new[] { 0.13f, 0.0095f, 0.56f, 0.0095f, 0.565f, 0.0075f }, 1f, 1f, 12, 0.02f), Blued);
            // Pompe en bois rainurée
            var l = new List<float>();
            for (int i = 0; i <= 16; i++) { l.Add(0.28f + i * 0.01f); l.Add(i == 0 || i == 16 ? 0.017f : (i % 2 == 0 ? 0.0195f : 0.0205f)); }
            Piece(v, Lathe(l.ToArray(), 1.05f, 1f, 16, 0.024f), Wood);
            Piece(v, Lathe(new[] { 0.6f, 0.0025f, 0.606f, 0.0025f }, 1f, 1f, 6, 0.058f), Brass);
            // Crosse en bois (descend vers l'arrière)
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            float[] zs = { -0.06f, -0.12f, -0.2f, -0.27f, -0.32f };
            for (int i = 0; i < zs.Length; i++)
            {
                float t = i / (float)(zs.Length - 1);
                p.Add(new Vector3(0, 0.02f - 0.035f * t, zs[i]));
                rings.Add(RRect(Mathf.Lerp(0.03f, 0.04f, t), Mathf.Lerp(0.045f, 0.12f, t), 0.012f));
            }
            Piece(v, Sweep(p, rings, Vector3.up, true), Wood);
            Piece(v, Block(0.041f, 0.122f, -0.33f, -0.318f, 0.012f, 0.002f), Rubber, new Vector3(0, -0.015f, 0));
            TriggerGuard(v, 0.06f, 0.004f, 0.003f, 0.026f);
        }

        static void Sniper(Transform v)
        {
            Grip(v, Polymer, 0.032f, 0.048f);
            // Fût et crosse synthétiques
            Piece(v, Block(0.042f, 0.042f, -0.02f, 0.44f, 0.012f, 0.006f, 0.034f), Polymer, new Vector3(0, 0.018f, 0));
            var p = new List<Vector3>(); var rings = new List<Vector2[]>();
            float[] zs = { -0.02f, -0.1f, -0.18f, -0.26f, -0.34f };
            for (int i = 0; i < zs.Length; i++)
            {
                float t = i / (float)(zs.Length - 1);
                p.Add(new Vector3(0, 0.022f - 0.03f * t, zs[i]));
                rings.Add(RRect(Mathf.Lerp(0.034f, 0.04f, t), Mathf.Lerp(0.05f, 0.115f, t), 0.012f));
            }
            Piece(v, Sweep(p, rings, Vector3.up, true), Polymer);
            Piece(v, Block(0.026f, 0.02f, -0.24f, -0.12f, 0.008f, 0.004f), Polymer, new Vector3(0, 0.055f, 0));
            Piece(v, Block(0.042f, 0.118f, -0.35f, -0.338f, 0.012f, 0.002f), Rubber, new Vector3(0, -0.009f, 0));
            // Boîtier, culasse et levier
            Piece(v, Lathe(new[] { -0.085f, 0.015f, -0.08f, 0.0175f, 0.12f, 0.0175f, 0.125f, 0.015f }, 1f, 1f, 16, 0.038f), Blued);
            Piece(v, Tube(Arc(new Vector3(0.012f, 0.036f, -0.045f), new Vector3(0.04f, 0.03f, -0.05f), new Vector3(0.05f, 0.012f, -0.06f), 6), 0.004f, 0.004f, 8), Blued);
            Piece(v, Lathe(new[] { -0.009f, 0.002f, -0.005f, 0.008f, 0.005f, 0.008f, 0.009f, 0.002f }, 1f, 1f, 10), Blued, new Vector3(0.05f, 0.012f, -0.06f));
            // Canon lourd et frein de bouche
            Piece(v, Lathe(new[] { 0.12f, 0.013f, 0.3f, 0.012f, 0.74f, 0.0095f }, 1f, 1f, 14, 0.038f), Blued);
            Piece(v, Block(0.026f, 0.026f, 0.74f, 0.79f, 0.006f, 0.003f), Blued, new Vector3(0, 0.038f, 0));
            foreach (float s in new[] { -1f, 1f }) Piece(v, Block(0.004f, 0.016f, 0.75f, 0.775f, 0.001f, 0.001f), Hole, new Vector3(s * 0.0115f, 0.038f, 0));
            Muzzle(v, 0.79f, 0.038f, 0.008f);
            // Lunette : oculaire, tube, objectif, tourelles, colliers
            Piece(v, Lathe(new[] { 0.005f, 0.017f, 0.01f, 0.02f, 0.055f, 0.019f, 0.075f, 0.0135f, 0.19f, 0.0135f, 0.215f, 0.024f, 0.27f, 0.025f, 0.275f, 0.023f }, 1f, 1f, 20, 0.096f), Blued);
            Piece(v, Lathe(new[] { 0.2745f, 0.021f, 0.276f, 0.021f }, 1f, 1f, 20, 0.096f), Glass);
            Piece(v, Lathe(new[] { 0.0045f, 0.015f, 0.006f, 0.015f }, 1f, 1f, 20, 0.096f), Glass);
            Piece(v, Lathe(new[] { 0f, 0.009f, 0.02f, 0.009f, 0.022f, 0.006f }, 1f, 1f, 14), Blued, new Vector3(0, 0.106f, 0.13f), Quaternion.Euler(-90f, 0, 0));
            Piece(v, Lathe(new[] { 0f, 0.009f, 0.02f, 0.009f, 0.022f, 0.006f }, 1f, 1f, 14), Blued, new Vector3(0.01f, 0.096f, 0.13f), Quaternion.Euler(0, 90f, 0));
            foreach (float z in new[] { 0.09f, 0.17f }) Piece(v, Block(0.022f, 0.04f, z - 0.008f, z + 0.008f, 0.004f, 0.002f), Blued, new Vector3(0, 0.07f, 0));
            // Bipied replié
            foreach (float s in new[] { -1f, 1f }) Piece(v, Lathe(new[] { 0.24f, 0.004f, 0.4f, 0.004f, 0.405f, 0.006f }, 1f, 1f, 8, -0.008f), DarkSteel, new Vector3(s * 0.012f, 0, 0));
            TriggerGuard(v, 0.062f, 0.004f, -0.004f, 0.026f);
        }
    }
}
