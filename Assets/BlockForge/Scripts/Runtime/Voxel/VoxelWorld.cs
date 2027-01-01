using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Monde en cubes de 1 m : génération (collines, déserts, montagnes enneigées, grottes, minerais, arbres),
    /// modification (casser / poser), dégâts progressifs (fissures), explosions et sauvegarde.
    /// </summary>
    public sealed partial class VoxelWorld : MonoBehaviour
    {
        public const int ChunkSize = 16;
        public const int Height = 64;
        public const int ChunksX = 8, ChunksZ = 8;
        public const int SizeX = ChunkSize * ChunksX, SizeZ = ChunkSize * ChunksZ;

        public static VoxelWorld Instance { get; private set; }

        public int Seed { get; private set; }
        public event Action<Vector3Int, Block> BlockBroken;

        byte[] _blocks; readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
        byte[] _prot;            // blocs d'origine protégés (arène indestructible)
        Chunk[,] _chunks;
        /// <summary>Durée moyenne de la reconstruction d'un morceau de monde (ms), pour les contrôles.</summary>
        public static float RebuildMs { get; private set; }

        /// <summary>Map chargée : 0 monde ouvert, 1 arène romaine, 2 tour du ciel.</summary>
        public int CurrentMap { get; private set; }
        /// <summary>Cartes faites d'un modèle 3D importé (salon, Manhattan) : pas de terrain en blocs.</summary>
        public bool IsModelMap => CurrentMap == 4;
        /// <summary>Le salon : une vraie maison au milieu de la campagne.</summary>
        public const int HouseMap = 3;
        public bool IsHouse => CurrentMap == HouseMap;
        public const int SandboxMap = 5;
        public static event Action WorldReady;

        /// <summary>Bloc indestructible (arène romaine avec l'option activée).</summary>
        public bool IsProtected(Vector3Int p) => CurrentMap == 1 && Settings.ArenaIndestructible && InBounds(p.x, p.y, p.z) && _prot[Idx(p.x, p.y, p.z)] != 0;

        /// <summary>Après génération : tout ce qui existe devient protégé.</summary>
        void ProtectAll() { for (int i = 0; i < _blocks.Length; i++) _prot[i] = (byte)(_blocks[i] != 0 && _blocks[i] != (byte)Block.Water ? 1 : 0); }
        Material _mat;
        bool _changedSinceSave;

        // Fissures (dégâts partiels)
        sealed class Crack { public float Damage; public float Last; public GameObject Go; public Material Mat; }
        readonly Dictionary<Vector3Int, Crack> _cracks = new Dictionary<Vector3Int, Crack>();
        readonly List<Vector3Int> _tmpKeys = new List<Vector3Int>();
        readonly List<(Vector3Int pos, float time)> _pendingTnt = new List<(Vector3Int, float)>();

        static string SavePath => Path.Combine(Application.persistentDataPath, "world.bfw");

        public static VoxelWorld Create()
        {
            var go = new GameObject("VoxelWorld");
            var w = go.AddComponent<VoxelWorld>();
            Instance = w;
            w._mat = Settings.AmbientOcclusion ? Mats.VoxelTerrain(TextureAtlas.Build()) : Mats.Voxel(TextureAtlas.Build());
            w._blocks = new byte[SizeX * Height * SizeZ];
            w._prot = new byte[SizeX * Height * SizeZ];
            w._chunks = new Chunk[ChunksX, ChunksZ];
            for (int cx = 0; cx < ChunksX; cx++)
                for (int cz = 0; cz < ChunksZ; cz++)
                {
                    var cgo = new GameObject("Chunk_" + cx + "_" + cz);
                    cgo.layer = Layers.World;
                    cgo.transform.SetParent(go.transform, false);
                    cgo.transform.localPosition = new Vector3(cx * ChunkSize, 0, cz * ChunkSize);
                    cgo.isStatic = true;
                    var ch = cgo.AddComponent<Chunk>();
                    ch.Init(cx, cz, w._mat);
                    w._chunks[cx, cz] = ch;
                }
            if (!w.Load()) w.Generate(UnityEngine.Random.Range(1, 999999));
            w.RebuildAll();
            WorldReady?.Invoke();
            return w;
        }

        // ───────────────────────── Accès ─────────────────────────
        static int Idx(int x, int y, int z) => (y * SizeZ + z) * SizeX + x;
        public static bool InBounds(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < SizeX && y < Height && z < SizeZ;

        /// <summary>Tableau brut des blocs (lecture seule : calcul de la lumière).</summary>
        internal byte[] Raw => _blocks;

        public Block Get(int x, int y, int z) => InBounds(x, y, z) ? (Block)_blocks[Idx(x, y, z)] : Block.Air;
        public Block Get(Vector3Int p) => Get(p.x, p.y, p.z);
        public bool IsSolid(Vector3Int p) => Blocks.Solid(Get(p));
        public bool IsWater(Vector3 world) => Get(ToBlock(world)) == Block.Water;
        public const int SeaLevel = 18;

        public static Vector3Int ToBlock(Vector3 world) => new Vector3Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y), Mathf.FloorToInt(world.z));
        public static Vector3 Center(Vector3Int p) => new Vector3(p.x + 0.5f, p.y + 0.5f, p.z + 0.5f);

        public bool Set(Vector3Int p, Block b) => Set(p.x, p.y, p.z, b);

        /// <summary>Écriture directe pendant la génération (sans reconstruction ni statistiques).</summary>
        public void SetRaw(int x, int y, int z, Block b) { if (InBounds(x, y, z)) _blocks[Idx(x, y, z)] = (byte)b; }

        public bool HasVillage { get; private set; }
        public Vector3Int VillageCenter { get; private set; }

        public bool Set(int x, int y, int z, Block b)
        {
            if (!InBounds(x, y, z)) return false;
            int i = Idx(x, y, z);
            if (_blocks[i] == (byte)b) return false;
            int light = BlockLight.Changed(i, _blocks[i], (byte)b);
            _blocks[i] = (byte)b;
            _prot[i] = 0;
            _changedSinceSave = true;
            int cx = x / ChunkSize, cz = z / ChunkSize;
            MarkDirty(cx, cz);
            int lx = x % ChunkSize, lz = z % ChunkSize;
            if (lx == 0) MarkDirty(cx - 1, cz);
            if (lx == ChunkSize - 1) MarkDirty(cx + 1, cz);
            if (lz == 0) MarkDirty(cx, cz - 1);
            if (lz == ChunkSize - 1) MarkDirty(cx, cz + 1);
            if (light > 0) for (int a = (x - light) / ChunkSize; a <= (x + light) / ChunkSize; a++) for (int c = (z - light) / ChunkSize; c <= (z + light) / ChunkSize; c++) MarkDirty(a, c);   // une lampe éclaire aussi les morceaux voisins
            var key = new Vector3Int(x, y, z);
            if (_cracks.TryGetValue(key, out var cr)) { Destroy(cr.Go); _cracks.Remove(key); }
            return true;
        }

        void MarkDirty(int cx, int cz)
        {
            if (cx < 0 || cz < 0 || cx >= ChunksX || cz >= ChunksZ) return;
            _chunks[cx, cz].Dirty = true;
        }

        void RebuildAll()
        {
            BlockLight.Reset();
            foreach (var c in _chunks) c.Rebuild(this);
        }

        /// <summary>Hauteur du premier bloc d'air au-dessus du sol en (x, z).</summary>
        public int SurfaceY(int x, int z)
        {
            for (int y = Height - 1; y >= 0; y--) if (Blocks.Solid(Get(x, y, z))) return y + 1;
            return 1;
        }

        /// <summary>
        /// Hauteur où poser les pieds d'une créature dans la colonne (x, z) : un sol plein (pas du feuillage) avec
        /// assez de place au-dessus (headroom blocs d'air), le plus proche de la hauteur souhaitée refY.
        /// Évite qu'elle apparaisse sur la cime d'un arbre ou dans le ciel et se tue en tombant.
        /// </summary>
        public float GroundNear(int x, int z, float refY, int headroom = 2)
        {
            x = Mathf.Clamp(x, 0, SizeX - 1); z = Mathf.Clamp(z, 0, SizeZ - 1);
            float best = SurfaceY(x, z); float bestD = float.MaxValue;
            for (int y = 1; y < Height - headroom; y++)
            {
                var below = Get(x, y - 1, z);
                if (!Blocks.Solid(below) || Blocks.IsLeaves(below)) continue;
                bool free = true;
                for (int k = 0; k < headroom; k++) if (Blocks.Solid(Get(x, y + k, z))) { free = false; break; }
                if (!free) continue;
                float d = Mathf.Abs(y - refY);
                if (d < bestD) { bestD = d; best = y; }
            }
            return best;
        }

        /// <summary>Position des pieds au sol, au centre de la colonne qui contient p.</summary>
        public Vector3 FeetAt(Vector3 p, float refY, int headroom = 2)
        {
            // hors de la zone en blocs (paysage lointain, station, autre endroit de la planète) : on cherche le vrai sol sous le point
            if (PlanetView.FlatOut(p) > 0.5f || refY > Height + 8f) { if (Physics.Raycast(new Vector3(p.x, refY + 2.2f, p.z), Vector3.down, out var gh, 14f, Layers.WorldMask, QueryTriggerInteraction.Ignore) || Physics.Raycast(new Vector3(p.x, refY + 30f, p.z), Vector3.down, out gh, 120f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) return gh.point + Vector3.up * 0.02f; if (PlanetView.FlatOut(p) > 0.5f) return new Vector3(p.x, refY, p.z); }
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 1, SizeX - 2), z = Mathf.Clamp(Mathf.FloorToInt(p.z), 1, SizeZ - 2);
            return new Vector3(x + 0.5f, GroundNear(x, z, refY, headroom) + 0.02f, z + 0.5f);
        }

        /// <summary>Direction dans laquelle le joueur regarde en apparaissant.</summary>
        public Vector3 SpawnForward => CurrentMap == 1 ? Vector3.right : Vector3.forward;

        public Vector3 SpawnPoint()
        {
            int x = SizeX / 2, z = SizeZ / 2;
            if (CurrentMap == 1) x = SizeX / 2 - 18;      // dans l'arène, près de la grande porte, face au centre
            if (CurrentMap == 2) z = SizeZ / 2 - 9;       // au pied de la tour
            if (CurrentMap == CityBuilder.Map) return CityBuilder.SpawnPoint(this);
            if (CurrentMap == PlanetMap) { if (_planetSpawn == Vector3.zero) _planetSpawn = new Vector3(x + 0.5f, 0, z + 0.5f); int px = Mathf.FloorToInt(_planetSpawn.x), pz = Mathf.FloorToInt(_planetSpawn.z); return new Vector3(px + 0.5f, GroundNear(px, pz, _planetSpawn.y > 1f ? _planetSpawn.y : 999f) + 0.05f, pz + 0.5f); }
            if (CurrentMap == SandboxMap) { x = SizeX / 2; z = SizeZ / 2 - 8; }
            else if (CurrentMap == IslandMap) { x = SizeX / 2 + 3; z = SizeZ / 2 - 30; }
            else if (IsModelMap || IsHouse) return WorldModel.SpawnPoint(this);  // dans le salon / dans la ville
            // jamais dans un lac : le sol sec le plus proche
            for (int r = 0; r < 44; r++) for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++)
            {
                if (Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) != r) continue; int qx = x + a, qz = z + b; if (qx < 4 || qz < 4 || qx >= SizeX - 4 || qz >= SizeZ - 4) continue; int y = SurfaceY(qx, qz);
                if (Get(qx, y, qz) != Block.Water && Get(qx, y - 1, qz) != Block.Water) return new Vector3(qx + 0.5f, y + 0.05f, qz + 0.5f);
            }
            return new Vector3(x + 0.5f, SurfaceY(x, z) + 0.05f, z + 0.5f);
        }

        // ───────────────────────── Lancer de rayon (DDA) ─────────────────────────
        public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out Vector3Int hit, out Vector3Int normal)
        {
            hit = default; normal = default;
            dir.Normalize();
            var p = ToBlock(origin);
            int stepX = dir.x > 0 ? 1 : -1, stepY = dir.y > 0 ? 1 : -1, stepZ = dir.z > 0 ? 1 : -1;
            float tDeltaX = Mathf.Abs(1f / (Mathf.Abs(dir.x) < 1e-6f ? 1e-6f : dir.x));
            float tDeltaY = Mathf.Abs(1f / (Mathf.Abs(dir.y) < 1e-6f ? 1e-6f : dir.y));
            float tDeltaZ = Mathf.Abs(1f / (Mathf.Abs(dir.z) < 1e-6f ? 1e-6f : dir.z));
            float tMaxX = ((stepX > 0 ? (p.x + 1 - origin.x) : (origin.x - p.x))) * tDeltaX;
            float tMaxY = ((stepY > 0 ? (p.y + 1 - origin.y) : (origin.y - p.y))) * tDeltaY;
            float tMaxZ = ((stepZ > 0 ? (p.z + 1 - origin.z) : (origin.z - p.z))) * tDeltaZ;
            var n = Vector3Int.zero;
            float t = 0f;
            for (int i = 0; i < 256 && t <= maxDist; i++)
            {
                if (Blocks.Solid(Get(p))) { hit = p; normal = n; return true; }
                if (tMaxX < tMaxY && tMaxX < tMaxZ) { p.x += stepX; t = tMaxX; tMaxX += tDeltaX; n = new Vector3Int(-stepX, 0, 0); }
                else if (tMaxY < tMaxZ) { p.y += stepY; t = tMaxY; tMaxY += tDeltaY; n = new Vector3Int(0, -stepY, 0); }
                else { p.z += stepZ; t = tMaxZ; tMaxZ += tDeltaZ; n = new Vector3Int(0, 0, -stepZ); }
            }
            return false;
        }

        // ───────────────────────── Dégâts / casse ─────────────────────────
        /// <summary>Ajoute des dégâts de minage à un bloc. Renvoie vrai s'il casse.</summary>
        public bool Damage(Vector3Int p, float amount)
        {
            var b = Get(p);
            if (!Blocks.Solid(b) || amount <= 0f) return false;
            var info = Blocks.Get(b);
            if (float.IsInfinity(info.Hardness) || IsProtected(p)) { FX.Sparks(Center(p), 4); return false; }
            if (b == Block.Tnt) { Set(p, Block.Air); Explosion.Detonate(Center(p), 4.2f, 1f); return true; }

            if (!_cracks.TryGetValue(p, out var cr))
            {
                cr = new Crack();
                cr.Go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                { var cc = cr.Go.GetComponent<Collider>(); cc.enabled = false; Destroy(cc); }
                cr.Go.name = "Crack";
                cr.Go.transform.position = Center(p);
                cr.Go.transform.localScale = Vector3.one * 1.012f;
                cr.Mat = Mats.Transparent(new Color(0, 0, 0, 0));
                var r = cr.Go.GetComponent<Renderer>();
                r.sharedMaterial = cr.Mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _cracks[p] = cr;
            }
            cr.Damage += amount;
            cr.Last = Time.time;
            float k = Mathf.Clamp01(cr.Damage / info.Hardness);
            cr.Mat.SetColor("_BaseColor", new Color(0, 0, 0, 0.12f + 0.5f * k));
            FX.Dust(Center(p), info.Debris, 3 + (int)(amount * 2));

            if (cr.Damage >= info.Hardness)
            {
                Break(p);
                return true;
            }
            return false;
        }

        /// <summary>Casse immédiatement un bloc (avec éclats et son).</summary>
        public void Break(Vector3Int p, bool effects = true)
        {
            var b = Get(p);
            if (!Blocks.Solid(b) || b == Block.Bedrock) return;
            if (IsProtected(p)) { if (effects) FX.Sparks(Center(p), 6); return; }
            Set(p, WaterNeighbour(p) ? Block.Water : Block.Air);
            QueueCollapse(p);
            Stats.BlocksBroken++; if (IsPlanet) Cosmos.PlanetSites.OnBreak(b, Center(p));
            if (effects)
            {
                var c = Blocks.Get(b).Debris;
                FX.BlockBurst(Center(p), c);
                Sfx.BlockBreak(b, Center(p));
            }
            BlockBroken?.Invoke(p, b);
        }

        public bool Place(Vector3Int p, Block b)
        {
            if (!InBounds(p.x, p.y, p.z) || Blocks.Solid(Get(p))) return false;
            // Ne pas emmurer le joueur ni un objet : la case doit être libre de colliders physiques.
            var c = Center(p);
            if (Physics.CheckBox(c, Vector3.one * 0.45f, Quaternion.identity, (1 << Layers.Player) | (1 << Layers.Enemy), QueryTriggerInteraction.Ignore))
                return false;
            Set(p, b);
            Stats.BlocksPlaced++;
            Sfx.BlockPlace(b, c);
            return true;
        }

        /// <summary>Un trou creusé à côté de l'eau se remplit d'eau (de côté ou par-dessus).</summary>
        bool WaterNeighbour(Vector3Int p)
        {
            return Get(p + Vector3Int.up) == Block.Water || Get(p + Vector3Int.left) == Block.Water || Get(p + Vector3Int.right) == Block.Water
                   || Get(p + new Vector3Int(0, 0, 1)) == Block.Water || Get(p + new Vector3Int(0, 0, -1)) == Block.Water;
        }

        /// <summary>Retire les blocs d'une sphère (explosion). Les TNT touchées s'enchaînent.</summary>
        public void Blast(Vector3 center, float radius)
        {
            if (CityBuilder.Active) CityBuilder.Damage(center, radius);
            int r = Mathf.CeilToInt(radius);
            var c = ToBlock(center);
            int count = 0;
            for (int y = -r; y <= r; y++)
                for (int z = -r; z <= r; z++)
                    for (int x = -r; x <= r; x++)
                    {
                        var p = new Vector3Int(c.x + x, c.y + y, c.z + z);
                        float d = new Vector3(x, y, z).magnitude + UnityEngine.Random.Range(-0.4f, 0.4f);
                        if (d > radius) continue;
                        var b = Get(p);
                        if (!Blocks.Solid(b) || b == Block.Bedrock || IsProtected(p)) continue;
                        if (b == Block.Obsidian && d > radius * 0.4f) continue;
                        if (b == Block.Tnt) { _pendingTnt.Add((p, Time.time + UnityEngine.Random.Range(0.25f, 0.6f))); continue; }
                        Set(p, Block.Air);
                        if (d > radius - 1.6f) QueueCollapse(p);   // bord du cratère : vérifie ce qui tient encore
                        if ((count++ & 7) == 0) FX.BlockBurst(Center(p), Blocks.Get(b).Debris, 4);
                        if (count < 10 && UnityEngine.Random.value < 0.35f) FX.PhysicalDebris(Center(p), Blocks.Get(b).Debris, center);
                    }
        }

        // ───────────────────────── Boucle ─────────────────────────
        void LateUpdate()
        {
            // TNT en chaîne
            for (int i = _pendingTnt.Count - 1; i >= 0; i--)
            {
                if (Time.time < _pendingTnt[i].time) continue;
                var p = _pendingTnt[i].pos;
                _pendingTnt.RemoveAt(i);
                if (Get(p) == Block.Tnt) { Set(p, Block.Air); Explosion.Detonate(Center(p), 4.2f, 1f); }
            }

            ProcessCollapse();

            // Reconstruction des morceaux modifiés : au moins un par image, puis tant qu'il reste du temps (fluidité en VR)
            _clock.Restart(); bool room = true;
            for (int cx = 0; cx < ChunksX && room; cx++)
                for (int cz = 0; cz < ChunksZ && room; cz++)
                    if (_chunks[cx, cz].Dirty) { double t0 = _clock.Elapsed.TotalMilliseconds; _chunks[cx, cz].Rebuild(this); double t1 = _clock.Elapsed.TotalMilliseconds; RebuildMs = Mathf.Lerp(RebuildMs, (float)(t1 - t0), 0.2f); room = t1 < 4.5; }

            // Les fissures se referment si on arrête de frapper
            if (_cracks.Count > 0)
            {
                _tmpKeys.Clear();
                foreach (var kv in _cracks) if (Time.time - kv.Value.Last > 5f) _tmpKeys.Add(kv.Key);
                foreach (var k in _tmpKeys) { Destroy(_cracks[k].Go); _cracks.Remove(k); }
            }
        }

        // ───────────────────────── Effondrements ─────────────────────────
        // Après chaque bloc cassé, les voisins cherchent un appui (sol, roche mère, gros massif). Un groupe
        // isolé (arbre coupé à la base, pont dont on a retiré le pilier, plafond sans murs…) devient un corps rigide qui tombe.
        readonly Queue<Vector3Int> _collapseQ = new Queue<Vector3Int>();
        int[] _visit;
        int _visitId, _batchStart;
        const int IslandMax = 500;
        static readonly Vector3Int[] N6 =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };
        readonly List<Vector3Int> _island = new List<Vector3Int>(IslandMax + 8);
        readonly Stack<Vector3Int> _stack = new Stack<Vector3Int>(512);
        public static bool CollapseDiag;

        public void QueueCollapse(Vector3Int p)
        {
            if (!Settings.Collapse || _collapseQ.Count > 600 || _blocks == null) return;
            _collapseQ.Enqueue(p);
        }

        void ProcessCollapse()
        {
            if (_collapseQ.Count == 0) return;
            if (_visit == null || _visit.Length != _blocks.Length) { _visit = new int[_blocks.Length]; _visitId = 0; }
            if (_visitId > int.MaxValue - 100000) { Array.Clear(_visit, 0, _visit.Length); _visitId = 0; }
            _batchStart = ++_visitId;
            int budget = 24;
            while (_collapseQ.Count > 0 && budget-- > 0)
            {
                var p = _collapseQ.Dequeue();
                for (int k = 0; k < 6; k++)
                {
                    var q = p + N6[k];
                    if (!InBounds(q.x, q.y, q.z) || !Blocks.Solid(Get(q))) continue;
                    if (_visit[Idx(q.x, q.y, q.z)] >= _batchStart) continue;   // déjà vu : appuyé
                    if (!FindIsland(q)) continue;
                    Detach(_island);
                }
            }
        }

        /// <summary>Vrai si le groupe relié à <paramref name="start"/> ne touche aucun appui (résultat dans _island).</summary>
        bool FindIsland(Vector3Int start)
        {
            int id = ++_visitId;
            _island.Clear(); _stack.Clear();
            _stack.Push(start);
            _visit[Idx(start.x, start.y, start.z)] = id;
            while (_stack.Count > 0)
            {
                var c = _stack.Pop();
                if (c.y <= 1 || IsProtected(c) || Get(c) == Block.Bedrock) return false;
                _island.Add(c);
                if (_island.Count > IslandMax) return false;
                for (int k = 0; k < 6; k++)
                {
                    var n = c + N6[k];
                    if (!InBounds(n.x, n.y, n.z)) continue;
                    if (!Blocks.Solid((Block)_blocks[Idx(n.x, n.y, n.z)])) continue;
                    int vi = Idx(n.x, n.y, n.z);
                    if (_visit[vi] == id) continue;
                    if (_visit[vi] >= _batchStart) return false;   // touche un groupe déjà reconnu comme appuyé
                    _visit[vi] = id;
                    _stack.Push(n);
                }
            }
            return _island.Count > 0;
        }

        void Detach(List<Vector3Int> cells)
        {
            var list = new List<Vector3Int>(cells);
            var types = new List<Block>(list.Count);
            int minCx = int.MaxValue, maxCx = int.MinValue, minCz = int.MaxValue, maxCz = int.MinValue;
            foreach (var c in list) types.Add(Get(c));
            foreach (var c in list)
            {
                Set(c, Block.Air);
                minCx = Mathf.Min(minCx, c.x / ChunkSize); maxCx = Mathf.Max(maxCx, c.x / ChunkSize);
                minCz = Mathf.Min(minCz, c.z / ChunkSize); maxCz = Mathf.Max(maxCz, c.z / ChunkSize);
            }
            foreach (var c in list) if (WaterNeighbour(c)) SetRaw(c.x, c.y, c.z, Block.Water);
            // Reconstruction immédiate : le corps rigide ne doit pas naître dans l'ancien collider
            for (int cx = Mathf.Max(0, minCx - 1); cx <= Mathf.Min(ChunksX - 1, maxCx + 1); cx++)
                for (int cz = Mathf.Max(0, minCz - 1); cz <= Mathf.Min(ChunksZ - 1, maxCz + 1); cz++)
                    if (_chunks[cx, cz].Dirty) _chunks[cx, cz].Rebuild(this);
            // Une coupe n'est jamais parfaite : les groupes hauts et étroits basculent (arbre abattu, pilier…)
            int minY = int.MaxValue, maxY = int.MinValue, minX = int.MaxValue, maxX = int.MinValue, minZ = int.MaxValue, maxZ = int.MinValue;
            foreach (var c in list) { minY = Mathf.Min(minY, c.y); maxY = Mathf.Max(maxY, c.y); minX = Mathf.Min(minX, c.x); maxX = Mathf.Max(maxX, c.x); minZ = Mathf.Min(minZ, c.z); maxZ = Mathf.Max(maxZ, c.z); }
            float tall = (maxY - minY + 1f) / Mathf.Max(1f, Mathf.Min(maxX - minX + 1f, maxZ - minZ + 1f));
            var tilt = UnityEngine.Random.insideUnitCircle.normalized;
            var ang = new Vector3(tilt.x, 0f, tilt.y) * Mathf.Clamp(tall * 0.12f, 0.05f, 0.45f);
            var fs = FallingStructure.Spawn(list, types, new Vector3(0f, -0.4f, 0f), ang);
            if (CollapseDiag) Debug.Log("[BlockForge] Effondrement : " + list.Count + " blocs détachés");
            if (fs != null) Sfx.BlockBreak(types[0], fs.transform.position + Vector3.one * 0.5f);
        }

        // ───────────────────────── Génération ─────────────────────────
        Block bSpruceLog, bSpruceLeaves, bBirchLog, bBirchLeaves, bAcaciaLog, bAcaciaLeaves, bCherryLog, bCherryLeaves;

        public void Generate(int seed)
        {
            Seed = seed;
            Array.Clear(_blocks, 0, _blocks.Length);
            Array.Clear(_prot, 0, _prot.Length);
            CurrentMap = Mathf.Clamp(Settings.MapType, 0, PlanetMap);
            HasVillage = false;
            if (CurrentMap == 1) { ArenaBuilder.Build(this, seed); ProtectAll(); return; }
            if (CurrentMap == 2) { TowerIsland(seed); return; }
            if (CurrentMap == SandboxMap) { GenerateSandbox(seed); return; }
            if (CurrentMap == IslandMap) { GenerateIsland(seed); return; }
            if (CurrentMap == PlanetMap) { GeneratePlanet(); return; }
            if (IsHouse) { GenerateHouseWorld(seed); return; }
            if (IsModelMap) { for (int x = 0; x < SizeX; x++) for (int z = 0; z < SizeZ; z++) _blocks[Idx(x, 0, z)] = (byte)Block.Bedrock; return; } // ville : sol invisible sous les rues
            GenerateOpenWorld(seed);
        }

        // ───────────────────────── Bac à sable Live ─────────────────────────
        void Put(int x, int y, int z, Block b) { if (InBounds(x, y, z)) _blocks[Idx(x, y, z)] = (byte)b; }

        /// <summary>
        /// Grande carte pensée pour les lives : plaine centrale dégagée (apparitions, bagarres, tornades), lac et plage au nord
        /// avec une île et son phare, village destructible à l'est, forêt dense à l'ouest, colline à falaise au sud-ouest,
        /// arène de combat au sud, tours et pont à faire tomber au sud-est, chemins entre les zones.
        /// </summary>
        void GenerateSandbox(int seed)
        {
            var rng = new System.Random(seed);
            const int G = 20;
            int cx = SizeX / 2, cz = SizeZ / 2;
            Block path = Blocks.Find("Chemin de terre"), stoneBricks = Blocks.Find("Briques de pierre"), glass = Blocks.Find("Verre");
            Block lamp = Blocks.Find("Lampe");
            if (path == Block.Air) path = Block.Gravel;
            if (stoneBricks == Block.Air) stoneBricks = Block.Cobble;
            var heights = new int[SizeX, SizeZ];
            // 1) relief de base
            for (int x = 0; x < SizeX; x++)
                for (int z = 0; z < SizeZ; z++)
                {
                    float dc = Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz));
                    float n = Mathf.PerlinNoise(x * 0.06f + seed % 97, z * 0.06f + 13.1f);
                    int h = G + (dc > 30f ? Mathf.RoundToInt((n - 0.5f) * 3f * Mathf.Clamp01((dc - 30f) / 12f)) : 0);
                    // colline à falaise (sud-ouest)
                    float dh = Vector2.Distance(new Vector2(x, z), new Vector2(26, 26));
                    if (dh < 22f)
                    {
                        float k = 1f - dh / 22f;
                        int hill = Mathf.RoundToInt(Mathf.Min(16f, k * k * 26f + k * 6f));
                        if (x > 30 && x < 46 && z > 14 && z < 38 && dh < 16f) hill = Mathf.Max(hill, 14);   // plateau qui se termine en falaise
                        h = Mathf.Max(h, G + hill);
                    }
                    heights[x, z] = h;
                }
            // 2) lac au nord (ellipse) avec plage
            float lx = cx, lz = SizeZ - 20, rx = 34f, rz = 15f;
            var water = new int[SizeX, SizeZ];
            for (int x = 0; x < SizeX; x++)
                for (int z = 0; z < SizeZ; z++)
                {
                    float d = Mathf.Sqrt(((x - lx) / rx) * ((x - lx) / rx) + ((z - lz) / rz) * ((z - lz) / rz));
                    water[x, z] = -1;
                    if (d < 1f)
                    {
                        int depth = Mathf.Clamp(Mathf.RoundToInt((1f - d) * 9f), 1, 7);
                        heights[x, z] = G - 1 - depth;
                        water[x, z] = G - 1;
                    }
                    else if (d < 1.22f) { heights[x, z] = G - (d < 1.1f ? 1 : 0); water[x, z] = -2; }   // plage
                }
            // 3) remplissage
            for (int x = 0; x < SizeX; x++)
                for (int z = 0; z < SizeZ; z++)
                {
                    int h = heights[x, z];
                    for (int y = 0; y <= h; y++)
                    {
                        Block b = y == 0 ? Block.Bedrock : y < h - 3 ? Block.Stone : y < h ? Block.Dirt : Block.Grass;
                        if (water[x, z] != -1 && y >= h - 2) b = Block.Sand;
                        if (h > G + 9 && y == h && (x + z) % 7 == 0) b = Block.Stone;
                        _blocks[Idx(x, y, z)] = (byte)b;
                    }
                    if (water[x, z] >= 0) for (int y = h + 1; y <= water[x, z]; y++) _blocks[Idx(x, y, z)] = (byte)Block.Water;
                }
            // 4) île + phare
            int ix = (int)lx + 10, iz = (int)lz + 2;
            for (int x = ix - 4; x <= ix + 4; x++)
                for (int z = iz - 4; z <= iz + 4; z++)
                {
                    float d = Vector2.Distance(new Vector2(x, z), new Vector2(ix, iz));
                    if (d > 4.3f) continue;
                    int top = G + (d < 2.5f ? 1 : 0);
                    for (int y = heights[x, z] + 1; y <= top; y++) Put(x, y, z, y >= top - 1 ? Block.Sand : Block.Stone);
                    heights[x, z] = Mathf.Max(heights[x, z], top);
                }
            for (int y = G + 2; y < G + 16; y++)
                for (int x = ix - 1; x <= ix + 1; x++) for (int z = iz - 1; z <= iz + 1; z++)
                {
                    bool edge = x != ix || z != iz;
                    Put(x, y, z, y > G + 13 ? (edge ? glass : lamp) : ((y / 2) % 2 == 0 ? Block.WoolRed : Block.WoolWhite));
                }
            Put(ix, G + 16, iz, Block.Glow);
            // 5) forêt à l'ouest
            var oakLog = Blocks.Find("Bois de chêne"); var oakLeaves = Blocks.Find("Feuilles de chêne");
            bBirchLog = Blocks.Find("Bois de bouleau"); bBirchLeaves = Blocks.Find("Feuilles de bouleau");
            for (int i = 0; i < 70; i++)
            {
                int x = rng.Next(3, 34), z = rng.Next(46, 92);
                if (water[x, z] != -1) continue;
                int h = heights[x, z];
                if (rng.NextDouble() < 0.6) Tree(x, h + 1, z, 4 + rng.Next(3), rng, oakLog, oakLeaves);
                else Tree(x, h + 1, z, 5 + rng.Next(3), rng, bBirchLog, bBirchLeaves);
            }
            // quelques arbres sur la colline
            for (int i = 0; i < 10; i++) { int x = rng.Next(10, 30), z = rng.Next(10, 36); Tree(x, heights[x, z] + 1, z, 4 + rng.Next(2), rng, oakLog, oakLeaves); }
            // 6) arène de combat au sud
            int ax = cx, az = 22;
            for (int x = ax - 14; x <= ax + 14; x++)
                for (int z = az - 14; z <= az + 14; z++)
                {
                    float d = Vector2.Distance(new Vector2(x, z), new Vector2(ax, az));
                    if (d > 13.5f) continue;
                    for (int y = G + 1; y < G + 8; y++) Put(x, y, z, Block.Air);
                    Put(x, G, z, d < 12.2f ? Block.Sand : Block.Grass);
                    if (d >= 12.2f)
                    {
                        bool gate = Mathf.Abs(x - ax) <= 1 || Mathf.Abs(z - az) <= 1;
                        for (int y = G + 1; y <= G + 4; y++) if (!(gate && y <= G + 3)) Put(x, y, z, y == G + 4 ? stoneBricks : Block.Cobble);
                    }
                }
            for (int k = 0; k < 4; k++) { float a = k * Mathf.PI / 2f + Mathf.PI / 4f; Put(ax + Mathf.RoundToInt(Mathf.Cos(a) * 12.8f), G + 5, az + Mathf.RoundToInt(Mathf.Sin(a) * 12.8f), lamp); }
            // 7) tours et pont au sud-est
            int[,] towers = { { 92, 14, 20 }, { 104, 14, 16 }, { 116, 26, 22 }, { 98, 34, 14 } };
            for (int t = 0; t < towers.GetLength(0); t++)
            {
                int tx = towers[t, 0], tz = towers[t, 1], th = towers[t, 2];
                Block wall = t % 2 == 0 ? Block.Brick : stoneBricks;
                for (int y = G + 1; y <= G + th; y++)
                    for (int x = tx - 2; x <= tx + 2; x++) for (int z = tz - 2; z <= tz + 2; z++)
                    {
                        bool edge = Mathf.Abs(x - tx) == 2 || Mathf.Abs(z - tz) == 2;
                        bool window = y % 5 == 3 && (x == tx || z == tz);
                        if (edge) Put(x, y, z, window ? glass : wall);
                        else if (y % 5 == 0) Put(x, y, z, x == tx && z == tz ? lamp : Block.Planks);      // une lampe par étage : les fenêtres s'allument la nuit
                    }
                for (int x = tx - 3; x <= tx + 3; x++) for (int z = tz - 3; z <= tz + 3; z++)
                    if ((Mathf.Abs(x - tx) == 3 || Mathf.Abs(z - tz) == 3) && (x + z) % 2 == 0) Put(x, G + th + 1, z, wall);
                    else if (Mathf.Abs(x - tx) <= 3 && Mathf.Abs(z - tz) <= 3) Put(x, G + th, z, wall);
            }
            // pont entre les deux premières tours (à faire tomber)
            for (int x = 95; x <= 101; x++) for (int z = 13; z <= 15; z++) { Put(x, G + 12, z, Block.Planks); if (z != 14) Put(x, G + 13, z, Block.Log); }
            // 8) village destructible à l'est
            var vc = new Vector3Int(SizeX - 24, G, cz + 6);
            for (int x = vc.x - 18; x <= Mathf.Min(SizeX - 2, vc.x + 18); x++)
                for (int z = vc.z - 18; z <= vc.z + 18; z++)
                {
                    if (!InBounds(x, G, z) || water[x, z] != -1) continue;
                    for (int y = G + 1; y < G + 4; y++) if (_blocks[Idx(x, y, z)] != (byte)Block.Log) Put(x, y, z, Block.Air);
                    Put(x, G, z, Block.Grass); Put(x, G - 1, z, Block.Dirt);
                }
            VillageBuilder.Build(this, vc);
            HasVillage = true;
            VillageCenter = vc;
            // 9) plaine centrale dégagée + chemins vers chaque zone
            for (int x = cx - 26; x <= cx + 26; x++)
                for (int z = cz - 22; z <= cz + 22; z++)
                {
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(cx, cz)) > 25f || water[x, z] != -1) continue;
                    for (int y = G + 1; y < G + 12; y++) Put(x, y, z, Block.Air);
                    Put(x, G, z, Block.Grass);
                }
            void Path(int x0, int z0, int x1, int z1)
            {
                int n = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(z1 - z0));
                for (int i = 0; i <= n; i++)
                {
                    int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, i / (float)n)), z = Mathf.RoundToInt(Mathf.Lerp(z0, z1, i / (float)n));
                    for (int w = -1; w <= 1; w++)
                    {
                        int px = x + (Mathf.Abs(x1 - x0) < Mathf.Abs(z1 - z0) ? w : 0), pz = z + (Mathf.Abs(x1 - x0) >= Mathf.Abs(z1 - z0) ? w : 0);
                        if (!InBounds(px, G, pz) || water[px, pz] >= 0) continue;
                        int top = SurfaceY(px, pz);
                        if (top <= G + 1 && _blocks[Idx(px, top, pz)] == (byte)Block.Grass) Put(px, top, pz, path);
                    }
                }
            }
            Path(cx, cz, cx, az + 13);            // vers l'arène
            Path(cx, cz, vc.x - 10, vc.z);        // vers le village
            Path(cx, cz, 36, cz + 4);             // vers la forêt
            Path(cx, cz, cx, (int)lz - 17);       // vers la plage
            Path(cx + 8, cz - 8, 92, 20);         // vers les tours
            // lampadaires autour de la plaine
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                int x = cx + Mathf.RoundToInt(Mathf.Cos(a) * 24f), z = cz + Mathf.RoundToInt(Mathf.Sin(a) * 20f);
                if (!InBounds(x, G, z) || water[x, z] != -1) continue;
                for (int y = G + 1; y <= G + 3; y++) Put(x, y, z, Block.Log);
                Put(x, G + 4, z, lamp);
            }
            _changedSinceSave = true;
            Debug.Log("[BlockForge] Bac à sable Live généré");
        }

        /// <summary>Île plate et herbeuse autour de la Tour du ciel (la tour elle-même est construite à part).</summary>
        void TowerIsland(int seed)
        {
            var rng = new System.Random(seed);
            for (int x = 0; x < SizeX; x++)
                for (int z = 0; z < SizeZ; z++)
                {
                    float n = Mathf.PerlinNoise(x * 0.05f + seed % 100, z * 0.05f);
                    int h = 20 + (Vector2.Distance(new Vector2(x, z), new Vector2(SizeX / 2f, SizeZ / 2f)) > 54f ? Mathf.RoundToInt((n - 0.5f) * 4f) : 0);
                    for (int y = 0; y <= h; y++)
                        _blocks[Idx(x, y, z)] = (byte)(y == 0 ? Block.Bedrock : y < h - 3 ? Block.Stone : y < h ? Block.Dirt : Block.Grass);
                }
            var oakLog = Blocks.Find("Bois de chêne"); var oakLeaves = Blocks.Find("Feuilles de chêne");
            bBirchLog = Blocks.Find("Bois de bouleau"); bBirchLeaves = Blocks.Find("Feuilles de bouleau");
            for (int i = 0; i < 40; i++)
            {
                int x = rng.Next(6, SizeX - 6), z = rng.Next(6, SizeZ - 6);
                if (Vector2.Distance(new Vector2(x, z), new Vector2(SizeX / 2f, SizeZ / 2f)) < 60f) continue; // loin des tours
                int h = SurfaceY(x, z);
                if (rng.NextDouble() < 0.5) Tree(x, h, z, 4 + rng.Next(3), rng, oakLog, oakLeaves);
                else Tree(x, h, z, 5 + rng.Next(3), rng, bBirchLog, bBirchLeaves);
            }
        }

        void GenerateOpenWorld(int seed)
        {
            var rng = new System.Random(seed);
            float ox = rng.Next(-10000, 10000), oz = rng.Next(-10000, 10000);
            float mx = rng.Next(-10000, 10000), mz = rng.Next(-10000, 10000);
            var heights = new int[SizeX, SizeZ];
            int type = Settings.WorldType;
            Block bDeep = Blocks.Find("Ardoise des profondeurs"), bGranite = Blocks.Find("Granite"), bDiorite = Blocks.Find("Diorite"), bAndesite = Blocks.Find("Andésite");
            Block bCoal = Blocks.Find("Minerai de charbon"), bIron = Blocks.Find("Minerai de fer"), bCopper = Blocks.Find("Minerai de cuivre"), bGold = Blocks.Find("Minerai d'or");
            Block bLapis = Blocks.Find("Minerai de lapis"), bRuby = Blocks.Find("Minerai de rubis"), bDiamond = Blocks.Find("Minerai de diamant"), bDiamondDeep = Blocks.Find("Minerai de diamant profond"), bEmerald = Blocks.Find("Minerai d'émeraude");
            Block bCactus = Blocks.Find("Cactus"), bPumpkin = Blocks.Find("Citrouille"), bMelon = Blocks.Find("Pastèque");
            bSpruceLog = Blocks.Find("Bois de sapin"); bSpruceLeaves = Blocks.Find("Feuilles de sapin");
            bBirchLog = Blocks.Find("Bois de bouleau"); bBirchLeaves = Blocks.Find("Feuilles de bouleau");
            bAcaciaLog = Blocks.Find("Bois de acacia"); bAcaciaLeaves = Blocks.Find("Feuilles de acacia");
            bCherryLog = Blocks.Find("Bois de cerisier"); bCherryLeaves = Blocks.Find("Feuilles de cerisier");

            for (int x = 0; x < SizeX; x++)
                for (int z = 0; z < SizeZ; z++)
                {
                    float hills = Fbm((x + ox) * 0.018f, (z + oz) * 0.018f, 4);
                    float mount = Mathf.Pow(Mathf.Clamp01(Fbm((x + mx) * 0.008f, (z + mz) * 0.008f, 2) * 1.6f - 0.55f), 1.6f);
                    // Zone de départ plus plate au centre
                    float dc = Vector2.Distance(new Vector2(x, z), new Vector2(SizeX / 2f, SizeZ / 2f));
                    float flat = Mathf.Clamp01((dc - 6f) / 18f);
                    float mountAmp = type == 2 ? 48f : 30f;
                    if (type == 2) mount = Mathf.Pow(Mathf.Clamp01(Fbm((x + mx) * 0.012f, (z + mz) * 0.012f, 3) * 1.8f - 0.5f), 1.3f);
                    int h = Mathf.RoundToInt(22 + (hills - 0.5f) * 14f * Mathf.Lerp(0.3f, 1f, flat) + mount * mountAmp * flat);
                    if (type == 1) h = 20;
                    if (type == 3) h = Mathf.RoundToInt(22 + (hills - 0.5f) * 10f);
                    // Lacs : des cuvettes sous le niveau de la mer, dont une toujours proche du départ
                    if (type != 1)
                    {
                        float lake = Mathf.Clamp01((Mathf.PerlinNoise((x + mz) * 0.025f, (z + ox) * 0.025f) - 0.6f) / 0.12f);
                        float near = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, z), new Vector2(SizeX / 2f + 20f, SizeZ / 2f + 12f)) / 11f);
                        float basin = Mathf.Max(lake, near * 1.3f);
                        if (basin > 0f) h = Mathf.RoundToInt(Mathf.Lerp(h, SeaLevel - 2 - 5 * Mathf.Clamp01(basin), Mathf.Clamp01(basin * 1.5f)));
                    }
                    h = Mathf.Clamp(h, 6, Height - 8);
                    heights[x, z] = h;
                    float moist = Mathf.PerlinNoise((x + oz) * 0.012f, (z + ox) * 0.012f);
                    bool desert = type == 3 || (type != 1 && type != 4 && moist < 0.33f && h < 30);

                    for (int y = 0; y <= h; y++)
                    {
                        Block b;
                        if (y == 0) b = Block.Bedrock;
                        else if (y < h - 3) b = Block.Stone;
                        else if (y < h) b = desert ? Block.Sand : Block.Dirt;
                        else b = desert ? Block.Sand : (h >= 38 ? Block.Snow : Block.Grass);
                        if (y > 0 && y < h - 3 && h >= 38 && y > h - 6) b = Block.Stone;
                        _blocks[Idx(x, y, z)] = (byte)b;
                    }
                }

            // Mers et lacs : l'eau remplit tout ce qui est sous le niveau de la mer, avec des plages de sable
            if (type != 1)
                for (int x = 0; x < SizeX; x++)
                    for (int z = 0; z < SizeZ; z++)
                    {
                        int h = heights[x, z];
                        if (h <= SeaLevel + 1)
                            for (int y = Mathf.Max(1, h - 2); y <= h; y++)
                                if (_blocks[Idx(x, y, z)] != 0 && y >= h - 2) _blocks[Idx(x, y, z)] = (byte)(h <= SeaLevel - 3 && y == h ? Block.Gravel : Block.Sand);
                        for (int y = h + 1; y <= SeaLevel; y++) _blocks[Idx(x, y, z)] = (byte)Block.Water;
                    }

            // Grottes (bruit 3D approché) et minerais
            for (int x = 0; x < SizeX; x++)
                for (int z = 0; z < SizeZ; z++)
                {
                    int h = heights[x, z];
                    for (int y = 2; y < h - 4; y++)
                    {
                        if (type == 1) break;
                        float n = (Mathf.PerlinNoise((x + ox) * 0.07f, (y + oz) * 0.09f) + Mathf.PerlinNoise((y + ox) * 0.09f, (z + oz) * 0.07f)
                                   + Mathf.PerlinNoise((x + mz) * 0.07f, (z + mx) * 0.07f)) / 3f;
                        if (n > 0.64f && h > SeaLevel + 2) { _blocks[Idx(x, y, z)] = 0; continue; }
                        if (_blocks[Idx(x, y, z)] == (byte)Block.Stone)
                        {
                            // Poches de granite, diorite, andésite et ardoise profonde
                            float pocket = Mathf.PerlinNoise((x + ox) * 0.08f + y * 0.05f, (z + oz) * 0.08f - y * 0.05f);
                            if (y < 7) _blocks[Idx(x, y, z)] = (byte)bDeep;
                            else if (pocket > 0.72f) _blocks[Idx(x, y, z)] = (byte)bGranite;
                            else if (pocket < 0.22f) _blocks[Idx(x, y, z)] = (byte)bDiorite;
                            else if (pocket > 0.66f) _blocks[Idx(x, y, z)] = (byte)bAndesite;
                            double r = rng.NextDouble();
                            Block ore = Block.Air;
                            if (r < 0.012) ore = bCoal;
                            else if (r < 0.020) ore = bIron;
                            else if (r < 0.026 && y < 32) ore = bCopper;
                            else if (r < 0.029 && y < 16) ore = bGold;
                            else if (r < 0.031 && y < 18) ore = bLapis;
                            else if (r < 0.033 && y < 12) ore = bRuby;
                            else if (r < 0.0345 && y < 10) ore = y < 7 ? bDiamondDeep : bDiamond;
                            else if (r < 0.035) ore = bEmerald;
                            else if (r < 0.041) ore = Block.Gravel;
                            else if (r < 0.042 && y < 8) ore = Block.Obsidian;
                            if (ore != Block.Air) _blocks[Idx(x, y, z)] = (byte)ore;
                        }
                    }
                }

            // Arbres (chêne, bouleau, sapin, acacia, cerisier), cactus, citrouilles et pastèques
            for (int x = 3; x < SizeX - 3; x++)
                for (int z = 3; z < SizeZ - 3; z++)
                {
                    int h = heights[x, z];
                    var top = Get(x, h, z);
                    if (top == Block.Sand && h > SeaLevel + 1 && rng.NextDouble() < 0.006)
                        for (int i = 1; i <= 2 + rng.Next(2); i++) if (InBounds(x, h + i, z)) _blocks[Idx(x, h + i, z)] = (byte)bCactus;
                    if (top == Block.Grass && rng.NextDouble() < 0.0015)
                        _blocks[Idx(x, h + 1, z)] = (byte)(rng.NextDouble() < 0.5 ? bPumpkin : bMelon);
                }
            for (int x = 3; x < SizeX - 3; x++)
                for (int z = 3; z < SizeZ - 3; z++)
                {
                    int h = heights[x, z];
                    var ground = Get(x, h, z);
                    if (ground != Block.Grass && ground != Block.Snow) continue;
                    float forest = Mathf.PerlinNoise((x + mx) * 0.03f, (z + oz) * 0.03f);
                    double treeChance = type == 4 ? 0.06 : type == 1 ? 0.004 : (forest > 0.55f ? 0.035 : 0.006);
                    if (rng.NextDouble() > treeChance) continue;
                    float dc = Vector2.Distance(new Vector2(x, z), new Vector2(SizeX / 2f, SizeZ / 2f));
                    if (dc < 5f) continue;
                    float moistT = Mathf.PerlinNoise((x + oz) * 0.012f, (z + ox) * 0.012f);
                    double pick = rng.NextDouble();
                    if (ground == Block.Snow || h >= 34) Spruce(x, h + 1, z, 6 + rng.Next(4), rng);
                    else if (moistT < 0.4f && pick < 0.5) Tree(x, h + 1, z, 4 + rng.Next(2), rng, bAcaciaLog, bAcaciaLeaves);
                    else if (pick < 0.3) Tree(x, h + 1, z, 5 + rng.Next(3), rng, bBirchLog, bBirchLeaves);
                    else if (pick < 0.34) Tree(x, h + 1, z, 4 + rng.Next(2), rng, bCherryLog, bCherryLeaves);
                    else Tree(x, h + 1, z, 4 + rng.Next(3), rng, Block.Log, Block.Leaves);
                }
            // Village
            HasVillage = false;
            if (VillageBuilder.FindSite(this, heights, out var vc))
            {
                VillageBuilder.Build(this, vc);
                HasVillage = true;
                VillageCenter = vc;
            }
            _changedSinceSave = true;
        }

        void Spruce(int x, int y, int z, int trunk, System.Random rng)
        {
            if (y + trunk + 2 >= Height) return;
            for (int i = 0; i < trunk; i++) _blocks[Idx(x, y + i, z)] = (byte)bSpruceLog;
            for (int i = 2; i <= trunk + 1; i++)
            {
                int rad = Mathf.Max(0, (trunk + 1 - i) / 2);
                if (i == trunk + 1) rad = 0;
                for (int lx = -rad; lx <= rad; lx++)
                    for (int lz = -rad; lz <= rad; lz++)
                    {
                        if (Mathf.Abs(lx) + Mathf.Abs(lz) > rad + 1) continue;
                        int bx = x + lx, by = y + i, bz = z + lz;
                        if (InBounds(bx, by, bz) && _blocks[Idx(bx, by, bz)] == 0) _blocks[Idx(bx, by, bz)] = (byte)bSpruceLeaves;
                    }
            }
        }

        void Tree(int x, int y, int z, int trunk, System.Random rng, Block log, Block leaves)
        {
            if (y + trunk + 3 >= Height) return;
            for (int i = 0; i < trunk; i++) _blocks[Idx(x, y + i, z)] = (byte)log;
            int top = y + trunk;
            for (int ly = -2; ly <= 1; ly++)
            {
                int rad = ly >= 0 ? 1 : 2;
                for (int lx = -rad; lx <= rad; lx++)
                    for (int lz = -rad; lz <= rad; lz++)
                    {
                        if (Mathf.Abs(lx) == rad && Mathf.Abs(lz) == rad && rng.NextDouble() < 0.5) continue;
                        int bx = x + lx, by = top + ly, bz = z + lz;
                        if (!InBounds(bx, by, bz)) continue;
                        if (_blocks[Idx(bx, by, bz)] == 0) _blocks[Idx(bx, by, bz)] = (byte)leaves;
                    }
            }
        }

        static float Fbm(float x, float z, int oct)
        {
            float sum = 0f, amp = 1f, norm = 0f, f = 1f;
            for (int i = 0; i < oct; i++)
            {
                sum += Mathf.PerlinNoise(x * f, z * f) * amp;
                norm += amp; amp *= 0.5f; f *= 2f;
            }
            return sum / norm;
        }

        /// <summary>Nouveau monde (efface la sauvegarde).</summary>
        public void Regenerate()
        {
            foreach (var kv in _cracks) Destroy(kv.Value.Go);
            _cracks.Clear();
            _pendingTnt.Clear();
            if (Settings.MapType != PlanetMap) Settings.SystemId = 0;            // les maps classiques sont sur Terre
            else if (Settings.PlanetIndex <= 0 && Settings.SystemId == 0) Settings.PlanetIndex = 3;
            if (Settings.MapType == PlanetMap && !IsPlanet) StoreHome();
            Generate(UnityEngine.Random.Range(1, 999999));
            foreach (var c in _chunks) c.Dirty = true;
            RebuildAll();
            Save(true);
            WorldReady?.Invoke();
        }

        // ───────────────────────── Sauvegarde ─────────────────────────
        public void Save(bool force = false)
        {
            if (!_changedSinceSave && !force) return;
            try
            {
                using (var fs = File.Create(SavePath))
                using (var bw = new BinaryWriter(fs))
                {
                    bw.Write(0x33574642); // « BFW3 »
                    bw.Write(SizeX); bw.Write(Height); bw.Write(SizeZ);
                    bw.Write(Seed);
                    bw.Write(HasVillage ? 1 : 0); bw.Write(VillageCenter.x); bw.Write(VillageCenter.y); bw.Write(VillageCenter.z);
                    bw.Write(CurrentMap);
                    using (var ms = new MemoryStream())
                    {
                        using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Fastest, true))
                            gz.Write(_blocks, 0, _blocks.Length);
                        bw.Write((int)ms.Length);
                        bw.Write(ms.ToArray());
                    }
                }
                _changedSinceSave = false;
            }
            catch (Exception e) { Debug.LogWarning("[BlockForge] Sauvegarde impossible : " + e.Message); }
        }

        bool Load()
        {
            try
            {
                if (!File.Exists(SavePath)) return false;
                using (var fs = File.OpenRead(SavePath))
                using (var br = new BinaryReader(fs))
                {
                    int magic = br.ReadInt32();
                    if (magic != 0x31574642 && magic != 0x32574642 && magic != 0x33574642) return false;
                    if (br.ReadInt32() != SizeX || br.ReadInt32() != Height || br.ReadInt32() != SizeZ) return false;
                    Seed = br.ReadInt32();
                    if (magic != 0x31574642)
                    {
                        HasVillage = br.ReadInt32() != 0;
                        VillageCenter = new Vector3Int(br.ReadInt32(), br.ReadInt32(), br.ReadInt32());
                    }
                    CurrentMap = magic == 0x33574642 ? Mathf.Clamp(br.ReadInt32(), 0, PlanetMap) : 0;
                    int len = br.ReadInt32();
                    var data = br.ReadBytes(len);
                    using (var ms = new MemoryStream(data))
                    using (var gz = new GZipStream(ms, CompressionMode.Decompress))
                    {
                        int read = 0;
                        while (read < _blocks.Length)
                        {
                            int n = gz.Read(_blocks, read, _blocks.Length - read);
                            if (n <= 0) break;
                            read += n;
                        }
                        if (read != _blocks.Length) return false;
                    }
                }
                Settings.MapType = CurrentMap;
                if (CurrentMap == PlanetMap) LoadSpawn(); else Settings.SystemId = 0;
                Array.Clear(_prot, 0, _prot.Length);
                if (CurrentMap == 1)
                {
                    // Protection : on reconstruit l'arène d'origine (même graine) pour savoir quels blocs sont d'époque,
                    // sans toucher aux modifications du joueur
                    var saved = (byte[])_blocks.Clone();
                    Array.Clear(_blocks, 0, _blocks.Length);
                    ArenaBuilder.Build(this, Seed);
                    for (int i = 0; i < _blocks.Length; i++) _prot[i] = (byte)(_blocks[i] != 0 && _blocks[i] == saved[i] && _blocks[i] != (byte)Block.Water ? 1 : 0);
                    Buffer.BlockCopy(saved, 0, _blocks, 0, saved.Length);
                }
                _changedSinceSave = false;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BlockForge] Sauvegarde illisible : " + e.Message);
                return false;
            }
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() => Save();
    }
}
