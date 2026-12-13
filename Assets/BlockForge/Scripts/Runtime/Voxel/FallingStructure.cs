using System.Collections.Generic;
using BlockForge.Enemies;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockForge.Voxel
{
    /// <summary>
    /// Morceau de construction détaché du monde (plus rien ne le soutient) : il tombe d'un bloc, garde ses textures,
    /// bascule, écrase ce qu'il rencontre et s'effrite au point d'impact quand le choc est violent.
    /// </summary>
    public sealed class FallingStructure : MonoBehaviour
    {
        static readonly List<FallingStructure> Live = new List<FallingStructure>();
        public static int LiveBlocks;
        const int MaxBodies = 40, MaxBlocks = 1600;
        const float Life = 90f;

        readonly List<Vector3Int> _cells = new List<Vector3Int>();
        readonly List<Block> _types = new List<Block>();
        Rigidbody _rb;
        float _born, _nextCrumble, _shrink = -1f;
        Vector3 _scale;

        static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };
        static readonly Vector3[][] Corners =
        {
            new[] { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) },
            new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) },
            new[] { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) },
            new[] { new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, 0) },
            new[] { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) },
            new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) },
        };

        /// <summary>Crée un corps rigide à partir de blocs (coordonnées monde) déjà retirés du monde.</summary>
        public static FallingStructure Spawn(List<Vector3Int> cells, List<Block> types, Vector3 velocity, Vector3 angular)
            => Spawn(cells, types, velocity, angular, null, Quaternion.identity);

        /// <summary>Variante avec position/rotation imposées (coin minimal du groupe).</summary>
        public static FallingStructure Spawn(List<Vector3Int> cells, List<Block> types, Vector3 velocity, Vector3 angular, Vector3? origin, Quaternion rotation)
        {
            if (cells.Count == 0) return null;
            while (Live.Count >= MaxBodies || (LiveBlocks + cells.Count > MaxBlocks && Live.Count > 0)) Live[0].Kill(true);
            var min = cells[0];
            foreach (var c in cells) min = Vector3Int.Min(min, c);
            var go = new GameObject("Effondrement (" + cells.Count + " blocs)");
            go.layer = Layers.Props;
            go.transform.SetPositionAndRotation(origin ?? (Vector3)min, rotation);
            var fs = go.AddComponent<FallingStructure>();
            for (int i = 0; i < cells.Count; i++) { fs._cells.Add(cells[i] - min); fs._types.Add(types[i]); }
            fs._rb = go.AddComponent<Rigidbody>();
            fs._rb.mass = Mathf.Clamp(cells.Count * 12f, 4f, 900f);
            fs._rb.interpolation = RigidbodyInterpolation.Interpolate;
            fs._rb.collisionDetectionMode = cells.Count < 6 ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            fs._rb.angularDamping = 0.15f;
            fs.Rebuild();
            fs._rb.linearVelocity = velocity;
            fs._rb.angularVelocity = angular;
            fs._born = Time.time;
            fs._nextCrumble = Time.time + 0.15f;
            fs._scale = Vector3.one;
            Live.Add(fs);
            LiveBlocks += cells.Count;
            return fs;
        }

        void Rebuild()
        {
            var set = new HashSet<Vector3Int>(_cells);
            var mf = GetComponent<MeshFilter>() ?? gameObject.AddComponent<MeshFilter>();
            var mr = GetComponent<MeshRenderer>() ?? gameObject.AddComponent<MeshRenderer>();
            var atlas = TextureAtlas.Build();
            mr.sharedMaterials = new[] { Mats.Voxel(atlas), Mats.VoxelGlass(atlas) };
            mr.shadowCastingMode = ShadowCastingMode.On;
            var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>();
            var T = new List<int>(); var TG = new List<int>();
            const float inset = 0.0012f, ts = 1f / TextureAtlas.Tiles;
            for (int i = 0; i < _cells.Count; i++)
            {
                var p = _cells[i];
                var info = Blocks.Get(_types[i]);
                var tris = info.Transparent ? TG : T;
                for (int f = 0; f < 6; f++)
                {
                    if (set.Contains(p + Dirs[f])) continue;
                    int tile = f == 2 ? info.Top : f == 3 ? info.Bottom : info.Side;
                    var uv0 = TextureAtlas.Uv(tile);
                    int s = V.Count;
                    var c = Corners[f];
                    for (int k = 0; k < 4; k++) { V.Add(p + c[k]); N.Add(Dirs[f]); }
                    U.Add(uv0 + new Vector2(inset, inset)); U.Add(uv0 + new Vector2(inset, ts - inset));
                    U.Add(uv0 + new Vector2(ts - inset, ts - inset)); U.Add(uv0 + new Vector2(ts - inset, inset));
                    tris.Add(s); tris.Add(s + 1); tris.Add(s + 2); tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
                }
            }
            var m = new Mesh { name = "Effondrement", indexFormat = V.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U);
            m.subMeshCount = 2; m.SetTriangles(T, 0); m.SetTriangles(TG, 1);
            m.RecalculateBounds();
            if (mf.sharedMesh != null) Destroy(mf.sharedMesh);
            mf.sharedMesh = m;

            // Collision : boîtes fusionnées par rangées en X (forme exacte, peu de colliders)
            foreach (var bc in GetComponents<BoxCollider>()) Destroy(bc);
            var done = new HashSet<Vector3Int>();
            foreach (var p in _cells)
            {
                if (done.Contains(p)) continue;
                var q = p; while (set.Contains(q - Vector3Int.right) && !done.Contains(q - Vector3Int.right)) q -= Vector3Int.right;
                int len = 0;
                while (set.Contains(q + Vector3Int.right * len) && !done.Contains(q + Vector3Int.right * len)) { done.Add(q + Vector3Int.right * len); len++; }
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(q.x + len * 0.5f, q.y + 0.5f, q.z + 0.5f);
                box.size = new Vector3(len - 0.02f, 0.98f, 0.98f);
            }
            if (_rb != null) { _rb.mass = Mathf.Clamp(_cells.Count * 12f, 4f, 900f); _rb.ResetCenterOfMass(); _rb.ResetInertiaTensor(); }
        }

        /// <summary>Flottabilité : bois, feuilles et laine flottent ; pierre, métal et terre coulent.</summary>
        public float FloatFactor
        {
            get
            {
                if (_types.Count == 0) return 1f;
                int light = 0;
                foreach (var b in _types)
                    if (Blocks.Get(b).Tool == Blocks.ToolAxe || Blocks.IsLeaves(b) || b == Block.Planks || b == Block.Log
                        || (b >= Block.WoolRed && b <= Block.WoolBlack) || b == Block.Snow) light++;
                float f = light / (float)_types.Count;
                return Mathf.Lerp(0.6f, 1.45f, f);
            }
        }

        void OnCollisionEnter(Collision c)
        {
            float speed = c.relativeVelocity.magnitude;
            if (speed < 2.5f) return;
            var cp = c.GetContact(0).point;
            // Écrase les PNJ
            var part = c.collider.GetComponentInParent<RagdollPart>();
            if (part != null && part.Owner != null && part.Owner.Alive && speed > 3f)
                part.Owner.TakeDamage(speed * Mathf.Sqrt(_rb.mass) * 0.9f, part, false);
            if (speed > 4f) Sfx.Impact(cp, speed, false);
            if (speed > 3.5f && _types.Count > 0) FX.Dust(cp, Blocks.Get(_types[0]).Debris, 6 + (int)speed);
            // S'effrite au point d'impact
            if (speed > 8.5f && _cells.Count > 1 && Time.time > _nextCrumble) Crumble(cp, speed);
        }

        void Crumble(Vector3 worldPoint, float speed)
        {
            _nextCrumble = Time.time + 0.4f;
            var local = transform.InverseTransformPoint(worldPoint);
            float radius = Mathf.Clamp(speed * 0.12f, 0.9f, 2.2f);
            var take = new List<int>();
            for (int i = 0; i < _cells.Count && take.Count < 10; i++)
                if (((Vector3)_cells[i] + Vector3.one * 0.5f - local).sqrMagnitude < radius * radius) take.Add(i);
            if (take.Count == 0 || take.Count >= _cells.Count) return;
            var v = _rb.linearVelocity;
            for (int k = take.Count - 1; k >= 0; k--)
            {
                int i = take[k];
                var wp = transform.TransformPoint((Vector3)_cells[i] + Vector3.one * 0.5f);
                var b = _types[i];
                _cells.RemoveAt(i); _types.RemoveAt(i);
                LiveBlocks--;
                if (Random.value < 0.55f)
                {
                    // bloc isolé qui roule
                    Spawn(new List<Vector3Int> { Vector3Int.zero }, new List<Block> { b }, v * 0.5f + Random.insideUnitSphere * 2.5f, Random.insideUnitSphere * 6f,
                        wp - transform.rotation * (Vector3.one * 0.5f), transform.rotation);
                }
                else
                {
                    FX.BlockBurst(wp, Blocks.Get(b).Debris, 6);
                    FX.PhysicalDebris(wp, Blocks.Get(b).Debris, worldPoint);
                }
            }
            Sfx.BlockBreak(_types.Count > 0 ? _types[0] : Block.Stone, worldPoint);
            Rebuild();
        }

        void Update()
        {
            if (_shrink >= 0f)
            {
                _shrink -= Time.deltaTime;
                transform.localScale = _scale * Mathf.Max(0.01f, _shrink / 0.6f);
                if (_shrink <= 0f) Destroy(gameObject);
                return;
            }
            if (Time.time - _born > Life || transform.position.y < -30f) Kill(false);
        }

        void Kill(bool now)
        {
            if (Live.Remove(this)) LiveBlocks -= _cells.Count;
            if (now) Destroy(gameObject);
            else { _shrink = 0.6f; _scale = transform.localScale; if (_rb != null) _rb.isKinematic = true; }
        }

        void OnDestroy()
        {
            if (Live.Remove(this)) LiveBlocks -= _cells.Count;
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
        }
    }
}
