using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using BlockForge.Player;

namespace BlockForge
{
    /// <summary>
    /// Rendu « cinéma » : volume global créé par code (tonemapping filmique, contraste, saturation, balance des blancs).
    /// Pas de bloom ni d'effets plein écran coûteux : reste fluide sur Quest 3. Réglage : Graphismes → Rendu cinéma.
    /// </summary>
    public sealed class PostFx : MonoBehaviour
    {
        public static PostFx Instance { get; private set; }
        Volume _vol;
        VolumeProfile _profile;

        public static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("Rendu cinéma");
            Instance = go.AddComponent<PostFx>();
        }

        /// <summary>Profil de couleurs (aussi utilisé par l'outil de construction pour garder les variantes de shaders).</summary>
        public static VolumeProfile MakeProfile()
        {
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.name = "BF_Post";
            var tm = p.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var ca = p.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.42f);   // l'ACES assombrit : on compense
            ca.contrast.Override(6f);
            ca.saturation.Override(12f);
            var wb = p.Add<WhiteBalance>(true);
            wb.temperature.Override(5f);
            var lgg = p.Add<LiftGammaGain>(true);
            lgg.lift.Override(new Vector4(1f, 1f, 1.02f, -0.015f));   // noirs plus profonds, légèrement froids
            lgg.gain.Override(new Vector4(1.02f, 1f, 0.98f, 0.02f));
            return p;
        }

        void Awake()
        {
            _profile = MakeProfile();
            _vol = gameObject.AddComponent<Volume>();
            _vol.isGlobal = true;
            _vol.priority = 10f;
            _vol.sharedProfile = _profile;
            Settings.Changed += Apply;
            Apply();
        }

        void OnDestroy() => Settings.Changed -= Apply;

        void Start() => Apply();

        public void Apply()
        {
            if (_vol != null) _vol.weight = Settings.Cinematic ? 1f : 0f;
            var cam = VRRig.Instance != null ? VRRig.Instance.Cam : Camera.main;
            if (cam != null)
            {
                var d = cam.GetUniversalAdditionalCameraData();
                if (d != null) { d.renderPostProcessing = Settings.Cinematic; d.antialiasing = AntialiasingMode.None; }
            }
        }
    }
}
