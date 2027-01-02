using System.Collections.Generic;
using BlockForge.Player;
using BlockForge.UI;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Cosmos
{
    /// <summary>
    /// À explorer sur les planètes : des reliques anciennes signalées par un rayon de lumière, le monolithe qui parle,
    /// et les minerais locaux qui rapportent des crédits quand on les casse.
    /// </summary>
    public sealed class PlanetSites : MonoBehaviour
    {
        static PlanetSites _i; static readonly string[] Words =
        {
            "« Nous étions là avant les étoiles. »", "« Celui qui vole entre les mondes ne possède rien et voit tout. »", "« Le silence aussi est une réponse. »",
            "« Trois soleils se sont éteints. Le quatrième t'attend. »", "« Ce monde se souvient de chaque pas. »", "« Ne cherche pas la porte : tu l'as déjà franchie. »", "« Les reliques chantent. Écoute leur lumière. »",
        };
        sealed class Relic { public Transform T; public Renderer Beam; public float Ph; }
        readonly List<Relic> _rel = new List<Relic>(); Transform _root; int _found, _total; Vector3 _mono; bool _spoke; TextMesh _prompt; float _nextPay; static Mesh _gem, _beamMesh; static Material _gemM, _beamM;

        public static void Create() { if (_i != null) return; _i = new GameObject("Sites à explorer").AddComponent<PlanetSites>(); VoxelWorld.WorldReady += () => { if (_i != null) _i.Setup(); }; }

        void Setup()
        {
            if (_root != null) Destroy(_root.gameObject); _root = null; _rel.Clear(); _mono = Vector3.zero; _spoke = false; _found = _total = 0; var w = VoxelWorld.Instance; if (w == null || !w.IsPlanet) return;
            _root = new GameObject("Reliques").transform; _root.SetParent(transform, false); var p = StarSystem.Here; var rng = new System.Random(p.Seed * 13 + Settings.SiteX * 7 + Settings.SiteZ * 3 + StarSystem.Current.Id); var sp = w.SpawnPoint(); if (VoxelWorld.Monolith.y > 0) _mono = new Vector3(VoxelWorld.Monolith.x + 0.5f, VoxelWorld.Monolith.y + 1f, VoxelWorld.Monolith.z + 0.5f);
            for (int t = 0; t < 160 && _rel.Count < 5; t++)
            {
                int x = rng.Next(6, VoxelWorld.SizeX - 6), z = rng.Next(6, VoxelWorld.SizeZ - 6); var q = new Vector3(x + 0.5f, 0, z + 0.5f); if (new Vector2(q.x - sp.x, q.z - sp.z).magnitude < 15f) continue; bool close = false; foreach (var r in _rel) if (new Vector2(r.T.position.x - q.x, r.T.position.z - q.z).magnitude < 16f) close = true; if (close) continue;
                float y = w.GroundNear(x, z, sp.y, 3); if (y < 3f || w.Get(new Vector3Int(x, Mathf.FloorToInt(y), z)) == Block.Water) continue; q.y = y + 1.05f; Make(q);
            }
            _total = _rel.Count;
        }

        void Make(Vector3 p)
        {
            if (_gemM == null)
            {
                _gemM = new Material(Mats.Lit(new Color(0.9f, 0.62f, 0.15f), 0.92f, 0.5f)); _gemM.EnableKeyword("_EMISSION"); _gemM.SetColor("_EmissionColor", new Color(1f, 0.62f, 0.15f) * 0.9f); _beamM = Mats.Fx(true, null, false, false, false, 1f);
                var v = new List<Vector3>(); var t = new List<int>(); void Tri(Vector3 a, Vector3 b, Vector3 c) { int k = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(k); t.Add(k + 1); t.Add(k + 2); }
                for (int i = 0; i < 6; i++) { float a0 = i * Mathf.PI / 3f, a1 = (i + 1) * Mathf.PI / 3f; var A = new Vector3(Mathf.Cos(a0), 0.18f, Mathf.Sin(a0)) * 0.17f; var B = new Vector3(Mathf.Cos(a1), 0.18f, Mathf.Sin(a1)) * 0.17f; var A2 = A; A2.y = -0.05f; var B2 = B; B2.y = -0.05f; Tri(new Vector3(0, 0.24f, 0), B, A); Tri(A, B, B2); Tri(A, B2, A2); Tri(A2, B2, new Vector3(0, -0.34f, 0)); }
                _gem = new Mesh { name = "Relique" }; _gem.SetVertices(v); _gem.SetTriangles(t, 0); _gem.RecalculateNormals(); _gem.RecalculateBounds();
                _beamMesh = new Mesh { name = "Rayon" }; var bv = new List<Vector3>(); var bc = new List<Color>(); var bt = new List<int>(); for (int i = 0; i < 3; i++) { var d = Quaternion.Euler(0, i * 60f, 0) * Vector3.right * 0.22f; int k = bv.Count; for (int y = 0; y <= 4; y++) { float h = y * 11f, al = Mathf.Pow(1f - y / 4f, 1.4f) * 0.5f; bv.Add(-d + Vector3.up * h); bc.Add(new Color(1, 1, 1, 0f)); bv.Add(Vector3.up * h); bc.Add(new Color(1, 1, 1, al)); bv.Add(d + Vector3.up * h); bc.Add(new Color(1, 1, 1, 0f)); } for (int y = 0; y < 4; y++) for (int s = 0; s < 2; s++) { int a = k + y * 3 + s; bt.AddRange(new[] { a, a + 3, a + 1, a + 1, a + 3, a + 4, a, a + 1, a + 3, a + 1, a + 4, a + 3 }); } } _beamMesh.SetVertices(bv); _beamMesh.SetColors(bc); _beamMesh.SetTriangles(bt, 0); _beamMesh.RecalculateBounds(); _beamM.SetColor("_BaseColor", new Color(1f, 0.72f, 0.3f));
            }
            var g = new GameObject("Relique"); g.transform.SetParent(_root, false); g.transform.position = p; var q = new GameObject("Gemme"); q.transform.SetParent(g.transform, false); q.AddComponent<MeshFilter>().sharedMesh = _gem; q.AddComponent<MeshRenderer>().sharedMaterial = _gemM; var b = new GameObject("Rayon"); b.transform.SetParent(g.transform, false); b.AddComponent<MeshFilter>().sharedMesh = _beamMesh; var br = b.AddComponent<MeshRenderer>(); br.sharedMaterial = _beamM; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _rel.Add(new Relic { T = g.transform, Beam = br, Ph = Random.value * 6f });
        }

        float _nextEvent = -1f;
        /// <summary>Événements propres à chaque type de planète : ver géant, aurores, pluie d'étoiles, météores, foudre.</summary>
        void Events(VRRig rig)
        {
            if (_nextEvent < 0f || PlanetView.TrueY(rig.Head.position) > PlanetView.Base + 60f || SpaceTravel.Busy) { _nextEvent = Time.time + Random.Range(55f, 110f); return; }
            if (Time.time < _nextEvent || SurvivalMode.Running) return; _nextEvent = Time.time + Random.Range(110f, 210f); var p = StarSystem.Here; bool night = EnvironmentController.Night > 0.5f;
            switch (p.Type)
            {
                case PlanetType.Desert: case PlanetType.Mars: case PlanetType.Morte: if (rig.Grounded && !SandWorm.Active) SandWorm.Call(Random.Range(0.8f, 1.3f)); break;
                case PlanetType.Glace: case PlanetType.Cristal: Live.LiveActions.Ambient(night ? Live.LiveAct.Aurore : Live.LiveAct.Foudre, 2, 1f); break;
                case PlanetType.Volcan: Live.LiveActions.Ambient(Live.LiveAct.Meteores, 4, 0.8f); break;
                default: if (night) Live.LiveActions.Ambient(Live.LiveAct.EtoilesFilantes); break;
            }
        }

        void Update()
        {
            var rig = VRRig.Instance; if (_root == null || rig == null) return; Events(rig); float t = Time.time; var c = rig.transform.position + Vector3.up;
            for (int i = _rel.Count - 1; i >= 0; i--)
            {
                var r = _rel[i]; var gem = r.T.GetChild(0); gem.localPosition = Vector3.up * Mathf.Sin(t * 1.6f + r.Ph) * 0.12f; gem.localRotation = Quaternion.Euler(0, t * 55f, 12f); float d = (r.T.position - c).magnitude; float hd = Mathf.Min((rig.LeftHand.transform.position - gem.position).magnitude, (rig.RightHand.transform.position - gem.position).magnitude); r.Beam.enabled = d > 5f;
                if (d > 1.1f && hd > 0.35f) continue;
                FX.Glow(gem.position, new Color(1f, 0.75f, 0.3f), 2.5f, 0.35f); FX.Sparks(gem.position, 22); Sfx.Play("space/gem", gem.position, 1f, 1f); XRInput.Left.Haptic(0.4f, 0.1f); XRInput.Right.Haptic(0.4f, 0.1f); Destroy(r.T.gameObject); _rel.RemoveAt(i); _found++; Credits.Add(20, gem.position); Achievements.Add("relic");
                Toast.Show("RELIQUE " + _found + " / " + _total, _found == _total ? "Toutes les reliques trouvées !   +80 ◆" : "Relique ancienne", _found == _total ? "Ce monde n'a plus de secret pour toi." : "Cherche les autres rayons dorés à l'horizon.", new Color(1f, 0.75f, 0.35f), 3.5f, "◆"); if (_found == _total) Credits.Add(80);
            }
            if (_mono != Vector3.zero)
            {
                bool near = !_spoke && (new Vector2(c.x - _mono.x, c.z - _mono.z)).magnitude < 4.2f && Mathf.Abs(c.y - _mono.y) < 6f && !GameMenu.AnyOpen; if (_prompt == null && near) { _prompt = WristDisplay.MakeText(_root, "Invite", 0.014f, new Color(0.7f, 0.95f, 1f), TextAnchor.MiddleCenter); _prompt.text = "A : toucher le monolithe"; }
                if (near) VRRig.OfferAction(); if (_prompt != null) { _prompt.gameObject.SetActive(near); var d = c - _mono; d.y = 0; _prompt.transform.position = _mono + d.normalized * 2.1f + Vector3.up * 1.5f; _prompt.transform.rotation = Quaternion.LookRotation(_prompt.transform.position - rig.Head.position); }
                if (near && XRInput.Right.PrimaryDown) { _spoke = true; Credits.Add(50, _mono + Vector3.up * 3f); Achievements.Add("monolith"); Sfx.Play("space/monolith", _mono + Vector3.up * 2f, 1f, 1f); FX.Glow(_mono + Vector3.up * 5f, new Color(0.5f, 0.9f, 1f), 14f, 0.8f); Toast.Show("LE MONOLITHE MURMURE", Words[Mathf.Abs(StarSystem.Here.Seed + Settings.SiteX) % Words.Length], "+50 ◆", new Color(0.6f, 0.9f, 1f), 7f, "✦", "ui/discover"); }
            }
        }

        /// <summary>Bloc cassé sur une planète : le minerai local vaut des crédits.</summary>
        public static void OnBreak(Block b, Vector3 at)
        {
            if (_i == null || Time.time < _i._nextPay) return; var p = StarSystem.Here; string n = Blocks.Get(b).Name; if (n != p.Ore && n != p.Glow) return; _i._nextPay = Time.time + 0.05f; Credits.Add(n == p.Ore ? 4 : 3, at);
        }
    }
}
