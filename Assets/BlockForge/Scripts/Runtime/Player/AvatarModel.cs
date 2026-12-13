using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BlockForge.Player
{
    /// <summary>
    /// Personnage 3D du joueur (ex. « James ») : maillage skinné préparé hors du jeu (squelette de 17 os et poids
    /// de la peau calculés à partir du modèle fourni), chargé depuis Resources/Avatars/&lt;nom&gt;.bytes.
    /// Les os sont posés à chaque image par PlayerAvatar (cinématique inverse casque + mains).
    /// </summary>
    public sealed class AvatarModel
    {
        public GameObject Root;
        public SkinnedMeshRenderer Renderer;
        public Transform[] Bones;
        public Vector3[] Bind, Tail;
        readonly Dictionary<string, int> _index = new Dictionary<string, int>();

        public Transform this[string n] => _index.TryGetValue(n, out var i) ? Bones[i] : null;
        public Vector3 BindOf(string n) => _index.TryGetValue(n, out var i) ? Bind[i] : Vector3.zero;
        public Vector3 TailOf(string n) => _index.TryGetValue(n, out var i) ? Tail[i] : Vector3.zero;
        public float Length(string n) => Vector3.Distance(BindOf(n), TailOf(n));

        static string Str(BinaryReader r) { int n = r.ReadInt32(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }

        public static AvatarModel Load(string name, bool shorts, Color skin, int layer) => Load(name, shorts, skin, layer, null, Color.black);

        /// <summary>Personnage réaliste : seules les pièces de la tenue sont gardées, avec ses couleurs (et la couleur des cheveux).</summary>
        public static AvatarModel Load(string name, Outfit outfit, Color skin, Color hair, int layer, Color? firstTint = null)
            => Load(name, false, skin, layer, outfit, hair, firstTint);

        static AvatarModel Load(string name, bool shorts, Color skin, int layer, Outfit outfit, Color hair, Color? firstTint = null)
        {
            var ta = Resources.Load<TextAsset>("Avatars/" + name);
            if (ta == null) { Debug.LogWarning("[BlockForge] Avatar introuvable : " + name); return null; }
            var a = new AvatarModel();
            using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
            {
                var magic = new string(r.ReadChars(4));
                if (magic != "BFM1" && magic != "BFM2") return null;
                bool v2 = magic == "BFM2";
                int nv = r.ReadInt32();
                var pos = new Vector3[nv];
                for (int i = 0; i < nv; i++) pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var bi = r.ReadBytes(nv * 4);
                var bw = new BoneWeight[nv];
                for (int i = 0; i < nv; i++)
                {
                    bw[i].boneIndex0 = bi[i * 4]; bw[i].boneIndex1 = bi[i * 4 + 1]; bw[i].boneIndex2 = bi[i * 4 + 2]; bw[i].boneIndex3 = bi[i * 4 + 3];
                }
                for (int i = 0; i < nv; i++) { bw[i].weight0 = r.ReadSingle(); bw[i].weight1 = r.ReadSingle(); bw[i].weight2 = r.ReadSingle(); bw[i].weight3 = r.ReadSingle(); }
                Vector2[] uv = null;
                if (v2) { uv = new Vector2[nv]; for (int i = 0; i < nv; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
                int ns = r.ReadInt32();
                var subs = new List<(string n, string tex, int[] t)>();
                for (int s = 0; s < ns; s++)
                {
                    var sn = Str(r); var tx = v2 ? Str(r) : ""; int c = r.ReadInt32(); var t = new int[c];
                    for (int k = 0; k < c; k++) t[k] = (int)r.ReadUInt32();
                    if (outfit == null) { if (sn == "Shorts" && !shorts) continue; }
                    else
                    {
                        bool garment = System.Array.IndexOf(Outfits.Garments, sn) >= 0;
                        bool worn = false;
                        foreach (var pc in outfit.Pieces) if (pc.piece == sn) worn = true;
                        if (garment && !worn) continue;
                        if (sn == "Feet")
                        {
                            bool shod = false;
                            foreach (var pc in outfit.Pieces) if (pc.piece == "Shoes" || pc.piece == "Boots") shod = true;
                            if (shod) continue;
                        }
                    }
                    subs.Add((sn, tx, t));
                }
                int nb = r.ReadInt32();
                var names = new string[nb]; var parents = new int[nb];
                a.Bind = new Vector3[nb]; a.Tail = new Vector3[nb];
                for (int b = 0; b < nb; b++)
                {
                    names[b] = Str(r); parents[b] = r.ReadInt32();
                    a.Bind[b] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    a.Tail[b] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                }
                a.Root = new GameObject("Avatar_" + name);
                a.Root.layer = layer;
                a.Bones = new Transform[nb];
                for (int b = 0; b < nb; b++)
                {
                    var t = new GameObject(names[b]).transform;
                    t.SetParent(parents[b] >= 0 ? a.Bones[parents[b]] : a.Root.transform, false);
                    t.position = a.Bind[b]; t.rotation = Quaternion.identity;
                    a.Bones[b] = t; a._index[names[b]] = b;
                }
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.vertices = pos;
                if (uv != null) mesh.uv = uv;
                mesh.boneWeights = bw;
                mesh.subMeshCount = subs.Count;
                var mats = new Material[subs.Count];
                for (int s = 0; s < subs.Count; s++)
                {
                    mesh.SetTriangles(subs[s].t, s);
                    mats[s] = string.IsNullOrEmpty(subs[s].tex) ? MatFor(subs[s].n, skin) : TexMat(subs[s].tex);
                    if (outfit == null) continue;
                    var sn = subs[s].n;
                    if (sn == "Hair" || sn == "HairLong" || sn == "Ponytail" || sn == "Eyebrows") mats[s] = Mats.Lit(hair, 0.35f);
                    else if (sn == "Feet") mats[s] = Mats.Lit(skin, 0.3f);
                    else if (sn == "Soles")
                    {
                        bool shod = false; foreach (var pc in outfit.Pieces) if (pc.piece == "Shoes" || pc.piece == "Boots") shod = true;
                        mats[s] = shod ? Mats.Lit(new Color(0.85f, 0.84f, 0.8f), 0.3f) : Mats.Skin(skin, 0.42f);
                    }
                    else
                        for (int k = 0; k < outfit.Pieces.Length; k++)
                            if (outfit.Pieces[k].piece == sn)
                            {
                                var col = k == 0 && firstTint.HasValue ? firstTint.Value : outfit.Pieces[k].color;
                                bool shiny = sn == "Boots" || sn == "Shoes" || sn == "Helmet";
                                mats[s] = Mats.Lit(col, shiny ? 0.45f : 0.15f);
                            }
                }
                var bp = new Matrix4x4[nb];
                for (int b = 0; b < nb; b++) bp[b] = a.Bones[b].worldToLocalMatrix * a.Root.transform.localToWorldMatrix;
                mesh.bindposes = bp;
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var go = new GameObject("Corps");
                go.layer = layer;
                go.transform.SetParent(a.Root.transform, false);
                var smr = go.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = mesh; smr.bones = a.Bones; smr.rootBone = a.Bones[0]; smr.sharedMaterials = mats;
                smr.updateWhenOffscreen = true;
                a.Renderer = smr;
            }
            return a;
        }

        static readonly Dictionary<string, Material> TexMats = new Dictionary<string, Material>();
        static Material TexMat(string tex)
        {
            if (TexMats.TryGetValue(tex, out var m) && m != null) return m;
            var t = Resources.Load<Texture2D>("Avatars/" + tex);
            m = new Material(Mats.Lit(Color.white, 0.3f)) { name = tex };
            if (t != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t); m.mainTexture = t; }
            TexMats[tex] = m;
            return m;
        }

        static Material MatFor(string n, Color skin)
        {
            switch (n)
            {
                case "Body": case "Head": return Mats.Skin(skin, 0.42f);
                case "Gums": return Mats.Lit(new Color(0.68f, 0.3f, 0.32f), 0.6f);
                case "Tongue": return Mats.Lit(new Color(0.74f, 0.36f, 0.38f), 0.6f);
                case "TeethBottom": case "TeethTop": return Mats.Lit(new Color(0.95f, 0.93f, 0.86f), 0.7f);
                case "TopEyelashes": case "BottomEyelashes": return Mats.Lit(new Color(0.08f, 0.06f, 0.05f), 0.2f);
                case "Pupil": return Mats.Lit(new Color(0.02f, 0.02f, 0.02f), 0.9f);
                case "Iris": return Mats.Lit(new Color(0.33f, 0.21f, 0.11f), 0.8f);
                case "Eyeball": return Mats.Lit(new Color(0.95f, 0.94f, 0.92f), 0.8f);
                case "FingerNails": case "ToeNails": return Mats.Lit(new Color(0.9f, 0.72f, 0.66f), 0.6f);
                case "Shorts": return Mats.Lit(new Color(0.1f, 0.12f, 0.2f), 0.2f);
                case "Pants": return Mats.Lit(new Color(0.16f, 0.22f, 0.36f), 0.18f);
                case "Shirt": return Mats.Lit(new Color(0.42f, 0.44f, 0.46f), 0.12f);
                case "Shoes": return Mats.Lit(new Color(0.12f, 0.08f, 0.06f), 0.45f);
                case "Soles": return Mats.Lit(new Color(0.85f, 0.84f, 0.8f), 0.3f);
                case "Hair": case "Eyebrows": return Mats.Lit(new Color(0.16f, 0.1f, 0.06f), 0.35f);
                case "Lips": return Mats.Skin(new Color(skin.r * 0.85f, skin.g * 0.6f, skin.b * 0.6f), 0.6f);
                case "Muscles": return Mats.Lit(new Color(0.58f, 0.12f, 0.11f), 0.65f);
                case "Tendons": return Mats.Lit(new Color(0.88f, 0.82f, 0.74f), 0.6f);
                default: return Mats.Skin(skin, 0.42f);
            }
        }

        public void Destroy() { if (Root != null) Object.Destroy(Root); }
    }
}
