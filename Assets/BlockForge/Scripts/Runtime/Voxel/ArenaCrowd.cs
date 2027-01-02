using System.Collections;
using System.Collections.Generic;
using BlockForge.Live;
using BlockForge.Player;
using BlockForge.UI;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Public de l'arène : plus de mille spectateurs assis dans les gradins (un dessin par secteur, animés par la carte graphique).
    /// Ils réagissent au combat : silence et « oh ! » devant un coup terrible, ovation pour une victoire, huées si le joueur tombe,
    /// ola après une série. Les spectateurs du live qui écrivent, aiment ou envoient un cadeau y ont leur propre place, au premier rang,
    /// avec leur photo, leur pseudo et leur commentaire.
    /// </summary>
    public sealed class ArenaCrowd : MonoBehaviour
    {
        static ArenaCrowd _i;
        const int Sectors = 16, MaxFans = 24;
        static readonly int P_Crowd = Shader.PropertyToID("_BF_Crowd"), P_Center = Shader.PropertyToID("_BF_CrowdC"), P_Solo = Shader.PropertyToID("_Solo");

        /// <summary>Nombre de spectateurs assis et de places occupées par le live (vérifications automatiques).</summary>
        public static int Seated { get; private set; }
        public static int Fans => _i != null ? _i._fans.Count : 0;
        public static float Mood => _i != null ? _i._ex : 0f;
        public static bool Here => _i != null && _i._root != null;

        sealed class Buf { public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Color> C = new List<Color>(); public readonly List<Vector4> U = new List<Vector4>(), U2 = new List<Vector4>(); public readonly List<int> T = new List<int>(); }
        struct Seat { public Vector3 P, F; public float Lamp; public bool Taken; }
        sealed class Fan { public string Id; public GameObject Go; public Material M; public int Seat; public float Solo, Last, SayUntil; public Transform Bubble; public TextMesh Text; public Transform Bg; }

        Transform _root; Material _mat; Coroutine _job; readonly List<Seat> _front = new List<Seat>(); readonly List<Fan> _fans = new List<Fan>();
        float _ex, _until, _level, _boo, _booUntil, _ola = -10f, _olaPow, _nextOla, _nextVoice, _roarAt, _killT; int _streak, _likes;

        public static void Create()
        {
            if (_i != null) return; _i = new GameObject("Public de l'arène").AddComponent<ArenaCrowd>();
            VoxelWorld.WorldReady += () => { if (_i != null) _i.Setup(); };
            LiveLink.OnMessage += m => { if (_i != null) _i.OnLive(m); };
            _i.Setup();
        }

        void Setup()
        {
            if (_job != null) StopCoroutine(_job); _job = null;
            foreach (var f in _fans) Remove(f); _fans.Clear(); _front.Clear(); Seated = 0;
            if (_root != null) { foreach (var mf in _root.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) Destroy(mf.sharedMesh); Destroy(_root.gameObject); _root = null; }
            _ex = _level = _boo = 0f; var w = VoxelWorld.Instance; if (w == null || w.CurrentMap != 1) return;
            if (_mat == null) _mat = Mats.Own("BF_Crowd"); if (_mat == null) return;
            _job = StartCoroutine(BuildAll(w));
        }

        // ───────────────────────── Construction ─────────────────────────
        static readonly Color[] Cloth = { new Color(0.80f, 0.76f, 0.68f), new Color(0.72f, 0.66f, 0.54f), new Color(0.55f, 0.13f, 0.10f), new Color(0.62f, 0.38f, 0.14f), new Color(0.16f, 0.26f, 0.44f), new Color(0.20f, 0.34f, 0.20f), new Color(0.42f, 0.30f, 0.20f), new Color(0.70f, 0.52f, 0.20f), new Color(0.36f, 0.16f, 0.32f), new Color(0.30f, 0.30f, 0.33f) };
        static readonly Color[] Skins = { new Color(0.78f, 0.55f, 0.42f), new Color(0.66f, 0.44f, 0.31f), new Color(0.50f, 0.31f, 0.20f), new Color(0.30f, 0.18f, 0.12f), new Color(0.84f, 0.63f, 0.50f) };
        static readonly Color[] Hairs = { new Color(0.06f, 0.045f, 0.035f), new Color(0.18f, 0.10f, 0.05f), new Color(0.36f, 0.22f, 0.10f), new Color(0.55f, 0.42f, 0.22f), new Color(0.42f, 0.41f, 0.40f), new Color(0.30f, 0.09f, 0.04f) };

        IEnumerator BuildAll(VoxelWorld w)
        {
            _root = new GameObject("Gradins occupés").transform; _root.SetParent(transform, false);
            int cx = VoxelWorld.SizeX / 2, cz = VoxelWorld.SizeZ / 2, g = ArenaBuilder.Ground; Shader.SetGlobalVector(P_Center, new Vector4(cx, cz, 0, 0));
            var bufs = new Buf[Sectors]; for (int i = 0; i < Sectors; i++) bufs[i] = new Buf(); var rng = new System.Random(77); float R() => (float)rng.NextDouble(); int count = 0;
            for (int x = cx - 47; x <= cx + 47; x++)
            {
                for (int z = cz - 37; z <= cz + 37; z++)
                {
                    float dx = x + 0.5f - cx, dz = z + 0.5f - cz, t = ArenaBuilder.EllipseT(dx, dz); if (t < 0.06f || t >= 0.86f) continue;
                    int k = Mathf.FloorToInt((t - 0.06f) / 0.8f * 16f), top = g + 4 + k; if (k % 5 == 4) continue;      // allées de circulation
                    if (!w.IsSolid(new Vector3Int(x, top, z)) || w.IsSolid(new Vector3Int(x, top + 1, z)) || w.IsSolid(new Vector3Int(x, top + 2, z))) continue;
                    float ang = Mathf.Atan2(dz / 36f, dx / 46f), cell = (ang + Mathf.PI) / (2f * Mathf.PI) * 24f; if (Mathf.Abs(cell - Mathf.Round(cell)) < 0.055f) continue;      // escaliers
                    var f = new Vector3(-dx / (36f * 36f), 0f, -dz / (26f * 26f)).normalized; var p = new Vector3(x + 0.5f, top + 1f, z + 0.5f) + f * 0.20f;
                    float lamp = Lamp(w, p + Vector3.up * 0.6f); bool front = k <= 3;
                    // tribunes vivantes : groupes serrés, quelques places libres, plus clairsemé tout en haut
                    float fill = 0.58f + 0.34f * Mathf.PerlinNoise(x * 0.17f + 3f, z * 0.17f + 9f) - (k > 11 ? 0.16f : 0f);
                    if (R() > fill) { if (front) _front.Add(new Seat { P = p, F = f, Lamp = lamp }); continue; }
                    p += Vector3.Cross(Vector3.up, f) * (R() - 0.5f) * 0.18f;
                    int s = Mathf.Clamp((int)((ang + Mathf.PI) / (2f * Mathf.PI) * Sectors), 0, Sectors - 1);
                    Person(bufs[s], p, Quaternion.Euler(0f, (R() - 0.5f) * 22f, 0f) * f, R(), Cloth[rng.Next(Cloth.Length)] * (0.8f + 0.35f * R()), Skins[rng.Next(Skins.Length)], Hairs[rng.Next(Hairs.Length)], lamp, 0.94f + 0.13f * R(), R() < 0.45f, k <= 5); count++;
                }
                if ((x & 7) == 0) yield return null;
            }
            // L'empereur sur son trône, et ses deux gardes
            int lz = cz + 18 + 2; var ep = new Vector3(cx + 0.5f, g + 9f, lz + 3.35f); float el = Mathf.Max(0.35f, Lamp(w, ep + Vector3.up));
            int es = Mathf.Clamp((int)((Mathf.Atan2((lz - cz) / 36f, 0f) + Mathf.PI) / (2f * Mathf.PI) * Sectors), 0, Sectors - 1);
            Person(bufs[es], ep, Vector3.back, 0.97f, new Color(0.34f, 0.06f, 0.30f), Skins[0], new Color(0.85f, 0.62f, 0.16f), el, 1.12f, false, true); count++;
            for (int i = 0; i < Sectors; i++)
            {
                var b = bufs[i]; if (b.V.Count == 0) continue; var mr = Make("Secteur " + i, b, _root, _mat); mr.receiveShadows = true;
                if ((i & 3) == 3) yield return null;
            }
            Seated = count; _nextOla = Time.time + Random.Range(25f, 50f); _job = null;
            Debug.Log("[Arène] " + count + " spectateurs, " + _front.Count + " places libres au premier rang");
        }

        static float Lamp(VoxelWorld w, Vector3 p) { var l = BlockLight.LightAt(w, p); return Mathf.Clamp01(Mathf.Max(l.x, Mathf.Max(l.y, l.z))); }

        static MeshRenderer Make(string n, Buf b, Transform parent, Material m)
        {
            var me = new Mesh { name = n, indexFormat = b.V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            me.SetVertices(b.V); me.SetNormals(b.N); me.SetColors(b.C); me.SetUVs(0, b.U); me.SetUVs(1, b.U2); me.SetTriangles(b.T, 0); me.RecalculateBounds(); var bo = me.bounds; bo.Expand(1.6f); me.bounds = bo;
            var go = new GameObject(n); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = me; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return mr;
        }

        /// <summary>Un spectateur assis, tourné vers la piste (p : bord de son siège).</summary>
        static void Person(Buf b, Vector3 p, Vector3 f, float seed, Color cloth, Color skin, Color hair, float lamp, float s, bool longHair, bool face = false)
        {
            var r = new Vector3(f.z, 0f, -f.x);
            // pos : centre local (droite, haut, avant) ; liftB / liftF : part soulevée à l'arrière et à l'avant de la pièce
            void Box(Vector3 c, Vector3 h, Color col, float liftB, float liftF, int arm, Vector3 piv, Color? frontCol = null, Color? topCol = null, bool noBack = false, bool noBottom = true)
            {
                for (int face = 0; face < 6; face++)
                {
                    if (face == 3 && noBottom || face == 5 && noBack) continue;
                    int a = face >> 1; float sg = (face & 1) == 0 ? 1f : -1f; var n = a == 0 ? r * sg : a == 1 ? Vector3.up * sg : f * sg; int i0 = b.V.Count;
                    var cc = face == 4 && frontCol.HasValue ? frontCol.Value : face == 2 && topCol.HasValue ? topCol.Value : col; if (face == 3) cc *= 0.7f; cc.a = lamp;
                    for (int q = 0; q < 4; q++)
                    {
                        float u = q == 1 || q == 2 ? 1f : -1f, v = q >= 2 ? 1f : -1f;
                        var l = a == 0 ? new Vector3(h.x * sg, v * h.y, u * h.z) : a == 1 ? new Vector3(u * h.x, h.y * sg, v * h.z) : new Vector3(u * h.x, v * h.y, h.z * sg);
                        var q3 = c + l; b.V.Add(p + (r * q3.x + Vector3.up * q3.y + f * q3.z) * s); b.N.Add(n); b.C.Add(cc);
                        b.U.Add(new Vector4(seed, l.z > 0f ? liftF : liftB, f.z, f.x)); b.U2.Add(arm == 0 ? Vector4.zero : (Vector4)(p + (r * piv.x + Vector3.up * piv.y + f * piv.z) * s) + new Vector4(0, 0, 0, arm));
                    }
                    bool flip = a == 0 ? sg > 0f : a == 1 ? sg < 0f : sg < 0f;
                    // a = 0 : (haut, avant) ; a = 1 : (droite, avant) ; a = 2 : (droite, haut)
                    if (a == 0) flip = sg > 0f; else if (a == 1) flip = sg > 0f; else flip = sg < 0f;
                    if (flip) { b.T.Add(i0); b.T.Add(i0 + 2); b.T.Add(i0 + 1); b.T.Add(i0); b.T.Add(i0 + 3); b.T.Add(i0 + 2); }
                    else { b.T.Add(i0); b.T.Add(i0 + 1); b.T.Add(i0 + 2); b.T.Add(i0); b.T.Add(i0 + 2); b.T.Add(i0 + 3); }
                }
            }
            var pants = Color.Lerp(cloth * 0.55f, new Color(0.22f, 0.17f, 0.12f), seed);
            Box(new Vector3(0f, 0.09f, 0.18f), new Vector3(0.17f, 0.085f, 0.24f), pants, 1f, 0.12f, 0, default);                                  // cuisses
            Box(new Vector3(0f, -0.20f, 0.36f), new Vector3(0.155f, 0.23f, 0.07f), skin * 0.9f, 0f, 0f, 0, default);                                 // jambes
            Box(new Vector3(0f, 0.42f, -0.02f), new Vector3(0.20f, 0.26f, 0.12f), cloth, 1f, 1f, 0, default, noBottom: false);                         // buste
            Box(new Vector3(0f, 0.83f, 0f), new Vector3(0.125f, 0.13f, 0.125f), longHair ? hair : Color.Lerp(skin, hair, 0.45f), 1f, 1f, 0, default, skin, hair, noBottom: false);   // tête
            if (longHair) Box(new Vector3(0f, 0.72f, -0.13f), new Vector3(0.13f, 0.17f, 0.035f), hair, 1f, 1f, 0, default);
            if (face)
            {
                // visage des premiers rangs : yeux et bouche (elle s'ouvre quand ils crient)
                void Mark(float x, float y, float w, float h, Color col, float open)
                {
                    int i0 = b.V.Count; col.a = lamp; for (int q = 0; q < 4; q++) { float u = q == 1 || q == 2 ? 1f : -1f, v = q >= 2 ? 1f : -1f; b.V.Add(p + (r * (x + u * w) + Vector3.up * (y + v * h) + f * 0.1275f) * s); b.N.Add(f); b.C.Add(col); b.U.Add(new Vector4(seed, 1f, f.z, f.x)); b.U2.Add((Vector4)(p + (Vector3.up * y + f * 0.1275f) * s) + new Vector4(0, 0, 0, open)); }
                    b.T.Add(i0); b.T.Add(i0 + 1); b.T.Add(i0 + 2); b.T.Add(i0); b.T.Add(i0 + 2); b.T.Add(i0 + 3);
                }
                foreach (int a in new[] { -1, 1 }) { Mark(a * 0.055f, 0.865f, 0.027f, 0.02f, new Color(0.9f, 0.89f, 0.86f), 0f); int k0 = b.V.Count; Mark(a * 0.05f, 0.865f, 0.012f, 0.0185f, new Color(0.05f, 0.04f, 0.035f), 0f); for (int q = k0; q < b.V.Count; q++) b.V[q] += f * 0.002f; Mark(a * 0.055f, 0.902f, 0.032f, 0.008f, hair * 0.8f, 0f); }
                Mark(0f, 0.765f, 0.038f, 0.010f, new Color(0.30f, 0.08f, 0.07f), 0.25f);
            }
            foreach (int a in new[] { -1, 1 })
            {
                var sh = new Vector3(a * 0.25f, 0.62f, 0f);
                Box(sh + new Vector3(0f, -0.11f, 0f), new Vector3(0.055f, 0.13f, 0.06f), cloth * 0.92f, 1f, 1f, a, sh); Box(sh + new Vector3(0f, -0.36f, 0f), new Vector3(0.046f, 0.13f, 0.05f), skin, 1f, 1f, a, sh, noBottom: false);
            }
        }

        // ───────────────────────── Réactions ─────────────────────────
        static bool Ready => _i != null && _i._root != null && VoxelWorld.Instance != null && VoxelWorld.Instance.CurrentMap == 1;
        static float Vol => Settings.AmbienceVolume;
        void Voice(string key, float vol, float gap) { if (Time.time < _nextVoice) return; _nextVoice = Time.time + gap; Sfx.Play2D(key, vol * Vol, Random.Range(0.95f, 1.05f)); }

        /// <summary>Les tribunes s'enflamment (k : 0 à 1) pendant quelques secondes.</summary>
        public static void Excite(float k, float seconds = 4.5f) { if (!Ready) return; _i._level = Mathf.Max(_i._level * 0.6f, k); _i._until = Mathf.Max(_i._until, Time.time + seconds); }

        /// <summary>Un adversaire est vaincu : ovation ; une série rapide déclenche la ola.</summary>
        public static void Victory()
        {
            if (!Ready) return; var c = _i; c._streak = Time.time - c._killT < 14f ? c._streak + 1 : 1; c._killT = Time.time;
            Excite(Mathf.Clamp01(0.62f + 0.12f * c._streak), 5f); c._roarAt = Time.time + (Time.time < c._nextVoice ? 0.9f : 0f);
            if (c._streak >= 3 && Time.time > c._nextOla) Ola();
        }

        /// <summary>Coup terrible : toute l'arène retient son souffle.</summary>
        public static void Gasp() { if (!Ready) return; _i._level = 0f; _i._until = 0f; _i.Voice("ambience/crowd_gasp", 0.75f, 1.0f); _i._roarAt = Time.time + 1.2f; Excite(0.55f, 4f); }
        /// <summary>Beau geste (parade, tir renvoyé) : applaudissements.</summary>
        public static void Applaud() { if (!Ready) return; Excite(0.36f, 3f); _i.Voice("ambience/crowd_clap", 0.5f, 3f); }
        /// <summary>Le joueur est tombé : huées.</summary>
        public static void Boo() { if (!Ready) return; _i._level = 0f; _i._until = 0f; _i._booUntil = Time.time + 4.5f; _i._nextVoice = 0f; _i.Voice("ambience/crowd_boo", 0.8f, 4f); }
        public static void Ola() { if (!Ready) return; _i._ola = Time.time; _i._nextOla = Time.time + Random.Range(55f, 110f); _i._nextVoice = 0f; _i.Voice("ambience/crowd_roar", 0.7f, 4f); }

        void Update()
        {
            if (_root == null) return; float dt = Time.deltaTime, now = Time.time;
            if (_roarAt > 0f && now > _roarAt) { _roarAt = 0f; _nextVoice = 0f; Voice(Random.value < 0.5f ? "ambience/crowd_roar" : "ambience/crowd_cheer", 0.62f, 4.5f); }
            float want = now < _until ? _level : 0.02f + 0.07f * Mathf.PerlinNoise(now * 0.11f, 3f);
            _ex = Mathf.MoveTowards(_ex, want, dt * (want > _ex ? 2.6f : 0.45f)); _boo = Mathf.MoveTowards(_boo, now < _booUntil ? 1f : 0f, dt * 2f);
            float ot = now - _ola; _olaPow = ot < 11f ? Mathf.Clamp01(ot * 2f) * Mathf.Clamp01((11f - ot) * 0.8f) : 0f;
            if (now > _nextOla && _nextOla > 0f) { if (Live.LiveLink.Connected || Random.value < 0.35f) Ola(); else _nextOla = now + 60f; }
            Shader.SetGlobalVector(P_Crowd, new Vector4(_ex, Mathf.Repeat(ot * 1.25f, Mathf.PI * 2f) - Mathf.PI, _olaPow, _boo));
            UpdateFans(now, dt); UpdateJudge(now);
        }

        // ───────────────────────── Verdict du public ─────────────────────────
        Enemies.RagdollEnemy _judged; float _judgeEnd; int _mercy, _fight; readonly HashSet<string> _voted = new HashSet<string>(); TextMesh _judgeText;
        /// <summary>Un vote est en cours sur le sort d'un adversaire qui s'est rendu.</summary>
        public static bool Judging => _i != null && _i._judged != null;

        /// <summary>Un adversaire s'est rendu dans l'arène : le chat décide (1 : grâce, 2 : combat). Sans live, les tribunes tranchent.</summary>
        public static void Judge(Enemies.RagdollEnemy e)
        {
            if (!Ready || _i._judged != null || e == null) return; var c = _i; c._judged = e; c._judgeEnd = Time.time + 11f; c._mercy = c._fight = 0; c._voted.Clear();
            Toast.Show("LE PUBLIC DÉCIDE", "Grâce ou combat ?", "Dans le chat : 1 pour la grâce, 2 pour qu'il se batte encore", new Color(1f, 0.8f, 0.35f), 5f, "⚖", "ui/open"); Excite(0.5f, 10f);
        }

        static bool Vote(string id, string text)
        {
            var c = _i; if (c == null || c._judged == null || string.IsNullOrEmpty(text)) return false; var t = text.Trim().TrimStart('!', '#').ToLowerInvariant(); bool yes = t == "1" || t.StartsWith("grace") || t.StartsWith("grâce") || t.Contains("👍") || t.StartsWith("pitié"), no = t == "2" || t.StartsWith("combat") || t.StartsWith("bagarre") || t.Contains("👎"); if (!yes && !no) return false;
            if (c._voted.Add(id)) { if (yes) c._mercy++; else c._fight++; } return true;
        }

        void UpdateJudge(float now)
        {
            if (_judged == null || !_judged.Alive || !_judged.Surrendered) { if (_judgeText != null) { Destroy(_judgeText.gameObject); _judgeText = null; } _judged = null; return; }
            var rig = VRRig.Instance; if (rig == null) return; if (_judgeText == null) { _judgeText = WristDisplay.MakeText(null, "Verdict", 0.022f, Color.white, TextAnchor.MiddleCenter); _judgeText.alignment = TextAlignment.Center; VRUI.Quad(_judgeText.transform, "Fond", new Vector2(0f, 0f), new Vector2(1.25f, 0.92f), new Color(0.03f, 0.035f, 0.05f), -12f); VRUI.Quad(_judgeText.transform, "Liseré", new Vector2(0f, 0.452f), new Vector2(1.25f, 0.016f), new Color(1f, 0.8f, 0.35f), -6f); }
            _judged.KeepKneeling(); int left = Mathf.CeilToInt(_judgeEnd - now); _judgeText.text = "<size=40><color=#ffd060>LE PUBLIC DÉCIDE</color></size>\n<color=#7dff9a>1  GRÂCE  " + _mercy + "</color>\n<color=#ff8a70>2  COMBAT  " + _fight + "</color>\n<size=48>" + Mathf.Max(0, left) + " s</size>"; var jh = _judged.HeadPosition; var side = Vector3.Cross(Vector3.up, jh - rig.Head.position); side.y = 0f; var p = jh + side.normalized * 1.3f + Vector3.down * 0.1f; var d = p - rig.Head.position; _judgeText.transform.SetPositionAndRotation(p, Quaternion.LookRotation(d)); _judgeText.transform.localScale = Vector3.one * Mathf.Clamp(d.magnitude * 0.24f, 0.75f, 3f);
            if (now < _judgeEnd) return; var e = _judged; _judged = null; Destroy(_judgeText.gameObject); _judgeText = null; bool mercy = _mercy == _fight ? Random.value < 0.6f : _mercy > _fight;
            if (mercy) { e.Pardon(); Credits.Add(20, e.HeadPosition + Vector3.up * 0.5f); _roarAt = now + 0.01f; Excite(0.9f, 5f); Toast.Show("LE PUBLIC ACCORDE SA GRÂCE", "Il quitte l'arène", "Beau geste : +20 ◆", new Color(0.5f, 1f, 0.65f), 3.5f, "✓", "ui/mission"); }
            else { e.FightAgain(); _nextVoice = 0f; Voice("ambience/crowd_roar", 0.7f, 4f); Excite(1f, 6f); Toast.Show("LE PUBLIC VEUT UN COMBAT !", "Il reprend une arme", "En garde !", new Color(1f, 0.5f, 0.3f), 3f, "⚔", "power/summon"); }
        }

        // ───────────────────────── Spectateurs du live ─────────────────────────
        void OnLive(LiveMsg m)
        {
            if (!Ready || m == null || string.IsNullOrEmpty(m.u) || LiveRules.IsBanned(m.u)) return;
            if (m.t != "chat" && m.t != "gift" && m.t != "like" && m.t != "follow" && m.t != "share" && m.t != "join" && m.t != "sub") return;
            var f = Sit(new Viewer(string.IsNullOrEmpty(m.n) ? m.u : m.n, m.u, m.av)); if (f == null) return;
            if (m.t == "gift" || m.t == "follow" || m.t == "sub" || m.t == "share") { f.Solo = 7f; if (m.t == "gift") { Excite(Mathf.Clamp01(0.4f + m.c * 0.05f), 4f); Voice("ambience/crowd_cheer", 0.5f, 5f); } }
            else if (m.t == "like") { f.Solo = Mathf.Max(f.Solo, 2f); _likes += Mathf.Max(1, m.c); if (_likes >= 60) { Excite(Mathf.Clamp(0.22f + _likes * 0.0012f, 0.22f, 0.8f), 3f); Voice("ambience/crowd_clap", 0.35f, 7f); _likes = 0; } }      // les likes font applaudir les tribunes
            if (m.t == "chat" && !string.IsNullOrEmpty(m.m)) { Vote(m.u, m.m); Say(f, m.m); }
        }

        /// <summary>Donne une place au premier rang à un spectateur du live (ou retrouve la sienne).</summary>
        Fan Sit(Viewer v)
        {
            foreach (var f in _fans) if (f.Id == v.Id) { f.Last = Time.time; return f; }
            if (_front.Count == 0) return null;
            if (_fans.Count >= MaxFans) { int o = 0; for (int i = 1; i < _fans.Count; i++) if (_fans[i].Last < _fans[o].Last) o = i; var old = _fans[o]; _fans.RemoveAt(o); var s0 = _front[old.Seat]; s0.Taken = false; _front[old.Seat] = s0; Remove(old); }
            // la place libre la mieux en vue du joueur
            var rig = VRRig.Instance; int best = -1; float bd = float.MaxValue; var hp = rig != null ? rig.Head.position : transform.position; var hf = rig != null ? rig.Head.forward : Vector3.forward; hf.y = 0f; hf.Normalize();
            for (int i = 0; i < _front.Count; i++)
            {
                var s = _front[i]; if (s.Taken) continue; var d = s.P - hp; d.y = 0f; float m = d.magnitude; if (m < 3f) continue;
                float score = m - 14f * Mathf.Max(0f, Vector3.Dot(d / m, hf)); foreach (var f in _fans) { float q = (_front[f.Seat].P - s.P).sqrMagnitude; if (q < 30f) score += 7f; if (q < 9f) score += 12f; }      // un peu d'espace entre les plaques
                if (score < bd) { bd = score; best = i; }
            }
            if (best < 0) return null; var st = _front[best]; st.Taken = true; _front[best] = st;
            int h = 7; foreach (var ch in v.Id) h = h * 31 + ch; h &= 0x7fffffff; var b = new Buf(); var mat = new Material(_mat);
            Person(b, Vector3.zero, st.F, (h % 97) / 97f, Color.HSVToRGB((h % 360) / 360f, 0.62f, 0.72f), Skins[h % Skins.Length], Hairs[(h / 7) % Hairs.Length], st.Lamp, 1.1f, (h & 1) == 0, true);
            var mr = Make("Spectateur " + v.Name, b, _root, mat); mr.transform.position = st.P;
            var fan = new Fan { Id = v.Id, Go = mr.gameObject, M = mat, Seat = best, Last = Time.time, Solo = 3f }; _fans.Add(fan); LiveTag.Attach(mr.gameObject, v, v.Name, Color.HSVToRGB((h % 360) / 360f, 0.35f, 1f), 9f); return fan;
        }

        void Say(Fan f, string text)
        {
            text = text.Trim(); if (text.Length > 78) text = text.Substring(0, 77) + "…";
            var lines = new List<string>(); var cur = ""; foreach (var word in text.Split(' ')) { if (cur.Length > 0 && cur.Length + word.Length > 25) { lines.Add(cur); cur = ""; } cur = cur.Length > 0 ? cur + " " + word : word; } if (cur != "") lines.Add(cur);
            int longest = 4; foreach (var l in lines) longest = Mathf.Max(longest, l.Length); float w = 0.10f + longest * 0.0118f, hgt = 0.055f + lines.Count * 0.048f;
            if (f.Bubble != null) Destroy(f.Bubble.gameObject);
            f.Bubble = new GameObject("Commentaire").transform; f.Bubble.SetParent(f.Go.transform, false);
            f.Bg = VRUI.Quad(f.Bubble, "Bulle", new Vector2(0f, hgt / 2f), new Vector2(w, hgt), new Color(0.96f, 0.96f, 0.93f), 0f).transform; f.Text = VRUI.Label(f.Bubble, string.Join("\n", lines), new Vector2(0f, hgt / 2f), 0.0082f, new Color(0.06f, 0.06f, 0.09f), TextAnchor.MiddleCenter, 2f); f.Text.alignment = TextAlignment.Center;
            f.SayUntil = Time.time + 4f + text.Length * 0.06f; f.Solo = Mathf.Max(f.Solo, 1.2f);
        }

        void UpdateFans(float now, float dt)
        {
            var rig = VRRig.Instance; if (rig == null) return;
            foreach (var f in _fans)
            {
                if (f.Go == null) continue; f.Solo = Mathf.Max(0f, f.Solo - dt); f.M.SetFloat(P_Solo, Mathf.Clamp01(f.Solo));
                if (f.Bubble == null) continue; if (now > f.SayUntil || !LiveFeed.Tags) { Destroy(f.Bubble.gameObject); f.Bubble = null; continue; }
                var p = f.Go.transform.position + Vector3.up * 1.45f; var d = p - rig.Head.position; float dist = d.magnitude, sc = Mathf.Clamp(dist / 3.2f, 0.6f, 9f) * Mathf.Clamp(LiveRules.Cfg.tagScale, 0.5f, 3f); f.Bubble.position = p + Vector3.up * 0.11f * sc; f.Bubble.rotation = Quaternion.LookRotation(d); f.Bubble.localScale = Vector3.one * sc;
            }
        }
        static void Remove(Fan f) { if (f.Go != null) { var mf = f.Go.GetComponent<MeshFilter>(); if (mf != null) Destroy(mf.sharedMesh); Destroy(f.Go); } if (f.M != null) Destroy(f.M); }
    }
}
