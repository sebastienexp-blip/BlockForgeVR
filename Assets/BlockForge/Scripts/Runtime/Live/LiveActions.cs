using System.Collections;
using System.Collections.Generic;
using BlockForge.Enemies;
using BlockForge.Items;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge.Live
{
    /// <summary>Exécute les actions déclenchées par le live (file d'attente avec débit limité pour ne jamais saturer le Quest).</summary>
    public sealed partial class LiveActions : MonoBehaviour
    {
        public static LiveActions Instance { get; private set; }
        public static bool Paused;
        public static int MaxNpc = 25;
        public static int Done;

        struct Job { public LiveRule Rule; public Viewer Who; public int Count; public string Why; public string Text; }
        static readonly Queue<Job> Jobs = new Queue<Job>();
        static readonly List<GameObject> LiveSpawned = new List<GameObject>();
        float _budget;
        float _gravityUntil, _slowUntil;
        static Vector3 BaseGravity => new Vector3(0f, -9.81f * Settings.Gravity * Cosmos.StarSystem.Here.Gravity, 0f);
        float _baseFixed = 0.02f;

        void Awake() { Instance = this; _baseFixed = Time.fixedDeltaTime; }

        public static void Enqueue(LiveRule r, Viewer who, int count, string why)
        {
            if (Paused && r.act != LiveAct.Remerciement) { LiveFeed.Add(who, "(pause) " + LiveRules.ActNames[(int)r.act], new Color(0.6f, 0.6f, 0.6f)); return; }
            if (Jobs.Count >= Mathf.Clamp(LiveRules.Cfg.maxQueue, 5, 200)) return;   // file pleine : on ignore plutôt que de ramer
            Jobs.Enqueue(new Job { Rule = r, Who = who, Count = count, Why = why, Text = LiveRules.CurrentText });
        }

        /// <summary>Essai depuis la montre (onglet Tests).</summary>
        /// <summary>Déclenché par le monde lui-même (météo d'une planète…) : ni annonce, ni pseudo.</summary>
        public static void Ambient(LiveAct a, int count = 1, float power = 1f, float duration = 15f) => Jobs.Enqueue(new Job { Rule = new LiveRule { act = a, count = count, power = power, duration = duration, announce = false, tag = false }, Who = new Viewer("", "monde", ""), Count = count, Why = "" });

        public static void Test(LiveAct a, string what = "", int count = 1, float power = 1f)
        {
            var r = new LiveRule { act = a, what = what, count = count, power = power, duration = 15f, announce = true, tag = true };
            Jobs.Enqueue(new Job { Rule = r, Who = Viewer.Test, Count = count, Why = "(essai)" });
        }

        void Update()
        {
            float rate = Mathf.Max(1, LiveRules.Cfg.actionsPerSecond);
            _budget = Mathf.Min(rate, _budget + Time.unscaledDeltaTime * rate);
            while (Jobs.Count > 0 && _budget >= 1f)
            {
                _budget -= 1f;
                var j = Jobs.Dequeue();
                try { Run(j); Done++; }
                catch (System.Exception e) { Debug.LogWarning("[Live] Action " + j.Rule.act + " : " + e.Message); }
            }
            // fins d'effets temporaires
            if (_gravityUntil > 0f && Time.unscaledTime > _gravityUntil) { _gravityUntil = 0f; Physics.gravity = BaseGravity; LiveFeed.Add(new Viewer("Live", "live", ""), "gravité normale", new Color(0.6f, 0.8f, 1f)); }
            if (_slowUntil > 0f && Time.unscaledTime > _slowUntil) { _slowUntil = 0f; Time.timeScale = 1f; Time.fixedDeltaTime = _baseFixed; }
            LiveSpawned.RemoveAll(g => g == null);
            TickEffects();
        }

        // ───────────── outils ─────────────
        static VRRig Rig => VRRig.Instance;

        static Vector3 Around(float rmin, float rmax)
        {
            var rig = Rig;
            var c = rig != null ? rig.transform.position : Vector3.zero;
            var f = rig != null ? rig.Head.forward : Vector3.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            // de préférence devant le joueur (champ de vision = ce que voient les spectateurs)
            float ang = Random.Range(-70f, 70f);
            var p = c + Quaternion.Euler(0f, ang, 0f) * f * Random.Range(rmin, rmax);
            var w = VoxelWorld.Instance;
            return w != null ? w.FeetAt(p + Vector3.up * 2f, c.y, 3) : p;
        }

        static Vector3 Front(float dist)
        {
            var rig = Rig;
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var p = rig.transform.position + f * dist;
            var w = VoxelWorld.Instance;
            return w != null ? w.FeetAt(p + Vector3.up * 2f, rig.transform.position.y, 3) : p;
        }

        static float YawToPlayer(Vector3 from)
        {
            var d = Rig.transform.position - from; d.y = 0f;
            return d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d).eulerAngles.y : 0f;
        }

        static void Track(GameObject go, Viewer who, bool tag, Color c, string prefix = "")
        {
            if (go == null) return;
            LiveSpawned.Add(go);
            // limite d'êtres apparus via le live : les plus anciens disparaissent
            int npc = 0;
            for (int i = LiveSpawned.Count - 1; i >= 0; i--)
            {
                var g = LiveSpawned[i];
                if (g == null || (g.GetComponent<RagdollEnemy>() == null && g.GetComponent<Animal>() == null)) continue;
                if (++npc > MaxNpc) { FX.Poof(g.transform.position + Vector3.up, Color.white, 10); Destroy(g); }
            }
            if (tag && LiveFeed.Tags && !string.IsNullOrEmpty(who.Name)) LiveTag.Attach(go, who, prefix + who.Name, c);
        }

        static string Pick(string[] options, string what)
        {
            if (!string.IsNullOrEmpty(what)) return what;
            return options[Random.Range(0, options.Length)];
        }

        // Catalogues utilisés par l'éditeur et par les actions
        public static string[] NpcNames()
        {
            var l = new List<string>();
            foreach (var c in CharacterSpec.All) l.Add(c.Name);
            foreach (var c in CharacterSpec.Extras) l.Add(c.Name);
            return l.ToArray();
        }
        public static string[] AnimalNames() { var l = new List<string>(); foreach (var s in Species.All) l.Add(s.Name); return l.ToArray(); }
        public static string[] ItemNames(bool weaponsOnly)
        {
            var l = new List<string>();
            for (int i = 0; i < (int)ItemKind.Count; i++)
            {
                var k = (ItemKind)i;
                var b = ItemFactory.BaseOf(k);
                bool food = (b >= ItemKind.Apple && b <= ItemKind.Bread) || b == ItemKind.Watermelon || b == ItemKind.Pumpkin;
                bool weapon = !food && b != ItemKind.Crate && b != ItemKind.Barrel && b != ItemKind.Lantern && b != ItemKind.Chair && b != ItemKind.Ball && b != ItemKind.Torch && b != ItemKind.Tnt;
                if (weaponsOnly && !weapon) continue;
                l.Add(new Entry(EntryType.Item, i).Name);
            }
            return l.ToArray();
        }
        public static readonly string[] BuildBlocks = { "Pierre", "Bois", "Briques", "Verre", "Or", "Diamant", "Obsidienne", "Laine", "TNT" };

        static Block BlockFor(string what)
        {
            switch (LiveRules.Norm(what))
            {
                case "bois": return Block.Planks;
                case "briques": return Block.Brick;
                case "verre": return Blocks.Find("Verre");
                case "or": return Block.Gold;
                case "diamant": return Blocks.Find("Bloc de diamant");
                case "obsidienne": return Block.Obsidian;
                case "laine": return (Block)((int)Block.WoolRed + Random.Range(0, 5));
                case "tnt": return Block.Tnt;
                case "pierre": return Block.Cobble;
                default:
                    var all = new[] { Block.Cobble, Block.Planks, Block.Brick, Block.Gold, Block.Iron, Block.Stone, Block.Log, Block.Sand };
                    return all[Random.Range(0, all.Length)];
            }
        }

        static CharacterSpec FindNpc(string what)
        {
            var key = LiveRules.Norm(what);
            CharacterSpec best = null;
            foreach (var list in new[] { CharacterSpec.All, CharacterSpec.Extras })
                foreach (var c in list)
                {
                    var n = LiveRules.Norm(c.Name);
                    if (n == key) return c;
                    if (best == null && key.Length > 0 && n.Contains(key)) best = c;
                }
            if (best != null) return best;
            var all = new List<CharacterSpec>(CharacterSpec.All);
            return all[Random.Range(0, all.Count)];
        }

        static Species FindAnimal(string what)
        {
            var key = LiveRules.Norm(what);
            Species best = null;
            foreach (var s in Species.All)
            {
                var n = LiveRules.Norm(s.Name);
                if (n == key) return s;
                if (best == null && key.Length > 0 && n.Contains(key)) best = s;
            }
            return best ?? Species.All[Random.Range(0, Species.All.Count)];
        }

        static ItemKind FindItem(string what, bool weapons)
        {
            var names = ItemNames(weapons);
            var key = LiveRules.Norm(what);
            for (int i = 0; i < (int)ItemKind.Count; i++)
            {
                var n = LiveRules.Norm(new Entry(EntryType.Item, i).Name);
                if (key.Length > 0 && (n == key || n.Contains(key))) return (ItemKind)i;
            }
            var pick = names[Random.Range(0, names.Length)];
            for (int i = 0; i < (int)ItemKind.Count; i++) if (new Entry(EntryType.Item, i).Name == pick) return (ItemKind)i;
            return ItemKind.Sword;
        }

        // ───────────── exécution ─────────────
        void Run(Job j)
        {
            var r = j.Rule;
            var rig = Rig;
            if (rig == null) return;
            int n = Mathf.Clamp(j.Count, 1, 60);
            float pw = Mathf.Clamp(r.power, 0.2f, 5f) * (LiveRules.Cfg.calm ? 0.6f : 1f);
            LiveStats.Action(j.Who, r.act);
            var who = j.Who;
            Color tc = new Color(1f, 0.85f, 0.3f);
            var ann = LiveRules.ActNames[(int)r.act] + (n > 1 && LiveRules.UsesCount(r.act) ? " x" + n : "");
            if (r.announce && r.act != LiveAct.Remerciement)
                LiveFeed.Alert(who, who.Name, ann + (string.IsNullOrEmpty(j.Why) ? "" : "  " + j.Why), new Color(1f, 0.85f, 0.3f));
            if (LiveRules.Cfg.showActions) LiveFeed.Add(who, "→ " + ann, new Color(0.55f, 1f, 0.55f));
            LiveLink.Log(who.Name + " : " + ann);

            // Dans l'espace il n'y a pas de sol : les créatures envoyées deviennent des vaisseaux à leur nom
            if (EnvironmentController.Space > 0.6f && !Cosmos.Station.Inside(rig.transform.position + Vector3.up * 0.4f) && !Cosmos.StarSystem.Here.Airless && LiveRules.CatOf(r.act) == LiveCat.Creatures && r.act != LiveAct.Familier && r.act != LiveAct.RaidPirates && PlanetView.TrueY(rig.transform.position) > PlanetView.Base + 200f)
            { Cosmos.Pirate.Raid(Mathf.Clamp(1 + n / 5, 1, 4), who.Name); return; }

            switch (r.act)
            {
                case LiveAct.Zombie:
                case LiveAct.Horde:
                    for (int i = 0; i < n; i++)
                    {
                        var p = r.act == LiveAct.Horde ? Around(9f, 15f) : Around(LiveRules.Cfg.spawnMin, LiveRules.Cfg.spawnMax);
                        var z = RagdollEnemy.Spawn(EnemyKind.Zombie, p, YawToPlayer(p));
                        FX.Poof(p + Vector3.up, new Color(0.4f, 0.5f, 0.35f), 12);
                        Track(z != null ? z.gameObject : null, who, r.tag, tc);
                    }
                    Sfx.Play(Sfx.Pop, rig.transform.position, 0.4f, 0.8f);
                    break;
                case LiveAct.Boss:
                    for (int i = 0; i < Mathf.Min(n, 4); i++)
                    {
                        var p = Around(8f, 12f);
                        // colosse aux runes de couleur : frappe au sol, salves à renvoyer d'un coup de main, serviteurs
                        var gd = Cosmos.Guardian.Wake(p, Quaternion.Euler(0f, YawToPlayer(p), 0f) * Vector3.forward, Color.HSVToRGB(Random.value, 0.65f, 1f), p, 800f * pw, true); var b = gd.Body;
                        if (b != null) { Track(b.gameObject, who, r.tag, new Color(1f, 0.3f, 0.25f), "BOSS "); }
                        Explosion.Detonate(p + Vector3.up * 0.2f, 0.01f, 0.05f);
                        WeatherSystem.Flash(p);
                    }
                    break;
                case LiveAct.Pnj:
                case LiveAct.Allie:
                    for (int i = 0; i < n; i++)
                    {
                        var spec = FindNpc(r.what);
                        if (r.act == LiveAct.Allie) { spec = spec.Clone(); spec.Faction = Faction.Ally; spec.FollowPlayer = true; }
                        var p = Around(LiveRules.Cfg.spawnMin, LiveRules.Cfg.spawnMax);
                        var e = RagdollEnemy.SpawnCharacter(spec, p, YawToPlayer(p));
                        FX.Poof(p + Vector3.up, Color.white, 20);
                        Track(e != null ? e.gameObject : null, who, r.tag, r.act == LiveAct.Allie ? new Color(0.5f, 0.9f, 1f) : tc);
                    }
                    Sfx.Play(Sfx.Pop, rig.transform.position, 0.5f, 1f);
                    break;
                case LiveAct.Animal:
                    for (int i = 0; i < n; i++)
                    {
                        var sp = FindAnimal(r.what);
                        var p = Around(LiveRules.Cfg.spawnMin, LiveRules.Cfg.spawnMax) + (sp.Habitat == Habitat.Air ? Vector3.up * 2f : Vector3.zero);
                        var a = Animal.Spawn(sp, p);
                        FX.Poof(p + Vector3.up * 0.5f, Color.white, 14);
                        Track(a != null ? a.gameObject : null, who, r.tag, tc);
                    }
                    break;
                case LiveAct.Arme:
                {
                    var k = FindItem(r.what, true);
                    var p = rig.Head.position + rig.Head.forward * 0.6f;
                    var go = ItemFactory.Spawn(k, p, Quaternion.LookRotation(rig.Head.forward));
                    FX.Poof(p, new Color(1f, 0.9f, 0.5f), 12);
                    Sfx.Play(Sfx.Pop, p, 0.6f, 1.2f);
                    if (go != null) LiveSpawned.Add(go);
                    break;
                }
                case LiveAct.PluieArmes:
                case LiveAct.Objet:
                    StartCoroutine(Rain(n, () =>
                    {
                        var k = FindItem(r.what, r.act == LiveAct.PluieArmes);
                        var p = rig.transform.position + Random.insideUnitSphere.Flat() * 4f + Vector3.up * Random.Range(8f, 14f);
                        var go = ItemFactory.Spawn(k, p, Random.rotation);
                        if (go != null) LiveSpawned.Add(go);
                    }, 0.12f));
                    break;
                case LiveAct.Explosion:
                    for (int i = 0; i < Mathf.Min(n, 8); i++)
                    {
                        var p = Around(Mathf.Max(5f, 3f * pw), Mathf.Max(9f, 5f * pw));
                        Explosion.Detonate(p + Vector3.up * 0.5f, 2.2f * pw, pw);
                    }
                    break;
                case LiveAct.Meteores:
                    StartCoroutine(Rain(n, () => Meteor.Launch(Around(5f, 22f), pw), 0.35f));
                    break;
                case LiveAct.Foudre:
                    StartCoroutine(Rain(n, () => Lightning(pw), 0.45f));
                    break;
                case LiveAct.PluieTnt:
                    StartCoroutine(Rain(n, () =>
                    {
                        var p = Around(4f, 12f) + Vector3.up * Random.Range(12f, 18f);
                        var go = ItemFactory.Spawn(ItemKind.Tnt, p, Random.rotation);
                        var tnt = go != null ? go.GetComponent<TntItem>() : null;
                        if (tnt != null) tnt.Prime(Random.Range(2.5f, 4f));
                    }, 0.25f));
                    break;
                case LiveAct.PluieBlocs:
                    StartCoroutine(Rain(n, () =>
                    {
                        var p = rig.transform.position + Random.insideUnitSphere.Flat() * 7f + Vector3.up * Random.Range(12f, 20f);
                        FallingStructure.Spawn(new List<Vector3Int> { Vector3Int.zero }, new List<Block> { BlockFor(r.what) }, Vector3.down * 4f, Random.insideUnitSphere * 2f, p, Random.rotation);
                    }, 0.15f));
                    break;
                case LiveAct.Meteo:
                {
                    int idx = System.Array.FindIndex(WeatherSystem.Names, s => LiveRules.Norm(s) == LiveRules.Norm(r.what));
                    if (idx < 0) idx = Random.Range(0, WeatherSystem.Names.Length);
                    Settings.Weather = idx; Settings.Notify();
                    break;
                }
                case LiveAct.Nuit: Settings.TimeOfDay = 23f; Settings.Notify(); break;
                case LiveAct.Jour: Settings.TimeOfDay = 12f; Settings.Notify(); break;
                case LiveAct.GraviteLune:
                    Physics.gravity = BaseGravity * 0.17f;
                    _gravityUntil = Mathf.Max(_gravityUntil, Time.unscaledTime) + Mathf.Clamp(r.duration, 3f, 180f);
                    foreach (var rb in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (!rb.isKinematic) rb.AddForce(Vector3.up * 1.5f, ForceMode.VelocityChange);
                    break;
                case LiveAct.Ralenti:
                    Time.timeScale = 0.35f; Time.fixedDeltaTime = _baseFixed * 0.35f;
                    _slowUntil = Mathf.Max(_slowUntil, Time.unscaledTime) + Mathf.Clamp(r.duration, 2f, 60f);
                    break;
                case LiveAct.Propulsion:
                {
                    var h = Random.insideUnitCircle * 3f;
                    rig.Launch(new Vector3(h.x, 9f * Mathf.Sqrt(pw), h.y));
                    Sfx.Play("power/whoosh", rig.Head.position, 0.8f, 1f);
                    break;
                }
                case LiveAct.Soin: rig.HealBy(40f * pw); FX.Poof(rig.Head.position - Vector3.up * 0.5f, new Color(0.4f, 1f, 0.5f), 20); break;
                case LiveAct.Degats: rig.Damage(8f * pw); break;
                case LiveAct.Tour: BuildTower(BlockFor(r.what), Mathf.RoundToInt(6 + 4 * pw)); break;
                case LiveAct.Mur: BuildWall(BlockFor(r.what), Mathf.RoundToInt(5 + 2 * pw), Mathf.RoundToInt(3 + pw)); break;
                case LiveAct.Cage: BuildCage(string.IsNullOrEmpty(r.what) ? Blocks.Find("Verre") : BlockFor(r.what)); break;
                case LiveAct.FeuArtifice: StartCoroutine(Rain(n, Firework, 0.4f)); break;
                case LiveAct.Remerciement:
                    LiveFeed.Alert(who, "Merci " + who.Name + " !", j.Why, new Color(1f, 0.6f, 0.8f));
                    break;
                case LiveAct.ToutSupprimer:
                    foreach (var g in LiveSpawned) if (g != null) { FX.Poof(g.transform.position + Vector3.up, Color.white, 6); Destroy(g); }
                    LiveSpawned.Clear();
                    Sandbox.Instance?.ClearSpawned();
                    break;
                case LiveAct.TousAuSol:
                    foreach (var e in RagdollEnemy.All.ToArray())
                    {
                        if (e == null || !e.Alive) continue;
                        if ((e.transform.position - rig.transform.position).sqrMagnitude > 900f) continue;
                        e.Push((Random.insideUnitSphere.Flat() * 120f + Vector3.up * 220f) * pw);
                    }
                    foreach (var a in Animal.All) if (a != null) { var rb = a.GetComponent<Rigidbody>(); if (rb != null) rb.AddForce((Vector3.up * 5f + Random.insideUnitSphere * 2f) * pw, ForceMode.VelocityChange); }
                    Sfx.Play("power/whoosh", rig.Head.position, 0.8f, 0.7f);
                    break;
                case LiveAct.Teleportation:
                {
                    var p = Around(20f, 45f);
                    FX.Poof(rig.Head.position, new Color(0.7f, 0.4f, 1f), 30);
                    rig.TeleportTo(p + Vector3.up * 0.1f);
                    FX.Poof(p + Vector3.up, new Color(0.7f, 0.4f, 1f), 30);
                    break;
                }
                default: RunMore(j, r, who, n, pw); break;
            }
        }

        static IEnumerator Rain(int n, System.Action one, float every)
        {
            for (int i = 0; i < n; i++)
            {
                one();
                yield return new WaitForSecondsRealtime(every * Random.Range(0.6f, 1.4f));
            }
        }

        static void Lightning(float pw)
        {
            var rig = Rig;
            // de préférence sur un ennemi proche, sinon au sol devant
            Vector3 p = Around(6f, 16f);
            foreach (var e in RagdollEnemy.All)
                if (e != null && e.Alive && e.IsHostile && (e.transform.position - rig.transform.position).sqrMagnitude < 400f && Random.value < 0.6f) { p = e.HeadPosition - Vector3.up * 1.6f; break; }
            Bolt.Strike(p, pw);
        }

        static void Firework()
        {
            var rig = Rig;
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var p = rig.transform.position + Quaternion.Euler(0, Random.Range(-50f, 50f), 0) * f * Random.Range(12f, 25f) + Vector3.up * Random.Range(10f, 18f);
            var c = Color.HSVToRGB(Random.value, 0.8f, 1f);
            FX.Firework(p, c, 1f);
            Sfx.Play("combat/explosion", p, 0.35f, Random.Range(1.4f, 1.8f));
        }

        static void BuildTower(Block b, int h)
        {
            var w = VoxelWorld.Instance; if (w == null) return;
            var p = VoxelWorld.ToBlock(Front(4f));
            for (int y = 0; y < Mathf.Min(h, 30); y++)
                for (int dx = 0; dx < 2; dx++) for (int dz = 0; dz < 2; dz++)
                {
                    var q = new Vector3Int(p.x + dx, p.y + y, p.z + dz);
                    if (VoxelWorld.InBounds(q.x, q.y, q.z) && !w.IsProtected(q)) w.Set(q, b);
                }
            FX.Poof(VoxelWorld.Center(p) + Vector3.up, Color.white, 20);
        }

        static void BuildWall(Block b, int width, int height)
        {
            var w = VoxelWorld.Instance; var rig = Rig; if (w == null) return;
            var f = rig.Head.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, f);
            var c = Front(3.5f);
            for (int i = -width / 2; i <= width / 2; i++)
                for (int y = 0; y < height; y++)
                {
                    var q = VoxelWorld.ToBlock(c + side * i + Vector3.up * (y + 0.5f));
                    if (VoxelWorld.InBounds(q.x, q.y, q.z) && !w.IsProtected(q) && w.Get(q) == Block.Air) w.Set(q, b);
                }
        }

        static void BuildCage(Block b)
        {
            var w = VoxelWorld.Instance; var rig = Rig; if (w == null) return;
            var c = VoxelWorld.ToBlock(rig.transform.position + Vector3.up * 0.1f);
            for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                    for (int dy = 0; dy <= 3; dy++)
                    {
                        bool shell = Mathf.Abs(dx) == 2 || Mathf.Abs(dz) == 2 || dy == 3;
                        if (!shell) continue;
                        var q = new Vector3Int(c.x + dx, c.y + dy, c.z + dz);
                        if (VoxelWorld.InBounds(q.x, q.y, q.z) && !w.IsProtected(q) && w.Get(q) == Block.Air) w.Set(q, b);
                    }
        }
    }

    static class VecExt
    {
        public static Vector3 Flat(this Vector3 v) { v.y = 0f; return v; }
    }

    /// <summary>Météore enflammé : tombe du ciel en biais, laisse une traînée et explose à l'impact.</summary>
    public sealed class Meteor : MonoBehaviour
    {
        float _pw; bool _done;

        public static void Launch(Vector3 target, float power)
        {
            var dir = (Vector3.down * 2.5f + Random.insideUnitSphere.Flat().normalized).normalized;
            var start = target - dir * 70f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Météore";
            go.transform.position = start;
            go.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1.4f, Mathf.Clamp01(power / 3f));
            go.GetComponent<Renderer>().sharedMaterial = Mats.Unlit(new Color(1f, 0.45f, 0.1f));
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 50f; rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = dir * 38f;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.8f; tr.startWidth = go.transform.localScale.x * 0.9f; tr.endWidth = 0f;
            tr.sharedMaterial = Mats.Unlit(new Color(1f, 0.55f, 0.15f));
            tr.startColor = new Color(1f, 0.8f, 0.3f); tr.endColor = new Color(0.4f, 0.4f, 0.4f, 0f);
            var m = go.AddComponent<Meteor>(); m._pw = power;
            Destroy(go, 8f);
            Sfx.Play("power/whoosh", target, 0.7f, 0.6f);
        }

        void OnCollisionEnter(Collision c)
        {
            if (_done) return;
            _done = true;
            Explosion.Detonate(transform.position, 2.4f * _pw, _pw);
            Destroy(gameObject);
        }
    }

    /// <summary>Éclair : trait lumineux brisé du ciel au sol, flash, tonnerre, petite explosion qui projette.</summary>
    public sealed class Bolt : MonoBehaviour
    {
        public static void Strike(Vector3 ground, float pw)
        {
            var go = new GameObject("Éclair");
            var lr = go.AddComponent<LineRenderer>();
            int seg = 14;
            lr.positionCount = seg;
            var top = ground + Vector3.up * 45f + Random.insideUnitSphere.Flat() * 6f;
            for (int i = 0; i < seg; i++)
            {
                float k = i / (float)(seg - 1);
                var p = Vector3.Lerp(top, ground, k);
                if (i > 0 && i < seg - 1) p += Random.insideUnitSphere * 2.2f * (1f - k * 0.6f);
                lr.SetPosition(i, p);
            }
            lr.startWidth = 0.35f; lr.endWidth = 0.12f;
            lr.sharedMaterial = Mats.Unlit(new Color(0.85f, 0.9f, 1f));
            go.AddComponent<Bolt>();
            Destroy(go, 0.25f);
            WeatherSystem.Flash(ground);
            Sfx.Play("ambience/thunder", ground, 1f, Random.Range(0.95f, 1.1f));
            Explosion.Detonate(ground + Vector3.up * 0.3f, 1.6f * pw, 0.6f * pw);
            FX.Sparks(ground + Vector3.up * 0.2f, 30);
        }

        void Update() { var lr = GetComponent<LineRenderer>(); lr.enabled = Random.value > 0.3f; }
    }
}
