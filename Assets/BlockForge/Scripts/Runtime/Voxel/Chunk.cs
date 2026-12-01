using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockForge.Voxel
{
    /// <summary>Morceau de 16×H×16 blocs : construit son maillage (seules les faces visibles) et son collider.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public sealed class Chunk : MonoBehaviour
    {
        public int Cx, Cz;
        public bool Dirty;

        Mesh _mesh;
        MeshFilter _mf;
        MeshCollider _mc;

        static readonly List<Vector3> V = new List<Vector3>(24000);
        static readonly List<Vector3> N = new List<Vector3>(24000);
        static readonly List<Vector2> U = new List<Vector2>(24000);
        static readonly List<int> T = new List<int>(36000);

        // 6 faces : +X, -X, +Y, -Y, +Z, -Z — coins dans l'ordre bas-gauche, haut-gauche, haut-droite, bas-droite (vus de l'extérieur).
        static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };

        static readonly Vector3[][] Corners =
        {
            new[] { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) }, // +X
            new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) }, // -X
            new[] { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) }, // +Y
            new[] { new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, 0) }, // -Y
            new[] { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) }, // +Z
            new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) }, // -Z
        };

        public void Init(int cx, int cz, Material mat)
        {
            Cx = cx; Cz = cz;
            _mf = GetComponent<MeshFilter>();
            _mc = GetComponent<MeshCollider>();
            var mr = GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            _mesh = new Mesh { name = "Chunk " + cx + "," + cz, indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _mf.sharedMesh = _mesh;
            Dirty = true;
        }

        public void Rebuild(VoxelWorld w)
        {
            Dirty = false;
            V.Clear(); N.Clear(); U.Clear(); T.Clear();
            int x0 = Cx * VoxelWorld.ChunkSize, z0 = Cz * VoxelWorld.ChunkSize;
            const float inset = 0.002f;
            const float ts = 1f / TextureAtlas.Tiles;

            for (int y = 0; y < VoxelWorld.Height; y++)
                for (int lz = 0; lz < VoxelWorld.ChunkSize; lz++)
                    for (int lx = 0; lx < VoxelWorld.ChunkSize; lx++)
                    {
                        int x = x0 + lx, z = z0 + lz;
                        var b = w.Get(x, y, z);
                        if (b == Block.Air) continue;
                        var info = Blocks.Get(b);
                        for (int f = 0; f < 6; f++)
                        {
                            var d = Dirs[f];
                            if (w.Get(x + d.x, y + d.y, z + d.z) != Block.Air) continue;
                            int tile = f == 2 ? info.Top : f == 3 ? info.Bottom : info.Side;
                            var uv0 = TextureAtlas.Uv(tile);
                            int start = V.Count;
                            var c = Corners[f];
                            var p = new Vector3(lx, y, lz);
                            V.Add(p + c[0]); V.Add(p + c[1]); V.Add(p + c[2]); V.Add(p + c[3]);
                            Vector3 n = d;
                            N.Add(n); N.Add(n); N.Add(n); N.Add(n);
                            U.Add(uv0 + new Vector2(inset, inset));
                            U.Add(uv0 + new Vector2(inset, ts - inset));
                            U.Add(uv0 + new Vector2(ts - inset, ts - inset));
                            U.Add(uv0 + new Vector2(ts - inset, inset));
                            T.Add(start); T.Add(start + 1); T.Add(start + 2);
                            T.Add(start); T.Add(start + 2); T.Add(start + 3);
                        }
                    }

            _mesh.Clear();
            _mesh.SetVertices(V);
            _mesh.SetNormals(N);
            _mesh.SetUVs(0, U);
            _mesh.SetTriangles(T, 0);
            _mesh.RecalculateBounds();
            _mc.sharedMesh = null;
            if (V.Count > 0) _mc.sharedMesh = _mesh;
        }
    }
}
