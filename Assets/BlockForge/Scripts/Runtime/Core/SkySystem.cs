using BlockForge.Cosmos;
using BlockForge.Player;
using BlockForge.Voxel;
using UnityEngine;

namespace BlockForge
{
    /// <summary>
    /// Ciel : calcule les couleurs de l'atmosphère selon l'heure, la météo, l'altitude et la planète, puis les donne
    /// aux shaders (ciel, nuages, planètes, eau). Gère aussi la mer de nuages que l'on traverse en montant.
    /// </summary>
    public sealed class SkySystem : MonoBehaviour
    {
        public static SkySystem Instance { get; private set; }
        public static Color Horizon { get; private set; } = new Color(0.72f, 0.82f, 0.93f);
        public static Color Zenith { get; private set; } = new Color(0.15f, 0.37f, 0.74f);
        public static Vector3 SunDir { get; private set; } = Vector3.up;
        public static float Day { get; private set; } = 1f;
        /// <summary>Altitude de la couche de nuages.</summary>
        public static float DeckY { get; private set; } = 150f;
        /// <summary>Vrai si le nouveau ciel est actif (shader disponible).</summary>
        public static bool Active { get; private set; }

        Material _deckMat; Transform _deck; MeshRenderer _deckR;
        float _cover = 0.45f, _gray;

        static readonly int IdCloud = Shader.PropertyToID("_BF_Cloud"), IdCloudH = Shader.PropertyToID("_BF_CloudH"), IdLit = Shader.PropertyToID("_BF_CloudLit"), IdShade = Shader.PropertyToID("_BF_CloudShade"),
            IdSun = Shader.PropertyToID("_BF_SunDirG"), IdLight = Shader.PropertyToID("_BF_LightDirG"), IdSunCol = Shader.PropertyToID("_BF_SunColG"), IdPlanet = Shader.PropertyToID("_BF_Planet"), IdSpace = Shader.PropertyToID("_BF_SpaceG"),
            IdZen = Shader.PropertyToID("_BF_Zen"), IdHor = Shader.PropertyToID("_BF_Hor"), IdDusk = Shader.PropertyToID("_BF_DuskCol"), IdMoon = Shader.PropertyToID("_BF_MoonDirG"), IdK = Shader.PropertyToID("_BF_SkyK"),
            IdFlora = Shader.PropertyToID("_BF_Flora"), IdGround = Shader.PropertyToID("_BF_Ground");

        public static void Create(bool real)
        {
            if (Instance != null) return;
            Active = real;
            Instance = new GameObject("Ciel").AddComponent<SkySystem>();
            Shader.SetGlobalTexture("_BF_CloudTex", Mats.Tex("CloudNoise"));
            Instance.BuildDeck();
        }

