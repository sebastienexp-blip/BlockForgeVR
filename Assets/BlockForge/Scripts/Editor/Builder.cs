#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace BlockForge.EditorTools
{
    /// <summary>
    /// Configuration automatique du projet (sans PC) et construction de l'APK Quest 3, appelée par GitHub Actions.
    /// Crée : le pipeline URP (profil VR mobile), les modèles de matériaux (Resources), la scène de démarrage,
    /// les réglages XR (OpenXR + Meta Quest + manettes Touch) et les réglages Android.
    /// </summary>
    public static class Builder
    {
        const string Root = "Assets/BlockForge";
        const string SettingsDir = Root + "/Settings";
        const string MaterialsDir = Root + "/Resources/Materials";
        const string ScenePath = Root + "/Scenes/Main.unity";
        const string Apk = "build/Android/BlockForgeVR.apk";

        /// <summary>1er passage CI : importe tout et crée les réglages, sans construire.</summary>
        public static void SetupOnly()
        {
            var rep = new StringBuilder("# Configuration\n\n");
            int code = 0;
            try
            {
                Directory.CreateDirectory("ci-out/quest");
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                Setup();
                rep.AppendLine("- ✅ Réglages créés");
            }
            catch (Exception e)
            {
                rep.AppendLine("- ❌ " + e.Message);
                Debug.LogException(e);
                code = 1;
            }
            File.WriteAllText("ci-out/quest/setup.md", rep.ToString());
            EditorApplication.Exit(code);
        }

        [MenuItem("BlockForge/Configurer le projet")]
        public static void Setup() => Setup(true);

        public static void Setup(bool android)
        {
            Folder(SettingsDir); Folder(MaterialsDir); Folder(Root + "/Scenes");
            var pipe = EnsurePipeline();
            GraphicsSettings.defaultRenderPipeline = pipe;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipe;
                QualitySettings.vSyncCount = 0;
                QualitySettings.antiAliasing = 4;
            }
            PlayerSettings.colorSpace = ColorSpace.Linear;
            EnsureMaterials();
            ExtraModels.Prepare();
            EnsureScene();
            if (android)
            {
                ConfigureAndroid(1);
                EnsureXR();
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ───────────────────────────── URP ─────────────────────────────
        static UniversalRenderPipelineAsset EnsurePipeline()
        {
            string rdPath = SettingsDir + "/BF_Renderer.asset";
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rdPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rdPath);
            }
            if (rd.postProcessData == null)
                rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(rd);

            string pPath = SettingsDir + "/BF_URP.asset";
            var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pPath);
            if (pipe == null)
            {
                pipe = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(pipe, pPath);
            }
            // Profil « casque autonome » : pas de HDR, MSAA 4× (net en VR), ombres courtes à une cascade.
            pipe.supportsHDR = false;
            pipe.msaaSampleCount = 4;
            pipe.renderScale = 1f;
            pipe.shadowDistance = 28f;
            pipe.shadowCascadeCount = 1;
            pipe.supportsCameraDepthTexture = false;
            pipe.supportsCameraOpaqueTexture = false;
            // ombres douces (4 échantillons, qualité « basse » : adaptée au casque)
            var so = new SerializedObject(pipe);
            void P(string n, int v) { var sp = so.FindProperty(n); if (sp == null) { Debug.LogWarning("[Builder] réglage URP absent : " + n); return; } if (sp.propertyType == SerializedPropertyType.Boolean) sp.boolValue = v != 0; else sp.intValue = v; }
            P("m_SoftShadowsSupported", 1); P("m_SoftShadowQuality", 1); P("m_MainLightShadowmapResolution", 2048);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipe);
            return pipe;
        }

        static void EnsureMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var simple = Shader.Find("Universal Render Pipeline/Simple Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var sky = Shader.Find("Skybox/Procedural");
            if (lit == null || simple == null || unlit == null || particles == null)
                throw new Exception("Shaders URP introuvables : le paquet URP est-il installé ?");

            var mLit = Mat("BF_Lit", lit);
            mLit.SetFloat("_Metallic", 0f);
            mLit.SetFloat("_Smoothness", 0.3f);

            var mVox = Mat("BF_Voxel", simple);
            mVox.SetColor("_BaseColor", Color.white);
            mVox.SetFloat("_Smoothness", 0.05f);

            // Terrain : shader maison (occlusion ambiante par sommet + atlas HD) ; repli Simple Lit.
            var voxLit = Shader.Find("BlockForge/VoxelLit");
            var mTer = Mat("BF_VoxelAO", voxLit != null ? voxLit : simple);
            mTer.SetColor("_BaseColor", Color.white);
            if (voxLit == null) Debug.LogWarning("[BlockForge] Shader BlockForge/VoxelLit introuvable : repli Simple Lit");

            var skinSh = Shader.Find("BlockForge/Skin");
            if (skinSh != null) Mat("BF_Skin", skinSh);
            else Debug.LogWarning("[BlockForge] Shader BlockForge/Skin introuvable");
            var waterSh = Shader.Find("BlockForge/Water");
            if (waterSh != null) Mat("BF_Water", waterSh);
            else Debug.LogWarning("[BlockForge] Shader BlockForge/Water introuvable");

            foreach (var (mat, sh) in new[] { ("BF_SkyReal", "BlockForge/Sky"), ("BF_CloudDeck", "BlockForge/CloudDeck"), ("BF_Planet", "BlockForge/Planet"), ("BF_Atmo", "BlockForge/Atmosphere"), ("BF_Fx", "BlockForge/Fx"), ("BF_Text", "BlockForge/Text"), ("BF_Star", "BlockForge/Star"), ("BF_Land", "BlockForge/Land"), ("BF_Grass", "BlockForge/Grass"), ("BF_Glass", "BlockForge/Glass"), ("BF_Crowd", "BlockForge/Crowd"), ("BF_Proxy", "BlockForge/Proxy"), ("BF_XRay", "BlockForge/XRay"), ("BF_Blood", "BlockForge/Blood") })
            {
                var own = Shader.Find(sh);
                if (own != null) { var om = Mat(mat, own); EditorUtility.SetDirty(om); if (UnityEditor.ShaderUtil.ShaderHasError(own)) Debug.LogError("[BlockForge] Erreur dans le shader " + sh); }
                else Debug.LogError("[BlockForge] Shader introuvable : " + sh);
            }

            Mat("BF_Unlit", unlit);

            var tr = Mat("BF_Transparent", unlit);
            Transparent(tr, false);

            var pa = Mat("BF_Particle", particles);
            Transparent(pa, false);
            pa.SetTexture("_BaseMap", Texture2D.whiteTexture);

            var add = Mat("BF_Additive", particles);
            Transparent(add, true);
            add.SetTexture("_BaseMap", Texture2D.whiteTexture);

            if (sky != null)
            {
                var s = Mat("BF_Sky", sky);
                s.SetFloat("_SunSize", 0.04f);
                s.SetFloat("_AtmosphereThickness", 1f);
                s.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
                s.SetColor("_GroundColor", new Color(0.42f, 0.45f, 0.5f));
                s.SetFloat("_Exposure", 1.25f);
            }

            // Profil de rendu cinéma présent dans le build : garde les variantes de post-traitement.
            string postPath = Root + "/Resources/BF_Post.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(postPath) == null)
            {
                var prof = BlockForge.PostFx.MakeProfile();
                AssetDatabase.CreateAsset(prof, postPath);
                foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
            }

            foreach (var n in new[] { "BF_Lit", "BF_Voxel", "BF_VoxelAO", "BF_Water", "BF_Skin", "BF_Unlit", "BF_Transparent", "BF_Particle", "BF_Additive", "BF_Sky" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/" + n + ".mat");
                if (m != null) EditorUtility.SetDirty(m);
            }
        }

        static Material Mat(string name, Shader shader)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            return m;
        }

        static void Transparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static void EnsureScene()
        {
            // Scène vide : le jeu se construit tout seul au chargement (GameBootstrap).
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("BlockForge Boot");
            // Brouillard linéaire activé dans la scène : garde les variantes de shaders « fog » dans l'APK.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 55f;
            RenderSettings.fogEndDistance = 120f;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ───────────────────────────── XR ─────────────────────────────
        static void EnsureXR()
        {
            // 1) Réglages généraux XR (XR Plug-in Management) avec le chargeur OpenXR pour Android.
            Folder("Assets/XR");
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                const string path = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
                perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(path);
                if (perTarget == null)
                {
                    perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(perTarget, path);
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            var general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            general.InitManagerOnStart = true;
            var manager = perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            bool hasLoader = manager.activeLoaders.Any(l => l != null && l.GetType() == typeof(OpenXRLoader));
            if (!hasLoader && !XRPackageMetadataStore.AssignLoader(manager, typeof(OpenXRLoader).FullName, BuildTargetGroup.Android))
                throw new Exception("Impossible d'assigner le chargeur OpenXR pour Android");
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(perTarget);

            // 2) Fonctions OpenXR : support Meta Quest + profil manettes Touch (+ Touch Plus du Quest 3).
            FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
            var oxr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (oxr == null) throw new Exception("Réglages OpenXR Android introuvables");
            var quest = oxr.GetFeature<MetaQuestFeature>();
            if (quest == null) throw new Exception("Fonction « Meta Quest Support » introuvable");
            quest.enabled = true;
            var touch = oxr.GetFeature<OculusTouchControllerProfile>();
            if (touch != null) touch.enabled = true;
            var touchPlus = oxr.GetFeature<MetaQuestTouchPlusControllerProfile>();
            if (touchPlus != null) touchPlus.enabled = true;
            oxr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            // Rendu fovéal (bords de l'image rendus moins finement) : fonction du paquet OpenXR, réglée en jeu par PerfGuard
            try
            {
                var fov = oxr.GetFeatures().FirstOrDefault(f => f != null && f.GetType().Name == "FoveatedRenderingFeature");
                if (fov != null)
                {
                    fov.enabled = true; EditorUtility.SetDirty(fov);
                    var api = typeof(OpenXRSettings).GetProperty("foveatedRenderingApi");
                    if (api != null && api.CanWrite) { var v = Enum.GetNames(api.PropertyType).FirstOrDefault(n => n.StartsWith("SRP")); if (v != null) api.SetValue(oxr, Enum.Parse(api.PropertyType, v)); }
                    Debug.Log("[Builder] rendu fovéal activé (" + (api != null ? api.GetValue(oxr) : "API par défaut") + ")");
                }
                else Debug.Log("[Builder] rendu fovéal : fonction absente du paquet");
            }
            catch (Exception e) { Debug.LogWarning("[Builder] rendu fovéal : " + e.Message); }
            EditorUtility.SetDirty(quest);
            if (touch != null) EditorUtility.SetDirty(touch);
            if (touchPlus != null) EditorUtility.SetDirty(touchPlus);
            EditorUtility.SetDirty(oxr);
        }

        // ───────────────────────────── Android / Quest ─────────────────────────────
        static void ConfigureAndroid(int build)
        {
            var t = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Sebrakon";
            PlayerSettings.productName = "BlockForge VR";
            PlayerSettings.SetApplicationIdentifier(t, "com.sebrakon.blockforgevr");
            PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
            PlayerSettings.bakeCollisionMeshes = true; // collisions des mondes 3D calculées à la construction, pas dans le casque
            PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.bundleVersionCode = build;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.forceInternetPermission = true;   // mode Live : connexion au pont Termux par le Wi-Fi
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.androidCreateSymbols = AndroidCreateSymbols.Disabled;
        }

        // ───────────────────────────── Construction ─────────────────────────────
        public static void BuildQuest()
        {
            var rep = new StringBuilder("# Construction Quest 3\n\n");
            int code = 1;
            try
            {
                Directory.CreateDirectory("ci-out/quest");
                Directory.CreateDirectory(Path.GetDirectoryName(Apk));
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                Setup();

                string run = Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER");
                if (string.IsNullOrEmpty(run) && File.Exists("ci-build-number.txt")) run = File.ReadAllText("ci-build-number.txt").Trim();
                int build = int.TryParse(run, out int n) ? n : 1;
                PlayerSettings.bundleVersion = "0.1." + build;
                ConfigureAndroid(build);
                ConfigureSigning(rep);
                AssetDatabase.SaveAssets();

                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                rep.AppendLine("- Scènes : " + string.Join(", ", scenes));
                var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes, locationPathName = Apk, target = BuildTarget.Android, options = BuildOptions.None
                });
                var s2 = r.summary;
                rep.AppendLine("- Résultat : **" + s2.result + "** en " + s2.totalTime.TotalMinutes.ToString("0.0") + " min, " + s2.totalErrors + " erreur(s), " + s2.totalWarnings + " avertissement(s)");
                rep.AppendLine("- Taille : " + (s2.totalSize / 1048576f).ToString("0.0") + " Mo");
                foreach (var step in r.steps)
                    foreach (var m in step.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception).Take(20))
                        rep.AppendLine("- ❌ " + step.name + " : " + m.content.Split('\n')[0]);
                code = s2.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception e)
            {
                rep.AppendLine("- ❌ Exception : " + e.Message);
                Debug.LogException(e);
            }
            File.WriteAllText("ci-out/quest/build.md", rep.ToString());
            EditorApplication.Exit(code);
        }

        /// <summary>
        /// Signature stable : toujours la même clé (signing/blockforge.keystore, protégée par mot de passe),
        /// pour pouvoir installer les nouvelles versions par-dessus l'ancienne. Le mot de passe arrive par
        /// le secret GitHub BF_KEYSTORE_PASS (paramètre -bfKeystorePass) ou la variable d'environnement du même nom.
        /// </summary>
        static void ConfigureSigning(StringBuilder rep)
        {
            const string ks = "signing/blockforge.keystore";
            string pass = Environment.GetEnvironmentVariable("BF_KEYSTORE_PASS");
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-bfKeystorePass" && !args[i + 1].StartsWith("-")) pass = args[i + 1];
            if (!string.IsNullOrEmpty(pass) && File.Exists(ks))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.GetFullPath(ks);
                PlayerSettings.Android.keystorePass = pass;
                PlayerSettings.Android.keyaliasName = "blockforge";
                PlayerSettings.Android.keyaliasPass = pass;
                rep.AppendLine("- 🔑 Signature : clé BlockForge (stable, mises à jour possibles)");
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
                rep.AppendLine("- ⚠️ Signature de débogage (secret BF_KEYSTORE_PASS absent) : il faudra désinstaller avant d'installer cette version");
            }
        }

        /// <summary>Version PC de test (sans casque) pour les captures d'écran automatiques du vrai rendu.</summary>
        public static void BuildWindows()
        {
            var rep = new StringBuilder("# Construction PC (captures)\n\n");
            int code = 1;
            try
            {
                Directory.CreateDirectory("ci-out/windows");
                Directory.CreateDirectory("build/Windows");
                Setup(false);
                // Charge les réglages OpenXR existants avant la construction (sinon : « OpenXR Settings found but not yet loaded »)
                FeatureHelpers.RefreshFeatures(BuildTargetGroup.Standalone);
                FeatureHelpers.RefreshFeatures(BuildTargetGroup.Android);
                PlayerSettings.companyName = "Sebrakon";
                PlayerSettings.productName = "BlockForge VR";
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1920;
                PlayerSettings.defaultScreenHeight = 1080;
                PlayerSettings.runInBackground = true;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                AssetDatabase.SaveAssets();
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes, locationPathName = "build/Windows/BlockForgeVR.exe", target = BuildTarget.StandaloneWindows64, options = File.Exists("ci-perf") ? BuildOptions.Development : BuildOptions.None
                });
                rep.AppendLine("- Résultat : **" + r.summary.result + "**, " + r.summary.totalErrors + " erreur(s)");
                foreach (var step in r.steps)
                    foreach (var m in step.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception).Take(20))
                        rep.AppendLine("- ❌ " + step.name + " : " + m.content.Split('\n')[0]);
                code = r.summary.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (Exception e) { rep.AppendLine("- ❌ Exception : " + e.Message); Debug.LogException(e); }
            File.WriteAllText("ci-out/windows/build.md", rep.ToString());
            EditorApplication.Exit(code);
        }

        static void Folder(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
#endif
