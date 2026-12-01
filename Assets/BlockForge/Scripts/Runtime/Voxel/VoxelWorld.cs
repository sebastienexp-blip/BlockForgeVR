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
    public sealed class VoxelWorld : MonoBehaviour
    {
        public const int ChunkSize = 16;
        public const int Height = 64;
        public const int ChunksX = 8, ChunksZ = 8;
        public const int SizeX = ChunkSize * ChunksX, SizeZ = ChunkSize * ChunksZ;

        public static VoxelWorld Instance { get; private set; }

        public int Seed { get; private set; }
        public event Action<Vector3Int, Block> BlockBroken;

        byte[] _blocks;
        Chunk[,] _chunks;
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
            w._mat = Mats.Voxel(TextureAtlas.Build());
            w._blocks = new byte[SizeX * Height * SizeZ];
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
            return w;
        }

        // ───────────────────────── Accès ─────────────────────────
        static int Idx(int x, int y, int z) => (y * SizeZ + z) * SizeX + x;
        public static bool InBounds(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < SizeX && y < Height && z < SizeZ;

        public Block Get(int x, int y, int z) => InBounds(x, y, z) ? (Block)_blocks[Idx(x, y, z)] : Block.Air;
        public Block Get(Vector3Int p) => Get(p.x, p.y, p.z);
        public bool IsSolid(Vector3Int p) => Blocks.Solid(Get(p));
        public bool IsWater(Vector3 world) => Get(ToBlock(world)) == Block.Water;
        public const int SeaLevel = 18;

        public static Vector3Int ToBlock(Vector3 world) => new Vector3Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y), Mathf.FloorToInt(world.z));
        public static Vector3 Center(Vector3Int p) => new Vector3(p.x + 0.5f, p.y + 0.5f, p.z + 0.5f);

        public bool Set(Vector3Int p, Block b) => Set(p.x, p.y, p.z, b);

        public bool Set(int x, int y, int z, Block b)
        {
            if (!InBounds(x, y, z)) return false;
            int i = Idx(x, y, z);
            if (_blocks[i] == (byte)b) return false;
            _blocks[i] = (byte)b;
            _changedSinceSave = true;
            int cx = x / ChunkSize, cz = z / ChunkSize;
            MarkDirty(cx, cz);
            int lx = x % ChunkSize, lz = z % ChunkSize;
            if (lx == 0) MarkDirty(cx - 1, cz);
            if (lx == ChunkSize - 1) MarkDirty(cx + 1, cz);
            if (lz == 0) MarkDirty(cx, cz - 1);
            if (lz == ChunkSize - 1) MarkDirty(cx, cz + 1);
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
            foreach (var c in _chunks) c.Rebuild(this);
        }

        /// <summary>Hauteur du premier bloc d'air au-dessus du sol en (x, z).</summary>
        public int SurfaceY(int x, int z)
        {
            for (int y = Height - 1; y >= 0; y--) if (Blocks.Solid(Get(x, y, z))) return y + 1;
            return 1;
        }

        public Vector3 SpawnPoint()
        {
            int x = SizeX / 2, z = SizeZ / 2;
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
            if (float.IsInfinity(info.Hardness)) { FX.Sparks(Center(p), 4); return false; }
            if (b == Block.Tnt) { Set(p, Block.Air); Explosion.Detonate(Center(p), 4.2f, 1f); return true; }

            if (!_cracks.TryGetValue(p, out var cr))
            {
                cr = new Crack();
                cr.Go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(cr.Go.GetComponent<Collider>());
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
            Set(p, WaterNeighbour(p) ? Block.Water : Block.Air);
            Stats.BlocksBroken++;
            if (effects)
            {
                var c = Blocks.Get(b).Debris;
                FX.BlockBurst(Center(p), c);
                Sfx.Play(Sfx.Break, Center(p), 0.9f, UnityEngine.Random.Range(0.85f, 1.15f));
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
            Sfx.Play(Sfx.Place, c, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f));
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
                        if (!Blocks.Solid(b) || b == Block.Bedrock) continue;
                        if (b == Block.Obsidian && d > radius * 0.4f) continue;
                        if (b == Block.Tnt) { _pendingTnt.Add((p, Time.time + UnityEngine.Random.Range(0.25f, 0.6f))); continue; }
                        Set(p, Block.Air);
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

            // Reconstruction des morceaux modifiés (au plus 4 par image pour rester fluide)
            int budget = 4;
            for (int cx = 0; cx < ChunksX && budget > 0; cx++)
                for (int cz = 0; cz < ChunksZ && budget > 0; cz++)
                    if (_chunks[cx, cz].Dirty) { _chunks[cx, cz].Rebuild(this); budget--; }

            // Les fissures se referment si on arrête de frapper
            if (_cracks.Count > 0)
            {
                _tmpKeys.Clear();
                foreach (var kv in _cracks) if (Time.time - kv.Value.Last > 5f) _tmpKeys.Add(kv.Key);
                foreach (var k in _tmpKeys) { Destroy(_cracks[k].Go); _cracks.Remove(k); }
            }
        }

        // ───────────────────────── Génération ─────────────────────────
        public void Generate(int seed)
        {
            Seed = seed;
            Array.Clear(_blocks, 0, _blocks.Length);
            var rng = new System.Random(seed);
            float ox = rng.Next(-10000, 10000), oz = rng.Next(-10000, 10000);
            float mx = rng.Next(-10000, 10000), mz = rng.Next(-10000, 10000);
            var heights = new int[SizeX, SizeZ];
            int type = Settings.WorldType;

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
                            double r = rng.NextDouble();
                            if (r < 0.006 && y < 18) _blocks[Idx(x, y, z)] = (byte)Block.Gold;
                            else if (r < 0.018) _blocks[Idx(x, y, z)] = (byte)Block.Iron;
                            else if (r < 0.024) _blocks[Idx(x, y, z)] = (byte)Block.Gravel;
                            else if (r < 0.0255 && y < 10) _blocks[Idx(x, y, z)] = (byte)Block.Obsidian;
                        }
                    }
                }

            // Arbres
            for (int x = 3; x < SizeX - 3; x++)
                for (int z = 3; z < SizeZ - 3; z++)
                {
                    int h = heights[x, z];
                    if (Get(x, h, z) != Block.Grass) continue;
                    float forest = Mathf.PerlinNoise((x + mx) * 0.03f, (z + oz) * 0.03f);
                    double treeChance = type == 4 ? 0.06 : type == 1 ? 0.004 : (forest > 0.55f ? 0.035 : 0.006);
                    if (rng.NextDouble() > treeChance) continue;
                    float dc = Vector2.Distance(new Vector2(x, z), new Vector2(SizeX / 2f, SizeZ / 2f));
                    if (dc < 5f) continue;
                    Tree(x, h + 1, z, 4 + rng.Next(3), rng);
                }
            _changedSinceSave = true;
        }

        void Tree(int x, int y, int z, int trunk, System.Random rng)
        {
            if (y + trunk + 3 >= Height) return;
            for (int i = 0; i < trunk; i++) _blocks[Idx(x, y + i, z)] = (byte)Block.Log;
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
                        if (_blocks[Idx(bx, by, bz)] == 0) _blocks[Idx(bx, by, bz)] = (byte)Block.Leaves;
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
            Generate(UnityEngine.Random.Range(1, 999999));
            foreach (var c in _chunks) c.Dirty = true;
            RebuildAll();
            Save();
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
                    bw.Write(0x31574642); // « BFW1 »
                    bw.Write(SizeX); bw.Write(Height); bw.Write(SizeZ);
                    bw.Write(Seed);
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
                    if (br.ReadInt32() != 0x31574642) return false;
                    if (br.ReadInt32() != SizeX || br.ReadInt32() != Height || br.ReadInt32() != SizeZ) return false;
                    Seed = br.ReadInt32();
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
