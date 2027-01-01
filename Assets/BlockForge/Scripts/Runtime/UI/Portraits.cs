using System.Collections.Generic;
using BlockForge.Enemies;
using UnityEngine;

namespace BlockForge.UI
{
    /// <summary>Petits portraits « pixel » des personnages et des animaux pour les menus : un seul maillage coloré par portrait, dessiné d'après leur fiche.</summary>
    public static class Portraits
    {
        static readonly Dictionary<int, Mesh> _cache = new Dictionary<int, Mesh>();
        static readonly List<Vector3> V = new List<Vector3>(); static readonly List<Color> C = new List<Color>(); static readonly List<int> T = new List<int>();

        /// <summary>Ajoute un rectangle ombré (plus clair en haut) ; chaque nouveau rectangle passe devant les précédents.</summary>
        static void R(float x0, float y0, float x1, float y1, Color c, float shade = 0.16f)
        {
            int k = V.Count; float z = -k * 0.0012f; V.Add(new Vector3(x0, y0, z)); V.Add(new Vector3(x1, y0, z)); V.Add(new Vector3(x1, y1, z)); V.Add(new Vector3(x0, y1, z)); var l = c.linear; Color lo = l * (1f - shade), hi = l * (1f + shade * 0.5f); lo.a = hi.a = 1f; C.Add(lo); C.Add(lo); C.Add(hi); C.Add(hi); T.Add(k); T.Add(k + 2); T.Add(k + 1); T.Add(k); T.Add(k + 3); T.Add(k + 2);
        }
        /// <summary>Rectangle symétrique (gauche et droite).</summary>
        static void S(float x0, float y0, float x1, float y1, Color c) { R(x0, y0, x1, y1, c); R(-x1, y0, -x0, y1, c); }
        static Mesh Done(int key) { var m = new Mesh { name = "Portrait" }; m.SetVertices(V); m.SetColors(C); m.SetUVs(0, new Vector2[V.Count]); m.SetTriangles(T, 0); m.RecalculateNormals(); m.RecalculateBounds(); _cache[key] = m; return m; }
        static void Begin() { V.Clear(); C.Clear(); T.Clear(); }

        static Mesh Get(EntryType type, int index)
        {
            int key = (type == EntryType.Animal ? 1 << 20 : 0) + index; if (_cache.TryGetValue(key, out var m) && m != null) return m; Begin();
            if (type == EntryType.Animal) { var sp = Species.All[Mathf.Clamp(index, 0, Species.All.Count - 1)]; if (sp.Habitat == Habitat.Water || sp.TailFin || sp.VerticalTailFin || sp.Tentacles > 0) Swimmer(sp); else Beast(sp); } else Person(index);
            return Done(key);
        }

        /// <summary>Crée le portrait dans une case (taille = côté du carré, en mètres).</summary>
        public static GameObject Make(Transform parent, EntryType type, int index, Vector3 pos, float size)
        {
            var g = new GameObject("Portrait"); g.layer = Layers.UI; g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = new Vector3(size, size, size * 0.1f); g.AddComponent<MeshFilter>().sharedMesh = Get(type, index); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Mats.Ui(Color.white); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return g;
        }

