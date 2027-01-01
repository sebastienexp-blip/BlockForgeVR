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

        Mesh _mesh, _waterMesh;
        MeshFilter _mf;
        MeshCollider _mc;
        static Material _waterMat;

        static readonly List<Vector3> V = new List<Vector3>(24000);
        static readonly List<Vector3> N = new List<Vector3>(24000);
        static readonly List<Vector2> U = new List<Vector2>(24000);
        static readonly List<Color32> C = new List<Color32>(24000);   // occlusion ambiante par sommet (canal R)
        static readonly byte[] AoLevel = { 82, 145, 205, 255 };
        static readonly List<int> T = new List<int>(36000);
        static readonly List<int> TG = new List<int>(6000);   // faces de verre / glace (2e matériau, transparent)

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
            mr.sharedMaterials = new[] { mat, Mats.VoxelGlass(TextureAtlas.Build()) };
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            _mesh = new Mesh { name = "Chunk " + cx + "," + cz, indexFormat = IndexFormat.UInt32 };
            _mesh.MarkDynamic();
            _mf.sharedMesh = _mesh;
            // Surface de l'eau : maillage transparent séparé, sans collision
            var wgo = new GameObject("Eau");
            wgo.transform.SetParent(transform, false);
            _waterMesh = new Mesh { name = "Water " + cx + "," + cz, indexFormat = IndexFormat.UInt32 };
            _waterMesh.MarkDynamic();
            wgo.AddComponent<MeshFilter>().sharedMesh = _waterMesh;
            var wr = wgo.AddComponent<MeshRenderer>();
            if (_waterMat == null) _waterMat = Mats.Water();
            wr.sharedMaterial = _waterMat;
            wr.shadowCastingMode = ShadowCastingMode.Off;
            Dirty = true;
        }

        public void Rebuild(VoxelWorld w)
        {
            Dirty = false;
            V.Clear(); N.Clear(); U.Clear(); C.Clear(); T.Clear(); TG.Clear();
            int x0 = Cx * VoxelWorld.ChunkSize, z0 = Cz * VoxelWorld.ChunkSize;
            const float inset = 0.0012f;   // marge contre le débordement entre tuiles (mipmaps)
            const float ts = 1f / TextureAtlas.Tiles;
            BlockLight.Begin(w.Raw, x0, z0);

            for (int y = 0; y < VoxelWorld.Height; y++)
                for (int lz = 0; lz < VoxelWorld.ChunkSize; lz++)
                    for (int lx = 0; lx < VoxelWorld.ChunkSize; lx++)
                    {
                        int x = x0 + lx, z = z0 + lz;
                        var b = w.Get(x, y, z);
                        if (b == Block.Air) continue;
                        if (b == Block.Water) { AddWater(w, x, y, z, lx, lz); continue; }
                        var info = Blocks.Get(b);
                        bool glass = info.Transparent;
                        var tris = glass ? TG : T;
                        for (int f = 0; f < 6; f++)
                        {
                            var d = Dirs[f];
                            var nb = w.Get(x + d.x, y + d.y, z + d.z);
                            if (Blocks.Opaque(nb) || (glass && nb == b)) continue;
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
                            // Occlusion ambiante : coins assombris par les blocs voisins (3 voisins par sommet)
                            int a0 = 3, a1 = 3, a2 = 3, a3 = 3;
                            if (!glass)
                            {
                                a0 = Ao(w, x, y, z, f, c[0]); a1 = Ao(w, x, y, z, f, c[1]);
                                a2 = Ao(w, x, y, z, f, c[2]); a3 = Ao(w, x, y, z, f, c[3]);
                            }
                            byte bb = (byte)b;
                            C.Add(BlockLight.Vertex(AoLevel[a0], x, y, z, d, c[0], bb)); C.Add(BlockLight.Vertex(AoLevel[a1], x, y, z, d, c[1], bb));
                            C.Add(BlockLight.Vertex(AoLevel[a2], x, y, z, d, c[2], bb)); C.Add(BlockLight.Vertex(AoLevel[a3], x, y, z, d, c[3], bb));
                            if (a0 + a2 >= a1 + a3)
                            {
                                tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
                                tris.Add(start); tris.Add(start + 2); tris.Add(start + 3);
                            }
                            else
                            {   // diagonale retournée : pas de dégradé « en papillon »
                                tris.Add(start + 1); tris.Add(start + 2); tris.Add(start + 3);
                                tris.Add(start + 1); tris.Add(start + 3); tris.Add(start);
                            }
                        }
                    }

            _mesh.Clear();
            _mesh.SetVertices(V);
            _mesh.SetNormals(N);
            _mesh.SetUVs(0, U);
            _mesh.SetColors(C);
            _mesh.subMeshCount = 2;
            _mesh.SetTriangles(T, 0);
            _mesh.SetTriangles(TG, 1);
            _mesh.RecalculateBounds();
            _mc.sharedMesh = null;
            if (V.Count > 0) _mc.sharedMesh = _mesh;

            _waterMesh.Clear();
            _waterMesh.SetVertices(WV);
            _waterMesh.SetNormals(WN);
            _waterMesh.SetColors(WC);
            _waterMesh.SetTriangles(WT, 0);
            _waterMesh.RecalculateBounds();
            WV.Clear(); WN.Clear(); WT.Clear(); WC.Clear();
        }

        /// <summary>Niveau d'occlusion 0 (coin très fermé) … 3 (dégagé) d'un sommet de face.</summary>
        static int Ao(VoxelWorld w, int x, int y, int z, int f, Vector3 corner)
        {
            var d = Dirs[f];
            int ox = x + d.x, oy = y + d.y, oz = z + d.z;
            int axis = d.x != 0 ? 0 : d.y != 0 ? 1 : 2;
            int ua = axis == 0 ? 1 : 0, va = axis == 2 ? 1 : 2;
            int su = corner[ua] > 0.5f ? 1 : -1, sv = corner[va] > 0.5f ? 1 : -1;
            var u = Vector3Int.zero; u[ua] = su;
            var v = Vector3Int.zero; v[va] = sv;
            bool s1 = Blocks.Opaque(w.Get(ox + u.x, oy + u.y, oz + u.z));
            bool s2 = Blocks.Opaque(w.Get(ox + v.x, oy + v.y, oz + v.z));
            if (s1 && s2) return 0;
            bool cn = Blocks.Opaque(w.Get(ox + u.x + v.x, oy + u.y + v.y, oz + u.z + v.z));
            return 3 - ((s1 ? 1 : 0) + (s2 ? 1 : 0) + (cn ? 1 : 0));
        }

        static readonly List<Vector3> WV = new List<Vector3>(4000);
        static readonly List<Vector3> WN = new List<Vector3>(4000);
        static readonly List<int> WT = new List<int>(6000);
        static readonly List<Color32> WC = new List<Color32>(4000);   // R = rive (écume), G = sommet de surface (vagues)

        /// <summary>Faces d'eau visibles (contre l'air) ; la surface est légèrement plus basse que le bloc.</summary>
        static int ColumnDepth(VoxelWorld w, int x, int y, int z)
        {
            x = Mathf.Clamp(x, 0, VoxelWorld.SizeX - 1); z = Mathf.Clamp(z, 0, VoxelWorld.SizeZ - 1);   // au-delà du bord, l'eau continue
            int d = 0;
            for (int yy = y; yy >= 0 && d < 10 && w.Get(x, yy, z) == Block.Water; yy--) d++;
            return d;
        }

        static void AddWater(VoxelWorld w, int x, int y, int z, int lx, int lz)
        {
            bool surface = w.Get(x, y + 1, z) != Block.Water;
            // Profondeur de la colonne d'eau (pour la couleur physique de l'eau, sans texture de profondeur)
            byte depthB = (byte)Mathf.Clamp(ColumnDepth(w, x, y, z) * 25, 0, 255);
            for (int f = 0; f < 6; f++)
            {
                var d = Dirs[f];
                if (x + d.x < 0 || z + d.z < 0 || x + d.x >= VoxelWorld.SizeX || z + d.z >= VoxelWorld.SizeZ) continue;
                var nb = w.Get(x + d.x, y + d.y, z + d.z);
                if (nb != Block.Air) continue;
                int start = WV.Count;
                var c = Corners[f];
                var p = new Vector3(lx, y, lz);
                for (int i = 0; i < 4; i++)
                {
                    var v = p + c[i];
                    bool top = surface && c[i].y > 0.5f;
                    if (top) v.y -= 0.12f;
                    WV.Add(v); WN.Add(d);
                    byte shore = 0;
                    if (top)
                    {
                        int wx = x + (c[i].x > 0.5f ? 0 : -1), wz = z + (c[i].z > 0.5f ? 0 : -1);
                        for (int ox = 0; ox < 2 && shore == 0; ox++)
                            for (int oz = 0; oz < 2; oz++)
                                { int sx = wx + ox, sz = wz + oz; if (sx < 0 || sz < 0 || sx >= VoxelWorld.SizeX || sz >= VoxelWorld.SizeZ) continue; if (Blocks.Solid(w.Get(sx, y, sz)) || Blocks.Solid(w.Get(sx, y + 1, sz))) { shore = 255; break; } }
                    }
                    else if (f != 2 && f != 3) shore = 90;
                    byte vd = depthB;
                    if (top)
                    {   // moyenne des 4 colonnes autour du coin : la profondeur tombe à 0 contre les rives (dégradé doux)
                        int wx = x + (c[i].x > 0.5f ? 0 : -1), wz = z + (c[i].z > 0.5f ? 0 : -1);
                        float sum = 0f;
                        for (int ox = 0; ox < 2; ox++) for (int oz = 0; oz < 2; oz++) sum += ColumnDepth(w, wx + ox, y, wz + oz);
                        vd = (byte)Mathf.Clamp(sum * 0.25f * 25f, 0f, 255f);
                    }
                    WC.Add(new Color32(shore, (byte)(top ? 255 : 0), vd, 255));
                }
                WT.Add(start); WT.Add(start + 1); WT.Add(start + 2);
                WT.Add(start); WT.Add(start + 2); WT.Add(start + 3);
                // Face arrière aussi (on voit la surface depuis sous l'eau)
                WT.Add(start); WT.Add(start + 2); WT.Add(start + 1);
                WT.Add(start); WT.Add(start + 3); WT.Add(start + 2);
            }
        }
    }
}
