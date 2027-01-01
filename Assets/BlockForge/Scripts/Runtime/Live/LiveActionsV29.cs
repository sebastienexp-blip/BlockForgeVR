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

        IEnumerator Aurora(float dur)
        {
            var rig = Rig;
            var root = new GameObject("Aurore boréale");
            var bands = new Mesh[3];
            var mats = new Material[3];
            const int seg = 40;
            for (int b = 0; b < 3; b++)
            {
                var go = new GameObject("Bande"); go.transform.SetParent(root.transform, false);
                bands[b] = new Mesh(); bands[b].MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = bands[b];
                mats[b] = Mats.Transparent(new Color(0.2f, 1f, 0.5f, 0f));
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats[b];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var tris = new int[seg * 6];
                for (int i = 0; i < seg; i++) { int v = i * 2; tris[i * 6] = v; tris[i * 6 + 1] = v + 1; tris[i * 6 + 2] = v + 2; tris[i * 6 + 3] = v + 1; tris[i * 6 + 4] = v + 3; tris[i * 6 + 5] = v + 2; }
                bands[b].vertices = new Vector3[(seg + 1) * 2];
                bands[b].triangles = tris;
            }
            float t0 = Time.time;
            var verts = new Vector3[(seg + 1) * 2];
            while (Time.time - t0 < dur && root != null)
            {
                float t = Time.time - t0;
                float fade = Mathf.Clamp01(t / 4f) * Mathf.Clamp01((dur - t) / 4f);
                root.transform.position = rig.transform.position + Vector3.up * 55f;
                for (int b = 0; b < 3; b++)
                {
                    for (int i = 0; i <= seg; i++)
                    {
                        float x = (i / (float)seg - 0.5f) * 180f;
                        float z = 40f + b * 18f + Mathf.Sin(x * 0.03f + t * 0.3f + b) * 14f + Mathf.Sin(x * 0.011f - t * 0.17f) * 10f;
                        float h = 16f + Mathf.Sin(x * 0.05f + t * 0.5f + b * 2f) * 6f;
                        verts[i * 2] = new Vector3(x, 0f, z);
                        verts[i * 2 + 1] = new Vector3(x, h, z + 3f);
                    }
                    bands[b].vertices = verts;
                    bands[b].RecalculateBounds();
                    var c = Color.HSVToRGB(Mathf.Repeat(0.38f + b * 0.12f + Mathf.Sin(t * 0.2f + b) * 0.06f, 1f), 0.8f, 1f);
                    c.a = 0.35f * fade;
                    mats[b].color = c;
                }
                yield return null;
            }
            if (root != null) Destroy(root);
        }
    }
}