        static void Person(int index)
        {
            CharacterSpec s = null; int n = CharacterSpec.All.Count; int foe = -1; if (index >= CharacterSpec.ExtraBase) s = CharacterSpec.Extras[Mathf.Clamp(index - CharacterSpec.ExtraBase, 0, CharacterSpec.Extras.Count - 1)]; else if (index < n) s = CharacterSpec.All[index]; else foe = index - n;
            var ink = new Color(0.07f, 0.06f, 0.07f); var white = new Color(0.96f, 0.96f, 0.94f);
            if (s == null)
            {
                string nm = Inventory.CharacterName(index); bool golem = nm.Contains("Golem"), dummy = nm.Contains("annequin"); var sk0 = golem ? new Color(0.72f, 0.71f, 0.68f) : dummy ? new Color(0.82f, 0.68f, 0.45f) : new Color(0.50f, 0.60f, 0.42f);
                R(-0.44f, -0.5f, 0.44f, -0.24f, golem ? sk0 * 0.85f : dummy ? sk0 * 0.8f : new Color(0.45f, 0.18f, 0.16f)); R(-0.29f, -0.28f, 0.29f, 0.36f, sk0); if (golem) { R(-0.33f, 0.16f, 0.33f, 0.24f, sk0 * 0.72f); R(-0.06f, -0.12f, 0.06f, 0.1f, sk0 * 0.85f); } else if (!dummy) { R(-0.31f, 0.26f, 0.31f, 0.38f, sk0 * 0.55f); R(-0.16f, -0.18f, 0.16f, -0.10f, ink); R(-0.10f, -0.13f, -0.04f, -0.10f, white); R(0.05f, -0.18f, 0.10f, -0.15f, white); }
                S(0.07f, 0.03f, 0.20f, 0.12f, dummy ? ink : new Color(0.95f, 0.16f, 0.10f)); return;
            }
            var skin = s.Skeleton ? new Color(0.90f, 0.89f, 0.83f) : s.Skin ?? (index % 4 == 1 ? new Color(0.48f, 0.32f, 0.22f) : index % 4 == 2 ? new Color(0.72f, 0.52f, 0.38f) : new Color(0.93f, 0.74f, 0.60f)); bool lng = s.LongHair || s.Female || (s.Model != null && s.Model.Contains("irl")); var hair = s.Real ? s.HairColor : s.Hair; bool bald = s.Bald || s.Skeleton;
            var shirt = s.Armor.a > 0.1f ? s.Armor : s.Shorts || s.Name.Contains("(nu)") ? skin * 0.95f : s.OutfitTint ?? s.Shirt; if (s.Cape.a > 0.1f) R(-0.48f, -0.5f, 0.48f, -0.2f, s.Cape);
            if (lng && !bald) R(-0.36f, -0.34f, 0.36f, 0.40f, hair * 0.8f);
            R(-0.42f, -0.5f, 0.42f, -0.28f, shirt); if (s.Apron.a > 0.1f) R(-0.18f, -0.5f, 0.18f, -0.28f, s.Apron); R(-0.10f, -0.34f, 0.10f, -0.22f, skin * 0.85f); R(-0.27f, -0.25f, 0.27f, 0.34f, skin);
            if (!bald) { R(-0.30f, 0.20f, 0.30f, 0.40f, hair); S(0.24f, lng ? -0.28f : 0.02f, 0.32f, 0.36f, hair); if (lng) R(-0.24f, 0.14f, 0.02f, 0.24f, hair); }
            if (s.Beard) { R(-0.27f, -0.27f, 0.27f, -0.10f, hair * 0.9f); R(-0.10f, -0.16f, 0.10f, -0.12f, skin * 0.7f); }
            if (s.Skeleton) { S(0.06f, -0.01f, 0.20f, 0.14f, ink); R(-0.03f, -0.09f, 0.03f, -0.02f, ink); R(-0.17f, -0.22f, 0.17f, -0.13f, ink); for (int i = -2; i <= 2; i++) R(i * 0.065f - 0.022f, -0.21f, i * 0.065f + 0.022f, -0.14f, white); }
            else { S(0.06f, 0.01f, 0.19f, 0.11f, white); S(0.09f, 0.01f, 0.155f, 0.11f, index % 3 == 0 ? new Color(0.22f, 0.42f, 0.66f) : new Color(0.28f, 0.19f, 0.12f)); S(0.05f, 0.13f, 0.20f, 0.16f, hair * 0.8f); R(-0.04f, -0.07f, 0.04f, 0.01f, skin * 0.86f); if (!s.Beard) R(-0.09f, -0.17f, 0.09f, -0.13f, new Color(skin.r * 0.72f, skin.g * 0.45f, skin.b * 0.42f)); }
            if (s.Glasses) { S(0.045f, -0.015f, 0.215f, 0.13f, ink); S(0.065f, 0.005f, 0.195f, 0.11f, new Color(0.45f, 0.62f, 0.75f)); R(-0.05f, 0.05f, 0.05f, 0.075f, ink); }
            var hc = s.HatColor;
            switch (s.Hat)
            {
                case NpcHat.Straw: R(-0.46f, 0.24f, 0.46f, 0.31f, new Color(0.86f, 0.72f, 0.38f)); R(-0.25f, 0.30f, 0.25f, 0.47f, new Color(0.90f, 0.77f, 0.42f)); R(-0.25f, 0.30f, 0.25f, 0.34f, hc); break;
                case NpcHat.Cap: R(-0.31f, 0.26f, 0.31f, 0.44f, hc); R(-0.36f, 0.20f, 0.20f, 0.27f, hc * 0.75f); break;
                case NpcHat.Hood: R(-0.34f, 0.24f, 0.34f, 0.46f, hc); S(0.24f, -0.28f, 0.35f, 0.40f, hc * 0.85f); break;
                case NpcHat.Helmet: R(-0.32f, 0.20f, 0.32f, 0.46f, hc); R(-0.33f, 0.18f, 0.33f, 0.23f, hc * 0.7f); break;
                case NpcHat.KnightHelm: R(-0.32f, -0.27f, 0.32f, 0.44f, hc); R(-0.25f, 0.02f, 0.25f, 0.09f, ink); R(-0.02f, -0.24f, 0.02f, 0.40f, hc * 0.65f); R(-0.04f, 0.42f, 0.04f, 0.5f, new Color(0.85f, 0.2f, 0.18f)); break;
                case NpcHat.Wizard: R(-0.42f, 0.22f, 0.42f, 0.28f, hc); R(-0.24f, 0.27f, 0.24f, 0.36f, hc); R(-0.14f, 0.35f, 0.16f, 0.44f, hc); R(-0.04f, 0.43f, 0.10f, 0.5f, hc * 1.1f); break;
                case NpcHat.Crown: R(-0.29f, 0.26f, 0.29f, 0.36f, new Color(0.96f, 0.76f, 0.24f)); for (int i = -1; i <= 1; i++) R(i * 0.22f - 0.05f, 0.35f, i * 0.22f + 0.05f, 0.45f, new Color(0.98f, 0.80f, 0.30f)); R(-0.04f, 0.28f, 0.04f, 0.34f, new Color(0.85f, 0.12f, 0.18f)); break;
                case NpcHat.Bandana: R(-0.31f, 0.18f, 0.31f, 0.32f, hc); R(0.28f, 0.06f, 0.37f, 0.24f, hc * 0.8f); break;
                case NpcHat.Chef: R(-0.28f, 0.26f, 0.28f, 0.34f, white * 0.9f); R(-0.34f, 0.33f, 0.34f, 0.5f, white); break;
                case NpcHat.Pirate: R(-0.42f, 0.22f, 0.42f, 0.32f, ink * 1.6f); R(-0.26f, 0.30f, 0.26f, 0.46f, ink * 1.6f); R(-0.05f, 0.32f, 0.05f, 0.42f, white); break;
            }
        }

