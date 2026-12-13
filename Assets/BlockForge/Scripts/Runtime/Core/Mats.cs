using System.Collections.Generic;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Matériaux du jeu. Les modèles (Resources/Materials) sont créés par l'outil de construction :
    /// ils garantissent que les shaders URP sont inclus dans l'APK.
    /// </summary>
    public static class Mats
    {
        static readonly Dictionary<string, Material> Templates = new Dictionary<string, Material>();
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        static Material Template(string name, string fallbackShader)
        {
            if (Templates.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("Materials/" + name);
            if (m == null)
            {
                var s = Shader.Find(fallbackShader) ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                m = new Material(s);
                Debug.LogWarning("[BlockForge] Modèle de matériau absent : " + name);
            }
            Templates[name] = m;
            return m;
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        /// <summary>Matériau éclairé (partagé par couleur).</summary>
        public static Material Lit(Color c, float smoothness = 0.25f, float metallic = 0f)
        {
            string key = "lit" + ColorUtility.ToHtmlStringRGBA(c) + smoothness.ToString("0.00") + metallic.ToString("0.00");
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var m = new Material(Template("BF_Lit", "Universal Render Pipeline/Lit"));
            SetColor(m, c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            Cache[key] = m;
            return m;
        }

        static Material _skinTemplate;
        static bool _skinChecked;

        /// <summary>Peau réaliste (diffusion sous la peau) ; repli sur le matériau éclairé standard.</summary>
        public static Material Skin(Color c, float smoothness = 0.45f)
        {
            if (!_skinChecked)
            {
                _skinChecked = true;
                var t = Resources.Load<Material>("Materials/BF_Skin");
                if (t != null && t.shader != null && t.shader.isSupported) _skinTemplate = t;
            }
            if (_skinTemplate == null) return Lit(c, smoothness * 0.7f);
            string key = "skin" + ColorUtility.ToHtmlStringRGBA(c) + smoothness.ToString("0.00");
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var m = new Material(_skinTemplate);
            SetColor(m, c);
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            Cache[key] = m;
            return m;
        }

        /// <summary>Matériau émissif simple (non éclairé).</summary>
        public static Material Unlit(Color c)
        {
            string key = "unlit" + ColorUtility.ToHtmlStringRGBA(c);
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var m = new Material(Template("BF_Unlit", "Universal Render Pipeline/Unlit"));
            SetColor(m, c);
            Cache[key] = m;
            return m;
        }

        /// <summary>Matériau transparent (instance propre : sa couleur peut être animée).</summary>
        public static Material Transparent(Color c)
        {
            var m = new Material(Template("BF_Transparent", "Universal Render Pipeline/Unlit"));
            SetColor(m, c);
            return m;
        }

        static Material _voxel;

        public static Material Voxel(Texture2D atlas)
        {
            if (_voxel != null) return _voxel;
            var m = _voxel = new Material(Template("BF_Voxel", "Universal Render Pipeline/Simple Lit"));
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", atlas);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", atlas);
            SetColor(m, Color.white);
            return m;
        }

        static Material _terrain;

        /// <summary>Matériau du terrain (morceaux de monde) : occlusion ambiante par sommet.</summary>
        public static Material VoxelTerrain(Texture2D atlas)
        {
            if (_terrain != null) return _terrain;
            var t = Resources.Load<Material>("Materials/BF_VoxelAO");
            if (t == null || t.shader == null || !t.shader.isSupported) return Voxel(atlas);
            var m = _terrain = new Material(t);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", atlas);
            SetColor(m, Color.white);
            m.enableInstancing = true;
            return m;
        }

        static Material _water;

        /// <summary>Eau : shader de vagues réaliste si disponible, sinon transparent simple.</summary>
        public static Material Water()
        {
            if (_water != null) return _water;
            var t = Resources.Load<Material>("Materials/BF_Water");
            if (t != null && t.shader != null && t.shader.isSupported) _water = new Material(t);
            else _water = Transparent(new Color(0.13f, 0.33f, 0.47f, 0.68f));
            return _water;
        }

        static Material _glass;

        /// <summary>Verre et glace : atlas avec transparence.</summary>
        public static Material VoxelGlass(Texture2D atlas)
        {
            if (_glass != null) return _glass;
            _glass = new Material(Template("BF_Transparent", "Universal Render Pipeline/Unlit"));
            if (_glass.HasProperty("_BaseMap")) _glass.SetTexture("_BaseMap", atlas);
            if (_glass.HasProperty("_MainTex")) _glass.SetTexture("_MainTex", atlas);
            SetColor(_glass, Color.white);
            return _glass;
        }

        public static Material Particle() => Template("BF_Particle", "Universal Render Pipeline/Particles/Unlit");
        public static Material Additive() => Template("BF_Additive", "Universal Render Pipeline/Particles/Unlit");

        public static Material Sky()
        {
            var m = Resources.Load<Material>("Materials/BF_Sky");
            return m;
        }

        public static void Tint(Renderer r, Color c)
        {
            if (r == null) return;
            r.sharedMaterial = Lit(c);
        }
    }
}
