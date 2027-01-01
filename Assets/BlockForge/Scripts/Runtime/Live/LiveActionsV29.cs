using System.Collections;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>Interactions ajoutées en v0.29 : pluie de poissons, bouquet final, vote du chat, trampolines, aurore boréale, gadgets.</summary>
    public sealed partial class LiveActions
    {
        void RunV29(Job j, LiveRule r, Viewer who, int n, float pw)
        {
            var rig = Rig;
            float dur = Mathf.Clamp(r.duration, 3f, 180f);
            switch (r.act)
            {
                case LiveAct.PluiePoissons: RainItems(Mathf.Clamp(n * 4, 4, 60), ItemKind.Cod, ItemKind.Pufferfish, 0.12f); break;
                case LiveAct.BouquetFinal: StartCoroutine(Finale(Mathf.Clamp(n * 8, 8, 80))); break;
                case LiveAct.VoteDuChat: LiveEvents.StartVote(); break;
                case LiveAct.Trampolines:
                    for (int i = 0; i < Mathf.Clamp(n * 3, 3, 12); i++) Trampoline(Around(2.5f, 9f), pw, dur * 3f);
                    break;
                case LiveAct.Aurore: StartCoroutine(Aurora(dur * 2f)); break;
                case LiveAct.Voyage:
                {
                    var sys = Cosmos.StarSystem.Current; var here = Cosmos.StarSystem.Here; int k = Random.Range(0, sys.Planets.Count);
                    for (int i = 0; i < 12 && (sys.Planets[k] == here || sys.Planets[k].Home); i++) k = Random.Range(0, sys.Planets.Count);
                    Cosmos.SpaceTravel.GoTo(k);
                    break;
                }
                case LiveAct.Hyperespace: Cosmos.SpaceTravel.Warp(Random.Range(1, 99999)); break;
                case LiveAct.Gadget:
                {
                    var kinds = new[] { ItemKind.Grapple, ItemKind.FishingRod, ItemKind.Boomerang, ItemKind.FireworkLauncher };
                    ItemKind k = kinds[Random.Range(0, kinds.Length)];
                    foreach (var kk in kinds) if (!string.IsNullOrEmpty(r.what) && ItemFactory.Name(kk) == r.what) k = kk;
                    var go = ItemFactory.Spawn(k, rig.Head.position + rig.Head.forward * 0.6f, Quaternion.LookRotation(rig.Head.forward));
                    if (go != null) { LiveSpawned.Add(go); FX.Poof(go.transform.position, new Color(1f, 0.9f, 0.4f), 12); }
                    break;
                }
            }
        }

        /// <summary>Fait apparaître un ennemi d'un type donné (Zombie, Golem, Bandit, Squelette) — aussi utilisé par le mode survie.</summary>
        public static Enemies.RagdollEnemy SpawnEnemy(string k, Vector3 p)
        {
            if (k == "Golem") return Enemies.RagdollEnemy.Spawn(Enemies.EnemyKind.Golem, p, YawToPlayer(p));
            if (k == "Zombie") return Enemies.RagdollEnemy.Spawn(Enemies.EnemyKind.Zombie, p, YawToPlayer(p));
            var spec = Named(k) ?? FindNpc(k);
            if (spec == null) return Enemies.RagdollEnemy.Spawn(Enemies.EnemyKind.Zombie, p, YawToPlayer(p));
            if (k == "Squelette") { spec = (Named("Bandit") ?? spec).Clone(); spec.Name = "Squelette"; spec.Shirt = spec.Pants = new Color(0.88f, 0.86f, 0.8f); spec.Held = ItemKind.Bow; }
            return Enemies.RagdollEnemy.SpawnCharacter(spec, p, YawToPlayer(p));
        }

        IEnumerator Finale(int n)
        {
            var rig = Rig;
            for (int i = 0; i < n; i++)
            {
                var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                var p = rig.transform.position + Quaternion.Euler(0, Random.Range(-60f, 60f), 0) * f * Random.Range(6f, 14f);
                Rocket.Launch(p, (Vector3.up + Random.insideUnitSphere * 0.25f).normalized, Color.HSVToRGB(Random.value, 0.85f, 1f));
                yield return new WaitForSeconds(Random.Range(0.08f, 0.3f));
            }
        }

        static void Trampoline(Vector3 p, float pw, float life)
        {
            var w = VoxelWorld.Instance;
            if (w != null) p.y = w.GroundNear(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z), p.y + 1f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Trampoline";
            go.layer = Layers.World;
            go.transform.position = p + Vector3.up * 0.15f;
            go.transform.localScale = new Vector3(1.6f, 0.3f, 1.6f);
            go.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.35f, 0.9f, 0.35f), 0.85f);
            go.AddComponent<JumpPad>().Height = 7f * Mathf.Clamp(pw, 0.5f, 3f);
            var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(edge.GetComponent<Collider>());
            edge.transform.SetParent(go.transform, false);
            edge.transform.localPosition = new Vector3(0, -0.35f, 0);
            edge.transform.localScale = new Vector3(1.08f, 0.5f, 1.08f);
            edge.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.15f, 0.15f, 0.17f), 0.3f);
            go.AddComponent<AutoDestroy>().Init(life);
            FX.Poof(p + Vector3.up * 0.4f, new Color(0.5f, 1f, 0.5f), 12);
            LiveSpawned.Add(go);
        }

        /// <summary>Aurore boréale : de grands rideaux de lumière ondulants, avec leurs rayons verticaux, très haut dans le ciel.</summary>
        IEnumerator Aurora(float dur)
        {
            var rig = Rig;
            var root = new GameObject("Aurore boréale");
            const int B = 4, seg = 90;
            var meshes = new Mesh[B]; var mats = new Material[B];
            var v = new Vector3[(seg + 1) * 4]; var c = new Color[v.Length]; var uv = new Vector2[v.Length]; var tri = new int[seg * 18];
            for (int i = 0; i <= seg; i++) for (int r = 0; r < 4; r++) uv[i * 4 + r] = new Vector2(i / (float)seg * 9f, r * 0.03f);
            for (int i = 0, q = 0; i < seg; i++) for (int r = 0; r < 3; r++) { int k = i * 4 + r; tri[q++] = k; tri[q++] = k + 1; tri[q++] = k + 4; tri[q++] = k + 1; tri[q++] = k + 5; tri[q++] = k + 4; }
            for (int b = 0; b < B; b++)
            {
                var go = new GameObject("Rideau"); go.transform.SetParent(root.transform, false);
                meshes[b] = new Mesh(); meshes[b].MarkDynamic(); meshes[b].vertices = v; meshes[b].uv = uv; meshes[b].colors = c; meshes[b].triangles = tri;
                go.AddComponent<MeshFilter>().sharedMesh = meshes[b];
                mats[b] = Mats.Fx(true, Mats.Tex("CloudNoise"), false, false, false, 2.6f);
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats[b]; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var low = new Color(0.25f, 1f, 0.45f); var high = new Color(0.55f, 0.25f, 1f);
            float t0 = Time.time;
            while (Time.time - t0 < dur && root != null)
            {
                float t = Time.time - t0, fade = Mathf.Clamp01(t / 4f) * Mathf.Clamp01((dur - t) / 4f) * Mathf.Lerp(0.25f, 1f, EnvironmentController.Night);
                root.transform.position = new Vector3(rig.transform.position.x, Mathf.Max(0f, rig.transform.position.y - 30f), rig.transform.position.z);
                for (int b = 0; b < B; b++)
                {
                    float dist = 330f + b * 110f, baseY = 130f + b * 34f;
                    for (int i = 0; i <= seg; i++)
                    {
                        float u = i / (float)seg, an = (u - 0.5f) * 3.6f + b * 0.45f - 0.6f;
                        float wav = Mathf.Sin(an * 3.1f + t * 0.22f + b * 2f) * 46f + Mathf.Sin(an * 7.3f - t * 0.31f + b) * 20f;
                        var d = new Vector3(Mathf.Sin(an), 0f, Mathf.Cos(an)) * (dist + wav);
                        float h = 105f + Mathf.Sin(an * 5f + t * 0.5f + b * 1.7f) * 38f, y = baseY + Mathf.Sin(an * 2.2f + t * 0.17f) * 24f;
                        float a = fade * Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 2f) * (0.45f + 0.55f * Mathf.PerlinNoise(u * 7f + b * 5f, t * 0.16f));
                        int k = i * 4;
                        v[k] = d + Vector3.up * y; v[k + 1] = d + Vector3.up * (y + h * 0.10f); v[k + 2] = d * 1.02f + Vector3.up * (y + h * 0.42f); v[k + 3] = d * 1.05f + Vector3.up * (y + h);
                        c[k] = new Color(low.r, low.g, low.b, 0f); c[k + 1] = new Color(low.r, low.g, low.b, a * 0.75f);
                        var m = Color.Lerp(low, high, 0.45f); c[k + 2] = new Color(m.r, m.g, m.b, a * 0.38f); c[k + 3] = new Color(high.r, high.g, high.b, 0f);
                    }
                    meshes[b].vertices = v; meshes[b].colors = c; meshes[b].RecalculateBounds();
                    mats[b].SetTextureOffset("_BaseMap", new Vector2(t * 0.012f * (b % 2 == 0 ? 1f : -1f), b * 0.23f));
                }
                yield return null;
            }
            if (root != null) Destroy(root);
        }
    }
}