        void BuildDeck()
        {
            _deckMat = Mats.Own("BF_CloudDeck");
            if (_deckMat == null) return;
            const int seg = 72, rings = 30;
            var v = new Vector3[(seg + 1) * (rings + 1)]; var t = new int[seg * rings * 6];
            for (int r = 0; r <= rings; r++)
            {
                float rad = 5200f * Mathf.Pow(r / (float)rings, 1.9f);
                for (int s = 0; s <= seg; s++) { float a = s * Mathf.PI * 2f / seg; v[r * (seg + 1) + s] = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad); }
            }
            int q = 0;
            for (int r = 0; r < rings; r++) for (int s = 0; s < seg; s++) { int a = r * (seg + 1) + s, b = a + seg + 1; t[q++] = a; t[q++] = a + 1; t[q++] = b; t[q++] = b; t[q++] = a + 1; t[q++] = b + 1; }
            var m = new Mesh { name = "MerDeNuages" };
            m.vertices = v; m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 20000f);
            var g = new GameObject("MerDeNuages");
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            _deckR = g.AddComponent<MeshRenderer>();
            _deckR.sharedMaterial = _deckMat; _deckR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _deckR.receiveShadows = false;
            _deckR.enabled = false;
            _deck = g.transform;
        }

        /// <summary>Pénombre d'un lieu souterrain (0 : dehors, 1 : au fond d'un temple).</summary>
        public static float Indoor;
        float _nextProbe, _sky0 = 1f, _sky1 = 1f; Vector3 _lamp0, _lamp1;

        /// <summary>Altitudes (début, fin) du passage à l'espace selon la map.</summary>
        public static void SpaceBand(int map, out float a, out float b)
        {
            if (map == 2) { a = 85f; b = 250f; }
            else if (map == CityBuilder.Map) { a = 620f; b = 2100f; }
            else { a = 340f; b = 1500f; }
        }

        static Vector4 L(Color c, float w = 1f) { var l = c.linear; return new Vector4(l.r, l.g, l.b, w); }
        static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);
        static Color Mul(Color a, float k) => new Color(a.r * k, a.g * k, a.b * k, 1f);

        /// <summary>Appelé à chaque image par EnvironmentController : soleil, lune, ciel, lumière ambiante, brouillard.</summary>
        public void Apply(Light sun, float headY, bool underwater, out float night, out float space)
        {
            var w = VoxelWorld.Instance; int map = w != null ? w.CurrentMap : 0;
            var p = StarSystem.Here;
            var sys = StarSystem.Current;
            float t = Settings.TimeOfDay / 24f;
            float elev = Mathf.Sin((t - 0.25f) * Mathf.PI * 2f);
            float day = Mathf.Clamp01(elev * 3.2f + 0.42f);
            night = 1f - day; Day = day;
            float gray = Mathf.Clamp01(WeatherSystem.Gray * 1.05f), flash = WeatherSystem.LightningFlash;
            if (p.Airless) { gray = 0f; flash = 0f; }
            float dusk = Mathf.Clamp01(1f - Mathf.Abs(elev - 0.04f) * 3.6f) * (1f - gray);

            SpaceBand(map, out float s0, out float s1);
            space = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(s0, s1, headY));
            if (p.Airless) space = 1f;

            // ── Soleil et lune
            float yaw = t * 360f - 35f;
            float sp = elev > 0f ? Mathf.Lerp(3f, 74f, Mathf.Pow(elev, 0.85f)) : elev * 50f;
            float mp = Mathf.Lerp(6f, 58f, Mathf.Clamp01(-elev));
            var sunDir = -(Quaternion.Euler(sp, yaw, 0f) * Vector3.forward);
            var moonDir = -(Quaternion.Euler(mp, yaw + 180f, 0f) * Vector3.forward);
            SunDir = sunDir;
            var sunCol = Mix(new Color(1f, 0.97f, 0.90f), new Color(1f, 0.66f, 0.36f), dusk * (1f - space)) * (p.Home ? Color.white : sys.Sun) * p.SunTint;
            bool sunUp = elev > -0.03f;
            float direct = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.03f, 0.24f, elev)) * 1.25f * WeatherSystem.SunFactor;
            float moonI = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.3f, -elev)) * 0.38f * Mathf.Lerp(1f, 0.35f, gray);
            if (sun != null)
            {
                sun.transform.rotation = sunUp ? Quaternion.Euler(Mathf.Max(sp, 4f), yaw, 0f) : Quaternion.Euler(mp, yaw + 180f, 0f);
                sun.color = sunUp ? sunCol : new Color(0.62f, 0.73f, 1f);
                sun.intensity = (sunUp ? direct : moonI) + flash * 1.5f;
                if (space > 0.5f && !p.Airless) { sun.transform.rotation = Quaternion.LookRotation(-sunDir); sun.color = Mix(sun.color, sunCol, space); sun.intensity = Mathf.Lerp(sun.intensity, 1.3f, (space - 0.5f) * 2f); }
                sun.shadowStrength = p.Airless ? 0.95f : Mathf.Lerp(0.82f, 0.45f, gray);
            }

            // ── Couleurs du ciel
            var nz = p.Home ? new Color(0.035f, 0.05f, 0.13f) : Mix(new Color(0.03f, 0.04f, 0.09f), Mul(p.Zen, 0.22f), 0.7f);
            var nh = p.Home ? new Color(0.09f, 0.12f, 0.22f) : Mix(new Color(0.07f, 0.09f, 0.16f), Mul(p.Hor, 0.26f), 0.7f);
            var zen = Mix(nz, p.Zen, day); var hor = Mix(nh, p.Hor, day);
            float dk = dusk * 0.55f;
            zen = Mix(zen, Mix(new Color(0.24f, 0.27f, 0.45f), p.Dusk, p.Home ? 0f : 0.25f), dk);
            hor = Mix(hor, p.Home ? new Color(0.93f, 0.62f, 0.45f) : Mix(p.Hor, p.Dusk, 0.65f), dk);
            float lum = Mathf.Lerp(0.07f, 1f, day);
            zen = Mix(zen, Mul(Mix(new Color(0.56f, 0.60f, 0.66f), p.Zen, p.Home ? 0f : 0.5f), lum), gray);
            hor = Mix(hor, Mul(Mix(new Color(0.62f, 0.66f, 0.71f), p.Hor, p.Home ? 0f : 0.5f), lum), gray);
            var fl = new Color(0.55f, 0.6f, 0.75f) * flash;
            zen += fl * 0.5f; hor += fl * 0.5f;
            if (p.Airless) { zen = hor = Color.black; }
            Zenith = zen; Horizon = hor;

            // ── Nuages
            float targetCover = p.Airless ? 0f : Mathf.Lerp(p.Cover, 0.99f, Mathf.Clamp01(WeatherSystem.Gray * 1.35f));
            if (Settings.Weather == 1) targetCover = Mathf.Max(targetCover, 0.72f);
            if (!Settings.Clouds) targetCover = 0f;
            _cover = Mathf.MoveTowards(_cover, targetCover, Time.deltaTime * 0.06f + (Mathf.Abs(_cover - targetCover) > 0.5f ? 1f : 0f));
            DeckY = map == 2 ? 120f : map == CityBuilder.Map ? 520f : p.Type == PlanetType.Gazeuse ? -4f : 150f;
            float scale = 0.085f / Mathf.Max(60f, Mathf.Abs(DeckY - 20f));
            if (p.Type == PlanetType.Gazeuse) scale = 0.0009f;
            float wind = Time.time * 5f * scale;
            var clit = Mix(new Color(0.20f, 0.24f, 0.36f), new Color(1f, 0.99f, 0.97f), day); var cshd = Mix(new Color(0.07f, 0.09f, 0.16f), new Color(0.56f, 0.63f, 0.74f), day);
            clit = Mix(clit, p.Home ? new Color(1f, 0.70f, 0.48f) : Mix(new Color(1f, 0.8f, 0.65f), p.Dusk, 0.4f), dusk * 0.8f); cshd = Mix(cshd, new Color(0.42f, 0.34f, 0.46f), dusk * 0.7f);
            float gl = Mathf.Lerp(0.08f, 1f, day);
            clit = Mix(clit, Mul(new Color(0.66f, 0.68f, 0.72f), gl), gray); cshd = Mix(cshd, Mul(new Color(0.34f, 0.36f, 0.41f), gl), gray);
            clit = clit * p.CloudTint + fl; cshd = cshd * Mix(Color.white, p.CloudTint, 0.8f) + fl * 0.6f;

            var lightDir = sunUp ? sunDir : moonDir;
            Shader.SetGlobalVector(IdCloud, new Vector4(_cover, scale, wind, wind * 0.35f));
            Shader.SetGlobalVector(IdCloudH, new Vector4(DeckY, PlanetView.Radius * 0.44f, Mathf.Lerp(0.17f, 0.30f, gray), p.Airless || !Settings.Clouds ? 0f : p.Home ? 1f : 0.6f));
            Shader.SetGlobalVector(IdLit, L(clit)); Shader.SetGlobalVector(IdShade, L(cshd));
            float sunVis = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.09f, 0.03f, elev)) * (1f - gray * 0.9f);
            sunVis = Mathf.Max(sunVis, space);
            Shader.SetGlobalVector(IdSun, new Vector4(sunDir.x, sunDir.y, sunDir.z, sunVis));
            Shader.SetGlobalVector(IdLight, new Vector4(lightDir.x, lightDir.y, lightDir.z, p.Airless || !Settings.Clouds ? 0f : (1f - gray) * (1f - Mathf.InverseLerp(0.75f, 0.95f, _cover))));
            Shader.SetGlobalVector(IdSunCol, L(sunCol));
            var c = PlanetView.Center;
            Shader.SetGlobalVector(IdPlanet, new Vector4(c.x, c.y, c.z, PlanetView.Radius));
            Shader.SetGlobalFloat(IdSpace, space);
            Shader.SetGlobalVector(IdZen, L(zen)); Shader.SetGlobalVector(IdHor, L(hor)); Shader.SetGlobalVector(IdDusk, L(p.Dusk, dusk));
            Shader.SetGlobalVector(IdMoon, new Vector4(moonDir.x, moonDir.y, moonDir.z, p.Home ? Mathf.Clamp01(night * 1.3f - 0.2f) * (1f - gray * 0.95f) * (1f - space) : 0f));
            float disc = sunVis * (space > 0.3f ? 1f : Mathf.Clamp01(Mathf.InverseLerp(-0.05f, 0.02f, elev)));
            Shader.SetGlobalVector(IdK, new Vector4(Mathf.Clamp01(night * 1.4f - 0.3f), gray, disc, 1f - 0.00045f * p.SunSize * p.SunSize));
            Shader.SetGlobalVector(IdFlora, L(p.FloraCol, p.Home ? 0f : p.FloraTint)); Shader.SetGlobalVector(IdGround, L(p.GroundTint));
            Shader.SetGlobalColor("_BF_SkyZenith", zen * 1.15f);
            Shader.SetGlobalColor("_BF_SkyHorizon", hor);

            // ── Lumière ambiante
            // lieux fermés : les objets proches s'assombrissent et prennent la teinte des lampes voisines (le décor a sa propre lumière)
            if (Time.unscaledTime > _nextProbe) { _nextProbe = Time.unscaledTime + 0.18f; _sky1 = 1f; _lamp1 = Vector3.zero; if (w != null && !w.IsModelMap && VRRig.Instance != null) BlockLight.Probe(w, VRRig.Instance.Head.position, out _sky1, out _lamp1); }
            float soft = 1f - Mathf.Exp(-Time.deltaTime * 4f); _sky0 = Mathf.Lerp(_sky0, _sky1, soft); _lamp0 = Vector3.Lerp(_lamp0, _lamp1, soft);
            float kIn = Mathf.Lerp(1f, 0.30f, Mathf.Max(Indoor, 1f - _sky0)), kg = Mathf.Pow(kIn, 0.4545f); Shader.SetGlobalVector("_BF_Probe", new Vector4(_lamp0.x, _lamp0.y, _lamp0.z, 1f / kIn)); Shader.SetGlobalFloat("_BF_Dark", Powers.Has(Powers.NightVision) ? 0.85f : 0.20f);
            var aSky = Mix(new Color(0.17f, 0.22f, 0.38f), new Color(0.62f, 0.70f, 0.85f), day);
            var aEq = Mix(new Color(0.12f, 0.14f, 0.23f), new Color(0.50f, 0.50f, 0.52f), day);
            var aGr = Mix(new Color(0.055f, 0.06f, 0.09f), new Color(0.28f, 0.25f, 0.22f), day);
            if (!p.Home) { aSky = Mix(aSky, zen * 1.05f + new Color(0.06f, 0.06f, 0.06f), 0.45f); aEq = Mix(aEq, hor * 0.62f, 0.5f); aGr = Mix(aGr, Mul(p.FarGround, 0.3f * gl), 0.5f); }
            aSky = Mix(aSky, Mul(new Color(0.50f, 0.52f, 0.58f), lum), gray * 0.8f); aEq = Mix(aEq, Mul(new Color(0.42f, 0.43f, 0.46f), lum), gray * 0.8f);
            aSky = Mix(aSky, new Color(1f, 0.72f, 0.6f) * 0.55f, dusk * 0.35f);
            float amb = Mathf.Lerp(1f, p.Airless ? 0.30f : 0.38f, space) * kg; fl *= kIn; Color Lamp(Color q) { var l = q.linear; return new Color(l.r + _lamp0.x, l.g + _lamp0.y, l.b + _lamp0.z, 1f).gamma; }
            RenderSettings.ambientSkyColor = Lamp(aSky * amb + fl); RenderSettings.ambientEquatorColor = Lamp(aEq * amb + fl); RenderSettings.ambientGroundColor = Lamp(aGr * amb);

            // ── Brouillard et distance de vue : plus on monte, plus on voit loin
            float ff = WeatherSystem.FogFactor * p.FogMul;
            float fd = Settings.FogDistance * ff;
            float clear = Mathf.Clamp01((ff - 0.45f) / 0.5f);
            float end = fd * Mathf.Lerp(1f, 4.2f, clear);
            if (map == CityBuilder.Map) end = Mathf.Max(end, 900f * Mathf.Max(0.3f, WeatherSystem.FogFactor));
            float alt = Mathf.Max(0f, headY - 24f);
            end = Mathf.Lerp(end, 6500f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 420f, alt)));
            float start = end * Mathf.Lerp(0.04f, 0.16f, clear);
            if (p.Airless) { start = 9000f; end = 30000f; }
            var fogC = hor;
            // traversée de la couche de nuages
            float cross = 1f - Mathf.Clamp01(Mathf.Abs(headY - DeckY) / 13f);
            if (cross > 0f && _cover > 0.3f && !p.Airless && p.Type != PlanetType.Gazeuse) { end = Mathf.Lerp(end, map == 2 ? 46f : 16f, Mathf.Sqrt(cross)); start = Mathf.Lerp(start, 0f, cross); fogC = Mix(fogC, clit, cross * 0.8f); }
            if (space > 0.001f && !p.Airless) { start = Mathf.Lerp(start, 9000f, space); end = Mathf.Lerp(end, 40000f, space * space); }
            if (Time.unscaledTime < EnvironmentController.FogOverrideUntil)
            {   // brouillard épais déclenché par le live
                fogC = Mix(fogC, Mul(new Color(0.62f, 0.64f, 0.68f), Mathf.Lerp(0.25f, 1f, day)), 0.85f);
                start = 0.5f; end = Mathf.Min(end, EnvironmentController.FogOverrideEnd);
            }
            if (underwater)
            {
                fogC = Mul(p.Home ? new Color(0.04f, 0.21f, 0.26f) : Mix(p.LiquidCol, Color.black, 0.45f), Mathf.Lerp(0.3f, 1f, day));
                start = 0.5f; end = 22f;
            }
            RenderSettings.fogColor = fogC; RenderSettings.fogStartDistance = start; RenderSettings.fogEndDistance = end;
            var rig = VRRig.Instance;
            if (rig != null)
            {
                rig.Cam.farClipPlane = space > 0.01f || alt > 60f || !p.Home ? 32000f : Mathf.Max(end + 60f, 900f);
                rig.Cam.nearClipPlane = alt > 160f && !rig.Grounded ? 0.08f : 0.03f;
            }

            // ── Mer de nuages (vue d'en haut)
            if (_deckR != null)
            {
                bool show = _cover > 0.05f && !p.Airless && headY > DeckY - 2f;
                if (_deckR.enabled != show) _deckR.enabled = show;
                if (show && rig != null) _deck.position = new Vector3(Mathf.Clamp(rig.Head.position.x, c.x - 4000f, c.x + 4000f), 0f, Mathf.Clamp(rig.Head.position.z, c.z - 4000f, c.z + 4000f));
            }
        }
    }
}
