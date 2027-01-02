using System.Collections;
using System.Collections.Generic;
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
                case LiveAct.RaidPirates: Cosmos.Pirate.Raid(Mathf.Clamp(n, 1, 5), who.Name); break;
                case LiveAct.VerGeant: Cosmos.SandWorm.Call(Mathf.Clamp(pw, 0.5f, 2f), who.Name); break;
                case LiveAct.Ovni: StartCoroutine(Ufo(who)); break;
                case LiveAct.EtoilesFilantes: StartCoroutine(Shooting(dur * 1.5f)); break;
                case LiveAct.CreditsSpatiaux: Credits.Add(Mathf.Clamp(n, 1, 100) * 10, rig.Head.position + rig.Head.forward * 1.2f); break;
                case LiveAct.Ovation:
                    if (ArenaCrowd.Here) { ArenaCrowd.Ola(); ArenaCrowd.Excite(1f, 6f); } else Sfx.Play2D("ambience/crowd_roar", 0.7f * Settings.AmbienceVolume);
                    Sfx.Play2D("ambience/crowd_clap", 0.45f * Settings.AmbienceVolume); foreach (var e in Enemies.RagdollEnemy.All) if (e != null && e.Alive && !e.IsHostile) e.Face?.Show(Enemies.Expression.Happy, 4f);
                    for (int i = 0; i < 4; i++) { var q = Around(4f, 9f); FX.Firework(q + Vector3.up * Random.Range(5f, 8f), Color.HSVToRGB(Random.value, 0.7f, 1f), 0.5f); }
                    break;
                case LiveAct.Duel:
                {
                    // un adversaire à son nom : plus solide qu'un bandit, il salue puis engage le joueur
                    var spec = (Named("Chef bandit") ?? Named("Bandit")).Clone(); spec.Name = who.Name; spec.Held = new[] { ItemKind.RSword, ItemKind.RKatana, ItemKind.RBattleAxe, ItemKind.RMace }[Random.Range(0, 4)]; spec.Damage = 16f * Mathf.Clamp(pw, 0.5f, 2.5f); spec.Shirt = Color.HSVToRGB(Random.value, 0.65f, 0.55f);
                    var p = Around(4.5f, 6.5f); var e = Enemies.RagdollEnemy.SpawnCharacter(spec, p, YawToPlayer(p)); if (e == null) break; e.EquipHeld(spec.Held); e.SetHealth(190f * Mathf.Clamp(pw, 0.5f, 3f) * Settings.EnemyHealthMult);
                    FX.Glow(p + Vector3.up, spec.Shirt * 2f, 3f, 0.4f); FX.Dust(p, new Color(0.6f, 0.55f, 0.45f), 16); Sfx.Play("combat/parry", p + Vector3.up, 1f, 0.9f); ArenaCrowd.Excite(0.7f, 4f); LiveSpawned.Add(e.gameObject); LiveTag.Attach(e.gameObject, who, "BOSS " + who.Name, new Color(1f, 0.55f, 0.35f)); break;
                }
                case LiveAct.Gladiateurs:
                    for (int i = 0; i < Mathf.Clamp(n, 1, 4); i++)
                    {
                        var c0 = Around(5f, 8f); var side = Vector3.Cross(Vector3.up, (c0 - rig.transform.position).normalized);
                        for (int k = 0; k < 2; k++)
                        {
                            var spec = (k == 0 ? Named("Chevalier") : Named("Bandit")).Clone(); spec.Faction = k == 0 ? Enemies.Faction.Ally : Enemies.Faction.Bandit; spec.FollowPlayer = false; var p = VoxelWorld.Instance.FeetAt(c0 + side * (k == 0 ? -1.8f : 1.8f), c0.y, 3); var e = Enemies.RagdollEnemy.SpawnCharacter(spec, p, Quaternion.LookRotation(k == 0 ? side : -side).eulerAngles.y); if (e == null) continue; e.EquipHeld(k == 0 ? ItemKind.RSword : ItemKind.RBattleAxe); e.SetHealth(130f); FX.Dust(p, new Color(0.6f, 0.55f, 0.45f), 10);
                            LiveSpawned.Add(e.gameObject); if (k == 0) LiveTag.Attach(e.gameObject, who, who.Name, new Color(0.5f, 0.9f, 1f));
                        }
                    }
                    Sfx.Play("combat/parry", rig.Head.position + rig.Head.forward * 4f, 0.9f, 0.85f); ArenaCrowd.Excite(0.8f, 6f);
                    break;
                case LiveAct.CrochePied:
                    foreach (var e in Enemies.RagdollEnemy.All) { if (e == null || !e.Alive || (e.Center - rig.Head.position).sqrMagnitude > 30f * 30f) continue; e.Push((Random.insideUnitSphere * 0.4f + Vector3.up * 0.35f + e.transform.forward).normalized * 130f * Mathf.Clamp(pw, 0.5f, 2f)); e.Stun(Random.Range(1.4f, 2.6f)); }
                    Sfx.Play2D("combat/swish_heavy", 0.8f, 0.7f); ArenaCrowd.Gasp();
                    break;
                case LiveAct.MotoVolante: Cosmos.Speeder.Call(); break;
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

        // ───────── OVNI : il arrive, cherche une créature, l'aspire dans son rayon et repart ─────────
        static Mesh Lathe((float r, float y)[] s, int seg)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < s.Length; i++) for (int k = 0; k <= seg; k++) { float a = k * Mathf.PI * 2f / seg; v.Add(new Vector3(Mathf.Cos(a) * s[i].r, s[i].y, Mathf.Sin(a) * s[i].r)); }
            for (int i = 0; i < s.Length - 1; i++) for (int k = 0; k < seg; k++) { int a = i * (seg + 1) + k, b = a + seg + 1; t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            var m = new Mesh { name = "Révolution" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        IEnumerator Ufo(Viewer who)
        {
            var rig = Rig; var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            // cible : la créature la plus proche devant le joueur ; sinon une vache apparaît
            Transform target = null; float bd = 32f;
            foreach (var a in Enemies.Animal.All) if (a != null && !a.IsDead && !a.Immortal) { float d = (a.transform.position - rig.transform.position - f * 8f).magnitude; if (d < bd) { bd = d; target = a.transform; } }
            foreach (var e in Enemies.RagdollEnemy.All) if (e != null && e.Alive) { float d = (e.HeadPosition - rig.transform.position - f * 8f).magnitude; if (d < bd) { bd = d; target = e.transform; } }
            if (target == null) { int cow = Mathf.Max(0, Enemies.Species.All.FindIndex(s => s.Name == "Vache")); var a = Enemies.Animal.Spawn(cow, Around(7f, 9f)); if (a != null) target = a.transform; }
            var root = new GameObject("OVNI"); LiveSpawned.Add(root); var t = root.transform; var metal = Cosmos.Ship.Metal(new Color(0.55f, 0.60f, 0.66f), 0.85f, 0.85f); var dark = Cosmos.Ship.Metal(new Color(0.12f, 0.13f, 0.16f), 0.7f, 0.6f);
            GameObject P(Mesh m, Material mt) { var g = new GameObject("Pièce"); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = m; var q = g.AddComponent<MeshRenderer>(); q.sharedMaterial = mt; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g; }
            P(Lathe(new[] { (0.01f, -0.55f), (1.6f, -0.52f), (3.4f, -0.18f), (4.2f, 0.02f), (4.25f, 0.12f), (3.6f, 0.34f), (2.0f, 0.72f), (1.5f, 0.82f) }, 48), metal); P(Lathe(new[] { (1.55f, -0.56f), (1.3f, -0.66f), (0.01f, -0.66f) }, 32), dark);
            var gl = Mats.Transparent(new Color(0.45f, 1f, 0.75f, 0.22f)); gl.SetFloat("_Cull", 0f); P(Lathe(new[] { (1.5f, 0.8f), (1.42f, 1.25f), (1.05f, 1.7f), (0.5f, 1.95f), (0.01f, 2.0f) }, 32), gl);
            var al = P(Lathe(new[] { (0.01f, 0.75f), (0.32f, 0.85f), (0.25f, 1.1f), (0.34f, 1.3f), (0.3f, 1.5f), (0.01f, 1.62f) }, 16), Mats.Lit(new Color(0.35f, 0.75f, 0.35f), 0.6f)); foreach (float s in new[] { -1f, 1f }) { var e = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(e.GetComponent<Collider>()); e.transform.SetParent(al.transform, false); e.transform.localPosition = new Vector3(s * 0.13f, 1.38f, -0.25f); e.transform.localScale = new Vector3(0.14f, 0.19f, 0.08f); e.GetComponent<Renderer>().sharedMaterial = Mats.Lit(Color.black, 0.95f); }
            var lamps = new List<(Renderer r, int i)>(); for (int i = 0; i < 14; i++) { var l = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(l.GetComponent<Collider>()); l.transform.SetParent(t, false); float a = i / 14f * Mathf.PI * 2f; l.transform.localPosition = new Vector3(Mathf.Cos(a) * 3.95f, -0.08f, Mathf.Sin(a) * 3.95f); l.transform.localScale = Vector3.one * 0.3f; lamps.Add((l.GetComponent<Renderer>(), i)); }
            var on = Mats.Unlit(new Color(0.5f, 1f, 0.7f)); var off = Mats.Unlit(new Color(0.08f, 0.25f, 0.16f));
            var bm = Mats.Fx(true, null, false, false, false, 1.1f); var beam = P(Lathe(new[] { (1.1f, -0.6f), (2.6f, -14f) }, 32), bm); { var me = beam.GetComponent<MeshFilter>().sharedMesh; var c = new Color[me.vertexCount]; for (int i = 0; i < c.Length; i++) c[i] = new Color(1, 1, 1, i < c.Length / 2 ? 0.55f : 0.05f); me.colors = c; } bm.SetColor("_BaseColor", new Color(0.4f, 1f, 0.6f, 0f)); bm.SetFloat("_Cull", 0f);
            if (LiveFeed.Tags && !string.IsNullOrEmpty(who.Name)) LiveTag.Attach(root, who, who.Name, new Color(0.6f, 1f, 0.75f));
            Vector3 start = rig.transform.position + f * 90f + Vector3.up * 70f, pos = start, vel = Vector3.zero; float t0 = Time.time, k = 0f; bool taken = false; Sfx.Play("power/levitate", pos, 1f, 0.6f); var snd = root.AddComponent<AudioSource>(); snd.clip = Sfx.First("ambience/space_loop"); snd.loop = true; snd.spatialBlend = 1f; snd.minDistance = 8f; snd.maxDistance = 90f; snd.pitch = 1.8f; snd.volume = 0.8f * Settings.SfxVolume; if (snd.clip != null) snd.Play();
            while (Time.time - t0 < 22f && root != null)
            {
                float age = Time.time - t0; if (target == null && !taken) taken = true; Vector3 want = taken ? start + Vector3.up * 160f : target.position + Vector3.up * 13.5f; if (taken) { vel = Vector3.MoveTowards(vel, (want - pos).normalized * 90f, 70f * Time.deltaTime); pos += vel * Time.deltaTime; } else pos = Vector3.SmoothDamp(pos, want, ref vel, 0.7f, 60f);
                t.position = pos + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.25f; t.rotation = Quaternion.Euler(Mathf.Clamp(vel.z * 0.6f, -22f, 22f), Time.time * 40f, Mathf.Clamp(-vel.x * 0.6f, -22f, 22f));
                foreach (var l in lamps) l.r.sharedMaterial = ((int)(Time.time * 14f) + l.i) % 4 == 0 ? on : off;
                bool over = !taken && target != null && new Vector2(pos.x - target.position.x, pos.z - target.position.z).magnitude < 1.6f && age > 1.5f; k = Mathf.MoveTowards(k, over ? 1f : 0f, Time.deltaTime * 1.6f); bm.SetColor("_BaseColor", new Color(0.4f, 1f, 0.6f, k * (0.45f + Mathf.Sin(Time.time * 18f) * 0.08f)));
                if (over && k > 0.6f)
                {
                    foreach (var rb in target.GetComponentsInChildren<Rigidbody>()) if (!rb.isKinematic) { var d = pos - rb.worldCenterOfMass; rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, new Vector3(d.x * 1.5f, 4.2f, d.z * 1.5f), 0.2f); }
                    var en = target.GetComponent<Enemies.RagdollEnemy>(); var an = target.GetComponent<Enemies.Animal>(); if (an != null) target.position += Vector3.up * 4f * Time.deltaTime; var body = en != null ? en.HeadPosition : target.position;
                    want = pos; if (body.y > pos.y - 3.2f) { FX.Glow(body, new Color(0.5f, 1f, 0.7f), 4f, 0.3f); Sfx.Play("power/teleport", body, 1f, 0.8f); Destroy(target.gameObject); target = null; taken = true; vel = Vector3.up * 5f; }
                }
                if (taken && pos.y > rig.transform.position.y + 150f) break; yield return null;
            }
            if (root != null) Destroy(root);
        }

        IEnumerator Shooting(float dur)
        {
            var rig = Rig; float end = Time.time + dur; Settings.TimeOfDay = Mathf.Abs(Settings.TimeOfDay - 12f) < 6.5f ? 22.5f : Settings.TimeOfDay; EnvironmentController.Instance?.Apply();
            while (Time.time < end)
            {
                var d = Quaternion.Euler(-Random.Range(18f, 55f), rig.Head.eulerAngles.y + Random.Range(-65f, 65f), 0f) * Vector3.forward; var go = new GameObject("Étoile filante"); go.transform.position = rig.Head.position + d * 140f; var tr = go.AddComponent<TrailRenderer>(); tr.sharedMaterial = Mats.Beam(4f); tr.time = 0.55f; tr.widthCurve = new AnimationCurve(new Keyframe(0, 0.9f), new Keyframe(1, 0f)); var c = Color.Lerp(new Color(0.7f, 0.88f, 1f), new Color(1f, 0.85f, 0.6f), Random.value); tr.startColor = c; c.a = 0f; tr.endColor = c; tr.minVertexDistance = 1f;
                StartCoroutine(Star(go, (Vector3.Cross(Vector3.up, d) * (Random.value < 0.5f ? -1f : 1f) + Vector3.down * 0.55f).normalized * Random.Range(110f, 190f))); yield return new WaitForSeconds(Random.Range(0.12f, 0.6f));
            }
        }
        IEnumerator Star(GameObject g, Vector3 v) { for (float q = 0; q < 0.9f && g != null; q += Time.deltaTime) { g.transform.position += v * Time.deltaTime; yield return null; } yield return new WaitForSeconds(0.6f); if (g != null) Destroy(g); }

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
