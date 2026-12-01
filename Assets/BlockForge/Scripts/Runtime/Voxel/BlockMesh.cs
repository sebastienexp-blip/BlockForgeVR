using System.Collections.Generic;
using UnityEngine;

namespace BlockForge.Voxel
{
    /// <summary>Petit maillage d'un bloc isolé (aperçu au poignet), centré sur l'origine, côté 1.</summary>
    public static class BlockMesh
    {
        static readonly Dictionary<Block, Mesh> Cache = new Dictionary<Block, Mesh>();

        static readonly Vector3[][] Corners =
        {
            new[] { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) },
            new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) },
            new[] { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) },
            new[] { new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, 0) },
            new[] { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) },
            new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) },
        };
        static readonly Vector3[] Normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        public static Mesh Get(Block b)
        {
            if (Cache.TryGetValue(b, out var m) && m != null) return m;
            var info = Blocks.Get(b);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            const float ts = 1f / TextureAtlas.Tiles, e = 0.0006f;
            for (int f = 0; f < 6; f++)
            {
                int tile = f == 2 ? info.Top : f == 3 ? info.Bottom : info.Side;
                var uv0 = TextureAtlas.Uv(tile);
                int s = v.Count;
                foreach (var c in Corners[f]) { v.Add(c - Vector3.one * 0.5f); n.Add(Normals[f]); }
                u.Add(uv0 + new Vector2(e, e)); u.Add(uv0 + new Vector2(e, ts - e)); u.Add(uv0 + new Vector2(ts - e, ts - e)); u.Add(uv0 + new Vector2(ts - e, e));
                t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3);
            }
            m = new Mesh { name = "Block_" + b };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            Cache[b] = m;
            return m;
        }
    }
}
