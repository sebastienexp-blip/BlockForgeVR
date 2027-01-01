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

        static Material _clear;
        /// <summary>Verre : invisible de face, reflets du ciel et du soleil sur les bords (il ne voile plus la vue, surtout dans l'espace).</summary>
        public static Material Glass()
        {
            if (_clear != null) return _clear;
            _clear = Own("BF_Glass"); if (_clear == null) { _clear = Transparent(new Color(0.02f, 0.03f, 0.04f, 0.08f)); _clear.SetFloat("_Cull", 0f); }
            return _clear;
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

        // ───────── Textures embarquées (Resources/BFTex) ─────────
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();

        /// <summary>Texture embarquée (image JPG/PNG rangée en .bytes : aucun réglage d'import à prévoir).</summary>
        public static Texture2D Tex(string name)
        {
            if (_tex.TryGetValue(name, out var t) && t != null) return t;
            var a = Resources.Load<TextAsset>("BFTex/" + name);
            if (a == null) { Debug.LogWarning("[BlockForge] Texture absente : " + name); t = Texture2D.grayTexture; }
            else if (name == "CloudNoise")
            {
                t = new Texture2D(512, 512, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
                t.SetPixelData(a.bytes, 0); t.Apply(true, true);
            }
            else
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name };
                ImageConversion.LoadImage(t, a.bytes, true);
                t.wrapMode = name == "Puff" || name == "Flame" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                t.filterMode = FilterMode.Trilinear; t.anisoLevel = name == "Puff" || name == "Flame" ? 1 : 4;
            }
            _tex[name] = t;
            return t;
        }

        static Texture2D _glowTex;
        /// <summary>Lueur ronde douce (calculée).</summary>
        public static Texture2D GlowTex
        {
            get
            {
                if (_glowTex != null) return _glowTex;
                const int N = 64;
                _glowTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Lueur", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r); a = a * a * 0.55f + Mathf.Clamp01(1f - r * 3.2f) * 0.6f;
                    px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
                _glowTex.SetPixels32(px); _glowTex.Apply(true, true);
                return _glowTex;
            }
        }

        static Texture2D _beamTex;
        /// <summary>Rayon lumineux : cœur blanc, bords qui s'éteignent (pour les lasers, traceurs, traînées, éclairs).</summary>
        public static Material Beam(float intensity = 2f)
        {
            if (_beamTex == null)
            {
                _beamTex = new Texture2D(4, 64, TextureFormat.RGBA32, true) { name = "Rayon", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) { float d = Mathf.Abs((y + 0.5f) / 32f - 1f); float a = Mathf.Exp(-d * d * 7f) * 0.55f + Mathf.Clamp01(1f - d * 3.4f) * 0.6f; for (int x = 0; x < 4; x++) _beamTex.SetPixel(x, y, new Color(1f, 1f, 1f, d > 0.97f ? 0f : Mathf.Clamp01(a))); }
                _beamTex.Apply(true, true);
            }
            return Fx(true, _beamTex, false, false, false, intensity);
        }

        /// <summary>Matériau maison chargé s'il est disponible et supporté (sinon null).</summary>
        public static Material Own(string name)
        {
            var t = Resources.Load<Material>("Materials/" + name);
            return t != null && t.shader != null && t.shader.isSupported ? new Material(t) : null;
        }

        static readonly int P_ = Shader.PropertyToID("_P");

        /// <summary>Effet non éclairé : additif (lueurs, feu) ou transparent (fumée, anneaux, interface).</summary>
        public static Material Fx(bool additive, Texture tex = null, bool fog = true, bool far = false, bool lit = false, float intensity = 1f)
        {
            var m = Own("BF_Fx");
            if (m == null)
            {
                m = new Material(additive ? Additive() : Particle());
                if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                return m;
            }
            m.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_Dst", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetVector(P_, new Vector4(fog ? 1f : 0f, far ? 1f : 0f, lit ? 1f : 0f, intensity));
            return m;
        }

        static readonly Dictionary<Color32, Material> _ui = new Dictionary<Color32, Material>();
        static bool _uiChecked; static Material _uiTemplate;

        /// <summary>Matériau d'interface : opaque, dégradé par sommet, jamais noyé dans le brouillard.</summary>
        public static Material Ui(Color c)
        {
            if (!_uiChecked) { _uiChecked = true; _uiTemplate = Own("BF_Fx"); }
            if (_uiTemplate == null) return Unlit(c);
            Color32 k = c;
            if (_ui.TryGetValue(k, out var m) && m != null) return m;
            m = new Material(_uiTemplate);
            bool solid = c.a > 0.99f;
            m.SetFloat("_Src", (float)(solid ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.SrcAlpha));
            m.SetFloat("_Dst", (float)(solid ? UnityEngine.Rendering.BlendMode.Zero : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZW", solid ? 1f : 0f);
            m.SetFloat("_Cull", 2f);
            m.SetVector(P_, new Vector4(0f, 0f, 0f, 1f));
            SetColor(m, c);
            m.renderQueue = solid ? 2460 : 3050;
            _ui[k] = m;
            return m;
        }

        public static Material Particle() => Template("BF_Particle", "Universal Render Pipeline/Particles/Unlit");
        public static Material Additive() => Template("BF_Additive", "Universal Render Pipeline/Particles/Unlit");

        public static Material Sky()
        {
            var own = Own("BF_SkyReal");
            if (own != null) return own;
            return Resources.Load<Material>("Materials/BF_Sky");
        }

        public static void Tint(Renderer r, Color c)
        {
            if (r == null) return;
            r.sharedMaterial = Lit(c);
        }
    }
}
