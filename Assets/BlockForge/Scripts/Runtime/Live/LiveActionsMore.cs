using System.Collections;
using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>Les 50 interactions ajoutées en v0.28 (créatures, pluies, constructions, catastrophes, physique, joueur, spécial).</summary>
    public sealed partial class LiveActions
    {
        float _speedUntil, _jumpUntil, _invUntil, _lapseUntil, _lapseRate, _eclipseUntil, _savedTime = -1f, _bounceUntil;
        readonly List<(Collider c, PhysicsMaterial m)> _bounced = new List<(Collider, PhysicsMaterial)>();
        PhysicsMaterial _bouncy;

        public static readonly string[] EnemyKinds = { "Zombie", "Golem", "Bandit", "Squelette" };
        static readonly LiveAct[] WheelActs =
        {
            LiveAct.Zombie, LiveAct.Horde, LiveAct.Animal, LiveAct.PluieArmes, LiveAct.Explosion, LiveAct.Meteores, LiveAct.Foudre, LiveAct.FeuArtifice,
            LiveAct.PluieOr, LiveAct.PluieBallons, LiveAct.Coffre, LiveAct.Tornade, LiveAct.Confettis, LiveAct.Fete, LiveAct.Levitation, LiveAct.GraviteLune,
            LiveAct.Troupeau, LiveAct.ArbreGeant, LiveAct.Maison, LiveAct.OndeDeChoc, LiveAct.Soin, LiveAct.SuperSaut, LiveAct.Boss, LiveAct.PluieAnimaux
        };

        void TickEffects()
        {
            float t = Time.unscaledTime;
            if (_speedUntil > 0f && t > _speedUntil) { _speedUntil = 0f; Powers.LiveSpeed = 1f; }
            if (_jumpUntil > 0f && t > _jumpUntil) { _jumpUntil = 0f; Powers.LiveJump = 1f; }
            if (_invUntil > 0f && t > _invUntil) { _invUntil = 0f; Powers.LiveInvincible = false; }
            if (_lapseUntil > 0f)
            {
                if (t > _lapseUntil) { _lapseUntil = 0f; Settings.Notify(); }
                else Settings.TimeOfDay = Mathf.Repeat(Settings.TimeOfDay + _lapseRate * Time.unscaledDeltaTime, 24f);
            }
            if (_eclipseUntil > 0f && t > _eclipseUntil) { _eclipseUntil = 0f; if (_savedTime >= 0f) { Settings.TimeOfDay = _savedTime; _savedTime = -1f; Settings.Notify(); } }
            if (_bounceUntil > 0f && t > _bounceUntil) { _bounceUntil = 0f; foreach (var b in _bounced) if (b.c != null) b.c.sharedMaterial = b.m; _bounced.Clear(); }
        }

        void ResetAll()
        {
            Physics.gravity = BaseGravity; _gravityUntil = 0f;
            Time.timeScale = 1f; Time.fixedDeltaTime = _baseFixed; _slowUntil = 0f;
            _speedUntil = _jumpUntil = _invUntil = 1f; _lapseUntil = 0f;
            _eclipseUntil = 1f; _bounceUntil = 1f;
            EnvironmentController.FogOverrideUntil = 0f;
            TickEffects();
            Settings.Notify();
        }

        static IEnumerable<Rigidbody> BodiesNear(Vector3 c, float r)
        {
            float r2 = r * r;
            foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (rb == null || rb.isKinematic) continue;
                int l = rb.gameObject.layer;
                if (l == Layers.Player || l == Layers.Hands || l == Layers.Held || l == Layers.UI) continue;
                if ((rb.worldCenterOfMass - c).sqrMagnitude <= r2) yield return rb;
            }
        }

        static Species LandSpecies()
        {
            for (int k = 0; k < 20; k++) { var s = Species.All[Random.Range(0, Species.All.Count)]; if (s.Habitat == Habitat.Land || s.Habitat == Habitat.Amphibious) return s; }
            return Species.All[0];
        }

        static CharacterSpec Named(string n)
        {
            foreach (var c in CharacterSpec.All) if (c.Name == n) return c;
            return null;
        }

        void RunMore(Job j, LiveRule r, Viewer who, int n, float pw)
        {
            var rig = Rig;
            Color tc = new Color(1f, 0.85f, 0.3f), ally = new Color(0.5f, 0.9f, 1f);
            float dur = Mathf.Clamp(r.duration, 3f, 180f);
            switch (r.act)
            {
                // ───────── Créatures ─────────
                case LiveAct.Ennemi:
                    for (int i = 0; i < n; i++)
                    {
                        var p = Around(LiveRules.Cfg.spawnMin + 2f, LiveRules.Cfg.spawnMax + 3f);
                        var k = string.IsNullOrEmpty(r.what) ? EnemyKinds[Random.Range(0, EnemyKinds.Length)] : r.what;
                        GameObject go = null;
                        if (k == "Golem") go = RagdollEnemy.Spawn(EnemyKind.Golem, p, YawToPlayer(p))?.gameObject;
                        else if (k == "Zombie") go = RagdollEnemy.Spawn(EnemyKind.Zombie, p, YawToPlayer(p))?.gameObject;
                        else
                        {
                            var spec = Named(k) ?? FindNpc(k);
                            if (k == "Squelette") { spec = (Named("Bandit") ?? spec).Clone(); spec.Name = "Squelette"; spec.Shirt = spec.Pants = new Color(0.88f, 0.86f, 0.8f); spec.Held = ItemKind.Bow; }
                            go = RagdollEnemy.SpawnCharacter(spec, p, YawToPlayer(p))?.gameObject;
                        }
                        FX.Poof(p + Vector3.up, new Color(0.4f, 0.4f, 0.4f), 14);
                        Track(go, who, r.tag, tc);
                    }
                    break;
                case LiveAct.PluieZombies:
                    StartCoroutine(Rain(n, () =>
                    {
                        var p = Around(4f, 12f) + Vector3.up * Random.Range(12f, 18f);
                        var z = RagdollEnemy.Spawn(EnemyKind.Zombie, p, YawToPlayer(p));
                        if (z != null) { z.Stun(2.5f); Track(z.gameObject, who, r.tag, tc); }
                    }, 0.3f));
                    break;
                case LiveAct.Invasion:
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 360f / n + Random.Range(-10f, 10f);
                        var c = rig.transform.position;
                        var p = c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * Random.Range(14f, 20f);
                        var w = VoxelWorld.Instance; if (w != null) p = w.FeetAt(p + Vector3.up * 3f, c.y, 4);
                        var z = RagdollEnemy.Spawn(EnemyKind.Zombie, p, YawToPlayer(p));
                        Track(z != null ? z.gameObject : null, who, r.tag && i % 4 == 0, tc);
                    }
                    Sfx.Play("ambience/thunder", rig.Head.position, 0.6f, 0.6f);
                    break;
                case LiveAct.Bagarre:
                {
                    var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                    var side = Vector3.Cross(Vector3.up, f);
                    var center = Front(10f);
                    var knight = Named("Chevalier");
                    for (int i = 0; i < n; i++)
                    {
                        bool good = i % 2 == 0;
                        var p = center + side * (good ? -4f : 4f) + f * Random.Range(-2f, 2f);
                        var w = VoxelWorld.Instance; if (w != null) p = w.FeetAt(p + Vector3.up * 3f, center.y, 4);
                        GameObject go;
                        if (good && knight != null) { var s = knight.Clone(); s.FollowPlayer = false; go = RagdollEnemy.SpawnCharacter(s, p, Quaternion.LookRotation(side).eulerAngles.y)?.gameObject; }
                        else go = RagdollEnemy.Spawn(EnemyKind.Zombie, p, Quaternion.LookRotation(-side).eulerAngles.y)?.gameObject;
                        Track(go, who, r.tag && i < 2, good ? ally : tc);
                    }
                    break;
                }
                case LiveAct.GardeDuCorps:
                    for (int i = 0; i < Mathf.Min(n, 6); i++)
                    {
                        var spec = (string.IsNullOrEmpty(r.what) ? Named("Chevalier") : FindNpc(r.what)).Clone();
                        spec.Faction = Faction.Ally; spec.FollowPlayer = true;
                        if (!spec.Armed) spec.Held = ItemKind.Sword;
                        spec.Health *= 2f;
                        var p = rig.transform.position - rig.Head.forward.Flat().normalized * 2f + Random.insideUnitSphere.Flat() * 1.5f;
                        var w = VoxelWorld.Instance; if (w != null) p = w.FeetAt(p + Vector3.up * 2f, rig.transform.position.y, 3);
                        var e = RagdollEnemy.SpawnCharacter(spec, p, rig.transform.eulerAngles.y);
                        FX.Poof(p + Vector3.up, ally, 20);
                        Track(e != null ? e.gameObject : null, who, r.tag, ally);
                    }
                    break;
                case LiveAct.Tireurs:
                    for (int i = 0; i < n; i++)
                    {
                        var spec = (Named("Bandit") ?? FindNpc("")).Clone();
                        spec.Held = Random.value < 0.5f ? ItemKind.Pistol : ItemKind.Rifle;
                        var p = Around(10f, 16f);
                        var e = RagdollEnemy.SpawnCharacter(spec, p, YawToPlayer(p));
                        Track(e != null ? e.gameObject : null, who, r.tag, tc);
                    }
                    break;
                case LiveAct.ArmeeAllies:
                {
                    var knight = Named("Chevalier");
                    for (int i = 0; i < n && knight != null; i++)
                    {
                        float a = i * 360f / n;
                        var p = rig.transform.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * Random.Range(3f, 5f);
                        var w = VoxelWorld.Instance; if (w != null) p = w.FeetAt(p + Vector3.up * 2f, rig.transform.position.y, 3);
                        var e = RagdollEnemy.SpawnCharacter(knight, p, a);
                        FX.Poof(p + Vector3.up, ally, 12);
                        Track(e != null ? e.gameObject : null, who, r.tag && i == 0, ally);
                    }
                    break;
                }
                case LiveAct.Troupeau:
                {
                    var sp = string.IsNullOrEmpty(r.what) ? LandSpecies() : FindAnimal(r.what);
                    var c = Around(6f, 10f);
                    for (int i = 0; i < n; i++)
                    {
                        var p = c + Random.insideUnitSphere.Flat() * 3f;
                        var w = VoxelWorld.Instance; if (w != null) p = w.FeetAt(p + Vector3.up * 2f, c.y, 3);
                        var a = Animal.Spawn(sp, p + (sp.Habitat == Habitat.Air ? Vector3.up * 2f : Vector3.zero));
                        Track(a != null ? a.gameObject : null, who, r.tag && i == 0, tc);
                    }
                    break;
                }
                case LiveAct.Zoo:
                    for (int i = 0; i < n; i++)
                    {
                        var sp = LandSpecies();
                        var p = Around(5f, 13f);
                        var a = Animal.Spawn(sp, p);
                        FX.Poof(p + Vector3.up * 0.5f, Color.white, 10);
                        Track(a != null ? a.gameObject : null, who, r.tag, tc);
                    }
                    break;
                case LiveAct.PluieAnimaux:
                    StartCoroutine(Rain(n, () =>
                    {
                        var sp = string.IsNullOrEmpty(r.what) ? LandSpecies() : FindAnimal(r.what);
                        var p = rig.transform.position + Random.insideUnitSphere.Flat() * 7f + Vector3.up * Random.Range(10f, 15f);
                        var a = Animal.Spawn(sp, p);
                        Track(a != null ? a.gameObject : null, who, r.tag, tc);
                    }, 0.25f));
                    break;

                // ───────── Objets ─────────
                case LiveAct.Coffre:
                {
                    var p = Front(1.6f) + Vector3.up * 0.4f;
                    var chest = ItemFactory.Spawn(ItemKind.Crate, p, Quaternion.LookRotation(-rig.Head.forward.Flat()));
                    if (chest != null) LiveSpawned.Add(chest);
                    FX.Sparks(p + Vector3.up * 0.5f, 40);
                    FX.Poof(p + Vector3.up * 0.6f, new Color(1f, 0.85f, 0.3f), 30);
                    StartCoroutine(Rain(n, () =>
                    {
                        var go = ItemFactory.Spawn(FindItem("", false), p + Vector3.up * 0.9f, Random.rotation);
                        var rb = go != null ? go.GetComponent<Rigidbody>() : null;
                        if (rb != null) rb.linearVelocity = Vector3.up * 4f + Random.insideUnitSphere * 2f;
                        if (go != null) LiveSpawned.Add(go);
                    }, 0.15f));
                    Sfx.Play(Sfx.Pop, p, 0.8f, 0.9f);
                    break;
                }
                case LiveAct.PluieNourriture: RainItems(n, ItemKind.Apple, ItemKind.Bread, 0.1f); break;
                case LiveAct.PluieBallons: RainItems(n, ItemKind.Ball, ItemKind.Ball, 0.12f); break;
                case LiveAct.PluieCaisses: RainItems(n, ItemKind.Crate, ItemKind.Crate, 0.15f, ItemKind.Barrel); break;
                case LiveAct.PluieOr:
                    StartCoroutine(Rain(n, () =>
                    {
                        var p = rig.transform.position + Random.insideUnitSphere.Flat() * 6f + Vector3.up * Random.Range(12f, 18f);
                        FallingStructure.Spawn(new List<Vector3Int> { Vector3Int.zero }, new List<Block> { Random.value < 0.25f ? Blocks.Find("Bloc de diamant") : Block.Gold },
                            Vector3.down * 3f, Random.insideUnitSphere * 2f, p, Random.rotation);
                        FX.Sparks(p, 6);
                    }, 0.12f));
                    break;
                case LiveAct.PluieFleches:
                    StartCoroutine(Rain(n * 3, () =>
                    {
                        var target = Around(3f, 14f);
                        var from = target + Vector3.up * 25f + Random.insideUnitSphere.Flat() * 4f;
                        var v = (target - from).normalized * 30f;
                        Arrow.Shoot(from, Quaternion.LookRotation(v), v, false, 35f, null);
                    }, 0.05f));
                    Sfx.Play("power/whoosh", rig.Head.position + Vector3.up * 5f, 0.6f, 1.4f);
                    break;

                // ───────── Constructions ─────────
                case LiveAct.Maison: BuildHouse(string.IsNullOrEmpty(r.what) ? Block.Planks : BlockFor(r.what)); break;
                case LiveAct.Pyramide: BuildPyramid(string.IsNullOrEmpty(r.what) ? Block.Sand : BlockFor(r.what), Mathf.RoundToInt(4 + 3 * pw)); break;
                case LiveAct.Escalier: BuildStairs(string.IsNullOrEmpty(r.what) ? Block.Cobble : BlockFor(r.what), Mathf.RoundToInt(12 * pw)); break;
                case LiveAct.ArbreGeant: BuildTree(Mathf.RoundToInt(10 + 6 * pw)); break;
                case LiveAct.Piscine: BuildPool(Mathf.RoundToInt(4 + 2 * pw)); break;
                case LiveAct.Statue:
                {
                    var w = VoxelWorld.Instance; if (w == null) break;
                    var b = string.IsNullOrEmpty(r.what) ? Block.Gold : BlockFor(r.what);
                    var p = VoxelWorld.ToBlock(Around(5f, 9f));
                    int h = 5;
                    for (int y = 0; y < h; y++) for (int dx = 0; dx < 2; dx++) for (int dz = 0; dz < 2; dz++)
                    {
                        var q = new Vector3Int(p.x + dx, p.y + y, p.z + dz);
                        if (VoxelWorld.InBounds(q.x, q.y, q.z) && !w.IsProtected(q)) w.Set(q, y == 0 ? Block.Obsidian : b);
                    }
                    var anchor = new GameObject("Statue de " + who.Name);
                    anchor.transform.position = new Vector3(p.x + 1f, p.y + h, p.z + 1f);
                    LiveSpawned.Add(anchor);
                    LiveTag.Attach(anchor, who, "★ " + who.Name + " ★", new Color(1f, 0.85f, 0.3f));
                    FX.Sparks(anchor.transform.position, 40);
                    break;
                }

                // ───────── Destruction ─────────
                case LiveAct.Trappe:
                {
                    var w = VoxelWorld.Instance; if (w == null) break;
                    var c = VoxelWorld.ToBlock(rig.transform.position + Vector3.up * 0.2f);
                    int depth = Mathf.RoundToInt(2 + pw * 2);
                    for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) for (int dy = 1; dy <= depth; dy++)
                    {
                        var q = new Vector3Int(c.x + dx, c.y - dy, c.z + dz);
                        if (q.y > 1 && VoxelWorld.InBounds(q.x, q.y, q.z) && !w.IsProtected(q) && w.Get(q) != Block.Bedrock) w.Set(q, Block.Air);
                    }
                    FX.Poof(rig.transform.position, new Color(0.45f, 0.35f, 0.25f), 30);
                    Sfx.BlockBreak(Block.Dirt, rig.transform.position);
                    break;
                }
                case LiveAct.Inondation:
                {
                    var w = VoxelWorld.Instance; if (w == null) break;
                    var c = rig.transform.position;
                    int R = Mathf.RoundToInt(6 + 3 * pw);
                    for (int dx = -R; dx <= R; dx++) for (int dz = -R; dz <= R; dz++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d > R || d < 2.5f) continue;
                        int x = Mathf.FloorToInt(c.x) + dx, z = Mathf.FloorToInt(c.z) + dz;
                        int y = w.SurfaceY(x, z);
                        var q = new Vector3Int(x, y, z);
                        if (VoxelWorld.InBounds(x, y, z) && w.Get(q) == Block.Air && !w.IsProtected(q)) w.Set(q, Block.Water);
                    }
                    FX.Splash(c + rig.Head.forward * 3f);
                    break;
                }
                case LiveAct.ChampDeMines:
                    for (int i = 0; i < n; i++)
                    {
                        var p = Around(4f, 14f) + Vector3.up * 0.3f;
                        var go = ItemFactory.Spawn(ItemKind.Tnt, p, Quaternion.identity);
                        var tnt = go != null ? go.GetComponent<TntItem>() : null;
                        if (tnt != null) tnt.Prime(Random.Range(4f, 14f));
                    }
                    break;
                case LiveAct.BombeNucleaire: StartCoroutine(Nuke(pw)); break;
                case LiveAct.FrappeAerienne: StartCoroutine(AirStrike(n, pw)); break;
                case LiveAct.Seisme: StartCoroutine(Quake(dur, pw)); break;
                case LiveAct.Purge:
                    foreach (var e in RagdollEnemy.All.ToArray())
                    {
                        if (e == null || !e.Alive || !e.IsHostile) continue;
                        if ((e.transform.position - rig.transform.position).sqrMagnitude > 1600f) continue;
                        Bolt.Strike(e.HeadPosition - Vector3.up * 1.5f, 0.3f);
                        e.Kill();
                    }
                    break;

                // ───────── Ciel & météo ─────────
                case LiveAct.Brouillard:
                    EnvironmentController.FogOverrideUntil = Mathf.Max(EnvironmentController.FogOverrideUntil, Time.unscaledTime) + dur;
                    EnvironmentController.FogOverrideEnd = 18f;
                    break;
                case LiveAct.Eclipse:
                    if (_savedTime < 0f) _savedTime = Settings.TimeOfDay;
                    Settings.TimeOfDay = 0.5f; Settings.Notify();
                    _eclipseUntil = Mathf.Max(_eclipseUntil, Time.unscaledTime) + dur;
                    WeatherSystem.Flash(rig.Head.position + Vector3.up * 40f);
                    break;
                case LiveAct.TempsAccelere:
                    _lapseUntil = Time.unscaledTime + dur;
                    _lapseRate = 24f / dur;   // une journée entière pendant la durée
                    break;
                case LiveAct.Confettis:
                    for (int i = 0; i < Mathf.Max(1, n); i++)
                    {
                        var p = rig.Head.position + rig.Head.forward * 2.5f + Vector3.up * 1.2f + Random.insideUnitSphere;
                        for (int k = 0; k < 4; k++) FX.BlockBurst(p, Color.HSVToRGB(Random.value, 0.75f, 1f), 18);
                    }
                    Sfx.Play(Sfx.Pop, rig.Head.position, 0.7f, 1.5f);
                    break;

                // ───────── Physique ─────────
                case LiveAct.Tornade: StartCoroutine(Tornado(Around(7f, 11f), dur, pw)); break;
                case LiveAct.TrouNoir: StartCoroutine(BlackHole(Front(9f) + Vector3.up * 3f, Mathf.Min(dur, 20f), pw)); break;
                case LiveAct.OndeDeChoc:
                {
                    var c = rig.transform.position;
                    foreach (var rb in BodiesNear(c, 14f * Mathf.Sqrt(pw)))
                    {
                        var d = rb.worldCenterOfMass - c; d.y = 0f;
                        float k = 1f - Mathf.Clamp01(d.magnitude / (14f * Mathf.Sqrt(pw)));
                        rb.AddForce((d.normalized * 12f + Vector3.up * 5f) * k * pw, ForceMode.VelocityChange);
                    }
                    for (int i = 0; i < 16; i++) FX.Poof(c + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * 3f + Vector3.up * 0.3f, new Color(0.85f, 0.9f, 1f), 6);
                    Sfx.Play("combat/explosion", c, 0.6f, 1.6f);
                    break;
                }
                case LiveAct.Aimant: StartCoroutine(Magnet(dur, pw)); break;
                case LiveAct.Levitation: StartCoroutine(Levitate(dur)); break;
                case LiveAct.GraviteInversee:
                    Physics.gravity = Vector3.up * 3.5f;
                    _gravityUntil = Time.unscaledTime + Mathf.Min(dur, 8f);
                    break;
                case LiveAct.GraviteLourde:
                    Physics.gravity = BaseGravity * 2.6f;
                    _gravityUntil = Mathf.Max(_gravityUntil, Time.unscaledTime) + dur;
                    break;
                case LiveAct.Geler:
                    foreach (var e in RagdollEnemy.All)
                        if (e != null && e.Alive && (e.transform.position - rig.transform.position).sqrMagnitude < 900f) { e.Stun(dur); FX.Poof(e.HeadPosition, new Color(0.6f, 0.85f, 1f), 10); }
                    StartCoroutine(FreezeAnimals(dur));
                    Sfx.Play("ui/open", rig.Head.position, 0.6f, 0.5f);
                    break;
                case LiveAct.Glissade: StartCoroutine(Bouncy(dur)); break;

                // ───────── Joueur ─────────
                case LiveAct.SuperSaut: Powers.LiveJump = 1.6f + 0.5f * pw; _jumpUntil = Time.unscaledTime + dur; break;
                case LiveAct.Vitesse: Powers.LiveSpeed = 1.6f + 0.5f * pw; _speedUntil = Time.unscaledTime + dur; break;
                case LiveAct.Invincible: Powers.LiveInvincible = true; _invUntil = Time.unscaledTime + dur; FX.Poof(rig.Head.position - Vector3.up * 0.4f, new Color(1f, 0.85f, 0.3f), 25); break;

                // ───────── Spécial ─────────
                case LiveAct.Fete: StartCoroutine(Party(dur)); break;
                case LiveAct.CommentaireGeant:
                {
                    var txt = string.IsNullOrEmpty(j.Text) ? "Coucou !" : j.Text;
                    if (LiveRules.IsRude(txt)) break;
                    LiveFeed.Alert(who, who.Name + " :", txt, new Color(0.6f, 0.9f, 1f));
                    break;
                }
                case LiveAct.PhotoGeante: StartCoroutine(BigPhoto(who, 8f)); break;
                case LiveAct.RoueChance:
                {
                    var pick = WheelActs[Random.Range(0, WheelActs.Length)];
                    var rr = new LiveRule { act = pick, count = LiveRules.UsesCount(pick) ? Random.Range(2, 7) : 1, power = 1f, duration = 15f, announce = true, tag = true };
                    LiveFeed.Alert(who, "Roue : " + LiveRules.ActNames[(int)pick], "lancée par " + who.Name, new Color(1f, 0.5f, 0.9f));
                    Jobs.Enqueue(new Job { Rule = rr, Who = who, Count = rr.count, Why = "(roue de la chance)" });
                    break;
                }
                case LiveAct.ToutNormal: ResetAll(); break;
                case LiveAct.Familier: LivePets.Adopt(who, r.what); break;
                default: RunV29(j, r, who, n, pw); break;
            }
        }

        // ───────── aides ─────────
        void RainItems(int n, ItemKind from, ItemKind to, float every, ItemKind extra = ItemKind.Count)
        {
            var rig = Rig;
            StartCoroutine(Rain(n, () =>
            {
                ItemKind k = extra != ItemKind.Count && Random.value < 0.4f ? extra : (ItemKind)Random.Range((int)from, (int)to + 1);
                var p = rig.transform.position + Random.insideUnitSphere.Flat() * 5f + Vector3.up * Random.Range(9f, 14f);
                var go = ItemFactory.Spawn(k, p, Random.rotation);
                if (go != null) LiveSpawned.Add(go);
            }, every));
        }

        static void SetIf(VoxelWorld w, Vector3Int q, Block b, bool onlyAir = false)
        {
            if (!VoxelWorld.InBounds(q.x, q.y, q.z) || w.IsProtected(q)) return;
            if (onlyAir && w.Get(q) != Block.Air) return;
            w.Set(q, b);
        }

        static Vector3Int Ahead(float dist) => VoxelWorld.ToBlock(Front(dist) + Vector3.up * 0.1f);

        static void BuildHouse(Block wall)
        {
            var w = VoxelWorld.Instance; if (w == null) return;
            var o = Ahead(6f);
            var glass = Blocks.Find("Verre");
            for (int x = -3; x <= 3; x++) for (int z = -3; z <= 3; z++)
            {
                SetIf(w, new Vector3Int(o.x + x, o.y - 1, o.z + z), Block.Cobble);
                for (int y = 0; y < 4; y++)
                {
                    bool edge = Mathf.Abs(x) == 3 || Mathf.Abs(z) == 3;
                    var q = new Vector3Int(o.x + x, o.y + y, o.z + z);
                    if (!edge) { SetIf(w, q, Block.Air); continue; }
                    bool door = z == -3 && x == 0 && y < 2;
                    bool window = y == 1 && ((Mathf.Abs(x) == 3 && Mathf.Abs(z) == 1) || (Mathf.Abs(z) == 3 && Mathf.Abs(x) == 2));
                    bool corner = Mathf.Abs(x) == 3 && Mathf.Abs(z) == 3;
                    SetIf(w, q, door ? Block.Air : window ? glass : corner ? Block.Log : wall);
                }
            }
            for (int s = 0; s <= 4; s++)
                for (int x = -4 + s; x <= 4 - s; x++) for (int z = -4 + s; z <= 4 - s; z++)
                    if (Mathf.Abs(x) == 4 - s || Mathf.Abs(z) == 4 - s || s == 4) SetIf(w, new Vector3Int(o.x + x, o.y + 4 + s, o.z + z), Block.Brick);
            SetIf(w, new Vector3Int(o.x, o.y + 6, o.z), Blocks.Find("Lampe"));
            FX.Poof(new Vector3(o.x, o.y + 2f, o.z), Color.white, 30);
        }

        static void BuildPyramid(Block b, int half)
        {
            var w = VoxelWorld.Instance; if (w == null) return;
            var o = Ahead(half + 4f);
            for (int y = 0; y <= half; y++)
                for (int x = -half + y; x <= half - y; x++) for (int z = -half + y; z <= half - y; z++)
                    SetIf(w, new Vector3Int(o.x + x, o.y + y, o.z + z), b);
            SetIf(w, new Vector3Int(o.x, o.y + half + 1, o.z), Block.Gold);
        }

        static void BuildStairs(Block b, int steps)
        {
            var w = VoxelWorld.Instance; var rig = Rig; if (w == null) return;
            var f = rig.Head.forward.Flat(); f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var dir = Mathf.Abs(f.x) > Mathf.Abs(f.z) ? new Vector3Int((int)Mathf.Sign(f.x), 0, 0) : new Vector3Int(0, 0, (int)Mathf.Sign(f.z));
            var side = new Vector3Int(dir.z, 0, -dir.x);
            var o = Ahead(2f);
            for (int i = 0; i < Mathf.Min(steps, 60); i++)
                for (int s = 0; s < 2; s++)
                {
                    var q = o + dir * i + Vector3Int.up * i + side * s;
                    SetIf(w, q, b);
                    for (int clear = 1; clear <= 3; clear++) SetIf(w, q + Vector3Int.up * clear, Block.Air);
                }
        }

        static void BuildTree(int h)
        {
            var w = VoxelWorld.Instance; if (w == null) return;
            var o = Ahead(7f);
            for (int y = 0; y < h; y++) for (int dx = 0; dx < 2; dx++) for (int dz = 0; dz < 2; dz++) SetIf(w, new Vector3Int(o.x + dx, o.y + y, o.z + dz), Block.Log);
            int R = Mathf.Max(3, h / 3);
            var top = new Vector3(o.x + 1f, o.y + h, o.z + 1f);
            for (int x = -R; x <= R; x++) for (int y = -R; y <= R; y++) for (int z = -R; z <= R; z++)
            {
                if (x * x + y * y * 1.6f + z * z > R * R) continue;
                var q = VoxelWorld.ToBlock(top + new Vector3(x, y, z));
                SetIf(w, q, Block.Leaves, true);
            }
        }

        static void BuildPool(int half)
        {
            var w = VoxelWorld.Instance; if (w == null) return;
            var o = Ahead(half + 3f);
            for (int x = -half - 1; x <= half + 1; x++) for (int z = -half - 1; z <= half + 1; z++)
                for (int y = -3; y < 0; y++)
                {
                    bool rim = Mathf.Abs(x) == half + 1 || Mathf.Abs(z) == half + 1 || y == -3;
                    SetIf(w, new Vector3Int(o.x + x, o.y + y, o.z + z), rim ? Blocks.Find("Bloc de quartz") : Block.Water);
                }
        }

        IEnumerator Nuke(float pw)
        {
            var rig = Rig;
            var f = rig.Head.forward.Flat(); f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var p = rig.transform.position + f * 28f;
            var w = VoxelWorld.Instance; if (w != null) p = w.FeetAt(p + Vector3.up * 5f, rig.transform.position.y, 6);
            Sfx.Play("power/whoosh", p + Vector3.up * 30f, 1f, 0.4f);
            yield return new WaitForSecondsRealtime(1.2f);
            for (int i = 0; i < 3; i++) WeatherSystem.Flash(p);
            Explosion.Detonate(p, 5f * pw, 3f * pw);
            Sfx.Play("ambience/thunder", rig.Head.position, 1f, 0.5f);
            // onde de choc qui arrive jusqu'au joueur
            foreach (var rb in BodiesNear(p, 45f))
            {
                var d = rb.worldCenterOfMass - p;
                rb.AddForce((d.normalized * 10f + Vector3.up * 6f) * (1f - Mathf.Clamp01(d.magnitude / 45f)) * pw, ForceMode.VelocityChange);
            }
            // champignon
            for (float t = 0f; t < 5f; t += 0.15f)
            {
                float h = Mathf.Min(t * 8f, 30f);
                FX.Poof(p + Vector3.up * h, new Color(0.35f, 0.3f, 0.28f), 14);
                if (h >= 25f) for (int k = 0; k < 4; k++) FX.Poof(p + Vector3.up * h + Random.insideUnitSphere.Flat() * Mathf.Min(10f, t * 2.5f), new Color(0.55f, 0.45f, 0.38f), 10);
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }

        IEnumerator AirStrike(int n, float pw)
        {
            var rig = Rig;
            var f = rig.Head.forward.Flat(); f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, f);
            var start = rig.transform.position + f * 12f - side * 14f;
            Sfx.Play("power/whoosh", rig.Head.position + Vector3.up * 20f, 1f, 0.5f);
            yield return new WaitForSecondsRealtime(0.8f);
            for (int i = 0; i < n; i++)
            {
                var p = start + side * (28f * i / Mathf.Max(1, n - 1)) + f * Random.Range(-2f, 2f);
                var w = VoxelWorld.Instance; if (w != null) p = w.FeetAt(p + Vector3.up * 4f, rig.transform.position.y, 6);
                Explosion.Detonate(p + Vector3.up * 0.3f, 2.2f * pw, pw);
                yield return new WaitForSecondsRealtime(0.18f);
            }
        }

        IEnumerator Quake(float dur, float pw)
        {
            var rig = Rig;
            float end = Time.unscaledTime + dur;
            Sfx.Play("ambience/thunder", rig.Head.position, 0.9f, 0.35f);
            while (Time.unscaledTime < end)
            {
                foreach (var rb in BodiesNear(rig.transform.position, 30f))
                    rb.AddForce(new Vector3(Random.Range(-1f, 1f), Random.Range(0.2f, 1f), Random.Range(-1f, 1f)) * 2.2f * pw, ForceMode.VelocityChange);
                foreach (var e in RagdollEnemy.All) if (e != null && e.Alive && Random.value < 0.15f) e.Push(Random.insideUnitSphere.Flat() * 60f * pw);
                if (Random.value < 0.3f) FX.Poof(Around(2f, 12f) + Vector3.up * 0.2f, new Color(0.5f, 0.42f, 0.32f), 8);
                if (Random.value < 0.25f) XRInput.Left.Haptic(0.3f, 0.1f);
                yield return new WaitForSecondsRealtime(0.22f);
            }
        }

        IEnumerator Tornado(Vector3 c, float dur, float pw)
        {
            float end = Time.unscaledTime + dur;
            var drift = Random.insideUnitSphere.Flat().normalized;
            float nextSnd = 0f, ang = 0f;
            while (Time.unscaledTime < end)
            {
                c += drift * 1.2f * Time.deltaTime;
                foreach (var rb in BodiesNear(c, 11f * pw))
                {
                    var d = rb.worldCenterOfMass - c; float h = d.y; d.y = 0f;
                    float dist = Mathf.Max(0.5f, d.magnitude);
                    var tang = Vector3.Cross(Vector3.up, d / dist);
                    float k = 1f - Mathf.Clamp01(dist / (11f * pw));
                    rb.AddForce((tang * 22f - d / dist * 9f + Vector3.up * (h < 14f ? 16f : -4f)) * k * pw, ForceMode.Acceleration);
                }
                ang += Time.deltaTime * 400f;
                for (int i = 0; i < 2; i++)
                {
                    float y = Random.Range(0f, 14f);
                    var p = c + Quaternion.Euler(0, ang + i * 180f, 0) * Vector3.forward * (0.6f + y * 0.25f) + Vector3.up * y;
                    FX.Poof(p, new Color(0.6f, 0.6f, 0.62f), 3);
                }
                if (Time.unscaledTime > nextSnd) { nextSnd = Time.unscaledTime + 1.1f; Sfx.Play("power/whoosh", c + Vector3.up * 3f, 0.8f, 0.5f); }
                yield return null;
            }
        }

        IEnumerator BlackHole(Vector3 c, float dur, float pw)
        {
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(orb.GetComponent<Collider>());
            orb.name = "Trou noir";
            orb.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(Color.black);
            orb.transform.position = c;
            float end = Time.unscaledTime + dur;
            while (Time.unscaledTime < end)
            {
                float t = 1f - (end - Time.unscaledTime) / dur;
                orb.transform.localScale = Vector3.one * (0.5f + t * 1.8f * pw) * (1f + Mathf.Sin(Time.time * 20f) * 0.05f);
                foreach (var rb in BodiesNear(c, 22f))
                {
                    var d = c - rb.worldCenterOfMass;
                    float dist = Mathf.Max(0.6f, d.magnitude);
                    rb.AddForce(d / dist * Mathf.Min(40f, 140f * pw / (dist + 2f)), ForceMode.Acceleration);
                    rb.linearVelocity *= 0.995f;
                }
                if (Random.value < 0.5f) FX.Poof(c + Random.onUnitSphere * 3f, new Color(0.4f, 0.2f, 0.6f), 3);
                yield return null;
            }
            Destroy(orb);
            Explosion.Detonate(c, 3f * pw, 2f * pw);
            foreach (var rb in BodiesNear(c, 22f)) rb.AddForce((rb.worldCenterOfMass - c).normalized * 14f * pw, ForceMode.VelocityChange);
        }

        IEnumerator Magnet(float dur, float pw)
        {
            var rig = Rig;
            float end = Time.unscaledTime + dur;
            while (Time.unscaledTime < end)
            {
                var target = rig.Head.position + rig.Head.forward * 1.2f - Vector3.up * 0.3f;
                foreach (var rb in BodiesNear(target, 25f))
                {
                    if (rb.GetComponentInParent<RagdollEnemy>() != null || rb.GetComponent<Animal>() != null) continue;
                    var d = target - rb.worldCenterOfMass;
                    rb.AddForce(d.normalized * Mathf.Min(25f, 8f + d.magnitude) * pw - rb.linearVelocity * 1.5f, ForceMode.Acceleration);
                }
                yield return new WaitForFixedUpdate();
            }
        }

        IEnumerator Levitate(float dur)
        {
            var rig = Rig;
            float end = Time.unscaledTime + dur;
            while (Time.unscaledTime < end)
            {
                foreach (var rb in BodiesNear(rig.transform.position, 25f))
                {
                    float h = rb.worldCenterOfMass.y - rig.transform.position.y;
                    rb.AddForce(-Physics.gravity + Vector3.up * (h < 4f ? 2.5f : -1.5f) - rb.linearVelocity * 0.6f, ForceMode.Acceleration);
                    rb.AddTorque(Random.insideUnitSphere * 0.5f, ForceMode.Acceleration);
                }
                yield return new WaitForFixedUpdate();
            }
        }

        IEnumerator FreezeAnimals(float dur)
        {
            var frozen = new List<Rigidbody>();
            foreach (var a in Animal.All)
            {
                if (a == null) continue;
                var rb = a.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic) { rb.isKinematic = true; frozen.Add(rb); a.enabled = false; }
            }
            yield return new WaitForSecondsRealtime(dur);
            foreach (var rb in frozen) if (rb != null) { rb.isKinematic = false; var a = rb.GetComponent<Animal>(); if (a != null) a.enabled = true; }
        }

        IEnumerator Bouncy(float dur)
        {
            if (_bouncy == null) _bouncy = new PhysicsMaterial("Rebond") { bounciness = 0.92f, bounceCombine = PhysicsMaterialCombine.Maximum, dynamicFriction = 0.2f, staticFriction = 0.2f };
            foreach (var rb in BodiesNear(Rig.transform.position, 35f))
                foreach (var c in rb.GetComponentsInChildren<Collider>())
                    if (c.attachedRigidbody == rb && !c.isTrigger) { _bounced.Add((c, c.sharedMaterial)); c.sharedMaterial = _bouncy; }
            _bounceUntil = Time.unscaledTime + dur;
            foreach (var rb in BodiesNear(Rig.transform.position, 35f)) rb.AddForce(Vector3.up * 4f, ForceMode.VelocityChange);
            yield break;
        }

        IEnumerator Party(float dur)
        {
            var rig = Rig;
            float end = Time.unscaledTime + Mathf.Min(dur, 30f);
            while (Time.unscaledTime < end)
            {
                Firework();
                var p = rig.Head.position + Random.insideUnitSphere * 3f + Vector3.up * 2f;
                FX.BlockBurst(p, Color.HSVToRGB(Random.value, 0.8f, 1f), 14);
                foreach (var e in RagdollEnemy.All)
                    if (e != null && e.Alive && Random.value < 0.25f && (e.transform.position - rig.transform.position).sqrMagnitude < 625f) e.Push(Vector3.up * 110f);
                foreach (var a in Animal.All)
                    if (a != null && Random.value < 0.2f) { var rb = a.GetComponent<Rigidbody>(); if (rb != null && !rb.isKinematic) rb.AddForce(Vector3.up * 3f, ForceMode.VelocityChange); }
                yield return new WaitForSecondsRealtime(0.6f);
            }
        }

        IEnumerator BigPhoto(Viewer v, float seconds)
        {
            var rig = Rig;
            var f = rig.Head.forward.Flat(); f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var root = new GameObject("Photo géante de " + v.Name).transform;
            root.position = rig.Head.position + f * 14f + Vector3.up * 5f;
            root.rotation = Quaternion.LookRotation(f, Vector3.up);
            UI.VRUI.Quad(root, "Cadre", Vector2.zero, new Vector2(5.4f, 6.4f), new Color(1f, 0.2f, 0.45f), -0.2f);
            UI.VRUI.Quad(root, "Fond", Vector2.zero, new Vector2(5.2f, 6.2f), LiveAvatars.Background, -0.1f);
            var ph = UI.VRUI.Quad(root, "Photo", new Vector2(0f, 0.45f), new Vector2(4.6f, 4.6f), Color.white, 0f);
            ph.sharedMaterial = LiveAvatars.Get(v, m => { if (ph != null) ph.sharedMaterial = m; });
            var tm = UI.VRUI.Label(root, v.Name, new Vector2(0f, -2.5f), 0.05f, new Color(1f, 0.85f, 0.3f), TextAnchor.MiddleCenter, 0.1f);
            FX.Sparks(root.position, 60);
            Sfx.Play2D("ui/open", 0.6f, 0.9f);
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
            {
                float k = Mathf.Clamp01((seconds - (end - Time.unscaledTime)) / 0.4f) * Mathf.Clamp01((end - Time.unscaledTime) / 0.5f);
                root.localScale = Vector3.one * Mathf.Max(0.01f, k);
                yield return null;
            }
            Destroy(root.gameObject);
        }
    }
}
