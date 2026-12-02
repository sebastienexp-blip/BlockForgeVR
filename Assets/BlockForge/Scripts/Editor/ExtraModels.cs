using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BlockForge.EditorTools
{
    /// <summary>
    /// Prépare les modèles 3D ajoutés (PNJ extra, mondes importés) : import lisible par le code, textures
    /// (cartes normales, compression, taille), et matériaux URP créés à partir des textures nommées
    /// « &lt;Matériau&gt;_Albedo / _Normal / _MS ». Appelé à chaque configuration du projet (CI).
    /// </summary>
    public static class ExtraModels
    {
        static readonly string[] Roots = { "Assets/BlockForge/Extras/Resources/Extras", "Assets/BlockForge/Extras/Resources/Worlds" };

        public static void Prepare()
        {
            foreach (var root in Roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (var folder in Directory.GetDirectories(root)) PrepareFolder(folder.Replace('\\', '/'));
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void PrepareFolder(string folder)
        {
            // Textures
            foreach (var png in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories))
            {
                var p = png.Replace('\\', '/');
                var ext = Path.GetExtension(p).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".tga" && ext != ".tif" && ext != ".bmp") continue;
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                bool normal = n.Contains("_normal") || n.EndsWith("_n") || n.Contains("normal");
                bool data = n.EndsWith("_ms") || n.Contains("metallic") || n.Contains("rough") || n.Contains("_ao");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !normal && !data;
                ti.alphaIsTransparency = !normal && !data;
                ti.mipmapEnabled = true;
                // Personnages : pleine résolution ; mondes : 2K (New York en 4K ne tenait pas en mémoire dans le casque)
                ti.maxTextureSize = folder.Contains("/Extras/Extras/") ? 8192 : 2048;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }
            // Modèles
            foreach (var f in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories))
            {
                var p = f.Replace('\\', '/');
                var fe = Path.GetExtension(p).ToLowerInvariant();
                if (fe != ".fbx" && fe != ".obj") continue;
                var mi = AssetImporter.GetAtPath(p) as ModelImporter;
                if (mi == null) continue;
                bool world = folder.Contains("/Worlds/") || folder.EndsWith("/Worlds");
                bool big = folder.Contains("NewYork");
                // Mondes : collisions générées à l'import (précalculées dans l'APK). New York (énorme) n'est pas
                // lisible par le processeur : moitié moins de mémoire, et pas de regroupement au chargement.
                mi.isReadable = !big;
                mi.addCollider = world;
                mi.importAnimation = false;
                mi.importBlendShapes = HasSkin(p); // expressions (clignement, bouche) des personnages
                mi.importCameras = false; mi.importLights = false;
                mi.optimizeGameObjects = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.animationType = HasSkin(p) ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
                mi.SaveAndReimport();
                MakeMaterials(p, folder);
            }
        }

        static bool HasSkin(string path)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return go != null && go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
        }

        static string Clean(string matName)
        {
            var n = matName.Replace(" (Instance)", "");
            int i = n.IndexOf('.'); if (i > 0) n = n.Substring(0, i);
            return n;
        }

        static Texture2D Tex(string folder, string mat, params string[] kinds)
        {
            foreach (var k in kinds)
                foreach (var ext in new[] { ".png", ".jpg", ".jpeg", ".tga", ".tif", ".bmp" })
                {
                    var t = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + mat + "_" + k + ext);
                    if (t != null) return t;
                }
            return null;
        }

        /// <summary>Matériau sans texture (couleur grise par défaut) : couleur devinée d'après son nom.</summary>
        static Color GuessColor(string name, Color c)
        {
            bool gray = Mathf.Abs(c.r - c.g) < 0.04f && Mathf.Abs(c.g - c.b) < 0.04f && c.r > 0.45f;
            if (!gray) return c;
            var n = name.ToLowerInvariant();
            if (n.Contains("skin") || n.Contains("peau") || n.Contains("body")) return new Color(0.86f, 0.67f, 0.56f);
            if (n.Contains("blonde")) return new Color(0.82f, 0.68f, 0.42f);
            if (n.Contains("brown_hair") || n.Contains("brown hair")) return new Color(0.3f, 0.2f, 0.12f);
            if (n.Contains("black_hair") || n.Contains("black hair")) return new Color(0.06f, 0.05f, 0.05f);
            if (n.Contains("hair") || n.Contains("cheveu")) return new Color(0.16f, 0.11f, 0.08f);
            if (n.Contains("brow") || n.Contains("lash") || n.Contains("beard")) return new Color(0.12f, 0.08f, 0.05f);
            if (n.Contains("jean")) return new Color(0.2f, 0.3f, 0.5f);
            if (n.Contains("blue")) return new Color(0.2f, 0.35f, 0.7f);
            if (n.Contains("red")) return new Color(0.65f, 0.1f, 0.1f);
            if (n.Contains("black")) return new Color(0.07f, 0.07f, 0.08f);
            if (n.Contains("white")) return new Color(0.92f, 0.92f, 0.9f);
            if (n.Contains("leather") || n.Contains("boot")) return new Color(0.35f, 0.22f, 0.12f);
            if (n.Contains("teeth") || n.Contains("dent")) return new Color(0.95f, 0.93f, 0.86f);
            if (n.Contains("eye")) return new Color(0.35f, 0.42f, 0.5f);
            if (n.Contains("metal") || n.Contains("stainless") || n.Contains("frame")) return new Color(0.6f, 0.6f, 0.62f);
            return c;
        }

        static void MakeMaterials(string fbx, string folder)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (go == null) return;
            string matDir = folder + "/Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(folder, "Materials");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var done = new HashSet<string>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                foreach (var src in r.sharedMaterials)
                {
                    if (src == null) continue;
                    string name = Clean(src.name);
                    // OBJ sans .mtl : matériau sans nom → nom du fichier (corps, cheveux, yeux…)
                    var ln = name.ToLowerInvariant();
                    if (ln.StartsWith("default") || ln == "no name" || ln == "none" || ln.StartsWith("lambert1") || ln.StartsWith("initialshading")) name = Path.GetFileNameWithoutExtension(fbx);
                    if (!done.Add(name)) continue;
                    string path = matDir + "/" + name + ".mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    bool fresh = m == null;
                    if (fresh) m = new Material(lit);
                    string texName = name.StartsWith("GP_Torso") ? "Torso" : name;
                    var cutTex = Tex(folder, texName, "AlbedoCut");
                    var albedo = cutTex ?? Tex(folder, texName, "Albedo", "BaseColor", "Diffuse", "Color");
                    // OBJ : textures nommées d'après le fichier (body_Albedo pour body.obj)
                    string fileTex = Path.GetFileNameWithoutExtension(fbx);
                    if (albedo == null && fbx.ToLowerInvariant().EndsWith(".obj")) { cutTex = Tex(folder, fileTex, "AlbedoCut"); albedo = cutTex ?? Tex(folder, fileTex, "Albedo"); }
                    var normal = Tex(folder, texName, "Normal") ?? (fbx.ToLowerInvariant().EndsWith(".obj") ? Tex(folder, fileTex, "Normal") : null);
                    var ms = Tex(folder, texName, "MS", "MetallicSmoothness");
                    Color baseC = src.HasProperty("_Color") ? src.color : Color.white;
                    if (albedo == null && src.mainTexture is Texture2D embedded) albedo = embedded;
                    if (albedo == null) baseC = GuessColor(name, baseC);
                    m.SetColor("_BaseColor", albedo != null ? Color.white : baseC);
                    if (albedo != null) { m.SetTexture("_BaseMap", albedo); m.mainTexture = albedo; }
                    if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
                    if (ms != null) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 0.6f); }
                    else m.SetFloat("_Smoothness", 0.3f);
                    string low = name.ToLowerInvariant();
                    // Cheveux, cils, iris, pupilles : découpe par l'alpha, double face
                    if (cutTex != null || low.Contains("transparency") || low.Contains("hair") || low.Contains("lash") || low.Contains("iris") || low.Contains("pupil") || low.Contains("brow") || low.Contains("leaf") || low.Contains("plant"))
                    {
                        m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON");
                        m.SetFloat("_Cull", 0f);
                        m.renderQueue = 2450;
                    }
                    // Verre, vitres, miroir : transparent ; lampe : émissive
                    if (low.Contains("watt") || low.Contains("water"))
                    {
                        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        m.SetColor("_BaseColor", new Color(0.55f, 0.7f, 0.8f, 0.82f)); m.SetFloat("_Smoothness", 0.92f);
                        m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
                    }
                    if (low.Contains("kaca") || low.Contains("glass") || low.Contains("gelas") || low.Contains("window") || low.Contains("verre"))
                    {
                        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        m.SetColor("_BaseColor", new Color(0.85f, 0.92f, 0.95f, 0.18f)); m.SetFloat("_Smoothness", 0.95f);
                        m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
                    }
                    if (low.Contains("cermin") || low.Contains("mirror") || low.Contains("aluminium") || low.Contains("metal"))
                    { m.SetFloat("_Metallic", low.Contains("alu") || low.Contains("metal") ? 0.9f : 1f); m.SetFloat("_Smoothness", 0.9f); }
                    if (low.Contains("emmision") || low.Contains("emission") || low.Contains("lamp"))
                    { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.92f, 0.78f) * 1.6f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                    if (low.Contains("tv") || low.Contains("kerangka") || low.Contains("pictureborder")) m.SetFloat("_Smoothness", 0.75f);
                    if (low.Contains("netflix") || low.Contains("screen")) { m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", albedo); m.SetColor("_EmissionColor", Color.white * 0.8f); }
                    if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
                    Debug.Log("[ExtraModels] " + fbx + " : matériau " + src.name + " → " + path + (albedo != null ? " (texture " + albedo.name + ")" : " (sans texture)"));
                }
        }
    }
}
