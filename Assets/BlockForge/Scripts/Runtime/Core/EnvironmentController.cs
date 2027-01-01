using BlockForge.Player;
using BlockForge.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace BlockForge
{
    /// <summary>
    /// Applique les réglages (temps, gravité, graphismes, son) et gère le cycle jour / nuit
    /// (soleil, lumière ambiante, ciel, brouillard).
    /// </summary>
    public sealed class EnvironmentController : MonoBehaviour
    {
        /// <summary>Brouillard épais temporaire (mode Live).</summary>
        public static float FogOverrideUntil, FogOverrideEnd = 20f;

        public static EnvironmentController Instance { get; private set; }
        public static bool IsNight => Instance != null && Instance._night > 0.5f;
        public static float Night => Instance != null ? Instance._night : 0f;

        Light _sun;
        Material _sky;
        GameObject _sign;
        float _night;
        /// <summary>
        /// Fréquence d'affichage du casque (72, 90 ou 120 Hz) : la physique tourne au même rythme que l'image,
        /// sinon les mains et les objets tenus tremblent quand on se déplace.
        /// </summary>
        public static float DisplayHz
        {
            get
            {
                var list = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
                SubsystemManager.GetSubsystems(list);
                foreach (var d in list) if (d.running && d.TryGetDisplayRefreshRate(out float hz) && hz > 30f) return hz;
                return 72f;
            }
        }

        /// <summary>0 au sol, 1 dans l'espace (haut de la Tour du ciel).</summary>
        public static float Space { get; private set; }
        float _saveTimer;

        static readonly Color DaySky = new Color(0.62f, 0.7f, 0.85f), NightSky = new Color(0.08f, 0.1f, 0.2f);
        static readonly Color DayEq = new Color(0.5f, 0.5f, 0.52f), NightEq = new Color(0.06f, 0.07f, 0.12f);
        static readonly Color DayGround = new Color(0.28f, 0.25f, 0.22f), NightGround = new Color(0.03f, 0.03f, 0.05f);
        static readonly Color DayFog = new Color(0.72f, 0.8f, 0.93f), NightFog = new Color(0.04f, 0.05f, 0.1f), DuskFog = new Color(0.95f, 0.6f, 0.4f);

        public static EnvironmentController Create(Light sun, Material sky, GameObject sign)
        {
            var go = new GameObject("Environment");
            var e = go.AddComponent<EnvironmentController>();
            go.AddComponent<FpsCounter>();
            e._sun = sun; e._sky = sky; e._sign = sign;
            Instance = e;
            Settings.Changed += e.Apply;
            e.Apply();
            e.ApplyTime();
            return e;
        }

        void OnDestroy() => Settings.Changed -= Apply;

        public void Apply()
        {
            if (!GameMenu.IsOpen || !Settings.PauseInMenu) Time.timeScale = Settings.TimeScale;
            Time.fixedDeltaTime = (1f / DisplayHz) * Mathf.Clamp(Settings.TimeScale, 0.1f, 1f);
            Physics.gravity = new Vector3(0, -9.81f * Settings.Gravity * Cosmos.StarSystem.Here.Gravity, 0);
            AudioListener.volume = Settings.MasterVolume;
            XRSettings.eyeTextureResolutionScale = Mathf.Clamp(Settings.RenderScale * (PerfGuard.Level >= 3 ? 0.86f : 1f), 0.5f, 2f);
            if (_sun != null) _sun.shadows = Settings.Shadows > 0 && PerfGuard.Level < 3 ? (Settings.Shadows > 1 && PerfGuard.Level == 0 ? LightShadows.Soft : LightShadows.Hard) : LightShadows.None;
            var urp = GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null) { urp.msaaSampleCount = Settings.Msaa; urp.shadowDistance = PerfGuard.Level == 0 ? 28f : PerfGuard.Level == 1 ? 20f : 14f; }
            if (VRRig.Instance != null && !SkySystem.Active) VRRig.Instance.Cam.farClipPlane = Settings.FogDistance + 30f;
            if (_sign != null) _sign.SetActive(Settings.ShowSign);
            Sfx.SetAmbienceVolume(Settings.AmbienceVolume);
        }

        void Update()
        {
            if (Settings.DayCycle && Time.timeScale > 0f)
            {
                Settings.TimeOfDay += Time.deltaTime * 24f / (Mathf.Max(1f, Settings.DayMinutes) * 60f);
                if (Settings.TimeOfDay >= 24f) Settings.TimeOfDay -= 24f;
            }
            ApplyTime();
            if (!SkySystem.Active)
            {   // couleurs du ciel pour les reflets de l'eau
                Shader.SetGlobalColor("_BF_SkyZenith", RenderSettings.ambientSkyColor * 1.25f);
                Shader.SetGlobalColor("_BF_SkyHorizon", RenderSettings.fogColor);
            }
            Stats.PlaySeconds += Time.unscaledDeltaTime;
            _saveTimer += Time.unscaledDeltaTime;
            if (_saveTimer > 60f) { _saveTimer = 0f; Stats.Save(); Settings.Save(); }
        }

        void OnApplicationPause(bool p) { if (p) { Stats.Save(); Settings.Save(); } }

        void ApplyTime()
        {
            if (SkySystem.Active && SkySystem.Instance != null)
            {
                var rig = VRRig.Instance;
                SkySystem.Instance.Apply(_sun, rig != null ? Voxel.PlanetView.TrueY(rig.Head.position) : 20f, rig != null && rig.HeadUnderwater, out _night, out float sp);
                Space = sp;
                return;
            }
            float t = Settings.TimeOfDay / 24f;                 // 0 = minuit, 0,5 = midi
            float elev = Mathf.Sin((t - 0.25f) * Mathf.PI * 2f); // -1 minuit … 1 midi
            float day = Mathf.Clamp01(elev * 2.6f + 0.62f); // encore clair au coucher du soleil
            _night = 1f - day;
            float dusk = Mathf.Clamp01(1f - Mathf.Abs(elev) * 4f) * (elev > -0.25f ? 1f : 0f);
            if (_sun != null)
            {
                _sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(-10f, 85f, Mathf.Clamp01(elev)) + (elev < 0 ? elev * 40f : 0f), (t * 360f) - 35f, 0f);
                _sun.intensity = Mathf.Lerp(0.06f, 1.15f, day) * WeatherSystem.SunFactor + WeatherSystem.LightningFlash * 1.5f;
                _sun.color = Color.Lerp(new Color(1f, 0.96f, 0.88f), new Color(1f, 0.6f, 0.4f), dusk);
                if (_night > 0.9f) { _sun.color = new Color(0.55f, 0.65f, 1f); _sun.intensity = 0.12f; }
            }
            // Altitude : plus on monte (Tour du ciel), plus le ciel s'assombrit jusqu'à l'espace étoilé
            float headY = VRRig.Instance != null ? VRRig.Instance.Head.position.y : 0f;
            float space = Voxel.VoxelWorld.Instance != null && Voxel.VoxelWorld.Instance.CurrentMap == 2 ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(85f, 250f, headY)) : 0f; // l'espace : seulement au sommet des tours
            Space = space;
            float wd = Mathf.Lerp(1f, 0.6f, WeatherSystem.Gray);
            var flash = Color.white * WeatherSystem.LightningFlash * 0.6f;
            RenderSettings.ambientSkyColor = Color.Lerp(NightSky, DaySky, day) * wd + flash;
            RenderSettings.ambientEquatorColor = Color.Lerp(NightEq, DayEq, day) * wd + flash;
            RenderSettings.ambientGroundColor = Color.Lerp(NightGround, DayGround, day);
            var fog = Color.Lerp(NightFog, DayFog, day);
            fog = Color.Lerp(fog, new Color(0.5f, 0.53f, 0.58f) * Mathf.Lerp(0.15f, 1f, day), WeatherSystem.Gray);
            RenderSettings.fogColor = Color.Lerp(fog, DuskFog, dusk * 0.5f * (1f - WeatherSystem.Gray)) + flash * 0.5f;
            float fd = Settings.FogDistance * WeatherSystem.FogFactor;
            // Manhattan : on doit voir les gratte-ciel de loin
            bool city = Voxel.VoxelWorld.Instance != null && Voxel.VoxelWorld.Instance.CurrentMap == Voxel.CityBuilder.Map;
            if (city) fd = Mathf.Max(fd, 650f * Mathf.Max(0.35f, WeatherSystem.FogFactor));
            RenderSettings.fogEndDistance = fd;
            RenderSettings.fogStartDistance = WeatherSystem.FogFactor < 0.5f ? 2f : fd * 0.45f;
            if (space > 0.001f)
            {
                // Dans l'espace : on voit très loin (la planète entière), avec la brume bleutée de l'atmosphère sur le sol
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.32f, 0.5f, 0.78f) * Mathf.Lerp(0.6f, 1f, day), space);
                RenderSettings.fogEndDistance = Mathf.Max(fd, Mathf.Lerp(fd, 6000f, Mathf.Pow(space, 0.6f)));
                RenderSettings.fogStartDistance = Mathf.Lerp(RenderSettings.fogStartDistance, 250f, space);
                RenderSettings.ambientSkyColor *= Mathf.Lerp(1f, 0.35f, space);
                RenderSettings.ambientEquatorColor *= Mathf.Lerp(1f, 0.35f, space);
            }
            if (VRRig.Instance != null) VRRig.Instance.Cam.farClipPlane = Mathf.Max(Settings.FogDistance + 30f, RenderSettings.fogEndDistance + 30f);
            if (Time.unscaledTime < FogOverrideUntil)
            {   // brouillard épais déclenché par le live
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.62f, 0.64f, 0.68f) * Mathf.Lerp(0.25f, 1f, day), 0.85f);
                RenderSettings.fogStartDistance = 0.5f;
                RenderSettings.fogEndDistance = Mathf.Min(RenderSettings.fogEndDistance, FogOverrideEnd);
            }
            if (VRRig.Instance != null && VRRig.Instance.HeadUnderwater)
            {
                RenderSettings.fogColor = new Color(0.04f, 0.21f, 0.26f) * Mathf.Lerp(0.3f, 1f, day);
                RenderSettings.fogStartDistance = 0.5f;
                RenderSettings.fogEndDistance = 22f;
            }
            if (_sky != null)
            {
                if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", (Mathf.Lerp(0.08f, 1.25f, day) * Mathf.Lerp(1f, 0.55f, WeatherSystem.Gray) + WeatherSystem.LightningFlash) * Mathf.Lerp(1f, 0.25f, space));
                if (_sky.HasProperty("_AtmosphereThickness")) _sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(Mathf.Lerp(1f, 0.6f, WeatherSystem.Gray), 0.02f, space));
                // Vu de l'espace, le dessous de l'horizon devient un océan bleu profond (la planète)
                if (_sky.HasProperty("_GroundColor")) _sky.SetColor("_GroundColor", Color.Lerp(RenderSettings.fogColor * 0.85f, Color.black, space)); // dans l'espace : noir tout autour // au-delà du brouillard : la même brume que l'horizon
                if (_sky.HasProperty("_SkyTint")) _sky.SetColor("_SkyTint", Color.Lerp(new Color(0.5f, 0.5f, 0.5f), new Color(0.3f, 0.3f, 0.32f), WeatherSystem.Gray));
            }
            else if (VRRig.Instance != null) VRRig.Instance.Cam.backgroundColor = RenderSettings.fogColor;
        }
    }
}
