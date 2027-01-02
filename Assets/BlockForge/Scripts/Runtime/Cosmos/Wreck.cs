using System.Collections.Generic;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// Épave d'un vaisseau écrasé sur une planète : coque plantée dans le sol, aile et réacteur arrachés, fumée et balise de détresse
    /// rouge visible au loin. En la fouillant : le journal de bord du pilote, des crédits et un objet.
    /// </summary>
    public sealed class Wreck : MonoBehaviour
    {
        static Wreck _i; Transform _root; Vector3 _p, _hatch; bool _looted, _seen; string _key; float _nextSmoke, _nextSpark, _nextBeep; Renderer _lamp, _beam; Material _beamM; TextMesh _prompt; System.Random _rng;
        static readonly string[] Who = { "Capitaine Ilario", "Pilote Nemra", "Éclaireuse Vaya", "Contrebandier Jost", "Docteure Selka", "Mécano Brann", "Lieutenant Oru", "Cartographe Tiss" };
        static readonly string[] Log =
        {
            "« Jour 12. Le moteur a lâché au-dessus des nuages. Si quelqu'un lit ça : la vue en valait la peine. »", "« J'ai suivi un rayon violet jusqu'à une pyramide. Quelque chose a bougé en bas. Je n'y retourne pas. »",
            "« Trois pirates. J'en ai renvoyé un avec son propre tir ! Les deux autres ont moins ri… et moi aussi. »", "« Les créatures d'ici ne mordent pas. Enfin, les petites. »",
            "« Note : les pierres dorées se vendent une fortune à la station. Ne pas le dire à Jost. »", "« Le sol tremble toutes les nuits. Ce n'est pas un séisme. C'est trop régulier. »",
            "« Je suis parti à la nage vers la mer. Gardez la cargaison, je garde le chapeau. »", "« Une comète me suit depuis trois systèmes. Elle a un moteur. »",
        };
        public static bool Exists => _i != null && _i._root != null;
        public static Vector3 Position => Exists ? _i._p : Vector3.zero;
        public static Vector3 Hatch => Exists ? _i._hatch : Vector3.zero;
        public static bool Looted => Exists && _i._looted;

        public static void Create() { if (_i != null) return; _i = new GameObject("Épave").AddComponent<Wreck>(); VoxelWorld.WorldReady += () => { if (_i != null) _i.Setup(); }; _i.Setup(); }

        void Setup()
        {
            if (_root != null) Destroy(_root.gameObject); _root = null; _prompt = null; _seen = false; var w = VoxelWorld.Instance; if (w == null || !w.IsPlanet) return; var p = StarSystem.Here; if (p.Type == PlanetType.Gazeuse) return;
            _rng = new System.Random(p.Seed * 41 + Settings.SiteX * 3 + Settings.SiteZ * 17 + StarSystem.Current.Id * 7); if (_rng.Next(100) >= 70) return; var sp = w.SpawnPoint(); bool ok = false;
            for (int t = 0; t < 120 && !ok; t++)
            {
                int x = _rng.Next(10, VoxelWorld.SizeX - 10), z = _rng.Next(10, VoxelWorld.SizeZ - 10); float ds = new Vector2(x - sp.x, z - sp.z).magnitude; if (ds < 20f || ds > 54f) continue;
                if (VoxelWorld.Temple.Ok) { var q = VoxelWorld.Temple.At(0, 0, 8); if (Mathf.Abs(q.x - x) < 27 && Mathf.Abs(q.z - z) < 27) continue; } if (VoxelWorld.Monolith.y > 0 && new Vector2(VoxelWorld.Monolith.x - x, VoxelWorld.Monolith.z - z).magnitude < 12f) continue;
                int y = w.SurfaceY(x, z); if (y < 3 || w.Get(new Vector3Int(x, y, z)) == Block.Water || Blocks.IsLeaves(w.Get(x, y - 1, z))) continue; int mn = y, mx = y; foreach (var o in new[] { (-3, 0), (3, 0), (0, -3), (0, 3), (2, 2), (-2, -2) }) { int h = w.SurfaceY(x + o.Item1, z + o.Item2); mn = Mathf.Min(mn, h); mx = Mathf.Max(mx, h); } if (mx - mn > 2) continue;
                _p = new Vector3(x + 0.5f, y, z + 0.5f); ok = true;
            }
            if (!ok) return; _key = "bfw_" + StarSystem.Current.Id + "_" + p.Index + "_" + Settings.SiteX + "_" + Settings.SiteZ; _looted = PlayerPrefs.GetInt(_key, 0) == 1; Build();
        }

        void Build()
        {
            _root = new GameObject("Vaisseau écrasé").transform; _root.SetParent(transform, false); _root.position = _p; var yaw = Quaternion.Euler(0, _rng.Next(360), 0); float H() => (float)_rng.NextDouble();
            var paint = Color.HSVToRGB(H(), 0.55f, 0.62f); var hull = Ship.Metal(new Color(0.46f, 0.47f, 0.48f), 0.38f, 0.55f); var acc = Ship.Metal(paint, 0.4f, 0.3f); var burnt = Ship.Metal(new Color(0.07f, 0.065f, 0.06f), 0.2f, 0.2f); var steel = Ship.Metal(new Color(0.34f, 0.33f, 0.32f), 0.55f, 0.8f);
            var body = new GameObject("Coque").transform; body.SetParent(_root, false); body.localRotation = yaw * Quaternion.Euler(17f, 0f, (H() < 0.5f ? 1 : -1) * 19f); body.localPosition = new Vector3(0, 0.35f, 0);
            GameObject M(Transform par, string n, Mesh m, Material mat, Vector3 pos, Quaternion r, Vector3 s, bool col = true) { var g = new GameObject(n); g.layer = Layers.World; g.transform.SetParent(par, false); g.transform.localPosition = pos; g.transform.localRotation = r; g.transform.localScale = s; g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat; if (col) g.AddComponent<MeshCollider>().sharedMesh = m; return g; }
            void Cube(Transform par, string n, Vector3 pos, Vector3 s, Material mat, Quaternion r) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.layer = Layers.World; Destroy(g.GetComponent<Collider>()); g.transform.SetParent(par, false); g.transform.localPosition = pos; g.transform.localScale = s; g.transform.localRotation = r; g.GetComponent<Renderer>().sharedMaterial = mat; }
            var low = new (float, float, float, float, float)[] { (-3.0f, 0.95f, 0.6f, 0.62f, 0.5f), (-1.9f, 1.30f, 0.55f, 0.86f, 0.5f), (-0.6f, 1.22f, 0.40f, 0.92f, 0.5f), (0.9f, 1.08f, 0.36f, 0.86f, 0.5f), (2.0f, 0.86f, 0.34f, 0.68f, 0.48f), (3.0f, 0.60f, 0.22f, 0.40f, 0.36f), (3.5f, 0.42f, 0.10f, 0.20f, 0.22f) };
            M(body, "Coque basse", Ship.Loft(low, 180f, 360f, 22, true), hull, Vector3.zero, Quaternion.identity, Vector3.one);
            var back = new (float, float, float, float, float)[] { (-3.0f, 0.95f, 0.78f, 0f, 0.5f), (-2.2f, 1.28f, 1.16f, 0f, 0.5f), (-1.2f, 1.26f, 1.22f, 0f, 0.5f) }; M(body, "Dos", Ship.Loft(back, 0f, 180f, 18, true), hull, Vector3.zero, Quaternion.identity, Vector3.one);
            var nose = new (float, float, float, float, float)[] { (1.5f, 0.95f, 0.46f, 0f, 0.49f), (2.2f, 0.80f, 0.40f, 0f, 0.47f), (3.0f, 0.60f, 0.26f, 0f, 0.36f), (3.5f, 0.42f, 0.12f, 0f, 0.22f) }; M(body, "Nez", Ship.Loft(nose, 0f, 180f, 18, true), acc, Vector3.zero, Quaternion.identity, Vector3.one);
            Cube(body, "Brûlure", new Vector3(0, 1.0f, -3.02f), new Vector3(1.5f, 0.9f, 0.06f), burnt, Quaternion.identity); Cube(body, "Siège", new Vector3(0, 0.62f, -0.2f), new Vector3(0.6f, 0.95f, 0.14f), burnt, Quaternion.Euler(-12f, 0, 0)); Cube(body, "Tableau", new Vector3(0, 0.72f, 1.25f), new Vector3(1.6f, 0.1f, 0.5f), steel, Quaternion.Euler(-8f, 0, 0)); for (int i = 0; i < 4; i++) Cube(body, "Câble", new Vector3(-0.5f + i * 0.33f, 0.95f + H() * 0.2f, 0.95f), new Vector3(0.02f, 0.45f, 0.02f), i % 2 == 0 ? acc : burnt, Quaternion.Euler(H() * 60f - 30f, 0, H() * 70f - 35f));
            M(body, "Aile", Ship.Wing(3.1f, 2.4f, 0.75f, 1.4f, 0.15f, -0.42f), hull, new Vector3(0.95f, 0.38f, -1.25f), Quaternion.Euler(0, 0, 9f), Vector3.one); Cube(body, "Moignon", new Vector3(-1.25f, 0.38f, -1.9f), new Vector3(0.7f, 0.16f, 1.5f), burnt, Quaternion.Euler(0, 8f, -14f)); M(body, "Dérive", Ship.Wing(1.2f, 1.3f, 0.5f, 0.8f, 0.07f, 0f), acc, new Vector3(0.8f, 1.15f, -2.3f), Quaternion.Euler(0, 0, 62f), Vector3.one);
            // débris arrachés, dispersés derrière la glissade
            float Gy(Vector3 q) { var w = VoxelWorld.Instance; return VoxelWorld.InBounds(Mathf.FloorToInt(q.x), 1, Mathf.FloorToInt(q.z)) ? w.SurfaceY(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.z)) : _p.y; }
            Vector3 Loc(float a, float b, float up) { var q = _p + yaw * new Vector3(a, 0, b); q.y = Gy(q) + up; return _root.InverseTransformPoint(q); }
            M(_root, "Aile arrachée", Ship.Wing(3.0f, 2.3f, 0.75f, 1.4f, 0.15f, -0.1f), hull, Loc(-3.4f, -5.2f, 0.25f), yaw * Quaternion.Euler(4f, 150f, 12f), Vector3.one);
            var eng = GameObject.CreatePrimitive(PrimitiveType.Cylinder); eng.name = "Réacteur arraché"; eng.layer = Layers.World; eng.transform.SetParent(_root, false); eng.transform.localPosition = Loc(2.6f, -6.4f, 0.32f); eng.transform.localRotation = yaw * Quaternion.Euler(96f, 32f, 0); eng.transform.localScale = new Vector3(0.95f, 1.0f, 0.95f); eng.GetComponent<Renderer>().sharedMaterial = steel; Cube(_root, "Tuyère", Loc(2.1f, -7.3f, 0.45f), new Vector3(0.75f, 0.75f, 0.2f), burnt, yaw * Quaternion.Euler(6f, 32f, 20f));
            for (int i = 0; i < 9; i++) { float s = 0.14f + H() * 0.34f; Cube(_root, "Débris", Loc((H() - 0.5f) * 6.5f, -3.5f - H() * 7f, 0.05f), new Vector3(s * 1.7f, 0.05f, s), i % 3 == 0 ? acc : i % 3 == 1 ? hull : burnt, Quaternion.Euler(H() * 26f, H() * 360f, H() * 26f)); }
            // caisse de cargaison et balise
            var crate = Mats.Lit(new Color(0.20f, 0.24f, 0.28f), 0.5f, 0.4f); var hp = Loc(-2.3f, 0.6f, 0.36f); _hatch = _root.TransformPoint(hp); Cube(_root, "Caisse", hp, new Vector3(0.9f, 0.66f, 0.66f), crate, yaw * Quaternion.Euler(0, 24f, 0)); foreach (float k in new[] { -0.3f, 0.3f }) Cube(_root, "Sangle", hp + yaw * Quaternion.Euler(0, 24f, 0) * new Vector3(k, 0, 0), new Vector3(0.08f, 0.69f, 0.69f), acc, yaw * Quaternion.Euler(0, 24f, 0)); var bc = new GameObject("Bloc caisse"); bc.layer = Layers.World; bc.transform.SetParent(_root, false); bc.transform.localPosition = hp; bc.transform.localRotation = yaw * Quaternion.Euler(0, 24f, 0); bc.AddComponent<BoxCollider>().size = new Vector3(0.9f, 0.66f, 0.66f);
            Cube(body, "Mât", new Vector3(0, 1.95f, -2.0f), new Vector3(0.05f, 1.1f, 0.05f), steel, Quaternion.identity); var lg = GameObject.CreatePrimitive(PrimitiveType.Sphere); lg.name = "Balise"; Destroy(lg.GetComponent<Collider>()); lg.transform.SetParent(body, false); lg.transform.localPosition = new Vector3(0, 2.55f, -2.0f); lg.transform.localScale = Vector3.one * 0.16f; _lamp = lg.GetComponent<Renderer>(); _lamp.sharedMaterial = new Material(Mats.Unlit(new Color(1f, 0.15f, 0.1f)));
            _beamM = Mats.Fx(true, null, false, false, false, 1f); _beamM.SetColor("_BaseColor", new Color(1f, 0.2f, 0.12f)); var bm = new GameObject("Signal"); bm.transform.SetParent(_root, false); bm.transform.position = lg.transform.position; bm.transform.localScale = new Vector3(0.5f, 0.8f, 0.5f); bm.AddComponent<MeshFilter>().sharedMesh = AncientTemple.BeamMesh(); _beam = bm.AddComponent<MeshRenderer>(); _beam.sharedMaterial = _beamM; _beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _beam.enabled = !_looted;
        }

        void Update()
        {
            var rig = VRRig.Instance; if (_root == null || rig == null) return; float t = Time.time; var hp = rig.Head.position; float d = (hp - _p).magnitude; bool on = !_looted && Mathf.Repeat(t, 1.6f) < 0.45f;
            if (_lamp != null) _lamp.enabled = on || _looted && Mathf.Repeat(t, 4f) < 0.1f; _beam.enabled = !_looted && d > 14f; _beamM.SetColor("_BaseColor", new Color(1f, 0.2f, 0.12f) * (on ? 1.25f : 0.35f));
            if (d < 70f && t > _nextSmoke) { _nextSmoke = t + 0.28f; FX.Smoke(_root.GetChild(0).TransformPoint(new Vector3(0.3f, 1.2f, -2.9f)), 0.55f); if (Random.value < 0.35f) FX.Flame(_root.GetChild(0).TransformPoint(new Vector3(-0.2f, 1.0f, -2.95f)), 0.35f, 2); }
            if (d < 40f && t > _nextSpark) { _nextSpark = t + Random.Range(0.8f, 3.2f); var q = _root.GetChild(0).TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f), 0.95f, 0.95f)); FX.Sparks(q, 8); Sfx.Play("power/zap", q, 0.18f, Random.Range(1.2f, 1.6f)); }
            if (!_looted && d < 45f && t > _nextBeep) { _nextBeep = t + 3.2f; Sfx.Play("space/beacon", _p + Vector3.up * 3f, 0.45f, 1f); }
            if (!_seen && d < 20f) { _seen = true; if (!_looted) Toast.Show("SIGNAL DE DÉTRESSE", "Un vaisseau s'est écrasé ici", "Fouille la caisse tombée à côté de l'épave.", new Color(1f, 0.5f, 0.35f), 4.5f, "!", "ui/open"); }
            if (_looted) { if (_prompt != null) _prompt.gameObject.SetActive(false); return; }
            bool near = (hp - _hatch).magnitude < 2.3f && !GameMenu.AnyOpen; if (near && _prompt == null) { _prompt = WristDisplay.MakeText(_root, "Invite", 0.013f, new Color(1f, 0.82f, 0.6f), TextAnchor.MiddleCenter); _prompt.text = "A ou touche la caisse : fouiller"; }
            if (near) VRRig.OfferAction(); if (_prompt != null) { _prompt.gameObject.SetActive(near); _prompt.transform.position = _hatch + Vector3.up * 0.75f; _prompt.transform.rotation = Quaternion.LookRotation(_prompt.transform.position - hp); }
            float hd = Mathf.Min((rig.LeftHand.transform.position - _hatch).magnitude, (rig.RightHand.transform.position - _hatch).magnitude); if (near && (hd < 0.6f || XRInput.Right.PrimaryDown)) Loot();
        }

        void Loot()
        {
            _looted = true; PlayerPrefs.SetInt(_key, 1); PlayerPrefs.Save(); int pay = 45 + _rng.Next(10) * 6; Credits.Add(pay, _hatch + Vector3.up * 0.5f); Achievements.Add("wreck");
            var pool = new[] { ItemKind.RKatana, ItemKind.RShotgun, ItemKind.RRifle, ItemKind.RBattleAxe, ItemKind.Grapple, ItemKind.FireworkLauncher, ItemKind.RSpear, ItemKind.RBow, ItemKind.Blaster }; ItemFactory.Spawn(pool[_rng.Next(pool.Length)], _hatch + Vector3.up * 0.75f, Quaternion.Euler(0, _rng.Next(360), 0)); Stats.ItemsSpawned++;
            FX.Sparks(_hatch, 24); FX.Glow(_hatch + Vector3.up * 0.4f, new Color(1f, 0.75f, 0.45f), 2f, 0.4f); Sfx.Play("space/hatch", _hatch, 1f, 1f); XRInput.Right.Haptic(0.5f, 0.15f);
            Toast.Show("JOURNAL DE BORD  ·  " + Who[_rng.Next(Who.Length)].ToUpper(), "Cargaison récupérée   +" + pay + " ◆", Log[_rng.Next(Log.Length)], new Color(1f, 0.72f, 0.45f), 9f, "✎", "ui/discover");
        }
    }
}