        static void Beast(Species p)
        {
            Color bc = p.BodyColor, hc = p.HeadColor.a > 0.1f ? p.HeadColor : bc, mk = p.MarkColor, ink = new Color(0.06f, 0.06f, 0.06f), ivory = new Color(0.93f, 0.89f, 0.78f), pink = new Color(0.90f, 0.60f, 0.60f); float asp = Mathf.Clamp(p.Head.x / Mathf.Max(0.05f, p.Head.y), 0.7f, 1.35f), w = 0.25f * Mathf.Sqrt(asp), h = 0.25f / Mathf.Sqrt(asp);
            // corps derrière, puis ailes, crinière, oreilles, cornes, tête
            if (p.Wings > 0f) { var wc = p.WingColor.a > 0.1f ? p.WingColor : bc * 0.8f; S(0.20f, -0.34f, 0.47f, 0.02f, wc); S(0.34f, -0.42f, 0.48f, -0.20f, wc * 0.8f); }
            R(-0.33f, -0.5f, 0.33f, -0.10f, bc * 0.88f); if (p.BellyColor.a > 0.1f) R(-0.17f, -0.5f, 0.17f, -0.14f, p.BellyColor); for (int i = 0; i < Mathf.Min(p.Spots, 4); i++) R(-0.28f + i * 0.15f, -0.44f + (i % 2) * 0.13f, -0.18f + i * 0.15f, -0.34f + (i % 2) * 0.13f, mk);
            if (p.Mane) R(-w - 0.15f, -h - 0.10f, w + 0.15f, h + 0.17f, mk);
            if (p.BigEars) S(w - 0.02f, -0.16f, w + 0.22f, h + 0.06f, hc * 0.9f); if (p.LongEars) { S(0.07f, h - 0.02f, 0.17f, Mathf.Min(0.5f, h + 0.27f), hc); S(0.095f, h + 0.02f, 0.145f, Mathf.Min(0.47f, h + 0.22f), pink); } if (p.Ears) { S(w - 0.11f, h - 0.03f, w + 0.03f, h + 0.11f, hc * 0.88f); S(w - 0.075f, h, w - 0.01f, h + 0.07f, pink * 0.9f); } if (p.FloppyEars) S(w - 0.02f, -0.12f, w + 0.10f, h - 0.02f, hc * 0.72f);
            if (p.Horns || p.CurvedHorns) { S(w - 0.03f, h - 0.03f, w + 0.11f, h + 0.04f, ivory); S(w + 0.05f, h, w + 0.12f, h + (p.CurvedHorns ? 0.10f : 0.16f), ivory); } if (p.Antlers) { var an = new Color(0.56f, 0.42f, 0.28f); S(0.08f, h - 0.02f, 0.13f, Mathf.Min(0.48f, h + 0.24f), an); S(0.12f, h + 0.08f, 0.26f, h + 0.12f, an); S(0.22f, h + 0.11f, 0.26f, Mathf.Min(0.48f, h + 0.22f), an); } if (p.Ossicones) { S(0.06f, h - 0.02f, 0.11f, h + 0.13f, hc); S(0.05f, h + 0.11f, 0.12f, h + 0.17f, mk); }
            R(-w, -h, w, h, hc); if (p.HorseMane) R(-0.06f, 0.02f, 0.06f, h + 0.08f, mk); for (int i = 0; i < Mathf.Min(p.Stripes, 3); i++) R(-0.10f + i * 0.08f, h - 0.11f, -0.06f + i * 0.08f, h, mk); if (p.MaskFace) R(-w + 0.02f, -0.03f, w - 0.02f, 0.11f, mk); if (p.EyePatches) S(0.05f, -0.03f, 0.20f, 0.13f, mk);
            S(Mathf.Min(0.08f, w * 0.4f), 0.0f, Mathf.Min(0.08f, w * 0.4f) + 0.085f, 0.095f, p.EyePatches || p.MaskFace || hc.grayscale < 0.22f ? new Color(0.95f, 0.95f, 0.92f) : p.EyeColor); S(Mathf.Min(0.08f, w * 0.4f) + 0.045f, 0.055f, Mathf.Min(0.08f, w * 0.4f) + 0.075f, 0.085f, p.EyePatches || p.MaskFace || hc.grayscale < 0.22f ? ink : Color.white);
            if (p.Trunk) { R(-0.065f, -0.48f, 0.065f, 0.0f, hc * 0.92f); for (int i = 0; i < 4; i++) R(-0.065f, -0.42f + i * 0.09f, 0.065f, -0.405f + i * 0.09f, hc * 0.7f); } else if (p.Snout) { var sn = Color.Lerp(hc, hc.r > hc.g * 1.25f && hc.grayscale > 0.5f ? pink : ivory, 0.45f); R(-w * 0.55f, -h - 0.02f, w * 0.55f, -h * 0.28f, sn); S(0.03f, -h * 0.62f, 0.065f, -h * 0.45f, ink); R(-0.05f, -h + 0.03f, 0.05f, -h + 0.045f, ink); }
            if (p.Beak) { R(-0.09f, -0.13f, 0.09f, -0.01f, new Color(0.97f, 0.66f, 0.16f)); R(-0.09f, -0.085f, 0.09f, -0.075f, new Color(0.70f, 0.42f, 0.08f)); } if (p.Wattle) { R(-0.05f, -0.23f, 0.05f, -0.13f, new Color(0.86f, 0.16f, 0.14f)); R(-0.05f, h - 0.01f, 0.05f, h + 0.08f, new Color(0.86f, 0.16f, 0.14f)); } if (p.Tusks) S(0.09f, -0.34f, 0.14f, -0.12f, ivory); if (p.Horn) { R(-0.045f, -0.02f, 0.045f, 0.12f, ivory * 0.9f); R(-0.025f, 0.10f, 0.025f, 0.24f, ivory); } if (p.Beard) R(-0.06f, -h - 0.15f, 0.06f, -h + 0.01f, ivory);
            if (!p.Snout && !p.Beak && !p.Trunk) { R(-0.03f, -0.09f, 0.03f, -0.04f, ink); R(-0.07f, -0.155f, 0.07f, -0.135f, ink); }
        }

