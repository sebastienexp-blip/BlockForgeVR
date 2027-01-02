using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// Vaisseau pilotable. On l'appelle depuis la montre (Espace → Vaisseau), on monte à bord avec A en s'approchant.
    /// Joystick gauche : avancer / glisser sur le côté. Joystick droit : tourner, monter, descendre. Gâchettes : lasers.
    /// Poignée gauche : turbo. A près du sol : descendre du vaisseau. Il suit le joueur de planète en planète.
    /// </summary>
    public sealed class Ship : MonoBehaviour
    {
        public static Ship Instance { get; private set; }
        public static bool Aboard => Instance != null && Instance._aboard;

        public static readonly string[] PaintNames = { "rouge course", "bleu nuit", "vert émeraude", "or", "violet", "noir mat", "orange", "rose" };
        static readonly Color[] PaintCols = { new Color(0.80f, 0.16f, 0.10f), new Color(0.10f, 0.24f, 0.72f), new Color(0.06f, 0.52f, 0.30f), new Color(0.95f, 0.68f, 0.18f), new Color(0.45f, 0.18f, 0.72f), new Color(0.07f, 0.07f, 0.08f), new Color(0.95f, 0.42f, 0.06f), new Color(0.95f, 0.35f, 0.58f) };
        public static int Paint => Mathf.Clamp(PlayerPrefs.GetInt("bf_paint", 0), 0, PaintCols.Length - 1);
        public static Color PaintColor => PaintCols[Paint];
        public static void NextPaint() { PlayerPrefs.SetInt("bf_paint", (Paint + 1) % PaintCols.Length); if (Instance != null && Instance._paintM != null) { Instance._paintM.SetColor("_BaseColor", PaintCols[Paint]); } Speeder.Repaint(); Toast.Show("PEINTURE", "Vaisseau " + PaintNames[Paint], "", PaintCols[Paint] * 1.3f, 2.5f, "●"); }
        static int Lvl(string k) => PlayerPrefs.GetInt("bf_up_" + k, 0);
        Material _paintM;

        static readonly Vector3 Eye = new Vector3(0f, 1.42f, 0.35f);   // place des yeux du pilote
        const float Gear = 1.18f;                                       // hauteur du vaisseau posé

        bool _aboard; Vector3 _vel; float _yaw, _pitch, _roll, _thr, _nextShot, _bootUntil; int _gun; bool _landed = true;
        Transform _tilt; readonly List<Collider> _cols = new List<Collider>();
        readonly Transform[] _engines = new Transform[2], _guns = new Transform[2]; readonly MeshRenderer[] _flames = new MeshRenderer[2]; Material _flameMat; ParticleSystem _trail;
        TextMesh _scrL, _scrC, _scrR, _prompt; Transform _stick, _lever, _gearT; float _nextText, _gearK = 1f; AudioSource _engine;
        LineRenderer[] _beams = new LineRenderer[2]; float _beamUntil;

        public static void Call()
        {
            var rig = VRRig.Instance; if (rig == null || SpaceTravel.Busy) return;
            Speeder.Eject(); House.Exit(false);
            if (Instance == null) { Instance = new GameObject("Vaisseau").AddComponent<Ship>(); Instance.Build(); VRRig.ExternalMove += Instance.Move; VoxelWorld.WorldReady += Instance.OnWorld; }
            if (Instance._aboard) return;
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var p = rig.transform.position + f * 7.5f; 
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 90f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y; 
            Instance.transform.position = p + Vector3.up * (Gear + 14f); Instance._vel = Vector3.down * 9f; Instance._landed = false; foreach (var q in Instance._cols) if (q != null) q.enabled = false;   // (il ne doit pas se poser sur lui-même)
            Instance._yaw = Quaternion.LookRotation(Vector3.Cross(Vector3.up, f)).eulerAngles.y;
            Sfx.Play("power/sonic", p + Vector3.up * 10f, 0.8f, 0.8f);
            Toast.Show("VAISSEAU", "Le « Comète » arrive", "Approche-toi du cockpit et appuie sur A pour monter à bord.", new Color(0.45f, 0.8f, 1f), 4.5f, "▲");
            WatchMenu.Close();
        }

        // ───────────────────────── Construction ─────────────────────────
        internal static Mesh Loft((float z, float w, float up, float dn, float y)[] s, float a0, float a1, int seg, bool capEnds)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < s.Length; i++)
                for (int k = 0; k <= seg; k++)
                {
                    float a = Mathf.Lerp(a0, a1, k / (float)seg) * Mathf.Deg2Rad, c = Mathf.Cos(a), n = Mathf.Sin(a);
                    // super-ellipse : flancs légèrement carrés
                    float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.72f) * s[i].w, y = Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), 0.8f) * (n > 0f ? s[i].up : s[i].dn);
                    v.Add(new Vector3(x, s[i].y + y, s[i].z));
                }
            int row = seg + 1;
            for (int i = 0; i < s.Length - 1; i++) for (int k = 0; k < seg; k++) { int a = i * row + k, b = a + row; t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1); }
            if (capEnds)
                foreach (int i in new[] { 0, s.Length - 1 })
                {
                    int c = v.Count; v.Add(new Vector3(0f, s[i].y, s[i].z)); int b0 = v.Count; for (int k = 0; k <= seg; k++) v.Add(v[i * row + k]);
                    for (int k = 0; k < seg; k++) { if (i == 0) { t.Add(c); t.Add(b0 + k); t.Add(b0 + k + 1); } else { t.Add(c); t.Add(b0 + k + 1); t.Add(b0 + k); } }
                }
            var m = new Mesh { name = "Coque" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        internal static Mesh Wing(float span, float root, float tip, float sweep, float thick, float dihedral)
        {
            // profil en losange étiré : bord d'attaque et bord de fuite fins
            Vector3[] P(float x, float chord, float zc, float th, float y) => new[] { new Vector3(x, y, zc + chord * 0.55f), new Vector3(x, y + th, zc + chord * 0.12f), new Vector3(x, y, zc - chord * 0.45f), new Vector3(x, y - th * 0.6f, zc + chord * 0.12f) };
            var a = P(0f, root, 0f, thick, 0f); var b = P(span, tip, -sweep, thick * 0.35f, dihedral);
            var v = new List<Vector3>(); var t = new List<int>();
            void Q(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) { int i = v.Count; v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3); t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Q(a[i], b[i], b[j], a[j]); }
            Q(b[0], b[3], b[2], b[1]);
            var m = new Mesh { name = "Aile" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        internal static Material Metal(Color c, float smooth, float metal) { var m = new Material(Mats.Lit(c, smooth, metal)); if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f); return m; }

        GameObject Piece(string n, Mesh m, Material mat, Vector3 p, Quaternion r, Vector3 s, bool collide = false)
        {
            var g = new GameObject(n); g.transform.SetParent(_tilt, false); g.transform.localPosition = p; g.transform.localRotation = r; g.transform.localScale = s;
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat; g.layer = Layers.World;
            if (collide) { var c = g.AddComponent<MeshCollider>(); c.sharedMesh = m; _cols.Add(c); }
            return g;
        }

        GameObject Box(string n, Vector3 p, Vector3 s, Material mat, Quaternion? r = null, bool collide = false)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.layer = Layers.World; g.transform.SetParent(_tilt, false); g.transform.localPosition = p; g.transform.localScale = s; g.transform.localRotation = r ?? Quaternion.identity;
            g.GetComponent<Renderer>().sharedMaterial = mat; if (collide) _cols.Add(g.GetComponent<Collider>()); else Destroy(g.GetComponent<Collider>()); return g;
        }

        GameObject Tube(string n, Vector3 p, float rad, float len, Material mat, Quaternion r)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = n; g.layer = Layers.World; Destroy(g.GetComponent<Collider>()); g.transform.SetParent(_tilt, false);
            g.transform.localPosition = p; g.transform.localRotation = r; g.transform.localScale = new Vector3(rad * 2f, len * 0.5f, rad * 2f); g.GetComponent<Renderer>().sharedMaterial = mat; return g;
        }

        void Build()
        {
            _tilt = new GameObject("Corps").transform; _tilt.SetParent(transform, false);
            var white = Metal(new Color(0.86f, 0.88f, 0.91f), 0.72f, 0.35f); var red = _paintM = Metal(PaintCols[Paint], 0.7f, 0.25f); var dark = Metal(new Color(0.10f, 0.11f, 0.13f), 0.55f, 0.6f);
            var steel = Metal(new Color(0.50f, 0.53f, 0.57f), 0.8f, 0.9f); var inner = Metal(new Color(0.16f, 0.17f, 0.20f), 0.35f, 0.2f); var seatM = Metal(new Color(0.30f, 0.17f, 0.10f), 0.45f, 0f);
            // Coque basse ouverte en haut au niveau du cockpit, nez et arrière fermés
            var low = new (float, float, float, float, float)[] { (-3.6f, 0.55f, 0.5f, 0.42f, 0.55f), (-3.1f, 1.05f, 0.62f, 0.62f, 0.5f), (-1.9f, 1.30f, 0.55f, 0.86f, 0.5f), (-0.6f, 1.22f, 0.40f, 0.92f, 0.5f), (0.9f, 1.08f, 0.36f, 0.86f, 0.5f), (2.0f, 0.86f, 0.34f, 0.68f, 0.48f), (3.1f, 0.52f, 0.30f, 0.42f, 0.42f), (3.9f, 0.20f, 0.16f, 0.18f, 0.36f), (4.15f, 0.03f, 0.03f, 0.03f, 0.34f) };
            Piece("Coque basse", Loft(low, 180f, 360f, 26, true), white, Vector3.zero, Quaternion.identity, Vector3.one, true);
            var aft = new (float, float, float, float, float)[] { (-3.6f, 0.55f, 0.50f, 0f, 0.55f), (-3.1f, 1.05f, 0.86f, 0f, 0.5f), (-2.2f, 1.28f, 1.16f, 0f, 0.5f), (-1.25f, 1.26f, 1.22f, 0f, 0.5f) };
            Piece("Dos", Loft(aft, 0f, 180f, 24, true), white, Vector3.zero, Quaternion.identity, Vector3.one, true);
            var nose = new (float, float, float, float, float)[] { (1.62f, 0.95f, 0.46f, 0f, 0.49f), (2.0f, 0.86f, 0.44f, 0f, 0.48f), (3.1f, 0.52f, 0.30f, 0f, 0.42f), (3.9f, 0.20f, 0.16f, 0f, 0.36f), (4.15f, 0.03f, 0.03f, 0f, 0.34f) };
            Piece("Nez", Loft(nose, 0f, 180f, 22, false), red, Vector3.zero, Quaternion.identity, Vector3.one, true);
            // Verrière et ses arceaux
            var can = new (float, float, float, float, float)[] { (-1.25f, 1.10f, 1.20f, 0f, 0.5f), (-0.5f, 1.12f, 1.42f, 0f, 0.5f), (0.35f, 1.08f, 1.40f, 0f, 0.5f), (1.1f, 1.00f, 1.02f, 0f, 0.5f), (1.72f, 0.92f, 0.46f, 0f, 0.49f) };
            var glass = Mats.Glass();
            var cg = Piece("Verrière", Loft(can, 0f, 180f, 24, false), glass, Vector3.zero, Quaternion.identity, Vector3.one); cg.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -0.5f : 1.1f; var c = i == 0 ? can[1] : can[3];
                var arch = new (float, float, float, float, float)[] { (z - 0.03f, c.Item2 + 0.015f, c.Item3 + 0.015f, 0f, c.Item5), (z + 0.03f, c.Item2 + 0.015f, c.Item3 + 0.015f, 0f, c.Item5) };
                Piece("Arceau", Loft(arch, 0f, 180f, 28, false), dark, Vector3.zero, Quaternion.identity, Vector3.one);
            }
            // Ailes, dérives, réacteurs
            foreach (float s in new[] { -1f, 1f })
            {
                var sc = new Vector3(s, 1f, 1f);
                Piece("Aile", Wing(3.3f, 2.5f, 0.75f, 1.5f, 0.15f, -0.42f), white, new Vector3(s * 0.95f, 0.38f, -1.25f), Quaternion.identity, sc, true);
                Piece("Bout d'aile", Wing(0.62f, 0.95f, 0.5f, 0.3f, 0.06f, 0.55f), red, new Vector3(s * 4.2f, -0.05f, -2.72f), Quaternion.Euler(0, 0, s * 18f), sc);
                Piece("Dérive", Wing(1.25f, 1.35f, 0.55f, 0.85f, 0.07f, 0f), red, new Vector3(s * 0.85f, 1.15f, -2.55f), Quaternion.Euler(0f, 0f, s * 68f), sc);
                int k = s < 0 ? 0 : 1;
                var ep = new Vector3(s * 1.18f, 0.78f, -2.6f);
                Tube("Réacteur", ep, 0.44f, 2.2f, steel, Quaternion.Euler(90f, 0, 0)); Tube("Bague", ep + Vector3.forward * 1.0f, 0.48f, 0.18f, red, Quaternion.Euler(90f, 0, 0)); Tube("Entrée", ep + Vector3.forward * 1.11f, 0.36f, 0.02f, dark, Quaternion.Euler(90f, 0, 0)); Tube("Tuyère", ep - Vector3.forward * 1.12f, 0.36f, 0.16f, dark, Quaternion.Euler(90f, 0, 0));
                var e = new GameObject("Poussée").transform; e.SetParent(_tilt, false); e.localPosition = ep - Vector3.forward * 1.2f; _engines[k] = e;
                Tube("Canon", new Vector3(s * 2.15f, 0.12f, -0.55f), 0.07f, 1.5f, dark, Quaternion.Euler(90f, 0, 0)); Tube("Bouche", new Vector3(s * 2.15f, 0.12f, 0.24f), 0.045f, 0.3f, steel, Quaternion.Euler(90f, 0, 0));
                var g = new GameObject("Bouche du canon").transform; g.SetParent(_tilt, false); g.localPosition = new Vector3(s * 2.15f, 0.12f, 0.42f); _guns[k] = g;
                // feux de position
                var lamp = Box("Feu", new Vector3(s * 4.28f, 0.02f, -2.45f), Vector3.one * 0.09f, Mats.Unlit(s < 0 ? new Color(1f, 0.15f, 0.1f) : new Color(0.15f, 1f, 0.3f)));
            }
            Box("Bande", new Vector3(0f, 1.705f, -1.9f), new Vector3(0.5f, 0.03f, 1.1f), red, Quaternion.Euler(-4f, 0, 0));
            // Train d'atterrissage
            _gearT = new GameObject("Train").transform; _gearT.SetParent(_tilt, false);
            foreach (var q in new[] { new Vector3(0f, -0.05f, 2.2f), new Vector3(-1.0f, -0.05f, -1.7f), new Vector3(1.0f, -0.05f, -1.7f) })
            {
                var leg = Box("Jambe", q + Vector3.down * 0.55f, new Vector3(0.1f, 1.0f, 0.1f), steel); leg.transform.SetParent(_gearT, true);
                var pad = Box("Patin", q + Vector3.down * 1.08f, new Vector3(0.42f, 0.08f, 0.55f), dark); pad.transform.SetParent(_gearT, true);
            }
            // Intérieur du cockpit
            Box("Plancher", new Vector3(0f, -0.10f, 0.2f), new Vector3(1.7f, 0.05f, 2.9f), inner);
            Box("Cloison", new Vector3(0f, 0.72f, -1.22f), new Vector3(2.0f, 1.65f, 0.06f), inner);
            Box("Assise", new Vector3(0f, 0.36f, 0.0f), new Vector3(0.58f, 0.14f, 0.58f), seatM); Box("Dossier", new Vector3(0f, 0.80f, -0.32f), new Vector3(0.58f, 0.95f, 0.13f), seatM, Quaternion.Euler(-10f, 0, 0)); Box("Appuie-tête", new Vector3(0f, 1.36f, -0.43f), new Vector3(0.34f, 0.22f, 0.12f), seatM, Quaternion.Euler(-10f, 0, 0)); Box("Pied de siège", new Vector3(0f, 0.12f, -0.02f), new Vector3(0.3f, 0.4f, 0.3f), dark);
            foreach (float s in new[] { -1f, 1f }) Box("Console", new Vector3(s * 0.66f, 0.52f, 0.35f), new Vector3(0.30f, 0.10f, 1.35f), inner, Quaternion.Euler(0, 0, -s * 6f));
            Box("Tableau de bord", new Vector3(0f, 0.72f, 1.28f), new Vector3(1.72f, 0.10f, 0.52f), inner, Quaternion.Euler(-6f, 0, 0));
            // écrans relevés sur le tableau de bord, perpendiculaires au regard du pilote
            var tiltS = Quaternion.Euler(31f, 0, 0); var ps = new Vector3(0f, 0.925f, 1.17f);
            Box("Façade", ps + tiltS * new Vector3(0, -0.01f, 0.035f), new Vector3(1.60f, 0.33f, 0.05f), dark, tiltS); Box("Pied", new Vector3(0f, 0.80f, 1.25f), new Vector3(1.3f, 0.14f, 0.12f), inner);
            var panel = new GameObject("Écrans").transform; panel.SetParent(_tilt, false); panel.localPosition = ps; panel.localRotation = tiltS;
            TextMesh Screen(float x, float w, Color c, float size)
            {
                VRUI.Quad(panel, "Cadre", new Vector2(x, 0f), new Vector2(w + 0.02f, 0.27f), new Color(0.22f, 0.24f, 0.28f), -0.6f);
                VRUI.Quad(panel, "Écran", new Vector2(x, 0f), new Vector2(w, 0.25f), new Color(0.02f, 0.05f, 0.08f), 0f);
                return VRUI.Label(panel, "", new Vector2(x - w / 2f + 0.02f, 0.1f), size, c, TextAnchor.UpperLeft);
            }
            _scrL = Screen(-0.52f, 0.44f, new Color(0.4f, 0.95f, 1f), 0.0052f); _scrC = Screen(0f, 0.52f, new Color(0.55f, 1f, 0.65f), 0.0052f); _scrR = Screen(0.52f, 0.44f, new Color(1f, 0.8f, 0.4f), 0.0052f);
            _stick = new GameObject("Manche").transform; _stick.SetParent(_tilt, false); _stick.localPosition = new Vector3(0.52f, 0.57f, 0.62f);
            var st = Box("Tige", Vector3.zero, new Vector3(0.035f, 0.2f, 0.035f), steel); st.transform.SetParent(_stick, false); st.transform.localPosition = new Vector3(0, 0.1f, 0); var kn = Box("Poignée", Vector3.zero, new Vector3(0.06f, 0.12f, 0.07f), red); kn.transform.SetParent(_stick, false); kn.transform.localPosition = new Vector3(0, 0.24f, 0);
            _lever = new GameObject("Manette des gaz").transform; _lever.SetParent(_tilt, false); _lever.localPosition = new Vector3(-0.54f, 0.57f, 0.55f);
            var lv = Box("Levier", Vector3.zero, new Vector3(0.03f, 0.2f, 0.03f), steel); lv.transform.SetParent(_lever, false); lv.transform.localPosition = new Vector3(0, 0.1f, 0); var lk = Box("Pommeau", Vector3.zero, new Vector3(0.14f, 0.05f, 0.05f), red); lk.transform.SetParent(_lever, false); lk.transform.localPosition = new Vector3(0, 0.21f, 0);
            for (int i = 0; i < 8; i++) Box("Voyant", new Vector3(-0.66f + (i % 2) * 0.08f, 0.585f, 0.0f + (i / 2) * 0.09f), new Vector3(0.025f, 0.012f, 0.025f), Mats.Unlit(Color.HSVToRGB(i * 0.13f % 1f, 0.8f, 1f)));
            // Flammes des réacteurs
            _flameMat = Mats.Fx(true, Mats.GlowTex, false, false, false, 2.6f);
            for (int k = 0; k < 2; k++)
            {
                var m = FlameMesh(); var g = new GameObject("Flamme"); g.transform.SetParent(_engines[k], false); g.AddComponent<MeshFilter>().sharedMesh = m; _flames[k] = g.AddComponent<MeshRenderer>(); _flames[k].sharedMaterial = _flameMat; _flames[k].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var b = new GameObject("Laser").AddComponent<LineRenderer>(); b.transform.SetParent(transform, false); b.useWorldSpace = true; b.sharedMaterial = Mats.Beam(3f); b.widthMultiplier = 0.14f; b.startColor = b.endColor = new Color(0.35f, 1f, 0.5f); b.enabled = false; _beams[k] = b;
            }
            _prompt = WristDisplay.MakeText(transform, "Invite", 0.02f, new Color(0.6f, 0.9f, 1f), TextAnchor.MiddleCenter); _prompt.alignment = TextAlignment.Center; _prompt.text = "A : monter à bord"; _prompt.gameObject.SetActive(false);
            _engine = gameObject.AddComponent<AudioSource>(); _engine.clip = Sfx.First("ship/engine_loop") ?? Sfx.First("ambience/high_wind_loop"); _engine.loop = true; _engine.spatialBlend = 0.6f; _engine.minDistance = 6f; _engine.volume = 0f; if (_engine.clip != null) _engine.Play();
            _engines[0].gameObject.SetActive(true);
        }

        internal static Mesh FlameMesh()
        {
            // trois plans croisés : une flamme visible de partout
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                var r = Quaternion.Euler(0, 0, i * 60f); int b = v.Count;
                v.Add(r * new Vector3(-0.42f, 0, 0.3f)); v.Add(r * new Vector3(0.42f, 0, 0.3f)); v.Add(r * new Vector3(0.42f, 0, -1f)); v.Add(r * new Vector3(-0.42f, 0, -1f));
                uv.Add(new Vector2(0, 0.75f)); uv.Add(new Vector2(1, 0.75f)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 0)); for (int k = 0; k < 4; k++) c.Add(Color.white);
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var m = new Mesh { name = "Flamme" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 8f); return m;
        }

        /// <summary>Écart entre la tête du joueur et la place du pilote (contrôle automatique).</summary>
        public static float EyeError;

        /// <summary>Changement de monde : le vaisseau suit seulement s'il transporte le joueur d'une planète à l'autre.</summary>
        void OnWorld() { if (_aboard && SpaceTravel.Busy) return; if (_aboard) { _aboard = false; PlayerAvatar.Hidden = false; VRRig.NoSnap = false; } Destroy(gameObject); }
        void OnDestroy() { VRRig.ExternalMove -= Move; VoxelWorld.WorldReady -= OnWorld; if (Instance == this) Instance = null; }
        /// <summary>Le joueur réapparaît (chute, K.-O.) : il n'est plus dans le vaisseau.</summary>
        public static void Eject() { if (Aboard) Instance.OnWorld(); }

        // ───────────────────────── Embarquer / débarquer ─────────────────────────
        void Board(VRRig rig)
        {
            _aboard = true; _bootUntil = Time.time + 0.6f; _vel = Vector3.zero;
            foreach (var c in _cols) if (c != null) c.enabled = false;
            foreach (var h in new[] { rig.LeftHand, rig.RightHand }) if (h != null) h.ReleaseAll();
            _yawOff = Mathf.DeltaAngle(0f, rig.Head.localEulerAngles.y);          // face au nez du vaisseau
            rig.TeleportTo(rig.transform.position, Quaternion.Euler(0f, _yaw - _yawOff, 0f)); rig.TeleportTo(RigPos(rig));
            PlayerAvatar.Hidden = true; VRRig.NoSnap = true;
            Sfx.Play2D("ui/equip", 0.7f, 0.8f); Sfx.Play2D("power/charge", 0.5f, 1.1f);
            Toast.Show("VAISSEAU « COMÈTE »", "Paré au décollage", "Joystick gauche : avancer  ·  Joystick droit : tourner, monter, descendre\nGâchettes : lasers  ·  Poignée gauche : turbo  ·  A au sol : sortir", new Color(0.45f, 0.8f, 1f), 7f, "▲");
            Achievements.Set("ship", 1);
        }

        void Leave(VRRig rig)
        {
            _aboard = false; _bootUntil = Time.time + 0.5f; PlayerAvatar.Hidden = false; VRRig.NoSnap = false; _vel = Vector3.zero;
            var side = transform.position + Quaternion.Euler(0, _yaw, 0) * new Vector3(-3.1f, 0f, 1.4f);
            if (Physics.Raycast(side + Vector3.up * 6f, Vector3.down, out var hit, 30f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) side.y = hit.point.y + 0.1f;
            rig.TeleportTo(side);
            foreach (var c in _cols) if (c != null) c.enabled = true;
            Sfx.Play2D("ui/close", 0.6f, 0.8f);
        }

        /// <summary>Position du joueur pour que ses yeux soient à la place du pilote.</summary>
        Vector3 RigPos(VRRig rig)
        {
            var eye = transform.position + Quaternion.Euler(0, _yaw, 0) * Eye; var hl = rig.Head.localPosition;
            return eye - rig.transform.rotation * hl;
        }

        // ───────────────────────── Pilotage ─────────────────────────
        bool Move(VRRig rig, float dt, out Vector3 vel)
        {
            vel = Vector3.zero;
            if (!_aboard) return false;
            var L = XRInput.Left; var R = XRInput.Right; bool menu = GameMenu.AnyOpen;
            _yaw = rig.transform.eulerAngles.y + _yawOff;   // le vaisseau tourne avec le joueur (joystick droit)
            var f = Quaternion.Euler(0, _yaw, 0) * Vector3.forward; var r = Quaternion.Euler(0, _yaw, 0) * Vector3.right;
            var ls = menu ? Vector2.zero : L.Stick; var rs = menu ? Vector2.zero : R.Stick; float up = Mathf.Abs(rs.y) > 0.18f ? rs.y : 0f;
            bool boost = L.GripHeld && !menu;
            float k = SpaceTravel.SpeedFactor(rig.Head.position) * (boost ? 2.4f : 1f) * (1f + 0.3f * Lvl("speed"));
            var want = f * ls.y * (ls.y > 0 ? 44f : 18f) + r * ls.x * 20f + Vector3.up * up * 26f; want *= k;
            float h = Clearance(out float groundY);
            // près du sol : on freine la descente et on se pose en douceur
            if (h < 14f && want.y < 0f) want.y = Mathf.Max(want.y, -Mathf.Max(0.8f, (h) * 1.3f));
            _vel = Vector3.Lerp(_vel, want, 1f - Mathf.Exp(-dt * (want.sqrMagnitude > _vel.sqrMagnitude ? 1.5f : 2.2f)));
            _thr = Mathf.Lerp(_thr, Mathf.Clamp01(ls.y * 0.7f + Mathf.Abs(up) * 0.25f + (boost && ls.y > 0.1f ? 0.45f : 0f)), dt * 4f);
            var step = _vel * dt;
            // obstacles devant la coque
            if (_vel.sqrMagnitude > 1f && Physics.SphereCast(transform.position + Vector3.up * 0.5f, 1.25f, _vel.normalized, out var hit, Mathf.Min(step.magnitude + 0.6f, 200f), Layers.WorldMask, QueryTriggerInteraction.Ignore) && hit.distance > 0f)
            {
                float into = Vector3.Dot(_vel, -hit.normal);
                if (into > 14f) { L.Haptic(0.8f, 0.15f); R.Haptic(0.8f, 0.15f); Sfx.Play("combat/clang", hit.point, 0.7f, 0.6f); FX.Sparks(hit.point, 16); }
                _vel += hit.normal * Mathf.Max(0f, into); 
            }
            _landed = h < 0.08f && Mathf.Abs(up) < 0.1f || h < 0.25f && up < 0f;
            if (h < 0f) _vel.y = Mathf.Max(_vel.y, -h * 8f); else if (_landed && _vel.y < 0f) _vel.y = -h * 4f;
            if (_landed) { _vel.x *= Mathf.Exp(-dt * 5f); _vel.z *= Mathf.Exp(-dt * 5f); }
            // sortir
            if (!menu && R.PrimaryDown && Time.time > _bootUntil)
            {
                if (h < 3.5f && _vel.magnitude < 6f) { Leave(rig); vel = Vector3.zero; return true; }
                Toast.Show("VAISSEAU", "Pose-toi d'abord", "Pousse le joystick droit vers le bas pour atterrir.", new Color(1f, 0.7f, 0.3f), 2.5f, "▼");
            }
            if (!menu && (R.TriggerHeld || L.TriggerHeld)) Shoot(f);
            vel = _vel;
            return true;
        }

        float Clearance(out float y)
        {
            y = -9999f;
            if (Physics.SphereCast(transform.position + Vector3.up * 3f, 0.9f, Vector3.down, out var hit, 2500f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { y = hit.point.y; return transform.position.y - Gear - y; }
            return 9999f;
        }

        void Shoot(Vector3 f)
        {
            if (Time.time < _nextShot) return; _nextShot = Time.time + 0.13f; _gun = 1 - _gun;
            var rig = VRRig.Instance; var g = _guns[_gun]; var dir = (rig.Head.position + rig.Head.forward * 260f - g.position).normalized;
            // on tire vers là où on regarde (dans un cône devant le nez)
            dir = Vector3.RotateTowards(_tilt.forward, dir, 38f * Mathf.Deg2Rad, 0f);
            var end = g.position + dir * 420f;
            if (Physics.Raycast(g.position, dir, out var hit, 420f, GadgetMask, QueryTriggerInteraction.Ignore)) { end = hit.point; float lv = Lvl("laser"); var tg = hit.collider.GetComponentInParent<SpaceTarget>(); if (tg != null) { tg.Hit(18f * (1f + lv * 0.7f), hit.point); FX.Glow(hit.point, new Color(0.5f, 1f, 0.6f), 3f, 0.12f); FX.Sparks(hit.point, 6); } else Explosion.Detonate(hit.point, 1.7f + lv * 0.5f, 0.8f + lv * 0.3f); }
            _beams[_gun].enabled = true; _beams[_gun].SetPosition(0, g.position); _beams[_gun].SetPosition(1, end); _beamUntil = Time.time + 0.05f;
            FX.Glow(g.position, new Color(0.4f, 1f, 0.55f), 0.9f, 0.08f);
            Sfx.Play(Sfx.Has("ship/laser") ? "ship/laser" : "power/laser", g.position, 0.45f, Random.Range(0.95f, 1.08f));
            (_gun == 0 ? XRInput.Left : XRInput.Right).Haptic(0.3f, 0.03f);
        }
        static int GadgetMask => ~((1 << Layers.Player) | (1 << Layers.Hands) | (1 << Layers.Held) | (1 << Layers.UI) | (1 << Layers.Debris));

        void LateUpdate()
        {
            var rig = VRRig.Instance; if (rig == null) return; float dt = Time.deltaTime;
            if (_aboard)
            {
                var eye = Quaternion.Euler(0, _yaw, 0) * Eye;
                // le vaisseau suit le joueur ; la tête peut bouger librement dans le cockpit
                var anchor = rig.transform.position + rig.transform.rotation * new Vector3(_anchor.x, _anchor.y, _anchor.z);
                transform.position = anchor - eye; EyeError = (transform.position + eye - rig.Head.position).magnitude;
                if (Time.time < _bootUntil) _anchor = rig.Head.localPosition;
            }
            else
            {
                float h = Clearance(out _);
                if (!_landed) { _vel.y = Mathf.Lerp(_vel.y, -Mathf.Clamp(h * 1.2f, 0.4f, 10f), dt * 3f); transform.position += new Vector3(0, _vel.y, 0) * dt; if (h < 0.03f) { _landed = true; _vel = Vector3.zero; foreach (var q in _cols) if (q != null) q.enabled = true; FX.Dust(transform.position + Vector3.down, new Color(0.7f, 0.66f, 0.6f), 20); Sfx.Play("world/land", transform.position, 0.7f, 0.6f); } }
                _thr = Mathf.Lerp(_thr, _landed ? 0f : 0.35f, dt * 3f);
                bool near = _landed && (rig.Head.position - (transform.position + Vector3.up)).sqrMagnitude < 4.6f * 4.6f && !GameMenu.AnyOpen;
                if (_prompt.gameObject.activeSelf != near) _prompt.gameObject.SetActive(near);
                if (near)
                {
                    VRRig.OfferAction();
                    _prompt.transform.position = transform.position + Quaternion.Euler(0, _yaw, 0) * new Vector3(0, 2.5f, 0.4f); _prompt.transform.rotation = Quaternion.LookRotation(_prompt.transform.position - rig.Head.position);
                    if (XRInput.Right.PrimaryDown && Time.time > _bootUntil) { _prompt.gameObject.SetActive(false); Board(rig); _anchor = rig.Head.localPosition; }
                }
            }
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            // inclinaison visuelle douce (le cockpit penche un peu, l'horizon du joueur reste stable)
            var lv = Quaternion.Inverse(transform.rotation) * _vel; float sp = Mathf.Max(20f, _vel.magnitude);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(-lv.y / sp * 16f + lv.z / sp * 2f, -14f, 14f), dt * 2f); _roll = Mathf.Lerp(_roll, Mathf.Clamp(-lv.x / sp * 14f, -14f, 14f), dt * 2.5f);
            if (_landed) { _pitch = Mathf.Lerp(_pitch, 0f, dt * 6f); _roll = Mathf.Lerp(_roll, 0f, dt * 6f); }
            _tilt.localRotation = Quaternion.Euler(_pitch, 0f, _roll);
            _gearK = Mathf.MoveTowards(_gearK, _landed || Clearance(out _) < 9f ? 1f : 0f, dt * 0.9f); _gearT.localPosition = Vector3.up * (1f - _gearK) * 0.95f; _gearT.gameObject.SetActive(_gearK > 0.02f);
            // flammes, son, commandes animées
            float fl = (_thr * 2.6f + (_aboard ? 0.35f : 0f) + (_landed ? 0f : 0.3f)) * (0.9f + Mathf.PerlinNoise(Time.time * 22f, 1f) * 0.25f);
            foreach (var q in _flames) if (q != null) { q.enabled = fl > 0.05f; q.transform.localScale = new Vector3(0.9f + _thr * 0.35f, 0.9f + _thr * 0.35f, Mathf.Max(0.1f, fl * 1.5f)); }
            var col = Color.Lerp(new Color(0.35f, 0.65f, 1f), new Color(1f, 0.75f, 0.45f), Mathf.Clamp01(_thr - 0.5f)); _flameMat.SetColor("_BaseColor", col);
            if (_engine != null) { _engine.volume = Mathf.Lerp(_engine.volume, (_aboard ? 0.25f + _thr * 0.5f : _landed ? 0f : 0.5f) * Settings.SfxVolume, dt * 4f); _engine.pitch = Mathf.Lerp(_engine.pitch, 0.75f + _thr * 0.7f, dt * 3f); }
            _stick.localRotation = Quaternion.Euler(XRInput.Right.Stick.y * -16f, 0f, XRInput.Right.Stick.x * -18f); _lever.localRotation = Quaternion.Euler(Mathf.Lerp(-25f, 30f, _thr), 0, 0);
            if (Time.time > _beamUntil) foreach (var b in _beams) if (b != null && b.enabled) b.enabled = false;
            if (_aboard && Time.time > _nextText) { _nextText = Time.time + 0.15f; Screens(rig); }
        }
        Vector3 _anchor = new Vector3(0, 1.6f, 0); float _yawOff;

        void Screens(VRRig rig)
        {
            float v = _vel.magnitude, alt = PlanetView.TrueY(rig.Head.position) - PlanetView.Base; var here = StarSystem.Here; float clear = Clearance(out _);
            _scrL.text = "VITESSE\n<size=100>" + (v > 1000f ? (v / 1000f).ToString("0.00") + " km/s" : Mathf.RoundToInt(v) + " m/s") + "</size>\nPoussée " + Mathf.RoundToInt(_thr * 70f) + " %\n" + (XRInput.Left.GripHeld ? "TURBO" : "Croisière");
            _scrC.text = SpaceTravel.DisplayName(here).ToUpper() + "\n<size=100>" + (alt > 3000f ? (alt / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(alt) + " m") + "</size>\nSol : " + (clear > 2000f ? "—" : Mathf.Max(0, Mathf.RoundToInt(clear)) + " m") + "  ·  " + here.Gravity.ToString("0.00") + " g\n" + (_landed ? "Posé  ·  A : sortir" : EnvironmentController.Space > 0.8f ? "Espace" : "Atmosphère");
            var b = PlanetView.Nearest(rig.Head.position, out float d);
            string best = ""; float bd = 0.86f; var look = rig.Head.forward;
            foreach (var q in PlanetView.Bodies) { float k = Vector3.Dot((q.Pos - rig.Head.position).normalized, look); if (k > bd) { bd = k; best = SpaceTravel.DisplayName(q.Def) + "\n" + q.Def.TypeName + "\n" + (((q.Pos - rig.Head.position).magnitude - q.R) / 1000f).ToString("0.0") + " km"; } }
            _scrR.text = "CIBLE\n" + (best != "" ? best : b != null ? "Regarde une planète\npour l'identifier\nProche : " + b.Def.Name : "—");
        }
    }
}