        static void Swimmer(Species p)
        {
            Color bc = p.BodyColor, ink = new Color(0.06f, 0.06f, 0.06f), be = p.BellyColor.a > 0.1f ? p.BellyColor : Color.Lerp(bc, Color.white, 0.35f), fin = p.WingColor.a > 0.1f ? p.WingColor : bc * 0.78f;
            if (p.Tentacles > 0) { int n = Mathf.Clamp(p.Tentacles, 4, 8); for (int i = 0; i < n; i++) { float x = Mathf.Lerp(-0.26f, 0.26f, i / (float)(n - 1)), d = (i % 2) * 0.09f; R(x - 0.03f, -0.46f + d, x + 0.03f, -0.02f, bc * (i % 2 == 0 ? 0.78f : 0.9f)); } R(-0.24f, 0.34f, 0.24f, 0.44f, bc); R(-0.32f, -0.08f, 0.32f, 0.36f, bc); R(-0.24f, 0.24f, -0.10f, 0.32f, Color.Lerp(bc, Color.white, 0.45f)); S(0.08f, 0.03f, 0.19f, 0.15f, Color.white); S(0.11f, 0.04f, 0.17f, 0.12f, ink); return; }
            float hh = Mathf.Clamp(0.34f * p.Body.y / Mathf.Max(0.1f, p.Body.z) + 0.08f, 0.12f, 0.27f);
            R(0.28f, -0.04f, 0.38f, 0.04f, bc * 0.9f); R(0.35f, -0.17f, 0.45f, 0.17f, fin); R(0.43f, 0.06f, 0.49f, 0.24f, fin); R(0.43f, -0.24f, 0.49f, -0.06f, fin); if (p.DorsalFin) { R(-0.06f, hh - 0.02f, 0.14f, hh + 0.10f, fin); R(0.02f, hh + 0.08f, 0.14f, hh + 0.19f, fin); } if (p.SideFins) R(-0.04f, -hh - 0.13f, 0.12f, -hh + 0.02f, fin);
            R(-0.44f, -hh * 0.55f, -0.34f, hh * 0.55f, bc); R(-0.36f, -hh * 0.85f, 0.20f, hh, bc); R(0.18f, -hh * 0.55f, 0.30f, hh * 0.6f, bc); R(-0.40f, -hh, 0.16f, -hh * 0.35f, be); for (int i = 0; i < Mathf.Min(p.Stripes, 4); i++) R(-0.14f + i * 0.11f, -hh * 0.35f, -0.09f + i * 0.11f, hh, p.MarkColor); if (p.Gills) for (int i = 0; i < 3; i++) R(-0.17f + i * 0.045f, -0.06f, -0.155f + i * 0.045f, 0.07f, ink);
            R(-0.335f, 0.02f, -0.235f, 0.12f, Color.white); R(-0.315f, 0.035f, -0.255f, 0.095f, ink); R(-0.44f, -0.045f, -0.33f, -0.03f, ink);
        }
    }
}
